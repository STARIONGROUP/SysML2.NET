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
        /// The session is closed, the project is not loaded, a cursor repeats or assembly fails after validation.
        /// In the last case, the session invalidates the loaded revision and <see cref="CurrentCommit"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="OperationCanceledException">Retrieval is cancelled.</exception>
        /// <exception cref="NotSupportedException">A change cannot be assembled as an element.</exception>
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
                return CommitApplication.AlreadyApplied;
            }

            if (loaded.CommitId is { } head ? parents.Count != 1 || parents[0] != head : parents.Count != 0)
            {
                return CommitApplication.CatchUpRequired;
            }

            var readGeneration = this.generation;
            var versions = await PageReader.ReadAllAsync((parameters, token) => client.GetChangesByProjectCommitAsync(projectId, commitId, parameters, token),
                cancellationToken: cancellationToken);

            if (this.generation != readGeneration || this.loadedCommit != loaded)
            {
                return CommitApplication.Stale;
            }

            cancellationToken.ThrowIfCancellationRequested();
            this.SynchronizeChanges(versions.Select(version => version.ToPim()));
            this.loadedCommit = loaded with { CommitId = commitId };
            this.appliedCommits.Add(commitId);
            return CommitApplication.Applied;
        }

        /// <summary>
        /// Closes the connection to the server and drops the element model it read
        /// </summary>
        public void Close()
        {
            this.generation++;
            this.SetLoadedCommit(null);
            this.Assembler.Synchronize([], this.Assembler.Cache.Keys.ToList());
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
        /// The session is closed, the server links a previously returned page of elements or diff assembly fails after validation.
        /// In the last case, the session invalidates the loaded revision and <see cref="CurrentCommit"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="OperationCanceledException">Loading was cancelled.</exception>
        public async Task LoadBranchHead(Guid projectId, Guid branchId, CancellationToken cancellationToken)
        {
            var client = this.QueryOpenClient();
            var readGeneration = this.generation;

            var branch = await client.GetBranchesByProjectAndIdAsync(projectId, branchId, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            if (branch.Head is { } headId)
            {
                await this.LoadCommitAsync(client, projectId, headId, branchId, readGeneration, cancellationToken);
            }
            else
            {
                this.Load((projectId, null, branchId), [], readGeneration);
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
        /// The session is closed, the server links a previously returned page of elements or diff assembly fails after validation.
        /// In the last case, the session invalidates the loaded revision and <see cref="CurrentCommit"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="OperationCanceledException">Loading was cancelled.</exception>
        public async Task LoadCommit(Guid projectId, Guid commitId, CancellationToken cancellationToken)
        {
            await this.LoadCommitAsync(this.QueryOpenClient(), projectId, commitId, null, this.generation, cancellationToken);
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
                    return;
                }
            }

            var elements = await ReadElementsAsync(client, projectId, commitId, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            this.Load((projectId, commitId, branchId), elements, readGeneration);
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
        public Task<PagedResult<Project>> Open(Uri baseAddress, CancellationToken cancellationToken) => this.Open(baseAddress, null, cancellationToken);

        /// <summary>
        /// Opens a connection to the server with the specified client options, replacing any open connection, and reads the first page of its projects
        /// </summary>
        /// <param name="baseAddress">
        /// The absolute base address of the server
        /// </param>
        /// <param name="clientOptions">
        /// The <see cref="PsmApiClientOptions"/> of the connection, or <c>null</c> to use the defaults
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
        public async Task<PagedResult<Project>> Open(Uri baseAddress, PsmApiClientOptions clientOptions, CancellationToken cancellationToken)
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

            var client = new PsmApiClient(httpClient, this.deSerializer, this.serializer, this.loggerFactory, clientOptions);

            var projects = await client.GetProjectsAsync(cancellationToken: cancellationToken);

            this.Client = client;

            return projects;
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
                return await PageReader.ReadAllAsync((parameters, token) => client.DiffAsync(projectId, baseCommitId, compareCommitId, parameters, token),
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
        /// <exception cref="InvalidOperationException">
        /// Thrown when the server links a page whose cursor it already returned
        /// </exception>
        private static async Task<IReadOnlyList<IElement>> ReadElementsAsync(IPsmApiClient client, Guid projectId, Guid commitId, CancellationToken cancellationToken)
        {
            return await PageReader.ReadAllAsync((parameters, token) => client.GetElementsByProjectCommitAsync(projectId, commitId, queryParameters: parameters, cancellationToken: token),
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
        /// Starts a new application sequence at the loaded revision or clears it when the graph is unavailable.
        /// </summary>
        /// <param name="commit">The project, head and optional branch, or null when no model is loaded.</param>
        private void SetLoadedCommit((Guid ProjectId, Guid? CommitId, Guid? BranchId)? commit)
        {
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
            if (differences.Any(difference => difference.CompareData is { Payload: null }
                || difference is { BaseData: not null, CompareData: not null } && difference.BaseData.Identity?.Id != difference.CompareData.Identity?.Id))
            {
                if (this.logger.IsEnabled(LogLevel.Warning))
                {
                    this.logger.LogWarning("The diff contains a missing comparison payload or mismatched identities; falling back to a full load.");
                }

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
                if (this.logger.IsEnabled(LogLevel.Warning))
                {
                    this.logger.LogWarning(exception, "The assembler rejected the diff; falling back to a full load.");
                }

                return false;
            }
        }
    }
}
