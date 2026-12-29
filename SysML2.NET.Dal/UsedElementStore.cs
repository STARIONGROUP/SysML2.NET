// ------------------------------------------------------------------------------------------------
// <copyright file="UsedElementStore.cs" company="Starion Group S.A.">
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
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Holds the elements of used project commits (Systems Modeling API and Services §7.1.2), each stored once per commit and kept while a pin owner needs it.
    /// </summary>
    /// <remarks>
    /// A commit is immutable, so a stored element is never updated and an evicted one can be read again. The store is not thread-safe.
    /// </remarks>
    public class UsedElementStore : IReadOnlyUsedElementStore
    {
        /// <summary>
        /// The stored elements, keyed by used commit and element identifier, each with its node in the <see cref="usageOrder"/>.
        /// </summary>
        private readonly Dictionary<(Guid UsedCommitId, Guid ElementId), LinkedListNode<((Guid UsedCommitId, Guid ElementId) Key, IElement Element)>> elements = [];

        /// <summary>
        /// The keys pinned by each pin owner.
        /// </summary>
        private readonly Dictionary<Guid, HashSet<(Guid UsedCommitId, Guid ElementId)>> pins = [];

        /// <summary>
        /// The stored elements, least recently used first.
        /// </summary>
        private readonly LinkedList<((Guid UsedCommitId, Guid ElementId) Key, IElement Element)> usageOrder = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="UsedElementStore"/> class without a capacity.
        /// </summary>
        public UsedElementStore() : this(null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UsedElementStore"/> class.
        /// </summary>
        /// <param name="capacity">The number of elements above which <see cref="Trim"/> evicts unpinned ones, or <c>null</c> for no capacity</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="capacity"/> is negative</exception>
        public UsedElementStore(int? capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "The capacity may not be negative.");
            }

            this.Capacity = capacity;
        }

        /// <summary>
        /// Gets the number of elements above which <see cref="Trim"/> evicts unpinned ones, or <c>null</c> when the store has no capacity.
        /// </summary>
        public int? Capacity { get; }

        /// <summary>
        /// Gets the number of stored elements.
        /// </summary>
        public int Count => this.elements.Count;

        /// <summary>
        /// Stores <paramref name="element"/> as an element of <paramref name="usedCommitId"/>, unless that commit already holds an element with its identifier, and marks it as the most recently used.
        /// </summary>
        /// <param name="usedCommitId">The identifier of the used commit the element belongs to</param>
        /// <param name="element">The element to store</param>
        /// <returns><c>true</c> when the element was added</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="usedCommitId"/> is empty</exception>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is null</exception>
        public bool Add(Guid usedCommitId, IElement element)
        {
            ValidateCommit(usedCommitId);

#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(element);
#else
            if (element == null)
            {
                throw new ArgumentNullException(nameof(element));
            }
#endif

            var key = (usedCommitId, element.Id);

            if (this.elements.TryGetValue(key, out var stored))
            {
                this.MarkUsed(stored);
                return false;
            }

            this.elements.Add(key, this.usageOrder.AddLast((key, element)));
            return true;
        }

        /// <summary>
        /// Removes every element and every pin.
        /// </summary>
        public void Clear()
        {
            this.elements.Clear();
            this.usageOrder.Clear();
            this.pins.Clear();
        }

        /// <summary>
        /// Queries whether any pin owner pins the element <paramref name="elementId"/> of <paramref name="usedCommitId"/>.
        /// </summary>
        /// <param name="usedCommitId">The identifier of the used commit</param>
        /// <param name="elementId">The identifier of the element</param>
        /// <returns><c>true</c> when the element is pinned</returns>
        public bool IsPinned(Guid usedCommitId, Guid elementId)
        {
            var key = (usedCommitId, elementId);
            return this.pins.Values.Any(pinned => pinned.Contains(key));
        }

        /// <summary>
        /// Pins the elements <paramref name="elementIds"/> of <paramref name="usedCommitId"/> on behalf of <paramref name="owner"/>, adding to what it already pins.
        /// </summary>
        /// <param name="owner">The identifier of the pin owner, such as a loaded commit</param>
        /// <param name="usedCommitId">The identifier of the used commit</param>
        /// <param name="elementIds">The identifiers of the elements to pin, stored or not</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="owner"/> or <paramref name="usedCommitId"/> is empty</exception>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="elementIds"/> is null</exception>
        public void Pin(Guid owner, Guid usedCommitId, IEnumerable<Guid> elementIds)
        {
            ValidateOwner(owner);
            ValidateCommit(usedCommitId);

#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(elementIds);
#else
            if (elementIds == null)
            {
                throw new ArgumentNullException(nameof(elementIds));
            }
#endif

            if (!this.pins.TryGetValue(owner, out var pinned))
            {
                pinned = [];
                this.pins.Add(owner, pinned);
            }

            pinned.UnionWith(elementIds.Select(elementId => (usedCommitId, elementId)));
        }

        /// <summary>
        /// Queries the stored elements that no pin owner pins, least recently used first.
        /// </summary>
        /// <returns>The used commit and element identifiers of the unpinned elements</returns>
        public IReadOnlyList<(Guid UsedCommitId, Guid ElementId)> QueryUnpinned()
        {
            var pinned = this.QueryPinnedKeys();
            return [.. this.usageOrder.Select(entry => entry.Key).Where(key => !pinned.Contains(key))];
        }

        /// <summary>
        /// Releases every pin of <paramref name="owner"/>; its elements stay stored.
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        /// <returns><c>true</c> when the owner held pins</returns>
        public bool Release(Guid owner) => this.pins.Remove(owner);

        /// <summary>
        /// Evicts unpinned elements, least recently used first, until the store holds no more than <see cref="Capacity"/> elements or only pinned ones remain.
        /// </summary>
        /// <returns>The used commit and element identifiers of the evicted elements; empty when the store has no capacity or is within it</returns>
        public IReadOnlyList<(Guid UsedCommitId, Guid ElementId)> Trim()
        {
            if (this.Capacity is not { } capacity || this.elements.Count <= capacity)
            {
                return [];
            }

            var evicted = this.QueryUnpinned().Take(this.elements.Count - capacity).ToList();

            foreach (var key in evicted)
            {
                this.usageOrder.Remove(this.elements[key]);
                this.elements.Remove(key);
            }

            return evicted;
        }

        /// <summary>
        /// Queries the element <paramref name="elementId"/> of <paramref name="usedCommitId"/>, marking it as the most recently used when it is stored.
        /// </summary>
        /// <param name="usedCommitId">The identifier of the used commit</param>
        /// <param name="elementId">The identifier of the element</param>
        /// <param name="element">The element, or <c>null</c> when it is not stored</param>
        /// <returns><c>true</c> when the element is stored</returns>
        public bool TryGetElement(Guid usedCommitId, Guid elementId, out IElement element)
        {
            if (!this.elements.TryGetValue((usedCommitId, elementId), out var stored))
            {
                element = null;
                return false;
            }

            this.MarkUsed(stored);
            element = stored.Value.Element;
            return true;
        }

        /// <summary>
        /// Rejects an empty used commit identifier.
        /// </summary>
        /// <param name="usedCommitId">The identifier to validate</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="usedCommitId"/> is empty</exception>
        private static void ValidateCommit(Guid usedCommitId)
        {
            if (usedCommitId == Guid.Empty)
            {
                throw new ArgumentException("A used commit identifier is required.", nameof(usedCommitId));
            }
        }

        /// <summary>
        /// Rejects an empty pin owner identifier.
        /// </summary>
        /// <param name="owner">The identifier to validate</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="owner"/> is empty</exception>
        private static void ValidateOwner(Guid owner)
        {
            if (owner == Guid.Empty)
            {
                throw new ArgumentException("A pin owner identifier is required.", nameof(owner));
            }
        }

        /// <summary>
        /// Moves a stored element to the most recently used end of the <see cref="usageOrder"/>.
        /// </summary>
        /// <param name="stored">The node of the stored element</param>
        private void MarkUsed(LinkedListNode<((Guid UsedCommitId, Guid ElementId) Key, IElement Element)> stored)
        {
            this.usageOrder.Remove(stored);
            this.usageOrder.AddLast(stored);
        }

        /// <summary>
        /// Queries the keys pinned by at least one pin owner.
        /// </summary>
        /// <returns>The pinned used commit and element identifiers</returns>
        private HashSet<(Guid UsedCommitId, Guid ElementId)> QueryPinnedKeys() => this.pins.Values.SelectMany(keys => keys).ToHashSet();
    }
}
