// ------------------------------------------------------------------------------------------------
// <copyright file="ContainmentBatch.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Collections
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A per-thread scope within which removals from containment lists are deferred, then compacted together when the outermost scope is disposed
    /// </summary>
    internal sealed class ContainmentBatch : IDisposable
    {
        /// <summary>
        /// The scope handed out by <see cref="Begin"/> while a batch is already open on the thread; disposing it does nothing
        /// </summary>
        private static readonly ContainmentBatch NestedScope = new();

        /// <summary>
        /// The outermost open batch of the current thread, if any
        /// </summary>
        [ThreadStatic]
        private static ContainmentBatch current;

        /// <summary>
        /// The lists whose compaction this batch defers
        /// </summary>
        private readonly HashSet<ICompactable> deferredLists = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="ContainmentBatch"/> class
        /// </summary>
        private ContainmentBatch()
        {
        }

        /// <summary>
        /// Closes the batch if it is the outermost one, compacting every list it deferred.
        /// </summary>
        public void Dispose()
        {
            if (!ReferenceEquals(this, current))
            {
                return;
            }

            CloseCurrent();

            foreach (var deferredList in this.deferredLists)
            {
                deferredList.Compact();
            }

            this.deferredLists.Clear();
        }

        /// <summary>
        /// Opens a batch on the current thread, or joins the one already open.
        /// </summary>
        /// <returns>The scope to dispose once the batched changes are made</returns>
        internal static ContainmentBatch Begin()
        {
            if (current != null)
            {
                return NestedScope;
            }

            current = new ContainmentBatch();
            return current;
        }

        /// <summary>
        /// Defers the compaction of the <paramref name="list"/> to the end of the batch open on the current thread.
        /// </summary>
        /// <param name="list">The list with deferred removals</param>
        /// <returns><c>true</c> if a batch is open and will compact the <paramref name="list"/>; <c>false</c> if the caller must compact it now</returns>
        internal static bool Defer(ICompactable list)
        {
            if (current == null)
            {
                return false;
            }

            current.deferredLists.Add(list);
            return true;
        }

        /// <summary>
        /// Leaves the current thread without an open batch.
        /// </summary>
        private static void CloseCurrent()
        {
            current = null;
        }
    }
}
