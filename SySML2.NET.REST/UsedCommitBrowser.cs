// ------------------------------------------------------------------------------------------------
// <copyright file="UsedCommitBrowser.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.REST.Exceptions;

    /// <summary>
    /// A handle on a used commit (Systems Modeling API and Services §7.1.2) that reads its elements lazily and pins every element it read until it is disposed
    /// </summary>
    /// <remarks>
    /// The elements read stay shallow: their references are applied only by <see cref="ResolveAsync"/>. Closing the session releases the handle's pins and ends its use.
    /// </remarks>
    public sealed class UsedCommitBrowser : IDisposable
    {
        /// <summary>
        /// The session whose connection and assembler the handle uses
        /// </summary>
        private readonly Session session;

        /// <summary>
        /// Initializes a new instance of the <see cref="UsedCommitBrowser"/> class.
        /// </summary>
        /// <param name="session">The session whose connection and assembler the handle uses</param>
        /// <param name="usedProjectId">The project of the used commit</param>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="generation">The connection generation the handle belongs to</param>
        internal UsedCommitBrowser(Session session, Guid usedProjectId, Guid usedCommitId, int generation)
        {
            this.session = session;
            this.UsedProjectId = usedProjectId;
            this.UsedCommitId = usedCommitId;
            this.Generation = generation;
        }

        /// <summary>
        /// Gets a value indicating whether the handle is disposed and its pins released
        /// </summary>
        public bool IsDisposed { get; private set; }

        /// <summary>
        /// Gets the root elements of the used commit, read when the handle was opened
        /// </summary>
        public IReadOnlyList<IElement> Roots { get; internal set; } = [];

        /// <summary>
        /// Gets the used commit the handle reads
        /// </summary>
        public Guid UsedCommitId { get; }

        /// <summary>
        /// Gets the project of the used commit
        /// </summary>
        public Guid UsedProjectId { get; }

        /// <summary>
        /// Gets the connection generation the handle belongs to
        /// </summary>
        internal int Generation { get; }

        /// <summary>
        /// Gets the owner of the pins on the elements the handle read
        /// </summary>
        internal Guid PinOwner { get; } = Guid.NewGuid();

        /// <summary>
        /// Releases the pins on the elements the handle read, so that they become evictable; a second call has no effect
        /// </summary>
        public void Dispose()
        {
            if (this.IsDisposed)
            {
                return;
            }

            this.IsDisposed = true;
            this.session.ReleaseBrowser(this);
        }

        /// <summary>
        /// Reads the owned relationships of an element of the used commit and the elements they own, reading only those not stored yet
        /// </summary>
        /// <param name="elementId">The identifier of the expanded element</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The owned related elements of the element's owned relationships, in order; empty when the used commit does not hold the element</returns>
        /// <exception cref="ObjectDisposedException">The handle is disposed.</exception>
        /// <exception cref="InvalidOperationException">The session the handle belongs to was closed.</exception>
        /// <exception cref="PsmApiException">A request fails other than as an unsupported operation.</exception>
        /// <exception cref="OperationCanceledException">The reads are cancelled.</exception>
        public Task<IReadOnlyList<IElement>> ExpandAsync(Guid elementId, CancellationToken cancellationToken)
        {
            this.ThrowIfDisposed();
            return this.session.ExpandAsync(this, elementId, cancellationToken);
        }

        /// <summary>
        /// Queries the used commit for the elements with a declared name
        /// </summary>
        /// <param name="declaredName">The declared name to match exactly</param>
        /// <param name="cancellationToken">The token that cancels the query</param>
        /// <returns>The matching elements</returns>
        /// <exception cref="ArgumentException"><paramref name="declaredName"/> is null, empty or whitespace.</exception>
        /// <exception cref="ObjectDisposedException">The handle is disposed.</exception>
        /// <exception cref="InvalidOperationException">The session the handle belongs to was closed.</exception>
        /// <exception cref="PsmApiException">The query fails.</exception>
        /// <exception cref="OperationCanceledException">The query is cancelled.</exception>
        public Task<IReadOnlyList<IElement>> FindByNameAsync(string declaredName, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(declaredName))
            {
                throw new ArgumentException("A declared name is required", nameof(declaredName));
            }

            this.ThrowIfDisposed();
            return this.session.FindByNameAsync(this, declaredName, cancellationToken);
        }

        /// <summary>
        /// Resolves the direct references of elements of the used commit, reading only the missing targets, and pins the targets under the handle
        /// </summary>
        /// <param name="elementIds">The identifiers of the elements whose references are resolved</param>
        /// <param name="cancellationToken">The token that cancels the reads</param>
        /// <returns>The POCOs whose references were applied; identifiers the used commit does not store are skipped</returns>
        /// <exception cref="ArgumentNullException"><paramref name="elementIds"/> is null.</exception>
        /// <exception cref="ObjectDisposedException">The handle is disposed.</exception>
        /// <exception cref="InvalidOperationException">The session the handle belongs to was closed.</exception>
        /// <exception cref="PsmApiException">A request fails other than as an unsupported operation.</exception>
        /// <exception cref="OperationCanceledException">The reads are cancelled.</exception>
        public Task<IReadOnlyList<IElement>> ResolveAsync(IEnumerable<Guid> elementIds, CancellationToken cancellationToken)
        {
            elementIds = elementIds ?? throw new ArgumentNullException(nameof(elementIds));

            this.ThrowIfDisposed();
            return this.session.ResolveBrowsedAsync(this, elementIds, cancellationToken);
        }

        /// <summary>
        /// Rejects the use of a disposed handle
        /// </summary>
        /// <exception cref="ObjectDisposedException">The handle is disposed.</exception>
        private void ThrowIfDisposed()
        {
#if NET7_0_OR_GREATER
            ObjectDisposedException.ThrowIf(this.IsDisposed, this);
#else
            if (this.IsDisposed)
            {
                throw new ObjectDisposedException(nameof(UsedCommitBrowser));
            }
#endif
        }
    }
}
