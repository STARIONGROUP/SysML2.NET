// ------------------------------------------------------------------------------------------------
// <copyright file="IndexSet.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System;

    /// <summary>
    /// A set of small non-negative integers, stored as bits so that sets are compared and combined a word at a time.
    /// </summary>
    internal sealed class IndexSet
    {
        /// <summary>
        /// The number of indexes stored per word.
        /// </summary>
        private const int WordSize = 64;

        /// <summary>
        /// The bits of the set; words beyond its length are empty.
        /// </summary>
        private ulong[] words;

        /// <summary>
        /// Initializes a new instance of the <see cref="IndexSet"/> class that is empty.
        /// </summary>
        internal IndexSet()
        {
            this.words = [];
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="IndexSet"/> class with the content of another one.
        /// </summary>
        /// <param name="source">The <see cref="IndexSet"/> to copy</param>
        internal IndexSet(IndexSet source)
        {
            this.words = [..source.words];
        }

        /// <summary>
        /// Adds an index.
        /// </summary>
        /// <param name="index">The index to add</param>
        internal void Add(int index)
        {
            this.EnsureLength((index / WordSize) + 1);
            this.words[index / WordSize] |= 1UL << (index % WordSize);
        }

        /// <summary>
        /// Adds the indexes of another set, optionally only those that a third set contains too.
        /// </summary>
        /// <param name="other">The <see cref="IndexSet"/> to add</param>
        /// <param name="filter">The <see cref="IndexSet"/> that limits what is added, or <c>null</c> for no limit</param>
        internal void AddRange(IndexSet other, IndexSet filter = null)
        {
            var length = filter == null ? other.words.Length : Math.Min(other.words.Length, filter.words.Length);
            this.EnsureLength(length);

            for (var wordIndex = 0; wordIndex < length; wordIndex++)
            {
                this.words[wordIndex] |= filter == null ? other.words[wordIndex] : other.words[wordIndex] & filter.words[wordIndex];
            }
        }

        /// <summary>
        /// Determines whether the set contains an index.
        /// </summary>
        /// <param name="index">The index to look for</param>
        /// <returns>True when the set contains the index</returns>
        internal bool Contains(int index)
        {
            return index / WordSize < this.words.Length && (this.words[index / WordSize] & (1UL << (index % WordSize))) != 0;
        }

        /// <summary>
        /// Determines whether every index of the set is in another one.
        /// </summary>
        /// <param name="other">The other <see cref="IndexSet"/></param>
        /// <returns>True when the set is a subset of <paramref name="other"/></returns>
        internal bool IsSubsetOf(IndexSet other)
        {
            for (var wordIndex = 0; wordIndex < this.words.Length; wordIndex++)
            {
                var otherWord = wordIndex < other.words.Length ? other.words[wordIndex] : 0;

                if ((this.words[wordIndex] & ~otherWord) != 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Determines whether the set has an index in common with another one.
        /// </summary>
        /// <param name="other">The other <see cref="IndexSet"/></param>
        /// <returns>True when at least one index is in both sets</returns>
        internal bool Overlaps(IndexSet other)
        {
            var length = Math.Min(this.words.Length, other.words.Length);

            for (var wordIndex = 0; wordIndex < length; wordIndex++)
            {
                if ((this.words[wordIndex] & other.words[wordIndex]) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Extends the storage to at least a number of words.
        /// </summary>
        /// <param name="length">The number of words needed</param>
        private void EnsureLength(int length)
        {
            if (this.words.Length < length)
            {
                Array.Resize(ref this.words, length);
            }
        }
    }
}
