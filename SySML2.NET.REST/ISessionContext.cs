// ------------------------------------------------------------------------------------------------
// <copyright file="ISessionContext.cs" company="Starion Group S.A.">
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
    using System.Threading;
    using System.Threading.Tasks;

    using SysML2.NET.Dal;
    using SysML2.NET.REST.Exceptions;

    /// <summary>
    /// Definition of the <see cref="ISessionContext"/> that reads from the connection of a session and loads its element model, without opening or closing it
    /// </summary>
    public interface ISessionContext
    {
        /// <summary>
        /// Gets the <see cref="IAssembler"/> that holds the element model of the current commit
        /// </summary>
        IAssembler Assembler { get; }

        /// <summary>
        /// Gets the <see cref="IPsmApiClient"/> of the open connection, or <c>null</c> when the session is closed
        /// </summary>
        IPsmApiClient Client { get; }

        /// <summary>
        /// Gets the project and branch whose model is loaded, or null for a detached commit or an unloaded context.
        /// </summary>
        (Guid ProjectId, Guid BranchId)? CurrentBranch { get; }

        /// <summary>
        /// Gets the project and commit whose element model the session holds, or <c>null</c> when it holds none
        /// </summary>
        (Guid ProjectId, Guid CommitId)? CurrentCommit { get; }

        /// <summary>
        /// Applies a direct successor to the loaded model without navigating across missing commits.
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
        Task<CommitApplication> ApplyCommit(Guid projectId, Guid branchId, Guid commitId, IReadOnlyList<Guid> parents, CancellationToken cancellationToken);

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
        Task<UsedCommitBrowser> BrowseAsync(Guid usedProjectId, Guid usedCommitId, CancellationToken cancellationToken);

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
        Task LoadBranchHead(Guid projectId, Guid branchId, CancellationToken cancellationToken);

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
        Task LoadCommit(Guid projectId, Guid commitId, CancellationToken cancellationToken);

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
        Task<UsedCommitBrowser> LoadUsedProjectAsync(Guid usedProjectId, Guid usedCommitId, CancellationToken cancellationToken);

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
        Task<IReadOnlyList<SysML2.NET.Core.POCO.Root.Elements.IElement>> ResolveAsync(IEnumerable<Guid> elementIds, CancellationToken cancellationToken);
    }
}
