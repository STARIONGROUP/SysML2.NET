// ------------------------------------------------------------------------------------------------
// <copyright file="ContainerList.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Collections
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// The <see cref="ContainerList{TParent,TChild}"/> provides containment support to automatically update the parent property when a <typeparamref name="TChild"/>
    /// is added
    /// </summary>
    /// <typeparam name="TParent">Any parent class</typeparam>
    /// <typeparam name="TChild">Any child class</typeparam>
    internal class ContainerList<TParent, TChild>: Collection<TChild> where TParent : IElement where TChild : IElement
    {
        /// <summary>
        /// The <typeparamref name="TParent"/> instance that will hold <typeparamref name="TChild"/>
        /// </summary>
        private readonly TParent owner;
        
        /// <summary>
        /// Provides access, from a <typeparamref name="TChild"/>, to his parent property setter
        /// </summary>
        private readonly Action<TChild, TParent> parentSetter;
        
        /// <summary>
        /// Provides access, from a <typeparamref name="TChild"/>, to his parent property getter
        /// </summary>
        private readonly Func<TChild, TParent> parentGetter;

        /// <summary>
        /// The items of this list, kept alongside it so that membership is tested in constant time
        /// </summary>
        private readonly HashSet<TChild> members = [];

        /// <summary>
        /// The stored sequence, which defers dropping removed items until it is next read
        /// </summary>
        private readonly LazilyCompactedList store;

        /// <summary>
        /// Initializes a new instance of the <see cref="ContainerList{TParent,TChild}"/>
        /// </summary>
        /// <param name="owner">The <typeparamref name="TParent"/> instance that will hold <typeparamref name="TChild"/></param>
        /// <param name="parentSetter">Provides access, from a <typeparamref name="TChild"/>, to his parent property setter</param>
        /// <param name="parentGetter">Provides access, from a <typeparamref name="TChild"/>, to his parent property getter</param>
        public ContainerList(TParent owner, Action<TChild, TParent> parentSetter, Func<TChild, TParent> parentGetter)
            : this(owner, parentSetter, parentGetter, new LazilyCompactedList())
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ContainerList{TParent,TChild}"/> over the given <paramref name="store"/>
        /// </summary>
        /// <param name="owner">The <typeparamref name="TParent"/> instance that will hold <typeparamref name="TChild"/></param>
        /// <param name="parentSetter">Provides access, from a <typeparamref name="TChild"/>, to his parent property setter</param>
        /// <param name="parentGetter">Provides access, from a <typeparamref name="TChild"/>, to his parent property getter</param>
        /// <param name="store">The stored sequence of items</param>
        private ContainerList(TParent owner, Action<TChild, TParent> parentSetter, Func<TChild, TParent> parentGetter, LazilyCompactedList store)
            : base(store)
        {
            this.owner = owner;
            this.parentSetter = parentSetter;
            this.parentGetter = parentGetter;
            this.store = store;
        }

        /// <summary>
        /// Gets the number of stored entries that compactions have visited since this list was created
        /// </summary>
        internal int CompactionVisitCount => this.store.CompactionVisitCount;

        /// <summary>
        /// Gets a value indicating whether removals made within an open <see cref="ContainmentBatch"/> still await compaction
        /// </summary>
        internal bool HasPendingRemovals => this.store.HasPendingRemovals;

        /// <summary>
        /// Removes every item and clears the owner of each of them.
        /// </summary>
        protected override void ClearItems()
        {
            foreach (var item in this.Items)
            {
                this.parentSetter(item, default);
            }

            base.ClearItems();
            this.members.Clear();
        }

        /// <summary>
        /// Determines whether the <paramref name="item"/> is in this list, in constant time.
        /// </summary>
        /// <param name="item">The item to look for.</param>
        /// <returns><c>true</c> if the <paramref name="item"/> is in this list; otherwise <c>false</c></returns>
        public new bool Contains(TChild item) => this.members.Contains(item);

        /// <summary>
        /// Returns the zero-based position of the <paramref name="item"/>, answering in constant time when it is not in this list.
        /// </summary>
        /// <param name="item">The item to look for.</param>
        /// <returns>The position of the <paramref name="item"/>, or -1 when it is not in this list</returns>
        public new int IndexOf(TChild item) => this.Contains(item) ? base.IndexOf(item) : -1;

        /// <summary>
        /// Removes the <paramref name="item"/> and clears its owner; within a <see cref="ContainmentBatch"/> this costs constant time, the compaction being deferred to the end of the batch.
        /// </summary>
        /// <param name="item">The item to remove.</param>
        /// <returns><c>true</c> if the <paramref name="item"/> was removed; otherwise <c>false</c></returns>
        public new bool Remove(TChild item)
        {
            if (!this.Detach(item))
            {
                return false;
            }

            this.CompactUnlessDeferred();
            return true;
        }

        /// <summary>Inserts an element into the <see cref="T:System.Collections.ObjectModel.Collection`1" /> at the specified index.</summary>
        /// <param name="index">The zero-based index at which <paramref name="item" /> should be inserted.</param>
        /// <param name="item">The object to insert. The value can be <see langword="null" /> for reference types.</param>
        /// <exception cref="T:System.ArgumentOutOfRangeException">
        ///         <paramref name="index" /> is less than zero.
        /// -or-
        /// <paramref name="index" /> is greater than <see cref="P:System.Collections.ObjectModel.Collection`1.Count" />.</exception>
        /// <exception cref="ArgumentNullException">If <paramref name="item"/> is null</exception>
        /// <exception cref="InvalidOperationException">If <paramref name="item"/> is already in this list or is owned by another parent</exception>
        protected override void InsertItem(int index, TChild item)
        {
            this.AssertCanBeAdded(item);

            base.InsertItem(index, item);
            this.members.Add(item);
            this.parentSetter(item, this.owner);
        }

        /// <summary>Removes the element at the specified index of the <see cref="T:System.Collections.ObjectModel.Collection`1" />.</summary>
        /// <param name="index">The zero-based index of the element to remove.</param>
        /// <exception cref="T:System.ArgumentOutOfRangeException">
        ///         <paramref name="index" /> is less than zero.
        /// -or-
        /// <paramref name="index" /> is equal to or greater than <see cref="P:System.Collections.ObjectModel.Collection`1.Count" />.</exception>
        protected override void RemoveItem(int index)
        {
            var currentItem = this[index];
            this.parentSetter(currentItem, default);
            base.RemoveItem(index);
            this.members.Remove(currentItem);
        }

        /// <summary>
        /// Replaces the item at <paramref name="index"/>, clearing the owner of the replaced item.
        /// </summary>
        /// <param name="index">The zero-based index of the item to replace.</param>
        /// <param name="item">The replacing item.</param>
        /// <exception cref="ArgumentNullException">If <paramref name="item"/> is null</exception>
        /// <exception cref="InvalidOperationException">If <paramref name="item"/> is already in this list or is owned by another parent</exception>
        protected override void SetItem(int index, TChild item)
        {
            var replacedItem = this[index];

            if (object.Equals(replacedItem, item))
            {
                return;
            }

            this.AssertCanBeAdded(item);

            this.parentSetter(replacedItem, default);
            base.SetItem(index, item);
            this.members.Remove(replacedItem);
            this.members.Add(item);
            this.parentSetter(item, this.owner);
        }

        /// <summary>
        /// Adds the <paramref name="item"/> at the end in constant time, leaving any deferred removal pending.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <exception cref="ArgumentNullException">If <paramref name="item"/> is null</exception>
        /// <exception cref="InvalidOperationException">If <paramref name="item"/> is already in this list or is owned by another parent</exception>
        internal void Append(TChild item)
        {
            this.AssertCanBeAdded(item);

            this.store.Append(item);
            this.members.Add(item);
            this.parentSetter(item, this.owner);
        }

        /// <summary>
        /// Moves the item at <paramref name="oldIndex"/> to <paramref name="newIndex"/> without changing its owner.
        /// </summary>
        /// <param name="oldIndex">The zero-based index of the item to move.</param>
        /// <param name="newIndex">The zero-based index the item occupies after the move.</param>
        /// <exception cref="ArgumentOutOfRangeException">If either index is outside the bounds of the list</exception>
        internal void Move(int oldIndex, int newIndex)
        {
            if (oldIndex < 0 || oldIndex >= this.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(oldIndex));
            }

            if (newIndex < 0 || newIndex >= this.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(newIndex));
            }

            var item = this.Items[oldIndex];
            this.Items.RemoveAt(oldIndex);
            this.Items.Insert(newIndex, item);
        }

        /// <summary>
        /// Removes every item that satisfies the <paramref name="match"/> in a single pass, clearing the owner of each of them.
        /// </summary>
        /// <param name="match">The predicate that selects the items to remove.</param>
        internal void RemoveAll(Func<TChild, bool> match)
        {
            foreach (var removedItem in this.Items.Where(match).ToList())
            {
                this.Detach(removedItem);
            }

            this.CompactUnlessDeferred();
        }

        /// <summary>
        /// Puts the items in the order of the <paramref name="orderedItems"/> in a single pass, without changing their owner; a list already in that order is not written to.
        /// </summary>
        /// <param name="orderedItems">The items of this list, in their new order.</param>
        /// <exception cref="ArgumentException">If the <paramref name="orderedItems"/> are not exactly the items of this list</exception>
        internal void Reorder(IReadOnlyList<TChild> orderedItems)
        {
            if (orderedItems.Count != this.Count || !this.members.SetEquals(orderedItems))
            {
                throw new ArgumentException("The ordered items must be exactly the items of this list.", nameof(orderedItems));
            }

            if (!this.Items.SequenceEqual(orderedItems))
            {
                this.ReplaceItems(orderedItems);
            }
        }

        /// <summary>
        /// Asserts that <paramref name="item"/> can join this list: non-null, not already listed, and not owned by another parent.
        /// </summary>
        /// <param name="item">The candidate item.</param>
        /// <exception cref="ArgumentNullException">If <paramref name="item"/> is null</exception>
        /// <exception cref="InvalidOperationException">If <paramref name="item"/> is already in this list or is owned by another parent</exception>
        private void AssertCanBeAdded(TChild item)
        {
            if (object.Equals(item, default(TChild)))
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (this.members.Contains(item))
            {
                throw new InvalidOperationException($"The element with Id {item.Id} is already contained in this list");
            }

            var currentParent = this.parentGetter(item);

            if (!object.Equals(currentParent, default(TParent)) && !ReferenceEquals(currentParent, this.owner))
            {
                throw new InvalidOperationException($"The current element with Id {item.Id} is already owned");
            }
        }

        /// <summary>
        /// Compacts the stored sequence now, unless a <see cref="ContainmentBatch"/> is open to compact it when it closes.
        /// </summary>
        private void CompactUnlessDeferred()
        {
            if (!ContainmentBatch.Defer(this.store))
            {
                this.store.Compact();
            }
        }

        /// <summary>
        /// Takes the <paramref name="item"/> out of the members and clears its owner, leaving it in the stored sequence until compaction.
        /// </summary>
        /// <param name="item">The item to remove.</param>
        /// <returns><c>true</c> if the <paramref name="item"/> was a member; otherwise <c>false</c></returns>
        private bool Detach(TChild item)
        {
            if (!this.members.Remove(item))
            {
                return false;
            }

            this.parentSetter(item, default);
            this.store.MarkRemoved(item);
            return true;
        }

        /// <summary>
        /// Replaces the stored sequence by the <paramref name="items"/>, leaving owners and membership untouched.
        /// </summary>
        /// <param name="items">The items to store, in order.</param>
        private void ReplaceItems(IEnumerable<TChild> items)
        {
            this.Items.Clear();

            foreach (var item in items)
            {
                this.Items.Add(item);
            }
        }

        /// <summary>
        /// A list whose removals through <see cref="MarkRemoved"/> cost constant time: the stale entries are dropped in one pass by <see cref="Compact"/>.
        /// </summary>
        /// <remarks>
        /// Any access other than <see cref="Append"/> compacts first, so a read writes while removals are pending; only an open <see cref="ContainmentBatch"/> leaves them pending.
        /// </remarks>
        private sealed class LazilyCompactedList : IList<TChild>, ICompactable
        {
            /// <summary>
            /// The stored items, possibly including stale entries
            /// </summary>
            private readonly List<TChild> items = [];

            /// <summary>
            /// The number of stale entries of each removed item in <see cref="items"/>, or <c>null</c> when no removal is pending
            /// </summary>
            private Dictionary<TChild, int> staleEntryCounts;

            /// <summary>
            /// Gets the number of stored entries that <see cref="Compact"/> has visited
            /// </summary>
            public int CompactionVisitCount { get; private set; }

            /// <summary>
            /// Gets a value indicating whether removals await compaction
            /// </summary>
            public bool HasPendingRemovals => this.staleEntryCounts != null;

            /// <summary>
            /// Gets the number of items
            /// </summary>
            public int Count
            {
                get
                {
                    this.Compact();
                    return this.items.Count;
                }
            }

            /// <summary>
            /// Gets a value indicating whether the list is read-only, which it never is
            /// </summary>
            public bool IsReadOnly => false;

            /// <summary>
            /// Gets or sets the item at <paramref name="index"/>
            /// </summary>
            /// <param name="index">The zero-based position</param>
            /// <returns>The item at <paramref name="index"/></returns>
            public TChild this[int index]
            {
                get
                {
                    this.Compact();
                    return this.items[index];
                }
                set
                {
                    this.Compact();
                    this.items[index] = value;
                }
            }

            /// <summary>
            /// Appends the <paramref name="item"/>
            /// </summary>
            /// <param name="item">The item to append</param>
            public void Add(TChild item)
            {
                this.Compact();
                this.items.Add(item);
            }

            /// <summary>
            /// Appends the <paramref name="item"/> without compacting, so that its own stale entries, if any, all precede it
            /// </summary>
            /// <param name="item">The item to append</param>
            public void Append(TChild item)
            {
                this.items.Add(item);
            }

            /// <summary>
            /// Removes every item, including those awaiting compaction
            /// </summary>
            public void Clear()
            {
                this.items.Clear();
                this.staleEntryCounts = null;
            }

            /// <summary>
            /// Drops, in one pass, the stale entries
            /// </summary>
            public void Compact()
            {
                if (this.staleEntryCounts == null)
                {
                    return;
                }

                this.CompactionVisitCount += this.items.Count;
                this.items.RemoveAll(this.TryDiscardStaleEntry);
                this.staleEntryCounts = null;
            }

            /// <summary>
            /// Determines whether the <paramref name="item"/> is stored
            /// </summary>
            /// <param name="item">The item to look for</param>
            /// <returns><c>true</c> if the <paramref name="item"/> is stored; otherwise <c>false</c></returns>
            public bool Contains(TChild item)
            {
                this.Compact();
                return this.items.Contains(item);
            }

            /// <summary>
            /// Copies the items to the <paramref name="array"/>, starting at <paramref name="arrayIndex"/>
            /// </summary>
            /// <param name="array">The destination array</param>
            /// <param name="arrayIndex">The zero-based position in <paramref name="array"/> at which copying starts</param>
            public void CopyTo(TChild[] array, int arrayIndex)
            {
                this.Compact();
                this.items.CopyTo(array, arrayIndex);
            }

            /// <summary>
            /// Returns an enumerator over the items
            /// </summary>
            /// <returns>The enumerator</returns>
            public IEnumerator<TChild> GetEnumerator()
            {
                this.Compact();
                return this.items.GetEnumerator();
            }

            /// <summary>
            /// Returns an enumerator over the items
            /// </summary>
            /// <returns>The enumerator</returns>
            IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

            /// <summary>
            /// Returns the zero-based position of the <paramref name="item"/>
            /// </summary>
            /// <param name="item">The item to look for</param>
            /// <returns>The position of the <paramref name="item"/>, or -1 when it is not stored</returns>
            public int IndexOf(TChild item)
            {
                this.Compact();
                return this.items.IndexOf(item);
            }

            /// <summary>
            /// Inserts the <paramref name="item"/> at <paramref name="index"/>
            /// </summary>
            /// <param name="index">The zero-based position afterwards</param>
            /// <param name="item">The item to insert</param>
            public void Insert(int index, TChild item)
            {
                this.Compact();
                this.items.Insert(index, item);
            }

            /// <summary>
            /// Marks the stored entry of the <paramref name="item"/> as stale, to be dropped by the next compaction
            /// </summary>
            /// <param name="item">The removed item</param>
            public void MarkRemoved(TChild item)
            {
                this.staleEntryCounts ??= [];
                this.staleEntryCounts.TryGetValue(item, out var staleEntryCount);
                this.staleEntryCounts[item] = staleEntryCount + 1;
            }

            /// <summary>
            /// Removes the <paramref name="item"/>
            /// </summary>
            /// <param name="item">The item to remove</param>
            /// <returns><c>true</c> if the <paramref name="item"/> was removed; otherwise <c>false</c></returns>
            public bool Remove(TChild item)
            {
                this.Compact();
                return this.items.Remove(item);
            }

            /// <summary>
            /// Removes the item at <paramref name="index"/>
            /// </summary>
            /// <param name="index">The zero-based position of the item to remove</param>
            public void RemoveAt(int index)
            {
                this.Compact();
                this.items.RemoveAt(index);
            }

            /// <summary>
            /// Uses up one stale entry of the <paramref name="item"/>, if any is left.
            /// </summary>
            /// <param name="item">The item of the visited entry</param>
            /// <returns><c>true</c> if the visited entry is stale; otherwise <c>false</c></returns>
            private bool TryDiscardStaleEntry(TChild item)
            {
                if (!this.staleEntryCounts.TryGetValue(item, out var staleEntryCount) || staleEntryCount == 0)
                {
                    return false;
                }

                this.staleEntryCounts[item] = staleEntryCount - 1;
                return true;
            }
        }
    }
}
