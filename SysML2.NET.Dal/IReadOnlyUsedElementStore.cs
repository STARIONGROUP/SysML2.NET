// ------------------------------------------------------------------------------------------------
// <copyright file="IReadOnlyUsedElementStore.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;
    using System.Collections.Generic;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// A read-only view of the elements of used project commits held by a <see cref="UsedElementStore"/>.
    /// </summary>
    /// <remarks>
    /// The view cannot add, remove or pin elements. The POCOs it returns are the generated, mutable POCOs, shared by every load that references them;
    /// a commit is immutable, so changing one misrepresents its commit for all of them.
    /// </remarks>
    public interface IReadOnlyUsedElementStore
    {
        /// <summary>
        /// Gets the number of elements above which unpinned ones are evicted, least recently used first, or <c>null</c> when the store has no capacity.
        /// </summary>
        int? Capacity { get; }

        /// <summary>
        /// Gets the number of stored elements.
        /// </summary>
        int Count { get; }

        /// <summary>
        /// Asserts whether a pin owner holds the element identified by <paramref name="elementId"/> in <paramref name="usedCommitId"/>.
        /// </summary>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="elementId">The identifier of the element</param>
        /// <returns><c>true</c> when at least one owner pins the element</returns>
        bool IsPinned(Guid usedCommitId, Guid elementId);

        /// <summary>
        /// Queries the stored elements that no owner pins, which may be evicted, least recently used first.
        /// </summary>
        /// <returns>The keys of the unpinned elements</returns>
        IReadOnlyList<(Guid UsedCommitId, Guid ElementId)> QueryUnpinned();

        /// <summary>
        /// Queries the element identified by <paramref name="elementId"/> in <paramref name="usedCommitId"/>, marking it as the most recently used when it is stored.
        /// </summary>
        /// <param name="usedCommitId">The used commit</param>
        /// <param name="elementId">The identifier of the element</param>
        /// <param name="element">The POCO, or <c>null</c> when it is not stored</param>
        /// <returns><c>true</c> when the element is stored</returns>
        bool TryGetElement(Guid usedCommitId, Guid elementId, out IElement element);
    }
}