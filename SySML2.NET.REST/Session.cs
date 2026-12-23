// ------------------------------------------------------------------------------------------------
// <copyright file="Session.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Runtime.Serialization;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;

    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Dal;
    using SysML2.NET.PSM;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;
    using SysML2.NET.REST.Exceptions;
    using SysML2.NET.Serializer.Json;

    using PimDataVersion = SysML2.NET.PIM.DTO.DataVersion;

    /// <summary>
    /// The <see cref="Session"/> holds the connection to a server of the Systems Modeling API and Services and the element model of its current commit
    /// </summary>
    /// <remarks>
    /// A <see cref="Session"/> is not thread-safe: it belongs to one scope, and each of its operations is awaited before the next one starts.
    /// </remarks>
    public class Session : ISession
    {
        /// <summary>
        /// The status codes that identify an unsupported operation, the only failures answered by a fallback request
        /// </summary>
        /// <remarks>
        /// A 400 is excluded: it cannot be told apart from a malformed query, which a fallback would hide.
        /// </remarks>
        private static readonly HashSet<HttpStatusCode> UnsupportedQueryStatusCodes = [HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotImplemented];

        /// <summary>
        /// The <see cref="IHttpClientFactory"/> that creates a new <see cref="HttpClient"/> for each opened connection
        /// </summary>
        private readonly IHttpClientFactory httpClientFactory;

        /// <summary>
        /// The <see cref="IDeSerializer"/> handed to each <see cref="PsmApiClient"/>
        /// </summary>
        private readonly IDeSerializer deSerializer;

        /// <summary>
        /// The <see cref="ISerializer"/> handed to each <see cref="PsmApiClient"/>
        /// </summary>
        private readonly ISerializer serializer;

        /// <summary>
        /// The <see cref="ILoggerFactory"/> handed to each <see cref="PsmApiClient"/>
        /// </summary>
        private readonly ILoggerFactory loggerFactory;

        /// <summary>
        /// The logger for session operations.
        /// </summary>
        private readonly ILogger<Session> logger;

        /// <summary>
        /// Identifiers applied since the last explicit model navigation.
        /// </summary>
        private readonly HashSet<Guid> appliedCommits = [];

        /// <summary>
        /// The project usages read per commit on the open connection; a commit is immutable (Systems Modeling API and Services §7.1.2), so they are read once
        /// </summary>
        private readonly Dictionary<Guid, IReadOnlyList<ProjectUsage>> usagesByCommit = [];

        /// <summary>
        /// The project of each used commit known on the open connection, which every request for its elements or usages needs
        /// </summary>
        private readonly Dictionary<Guid, Guid> usedProjects = [];

        /// <summary>
        /// The commits searched after each used commit when its elements are explicitly resolved, as found by walking its usages
        /// </summary>
        private readonly Dictionary<Guid, IReadOnlyList<Guid>> usedSearchOrders = [];

        /// <summary>
        /// The owner of the pins on the used elements the loaded commit references, or <c>null</c> when none are pinned
        /// </summary>
        private Guid? pinOwner;

        /// <summary>
        /// Whether the resolution of the loaded commit's used elements ran to completion, so that only an interrupted one is resumed by a same-commit reload
        /// </summary>
        private bool usedElementsResolved;

        /// <summary>
        /// The project, commit and optional branch loaded in the <see cref="Assembler"/>, or <c>null</c> when no model is loaded.
        /// </summary>
        private (Guid ProjectId, Guid? CommitId, Guid? BranchId)? loadedCommit;

        /// <summary>
        /// The number of times the session was closed, so that a model read before a close is not loaded after it
        /// </summary>
        private int generation;

        /// <summary>
        /// Initializes a new instance of the <see cref="Session"/> class
        /// </summary>
        /// <param name="httpClientFactory">
        /// The <see cref="IHttpClientFactory"/> that creates a new <see cref="HttpClient"/> for each opened connection
        /// </param>
        /// <param name="deSerializer">
        /// The <see cref="IDeSerializer"/> that reads the response payloads
        /// </param>
        /// <param name="serializer">
        /// The <see cref="ISerializer"/> that writes the request payloads
        /// </param>
        /// <param name="assembler">
        /// The <see cref="IAssembler"/> that holds the element model of the current commit
        /// </param>
        /// <param name="loggerFactory">
        /// The <see cref="ILoggerFactory"/> used to set up logging, or <c>null</c> to disable logging
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="httpClientFactory"/>, <paramref name="deSerializer"/>, <paramref name="serializer"/> or <paramref name="assembler"/> is <c>null</c>
        /// </exception>
        public Session(IHttpClientFactory httpClientFactory, IDeSerializer deSerializer, ISerializer serializer, IAssembler assembler, ILoggerFactory loggerFactory = null)
        {
            this.httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            this.deSerializer = deSerializer ?? throw new ArgumentNullException(nameof(deSerializer));
            this.serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            this.Assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));
            this.loggerFactory = loggerFactory;
            this.logger = loggerFactory == null ? NullLogger<Session>.Instance : loggerFactory.CreateLogger<Session>();
        }

        /// <summary>
        /// Gets the <see cref="IAssembler"/> that holds the element model of the current commit
        /// </summary>
        public IAssembler Assembler { get; }

        /// <summary>
        /// Gets the <see cref="IPsmApiClient"/> of the open connection, or <c>null</c> when the session is closed
        /// </summary>
        public IPsmApiClient Client { get; private set; }

        /// <summary>
        /// Gets the loaded project and branch, including a branch without a head, or null after detached loading or closing.
        /// </summary>
        public (Guid ProjectId, Guid BranchId)? CurrentBranch => this.loadedCommit is { BranchId: { } branchId } loaded ? (loaded.ProjectId, branchId) : null;

        /// <summary>
        /// Gets the project and commit whose element model the session holds, or <c>null</c> when it holds none
        /// </summary>
        public (Guid ProjectId, Guid CommitId)? CurrentCommit => this.loadedCommit is { CommitId: { } commitId } loaded ? (loaded.ProjectId, commitId) : null;

        /// <summary>
        /// Reads all changes of a direct successor and advances the current commit without changing the branch.
        /// </summary>
        /// <param name="projectId">The loaded project identifier.</param>
        /// <param name="branchId">The branch the commit belongs to.</param>
        /// <param name="commitId">The commit to apply.</param>
        /// <param name="parents">The parent identifiers, empty for an initial commit.</param>
        /// <param name="cancellationToken">The token that cancels retrieval.</param>
        /// <returns>The application result, including catch-up for a branch or parent mismatch and stale for a superseded read.</returns>
        /// <exception cref="ArgumentNullException">The parent collection is null.</exception>
        /// <exception cref="ArgumentException">An identifier is empty or the changes have invalid identities.</exception>
        /// <exception cref="InvalidOperationException">
        /// The session is closed, the project is not loaded or assembly fails after validation.
        /// In the last case, the session invalidates the loaded revision and <see cref="CurrentCommit"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="RepeatedPageCursorException">The server repeats a cursor while reading changes, leaving the loaded revision unchanged.</exception>
        /// <exception cref="OperationCanceledException">Retrieval is cancelled.</exception>
        /// <exception cref="NotSupportedException">A change cannot be assembled as an element.</exception>
        /// <exception cref="PsmApiException">Resolving the used elements fails after the commit is applied; its references into used projects stay unresolved.</exception>
        public async Task<CommitApplication> ApplyCommit(Guid projectId, Guid branchId, Guid commitId, IReadOnlyList<Guid> parents, CancellationToken cancellationToken)
        {
            parents = parents ?? throw new ArgumentNullException(nameof(parents));

            if (projectId == Guid.Empty)
            {
                throw new ArgumentException("A project identifier is required.", nameof(projectId));
            }

            if (branchId == Guid.Empty)
            {
                throw new ArgumentException("A branch identifier is required.", nameof(branchId));
            }

            if (commitId == Guid.Empty)
            {
                throw new ArgumentException("A commit identifier is required.", nameof(commitId));
            }

            if (parents.Contains(Guid.Empty))
            {
                throw new ArgumentException("A parent identifier cannot be empty.", nameof(parents));
            }

            var client = this.QueryOpenClient();
            cancellationToken.ThrowIfCancellationRequested();

            using var deferral = this.Assembler.DeferUsedElementEviction();

            if (this.loadedCommit is not { } loaded || loaded.ProjectId != projectId)
            {
                throw new InvalidOperationException("The commit's project is not loaded.");
            }

            if (loaded.BranchId != branchId)
            {
                return CommitApplication.CatchUpRequired;
            }

            if (this.appliedCommits.Contains(commitId))
            {
                if (loaded.CommitId == commitId && !this.usedElementsResolved)
                {
                    await this.ResolveUsedElementsAsync(client, projectId, commitId, this.generation, cancellationToken);
                }

                return CommitApplication.AlreadyApplied;
            }

            if (loaded.CommitId is { } head ? parents.Count != 1 || parents[0] != head : parents.Count != 0)
            {
                return CommitApplication.CatchUpRequired;
            }

            var readGeneration = this.generation;
            var versions = await PageReader.ReadAllAsync((parameters, token) => client.GetChangesByProjectCommitAsync(projectId, commitId, parameters, cancellationToken: token),
                cancellationToken: cancellationToken);

            if (this.generation != readGeneration || this.loadedCommit != loaded)
            {
                return CommitApplication.Stale;
            }

            cancellationToken.ThrowIfCancellationRequested();
            this.SynchronizeChanges(versions.Select(version => version.ToPim()).Where(version => version.Payload is not ProjectUsage));
            this.loadedCommit = loaded with { CommitId = commitId };
            this.appliedCommits.Add(commitId);
            await this.ResolveUsedElementsAsync(client, projectId, commitId, readGeneration, cancellationToken);
            return CommitApplication.Applied;
        }

        /// <summary>
        /// Opens a browse handle on a used commit, reading its root elements only
        /// </summary>
        /// <param name="usedProjectId">The project of the used commit</param>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="cancellationToken">The token that cancels the read</param>
        /// <returns>The handle, pinning the roots until it is disposed</returns>
        /// <exception cref="ArgumentException">An identifier is empty.</exception>
        /// <exception cref="InvalidOperationException">The session is closed, or was closed during the read.</exception>
        /// <exception cref="RepeatedPageCursorException">The server repeats a cursor while reading the roots.</exception>
        /// <exception cref="PsmApiException">The read fails.</exception>
        /// <exception cref="OperationCanceledException">The read is cancelled.</exception>
        public async Task<UsedCommitBrowser> BrowseAsync(Guid usedProjectId, Guid usedCommitId, CancellationToken cancellationToken)
        {
            ValidateUsedCommit(usedProjectId, usedCommitId);

            var client = this.QueryOpenClient();
            var readGeneration = this.generation;

            using var deferral = this.Assembler.DeferUsedElementEviction();

            this.RegisterUsedCommit(usedProjectId, usedCommitId);

            var roots = await PageReader.ReadAllAsync((parameters, token) => client.GetRootsByProjectCommitAsync(usedProjectId, usedCommitId, excludeUsed: true, queryParameters: parameters, cancellationToken: token),
                cancellationToken: cancellationToken);

            return this.OpenBrowser(usedProjectId, usedCommitId, roots, roots, readGeneration, cancellationToken);
        }

        /// <summary>
        /// Closes the connection to the server and drops the element model it read
        /// </summary>
        public void Close()
        {
            this.generation++;
            this.SetLoadedCommit(null);
            this.Assembler.Synchronize([], this.Assembler.Cache.Keys.ToList());
            this.Assembler.ClearUsedElements();
            this.pinOwner = null;
            this.usagesByCommit.Clear();
            this.usedProjects.Clear();
            this.usedSearchOrders.Clear();
            this.Client = null;
        }

        /// <summary>
        /// Loads the element model of the head of a branch into the <see cref="Assembler"/>, leaving it empty when the branch has no commit
        /// </summary>
        /// <param name="projectId">
        /// The identifier of the project
        /// </param>
        /// <param name="branchId">
        /// The identifier of the branch
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the operation
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The session is closed or diff assembly fails after validation.
        /// In the last case, the session invalidates the loaded revision and <see cref="CurrentCommit"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="RepeatedPageCursorException">The server repeats a cursor while reading elements, leaving the loaded revision unchanged.</exception>
        /// <exception cref="OperationCanceledException">Loading was cancelled.</exception>
        /// <exception cref="PsmApiException">Resolving the used elements fails after the commit is loaded; its references into used projects stay unresolved.</exception>
        public async Task LoadBranchHead(Guid projectId, Guid branchId, CancellationToken cancellationToken)
        {
            var client = this.QueryOpenClient();
            var readGeneration = this.generation;

            using var deferral = this.Assembler.DeferUsedElementEviction();

            var branch = await client.GetBranchesByProjectAndIdAsync(projectId, branchId, cancellationToken: cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            if (branch.Head is { } headId)
            {
                await this.LoadCommitAsync(client, projectId, headId, branchId, readGeneration, cancellationToken);
            }
            else
            {
                this.Load((projectId, null, branchId), [], readGeneration);
                await this.ResolveUsedElementsAsync(client, projectId, null, readGeneration, cancellationToken);
            }
        }

        /// <summary>
        /// Loads the element model of a commit into the <see cref="Assembler"/>, read once per commit since a commit is immutable (Systems Modeling API and Services §7.1.2)
        /// </summary>
        /// <param name="projectId">
        /// The identifier of the project
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the operation
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The session is closed or diff assembly fails after validation.
        /// In the last case, the session invalidates the loaded revision and <see cref="CurrentCommit"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="RepeatedPageCursorException">The server repeats a cursor while reading elements, leaving the loaded revision unchanged.</exception>
        /// <exception cref="OperationCanceledException">Loading was cancelled.</exception>
        /// <exception cref="PsmApiException">Resolving the used elements fails after the commit is loaded; its references into used projects stay unresolved.</exception>
        public async Task LoadCommit(Guid projectId, Guid commitId, CancellationToken cancellationToken)
        {
            var client = this.QueryOpenClient();

            using var deferral = this.Assembler.DeferUsedElementEviction();

            await this.LoadCommitAsync(client, projectId, commitId, null, this.generation, cancellationToken);
        }

        /// <summary>
        /// Loads a commit and publishes its optional branch alongside it.
        /// </summary>
        /// <param name="client">The connection that started the load.</param>
        /// <param name="projectId">The project identifier.</param>
        /// <param name="commitId">The commit identifier.</param>
        /// <param name="branchId">The branch identifier, or null for a detached commit.</param>
        /// <param name="readGeneration">The connection generation at the start of the load.</param>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>The completion of the load.</returns>
        private async Task LoadCommitAsync(IPsmApiClient client, Guid projectId, Guid commitId, Guid? branchId, int readGeneration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (readGeneration != this.generation)
            {
                return;
            }

            if (this.CurrentCommit == (projectId, commitId))
            {
                if (this.loadedCommit.Value.BranchId != branchId)
                {
                    this.SetLoadedCommit((projectId, commitId, branchId));
                }

                if (this.usedElementsResolved)
                {
                    this.PinReferencedUsedElements();
                }
                else
                {
                    await this.ResolveUsedElementsAsync(client, projectId, commitId, readGeneration, cancellationToken);
                }

                return;
            }

            if (this.CurrentCommit is { } current && current.ProjectId == projectId)
            {
                var differences = await this.ReadDifferencesAsync(client, projectId, current.CommitId, commitId, cancellationToken);

                if (readGeneration != this.generation)
                {
                    return;
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (differences != null && this.TryApplyDifferences(differences))
                {
                    this.SetLoadedCommit((projectId, commitId, branchId));
                    await this.ResolveUsedElementsAsync(client, projectId, commitId, readGeneration, cancellationToken);
                    return;
                }
            }

            var elements = await ReadElementsAsync(client, projectId, commitId, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            this.Load((projectId, commitId, branchId), elements, readGeneration);
            await this.ResolveUsedElementsAsync(client, projectId, commitId, readGeneration, cancellationToken);
        }

        /// <summary>
        /// Reads every element of a used commit on explicit request, shallow, and opens a handle that pins them all until it is disposed
        /// </summary>
        /// <param name="usedProjectId">The project of the used commit</param>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="cancellationToken">The token that cancels the read</param>
        /// <returns>The handle, whose <see cref="UsedCommitBrowser.Roots"/> are the elements without an owning relationship</returns>
        /// <exception cref="ArgumentException">An identifier is empty.</exception>
        /// <exception cref="InvalidOperationException">The session is closed, or was closed during the read.</exception>
        /// <exception cref="RepeatedPageCursorException">The server repeats a cursor while reading the elements.</exception>
        /// <exception cref="PsmApiException">The read fails.</exception>
        /// <exception cref="OperationCanceledException">The read is cancelled.</exception>
        public async Task<UsedCommitBrowser> LoadUsedProjectAsync(Guid usedProjectId, Guid usedCommitId, CancellationToken cancellationToken)
        {
            ValidateUsedCommit(usedProjectId, usedCommitId);

            var client = this.QueryOpenClient();
            var readGeneration = this.generation;

            using var deferral = this.Assembler.DeferUsedElementEviction();

            this.RegisterUsedCommit(usedProjectId, usedCommitId);

            var elements = await ReadElementsAsync(client, usedProjectId, usedCommitId, cancellationToken);

            return this.OpenBrowser(usedProjectId, usedCommitId, elements, elements.Where(element => element.OwningRelationship == null), readGeneration, cancellationToken);
        }

        /// <summary>
        /// Opens a connection to the server, replacing any open connection, and reads the first page of its projects
        /// </summary>
        /// <param name="baseAddress">
        /// The absolute base address of the server
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the operation
        /// </param>
        /// <returns>
        /// The first page of the projects of the server
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="baseAddress"/> is <c>null</c>
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="baseAddress"/> is not absolute
        /// </exception>
        public async Task<PagedResult<Project>> Open(Uri baseAddress, CancellationToken cancellationToken)
        {
#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(baseAddress);
#else
            if (baseAddress is null)
            {
                throw new ArgumentNullException(nameof(baseAddress));
            }
#endif

            if (!baseAddress.IsAbsoluteUri)
            {
                throw new ArgumentException("The base address must be absolute", nameof(baseAddress));
            }

            this.Close();

            var httpClient = this.httpClientFactory.CreateClient(nameof(Session));

            // a relative request URI drops the last path segment of a base address that does not end with a slash
            httpClient.BaseAddress = baseAddress.AbsoluteUri.EndsWith('/') ? baseAddress : new Uri($"{baseAddress.AbsoluteUri}/");

            var client = new PsmApiClient(httpClient, this.deSerializer, this.serializer, this.loggerFactory);

            var projects = await client.GetProjectsAsync(cancellationToken: cancellationToken);

            this.Client = client;

            return projects;
        }

        /// <summary>
        /// Resolves the direct references of used elements on request, reading only the missing targets; the targets read stay shallow
        /// </summary>
        /// <param name="elementIds">The identifiers of the used elements whose own references are resolved, each taken from the first used commit of the loaded commit that stores it</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The used POCOs whose references were applied; identifiers not stored are skipped</returns>
        /// <exception cref="ArgumentNullException">The identifier sequence is null.</exception>
        /// <exception cref="InvalidOperationException">The session is closed or holds no commit.</exception>
        /// <exception cref="PsmApiException">A request fails other than as an unsupported operation.</exception>
        /// <exception cref="OperationCanceledException">Resolution is cancelled.</exception>
        public async Task<IReadOnlyList<SysML2.NET.Core.POCO.Root.Elements.IElement>> ResolveAsync(IEnumerable<Guid> elementIds, CancellationToken cancellationToken)
        {
            elementIds = elementIds ?? throw new ArgumentNullException(nameof(elementIds));

            var client = this.QueryOpenClient();

            if (this.CurrentCommit == null)
            {
                throw new InvalidOperationException("The session holds no commit");
            }

            var readGeneration = this.generation;
            var resolved = new List<SysML2.NET.Core.POCO.Root.Elements.IElement>();

            using var deferral = this.Assembler.DeferUsedElementEviction();

            var requested = elementIds.Distinct()
                .Select(elementId => (UsedCommitId: this.Assembler.UsedCommitIds.FirstOrDefault(usedCommitId => this.Assembler.UsedElements.TryGetElement(usedCommitId, elementId, out _)), ElementId: elementId))
                .Where(key => key.UsedCommitId != Guid.Empty)
                .GroupBy(key => key.UsedCommitId, key => key.ElementId)
                .ToList();

            foreach (var group in requested)
            {
                var elements = await this.ResolveUsedCommitAsync(client, group.Key, [.. group], readGeneration, cancellationToken);

                if (elements == null)
                {
                    return [];
                }

                resolved.AddRange(elements);
            }

            this.PinReferencedUsedElements();
            return resolved;
        }

        /// <summary>
        /// Reads the owned relationships of an element of a browsed commit and the elements they own, reading only those not stored yet, and pins them under the handle
        /// </summary>
        /// <param name="browser">The handle on the used commit</param>
        /// <param name="elementId">The identifier of the expanded element</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The owned related elements of the element's owned relationships, in order; empty when the used commit does not hold the element</returns>
        internal async Task<IReadOnlyList<SysML2.NET.Core.POCO.Root.Elements.IElement>> ExpandAsync(UsedCommitBrowser browser, Guid elementId, CancellationToken cancellationToken)
        {
            var client = this.QueryBrowserClient(browser);

            using var deferral = this.Assembler.DeferUsedElementEviction();

            await this.ReadMissingBrowsedAsync(client, browser, [elementId], cancellationToken);

            if (!this.Assembler.TryGetUsedElementDto(browser.UsedCommitId, elementId, out var node))
            {
                return [];
            }

            await this.ReadMissingBrowsedAsync(client, browser, node.OwnedRelationship, cancellationToken);

            var memberIds = node.OwnedRelationship
                .Select(relationshipId => this.Assembler.TryGetUsedElementDto(browser.UsedCommitId, relationshipId, out var relationship) ? relationship : null)
                .OfType<IRelationship>()
                .SelectMany(relationship => relationship.OwnedRelatedElement)
                .ToList();

            await this.ReadMissingBrowsedAsync(client, browser, memberIds, cancellationToken);

            return this.QueryUsedElements(browser.UsedCommitId, memberIds);
        }

        /// <summary>
        /// Queries a browsed commit for the elements with a declared name and pins them under the handle
        /// </summary>
        /// <param name="browser">The handle on the used commit</param>
        /// <param name="declaredName">The declared name to match exactly</param>
        /// <param name="cancellationToken">The token that cancels the query</param>
        /// <returns>The matching elements</returns>
        internal async Task<IReadOnlyList<SysML2.NET.Core.POCO.Root.Elements.IElement>> FindByNameAsync(UsedCommitBrowser browser, string declaredName, CancellationToken cancellationToken)
        {
            var client = this.QueryBrowserClient(browser);

            using var deferral = this.Assembler.DeferUsedElementEviction();

            var query = CreateQuery("declaredName", PrimitiveConstraintRequestOperator.equalto, [ConstraintValue.From(declaredName)]);
            var data = await PageReader.ReadAllAsync((parameters, token) => client.GetQueryResultsByProjectIdQueryPostAsync(browser.UsedProjectId, query, browser.UsedCommitId, parameters, cancellationToken: token),
                cancellationToken: cancellationToken);

            this.ThrowIfClosedSince(browser.Generation);
            cancellationToken.ThrowIfCancellationRequested();

            var matches = data.OfType<IElement>().ToList();
            this.StoreBrowsed(browser, matches);

            return this.QueryUsedElements(browser.UsedCommitId, matches.Select(match => match.Id));
        }

        /// <summary>
        /// Releases the pins of a disposed handle, unless the session was closed since it was opened
        /// </summary>
        /// <param name="browser">The disposed handle</param>
        internal void ReleaseBrowser(UsedCommitBrowser browser)
        {
            if (browser.Generation == this.generation)
            {
                this.Assembler.ReleaseUsedElements(browser.PinOwner);
            }
        }

        /// <summary>
        /// Resolves the direct references of elements of a browsed commit and pins them, with the targets read, under the handle
        /// </summary>
        /// <param name="browser">The handle on the used commit</param>
        /// <param name="elementIds">The identifiers of the elements whose references are resolved</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The POCOs whose references were applied; identifiers the used commit does not store are skipped</returns>
        internal async Task<IReadOnlyList<SysML2.NET.Core.POCO.Root.Elements.IElement>> ResolveBrowsedAsync(UsedCommitBrowser browser, IEnumerable<Guid> elementIds, CancellationToken cancellationToken)
        {
            var client = this.QueryBrowserClient(browser);

            using var deferral = this.Assembler.DeferUsedElementEviction();

            var stored = elementIds.Distinct().Where(elementId => this.Assembler.UsedElements.TryGetElement(browser.UsedCommitId, elementId, out _)).ToList();

            if (stored.Count == 0)
            {
                return [];
            }

            var resolved = await this.ResolveUsedCommitAsync(client, browser.UsedCommitId, stored, browser.Generation, cancellationToken);

            this.ThrowIfClosedSince(browser.Generation);
            this.Assembler.PinUsedElements(browser.PinOwner, browser.UsedCommitId, stored);

            return resolved;
        }

        /// <summary>
        /// Rejects an empty used project or commit identifier
        /// </summary>
        /// <param name="usedProjectId">The project of the used commit</param>
        /// <param name="usedCommitId">The used commit</param>
        /// <exception cref="ArgumentException">An identifier is empty.</exception>
        private static void ValidateUsedCommit(Guid usedProjectId, Guid usedCommitId)
        {
            if (usedProjectId == Guid.Empty)
            {
                throw new ArgumentException("A used project identifier is required.", nameof(usedProjectId));
            }

            if (usedCommitId == Guid.Empty)
            {
                throw new ArgumentException("A used commit identifier is required.", nameof(usedCommitId));
            }
        }

        /// <summary>
        /// Stores the elements read for a handle and opens it, unless the session was closed during the read
        /// </summary>
        /// <param name="usedProjectId">The project of the used commit</param>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="elements">The elements read, all pinned under the handle</param>
        /// <param name="roots">The elements exposed as the handle's roots</param>
        /// <param name="readGeneration">The connection generation at the start of the read</param>
        /// <param name="cancellationToken">The token that cancels the read</param>
        /// <returns>The handle</returns>
        /// <exception cref="InvalidOperationException">The session was closed during the read.</exception>
        private UsedCommitBrowser OpenBrowser(Guid usedProjectId, Guid usedCommitId, IReadOnlyCollection<IElement> elements, IEnumerable<IElement> roots, int readGeneration,
            CancellationToken cancellationToken)
        {
            this.ThrowIfClosedSince(readGeneration);
            cancellationToken.ThrowIfCancellationRequested();

            var browser = new UsedCommitBrowser(this, usedProjectId, usedCommitId, readGeneration);
            this.StoreBrowsed(browser, elements);
            browser.Roots = this.QueryUsedElements(usedCommitId, roots.Select(root => root.Id));

            return browser;
        }

        /// <summary>
        /// Queries the connection a handle reads through
        /// </summary>
        /// <param name="browser">The handle</param>
        /// <returns>The <see cref="Client"/></returns>
        /// <exception cref="InvalidOperationException">The session was closed since the handle was opened.</exception>
        private IPsmApiClient QueryBrowserClient(UsedCommitBrowser browser)
        {
            this.ThrowIfClosedSince(browser.Generation);
            return this.QueryOpenClient();
        }

        /// <summary>
        /// Queries the stored POCOs of <paramref name="elementIds"/> in a used commit, each listed once
        /// </summary>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="elementIds">The identifiers of the elements</param>
        /// <returns>The stored POCOs, in the order of <paramref name="elementIds"/></returns>
        private IReadOnlyList<SysML2.NET.Core.POCO.Root.Elements.IElement> QueryUsedElements(Guid usedCommitId, IEnumerable<Guid> elementIds)
        {
            return [.. elementIds.Distinct()
                .Select(elementId => this.Assembler.UsedElements.TryGetElement(usedCommitId, elementId, out var element) ? element : null)
                .Where(element => element != null)];
        }

        /// <summary>
        /// Reads the <paramref name="elementIds"/> a browsed commit does not store yet with one query, then pins every stored one under the handle
        /// </summary>
        /// <param name="client">The connection the handle reads through</param>
        /// <param name="browser">The handle on the used commit</param>
        /// <param name="elementIds">The identifiers of the elements</param>
        /// <param name="cancellationToken">The token that cancels the read</param>
        /// <returns>The completion of the read</returns>
        /// <exception cref="InvalidOperationException">The session was closed during the read.</exception>
        private async Task ReadMissingBrowsedAsync(IPsmApiClient client, UsedCommitBrowser browser, IReadOnlyCollection<Guid> elementIds, CancellationToken cancellationToken)
        {
            var missing = elementIds.Where(elementId => !this.Assembler.TryGetUsedElementDto(browser.UsedCommitId, elementId, out _)).ToHashSet();

            if (missing.Count > 0)
            {
                var elements = await this.ReadUsedElementsAsync(client, browser.UsedProjectId, browser.UsedCommitId, missing, cancellationToken);

                this.ThrowIfClosedSince(browser.Generation);
                cancellationToken.ThrowIfCancellationRequested();
                this.Assembler.SynchronizeUsed(browser.UsedCommitId, elements);
            }

            this.Assembler.PinUsedElements(browser.PinOwner, browser.UsedCommitId, elementIds.Where(elementId => this.Assembler.TryGetUsedElementDto(browser.UsedCommitId, elementId, out _)));
        }

        /// <summary>
        /// Stores the elements read for a handle and pins them under it
        /// </summary>
        /// <param name="browser">The handle on the used commit</param>
        /// <param name="elements">The elements read</param>
        private void StoreBrowsed(UsedCommitBrowser browser, IReadOnlyCollection<IElement> elements)
        {
            this.Assembler.SynchronizeUsed(browser.UsedCommitId, elements);
            this.Assembler.PinUsedElements(browser.PinOwner, browser.UsedCommitId, elements.Select(element => element.Id));
        }

        /// <summary>
        /// Rejects an operation that started before the session was last closed
        /// </summary>
        /// <param name="readGeneration">The connection generation when the operation started</param>
        /// <exception cref="InvalidOperationException">The session was closed since.</exception>
        private void ThrowIfClosedSince(int readGeneration)
        {
            if (readGeneration != this.generation)
            {
                throw new InvalidOperationException("The session was closed since the operation started");
            }
        }

        /// <summary>
        /// Reads every difference before changing the model, returning null when a full load is needed.
        /// </summary>
        /// <param name="client">The client that started the load.</param>
        /// <param name="projectId">The common project identifier.</param>
        /// <param name="baseCommitId">The loaded commit identifier.</param>
        /// <param name="compareCommitId">The target commit identifier.</param>
        /// <param name="cancellationToken">The token that cancels retrieval.</param>
        /// <returns>The complete diff, or null if the server cannot provide it.</returns>
        private async Task<IReadOnlyList<DataDifference>> ReadDifferencesAsync(IPsmApiClient client, Guid projectId, Guid baseCommitId, Guid compareCommitId,
            CancellationToken cancellationToken)
        {
            try
            {
                return await PageReader.ReadAllAsync((parameters, token) => client.DiffAsync(projectId, baseCommitId, compareCommitId, parameters, cancellationToken: token),
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is PsmApiException or HttpRequestException or JsonException or SerializationException
                or InvalidOperationException or NotSupportedException or OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (this.logger.IsEnabled(LogLevel.Warning))
                {
                    this.logger.LogWarning(exception, "Could not read the diff from {BaseCommitId} to {CompareCommitId} in project {ProjectId}; falling back to a full load.", baseCommitId, compareCommitId, projectId);
                }

                return null;
            }
        }

        /// <summary>
        /// Creates a query whose single primitive constraint compares <paramref name="property"/> with <paramref name="values"/>
        /// </summary>
        /// <param name="property">The compared property</param>
        /// <param name="constraintOperator">The comparison operator</param>
        /// <param name="values">The compared values</param>
        /// <returns>The query</returns>
        private static QueryRequest CreateQuery(string property, PrimitiveConstraintRequestOperator constraintOperator, List<ConstraintValue> values)
        {
            return new QueryRequest { Where = new PrimitiveConstraintRequest { Property = property, Operator = constraintOperator, Value = values } };
        }

        /// <summary>
        /// Reads every page of the elements of a commit
        /// </summary>
        /// <param name="client">
        /// The <see cref="IPsmApiClient"/> of the open connection
        /// </param>
        /// <param name="projectId">
        /// The identifier of the project
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the operation
        /// </param>
        /// <returns>
        /// The elements of the commit
        /// </returns>
        /// <exception cref="RepeatedPageCursorException">
        /// Thrown when the server repeats a cursor while reading elements
        /// </exception>
        private static async Task<IReadOnlyList<IElement>> ReadElementsAsync(IPsmApiClient client, Guid projectId, Guid commitId, CancellationToken cancellationToken)
        {
            return await PageReader.ReadAllAsync((parameters, token) => client.GetElementsByProjectCommitAsync(projectId, commitId, excludeUsed: true, queryParameters: parameters, cancellationToken: token),
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Replaces the content of the <see cref="Assembler"/> with the elements of a commit, unless the session was closed while they were read
        /// </summary>
        /// <param name="commit">
        /// The project, commit and optional branch of the <paramref name="elements"/>, with a <c>null</c> commit for an empty branch.
        /// </param>
        /// <param name="elements">
        /// The elements of the commit
        /// </param>
        /// <param name="readGeneration">
        /// The <see cref="generation"/> when the read started
        /// </param>
        private void Load((Guid ProjectId, Guid? CommitId, Guid? BranchId) commit, IReadOnlyCollection<IElement> elements, int readGeneration)
        {
            if (this.generation != readGeneration)
            {
                return;
            }

            var keptIdentifiers = elements.Select(element => element.Id).ToHashSet();
            var deleted = this.Assembler.Cache.Keys.Where(identifier => !keptIdentifiers.Contains(identifier)).ToList();

            try
            {
                this.Assembler.Synchronize(elements, deleted);
            }
            catch
            {
                this.SetLoadedCommit(null);
                throw;
            }

            this.SetLoadedCommit(commit);
        }

        /// <summary>
        /// Pins the used elements the loaded commit references under a new owner, then releases the pins of the previous owner
        /// </summary>
        private void PinReferencedUsedElements()
        {
            var owner = Guid.NewGuid();

            this.Assembler.PinReferencedUsedElements(owner);

            if (this.pinOwner is { } previousOwner)
            {
                this.Assembler.ReleaseUsedElements(previousOwner);
            }

            this.pinOwner = owner;
        }

        /// <summary>
        /// Reads, one element at a time, the project usages that originate the <paramref name="elementIds"/> at a commit whose server declines the usage query
        /// </summary>
        /// <param name="client">The connection that started the load</param>
        /// <param name="projectId">The project of the commit</param>
        /// <param name="commitId">The commit</param>
        /// <param name="elementIds">The identifiers of the missing elements</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The project usages found</returns>
        private async Task<IReadOnlyList<ProjectUsage>> ProbeUsagesAsync(IPsmApiClient client, Guid projectId, Guid commitId, IEnumerable<Guid> elementIds, CancellationToken cancellationToken)
        {
            var usages = new List<ProjectUsage>();

            foreach (var elementId in elementIds)
            {
                try
                {
                    usages.Add(await client.GetProjectUsageByProjectCommitElementAsync(projectId, commitId, elementId, cancellationToken: cancellationToken));
                }
                catch (PsmApiException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
                {
                    if (this.logger.IsEnabled(LogLevel.Debug))
                    {
                        this.logger.LogDebug(exception, "No project usage originates the element {ElementId} at commit {CommitId}", elementId, commitId);
                    }
                }
                catch (PsmApiException exception) when (UnsupportedQueryStatusCodes.Contains(exception.StatusCode))
                {
                    this.logger.LogWarning(exception, "The server declines project usage lookups at commit {CommitId}; the elements it uses stay unresolved.", commitId);
                    break;
                }
            }

            return usages;
        }

        /// <summary>
        /// Queries the <see cref="IPsmApiClient"/> of the open connection
        /// </summary>
        /// <returns>
        /// The <see cref="Client"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the session is closed
        /// </exception>
        private IPsmApiClient QueryOpenClient() => this.Client ?? throw new InvalidOperationException("The session is closed");

        /// <summary>
        /// Queries the identifiers of the elements the loaded commit references but neither it nor its registered used commits hold
        /// </summary>
        /// <returns>The identifiers of the missing elements</returns>
        private HashSet<Guid> QueryMissingElements() => this.Assembler.QueryUnresolvedReferences().Select(reference => reference.TargetId).ToHashSet();

        /// <summary>
        /// Reads the project usages of a commit with one query, or by probing the usage of each given element when the server does not support the query
        /// </summary>
        /// <param name="client">The connection that started the load</param>
        /// <param name="projectId">The project of the commit</param>
        /// <param name="commitId">The commit</param>
        /// <param name="probedElements">The identifiers of the missing and referenced used elements, probed when the server does not support the query</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The project usages of the commit</returns>
        private async Task<IReadOnlyList<ProjectUsage>> ReadUsagesAsync(IPsmApiClient client, Guid projectId, Guid commitId, IReadOnlyCollection<Guid> probedElements, CancellationToken cancellationToken)
        {
            if (this.usagesByCommit.TryGetValue(commitId, out var usages))
            {
                return usages;
            }

            var query = CreateQuery("@type", PrimitiveConstraintRequestOperator.equalto, ["ProjectUsage"]);

            try
            {
                var data = await PageReader.ReadAllAsync((parameters, token) => client.GetQueryResultsByProjectIdQueryPostAsync(projectId, query, commitId, parameters, cancellationToken: token),
                    cancellationToken: cancellationToken);

                usages = [.. data.OfType<ProjectUsage>()];
                this.usagesByCommit[commitId] = usages;
                return usages;
            }
            catch (PsmApiException exception) when (UnsupportedQueryStatusCodes.Contains(exception.StatusCode))
            {
                this.logger.LogWarning(exception, "The server does not support the project usage query at commit {CommitId}; probing the usage of each element.", commitId);
                return await this.ProbeUsagesAsync(client, projectId, commitId, probedElements, cancellationToken);
            }
        }

        /// <summary>
        /// Reads the <paramref name="missing"/> elements a used commit holds with one query, or one at a time when the server does not support the query
        /// </summary>
        /// <param name="client">The connection that started the load</param>
        /// <param name="usedProjectId">The project of the used commit</param>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="missing">The identifiers of the missing elements</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The missing elements the used commit holds</returns>
        private async Task<IReadOnlyList<IElement>> ReadUsedElementsAsync(IPsmApiClient client, Guid usedProjectId, Guid usedCommitId, IReadOnlyCollection<Guid> missing, CancellationToken cancellationToken)
        {
            var query = CreateQuery("@id", PrimitiveConstraintRequestOperator.@in, [.. missing.Select(identifier => ConstraintValue.From(identifier.ToString()))]);

            try
            {
                var data = await PageReader.ReadAllAsync((parameters, token) => client.GetQueryResultsByProjectIdQueryPostAsync(usedProjectId, query, usedCommitId, parameters, cancellationToken: token),
                    cancellationToken: cancellationToken);

                return [.. data.OfType<IElement>().Where(element => missing.Contains(element.Id))];
            }
            catch (PsmApiException exception) when (UnsupportedQueryStatusCodes.Contains(exception.StatusCode))
            {
                this.logger.LogWarning(exception, "The server does not support the element query at commit {CommitId}; reading each missing element.", usedCommitId);
            }

            var elements = new List<IElement>();

            foreach (var identifier in missing)
            {
                try
                {
                    elements.Add(await client.GetElementByProjectCommitIdAsync(usedProjectId, usedCommitId, identifier, excludeUsed: true, cancellationToken: cancellationToken));
                }
                catch (PsmApiException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
                {
                    if (this.logger.IsEnabled(LogLevel.Debug))
                    {
                        this.logger.LogDebug(exception, "The element {ElementId} is not in commit {CommitId}", identifier, usedCommitId);
                    }
                }
            }

            return elements;
        }

        /// <summary>
        /// Records the project of a used commit, so that its elements and usages can be requested
        /// </summary>
        /// <param name="usedProjectId">The project of the used commit</param>
        /// <param name="usedCommitId">The used commit</param>
        /// <remarks>
        /// Every way a used commit enters the session, through a project usage, a browse handle or a whole-project load, records it here.
        /// </remarks>
        private void RegisterUsedCommit(Guid usedProjectId, Guid usedCommitId)
        {
            this.usedProjects[usedCommitId] = usedProjectId;
        }

        /// <summary>
        /// Resolves missing references level by level through the project usages of a commit: each level of used commits is registered, then queried once per commit
        /// for the missing elements, and the next level is read only while elements are still missing
        /// </summary>
        /// <param name="client">The connection that started the operation</param>
        /// <param name="commit">The project and commit whose usages are walked</param>
        /// <param name="registerUsedCommits">Registers the used commits found so far, in search order, as the place the references resolve</param>
        /// <param name="queryMissingElements">Queries the identifiers still missing</param>
        /// <param name="queryProbedElements">Queries the identifiers whose usage is probed when a server does not support the usage query</param>
        /// <param name="readGeneration">The connection generation at the start of the operation</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns><c>false</c> when the session was closed meanwhile</returns>
        private async Task<bool> ResolveLevelsAsync(IPsmApiClient client, (Guid ProjectId, Guid CommitId) commit, Action<IReadOnlyList<Guid>> registerUsedCommits, Func<HashSet<Guid>> queryMissingElements,
            Func<IReadOnlyCollection<Guid>> queryProbedElements, int readGeneration, CancellationToken cancellationToken)
        {
            var usedCommits = new List<Guid>();
            var visitedCommits = new HashSet<Guid> { commit.CommitId };
            var missing = queryMissingElements();

            if (this.CurrentCommit is { } loaded)
            {
                visitedCommits.Add(loaded.CommitId);
            }

            IReadOnlyList<(Guid ProjectId, Guid CommitId)> usingCommits = [commit];

            while (usingCommits.Count > 0)
            {
                var level = new List<ProjectUsage>();
                var probedElements = queryProbedElements();

                foreach (var (usingProjectId, usingCommitId) in usingCommits)
                {
                    var usages = await this.ReadUsagesAsync(client, usingProjectId, usingCommitId, probedElements, cancellationToken);

                    if (readGeneration != this.generation)
                    {
                        return false;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    level.AddRange(usages.Where(usage => usage.UsedCommit != Guid.Empty && visitedCommits.Add(usage.UsedCommit)));
                }

                foreach (var usage in level)
                {
                    this.RegisterUsedCommit(usage.UsedProject, usage.UsedCommit);
                }

                usedCommits.AddRange(level.Select(usage => usage.UsedCommit));
                registerUsedCommits(usedCommits);
                missing = queryMissingElements();

                foreach (var usage in level.TakeWhile(_ => missing.Count > 0))
                {
                    var elements = await this.ReadUsedElementsAsync(client, usage.UsedProject, usage.UsedCommit, missing, cancellationToken);

                    if (readGeneration != this.generation)
                    {
                        return false;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    this.Assembler.SynchronizeUsed(usage.UsedCommit, elements);
                    missing.ExceptWith(elements.Select(element => element.Id));
                }

                usingCommits = missing.Count == 0 ? [] : [.. level.Select(usage => (usage.UsedProject, usage.UsedCommit))];
            }

            if (missing.Count > 0 && this.logger.IsEnabled(LogLevel.Information))
            {
                this.logger.LogInformation("{MissingCount} referenced elements are found neither in commit {CommitId} nor in the commits it uses", missing.Count, commit.CommitId);
            }

            return true;
        }

        /// <summary>
        /// Resolves the direct references of the <paramref name="elementIds"/> of one used commit: the missing targets are read from that commit first, then level by level from the commits it uses
        /// </summary>
        /// <param name="client">The connection that started the operation</param>
        /// <param name="usedCommitId">The used commit holding the elements</param>
        /// <param name="elementIds">The identifiers of the used elements to resolve</param>
        /// <param name="readGeneration">The connection generation at the start of the operation</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The used POCOs whose references were applied, or <c>null</c> when the session was closed meanwhile</returns>
        private async Task<IReadOnlyList<SysML2.NET.Core.POCO.Root.Elements.IElement>> ResolveUsedCommitAsync(IPsmApiClient client, Guid usedCommitId, IReadOnlyList<Guid> elementIds, int readGeneration,
            CancellationToken cancellationToken)
        {
            var resolved = this.Assembler.ResolveUsedReferences(usedCommitId, elementIds, this.usedSearchOrders.TryGetValue(usedCommitId, out var searchOrder) ? searchOrder : []);

            HashSet<Guid> QueryMissingTargets() => this.Assembler.QueryUnresolvedUsedReferences()
                .Where(reference => resolved.Any(element => ReferenceEquals(element, reference.Referencing)))
                .Select(reference => reference.TargetId)
                .ToHashSet();

            var missing = QueryMissingTargets();

            if (missing.Count == 0)
            {
                return resolved;
            }

            if (!this.usedProjects.TryGetValue(usedCommitId, out var usedProjectId))
            {
                this.logger.LogWarning("The project of commit {CommitId} is unknown; the references of its elements stay unresolved.", usedCommitId);
                return resolved;
            }

            var ownElements = await this.ReadUsedElementsAsync(client, usedProjectId, usedCommitId, missing, cancellationToken);

            if (readGeneration != this.generation)
            {
                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();
            this.Assembler.SynchronizeUsed(usedCommitId, ownElements);

            if (QueryMissingTargets().Count == 0)
            {
                return resolved;
            }

            void RegisterSearchOrder(IReadOnlyList<Guid> usedCommits)
            {
                this.usedSearchOrders[usedCommitId] = [.. usedCommits];
                this.Assembler.ResolveUsedReferences(usedCommitId, elementIds, usedCommits);
            }

            var isCompleted = await this.ResolveLevelsAsync(client, (usedProjectId, usedCommitId), RegisterSearchOrder, QueryMissingTargets, QueryMissingTargets, readGeneration, cancellationToken);

            return isCompleted ? resolved : null;
        }

        /// <summary>
        /// Resolves the loaded commit's references into its used commits, then pins every used element referenced and marks the resolution as completed
        /// </summary>
        /// <param name="client">The connection that started the load</param>
        /// <param name="projectId">The project of the loaded commit</param>
        /// <param name="commitId">The loaded commit, or <c>null</c> for a branch without a head</param>
        /// <param name="readGeneration">The connection generation at the start of the load</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The completion of the resolution</returns>
        /// <exception cref="PsmApiException">A request fails other than as an unsupported operation; the loaded commit's own model is kept and a same-commit reload resumes the resolution.</exception>
        /// <exception cref="OperationCanceledException">Resolution is cancelled; the loaded commit's own model is kept and a same-commit reload resumes the resolution.</exception>
        private async Task ResolveUsedElementsAsync(IPsmApiClient client, Guid projectId, Guid? commitId, int readGeneration, CancellationToken cancellationToken)
        {
            if (readGeneration != this.generation)
            {
                return;
            }

            this.usedElementsResolved = false;

            if (commitId is not { } loadedCommitId)
            {
                this.Assembler.SetUsedCommits([]);
            }
            else if ((this.Assembler.QueryUnresolvedReferences().Count > 0 || this.Assembler.UsedCommitIds.Count > 0)
                     && !await this.ResolveLevelsAsync(client, (projectId, loadedCommitId), usedCommits => this.Assembler.SetUsedCommits(usedCommits), this.QueryMissingElements,
                         () => this.QueryMissingElements().Union(this.Assembler.QueryReferencedUsedElements().Select(element => element.ElementId)).ToList(), readGeneration, cancellationToken))
            {
                return;
            }

            this.PinReferencedUsedElements();
            this.usedElementsResolved = true;
        }

        /// <summary>
        /// Starts a new application sequence at the loaded revision or clears it when the graph is unavailable.
        /// </summary>
        /// <param name="commit">The project, head and optional branch, or null when no model is loaded.</param>
        private void SetLoadedCommit((Guid ProjectId, Guid? CommitId, Guid? BranchId)? commit)
        {
            if (commit is not { CommitId: { } loadedCommitId } || this.CurrentCommit != (commit.Value.ProjectId, loadedCommitId))
            {
                this.usedElementsResolved = false;
            }

            this.appliedCommits.Clear();

            if (commit?.CommitId is { } head)
            {
                this.appliedCommits.Add(head);
            }

            this.loadedCommit = commit;
        }

        /// <summary>
        /// Applies versions through the native assembler and invalidates the revision if assembly is interrupted.
        /// </summary>
        /// <param name="versions">The PIM changes to apply.</param>
        private void SynchronizeChanges(IEnumerable<PimDataVersion> versions)
        {
            try
            {
                this.Assembler.Synchronize(versions);
            }
            catch (Exception exception) when (exception is not (ArgumentException or NotSupportedException))
            {
                this.SetLoadedCommit(null);
                throw;
            }
        }

        /// <summary>
        /// Applies comparison versions, using the base identity for a deletion with no comparison version.
        /// </summary>
        /// <param name="differences">The complete REST diff.</param>
        /// <returns>False when the diff cannot describe a valid element update.</returns>
        private bool TryApplyDifferences(IReadOnlyList<DataDifference> differences)
        {
            differences = [.. differences.Where(difference => difference.CompareData?.Payload is not ProjectUsage && difference.BaseData?.Payload is not ProjectUsage)];

            if (differences.Any(difference => difference.CompareData is { Payload: null }
                || difference is { BaseData: not null, CompareData: not null } && difference.BaseData.Identity?.Id != difference.CompareData.Identity?.Id))
            {
                this.logger.LogWarning("The diff contains a missing comparison payload or mismatched identities; falling back to a full load.");
                return false;
            }

            try
            {
                this.SynchronizeChanges(differences.Select(difference => difference.CompareData?.ToPim()
                    ?? new PimDataVersion { Identity = difference.BaseData?.Identity?.ToPim() }));
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                this.logger.LogWarning(exception, "The assembler rejected the diff; falling back to a full load.");
                return false;
            }
        }
    }
}
