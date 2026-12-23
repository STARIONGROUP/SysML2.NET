// ------------------------------------------------------------------------------------------------
// <copyright file="ElementLookup.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// An <see cref="IElementLookup"/> over the elements of the loaded commit, then those of its used commits held by a <see cref="UsedElementStore"/>.
    /// </summary>
    public class ElementLookup : IElementLookup
    {
        /// <summary>
        /// The elements of the loaded commit.
        /// </summary>
        private readonly ConcurrentDictionary<Guid, Lazy<IElement>> cache;

        /// <summary>
        /// The store of used elements, or <c>null</c> when only the <see cref="cache"/> is searched.
        /// </summary>
        private readonly UsedElementStore usedElements;

        /// <summary>
        /// The used commits searched in the <see cref="usedElements"/>, in order.
        /// </summary>
        private readonly IReadOnlyList<Guid> usedCommitIds;

        /// <summary>
        /// The references that could not be resolved, in the order they were reported.
        /// </summary>
        private readonly List<UnresolvedReference> unresolvedReferences = [];

        /// <summary>
        /// The references already in <see cref="unresolvedReferences"/>.
        /// </summary>
        private readonly HashSet<UnresolvedReference> reportedReferences = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="ElementLookup"/> class that searches the <paramref name="cache"/> only.
        /// </summary>
        /// <param name="cache">The elements of the loaded commit</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="cache"/> is null</exception>
        public ElementLookup(ConcurrentDictionary<Guid, Lazy<IElement>> cache) : this(cache, null, [])
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ElementLookup"/> class.
        /// </summary>
        /// <param name="cache">The elements of the loaded commit, searched first</param>
        /// <param name="usedElements">The store of used elements, or <c>null</c> to search the <paramref name="cache"/> only</param>
        /// <param name="usedCommitIds">The used commits searched in the <paramref name="usedElements"/>, in order</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="cache"/> or <paramref name="usedCommitIds"/> is null</exception>
        public ElementLookup(ConcurrentDictionary<Guid, Lazy<IElement>> cache, UsedElementStore usedElements, IEnumerable<Guid> usedCommitIds)
        {
            this.cache = cache ?? throw new ArgumentNullException(nameof(cache));
            this.usedElements = usedElements;
            this.usedCommitIds = usedCommitIds?.Distinct().ToList() ?? throw new ArgumentNullException(nameof(usedCommitIds));
        }

        /// <summary>
        /// Gets the used elements found in a used commit rather than in the cache, each listed once
        /// </summary>
        public HashSet<(Guid UsedCommitId, Guid ElementId)> ResolvedUsedElements { get; } = [];

        /// <summary>
        /// Gets the references reported as unresolved, each listed once, in the order they were first reported.
        /// </summary>
        public IReadOnlyList<UnresolvedReference> UnresolvedReferences => this.unresolvedReferences;

        /// <summary>
        /// Records that a reference of <paramref name="referencing"/> names an element neither the cache nor the used commits hold.
        /// </summary>
        /// <param name="referencing">The POCO that holds the reference</param>
        /// <param name="propertyName">The metamodel name of the referencing property</param>
        /// <param name="identifier">The identifier of the missing element</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="referencing"/> or <paramref name="propertyName"/> is null</exception>
        public void ReportUnresolved(IElement referencing, string propertyName, Guid identifier)
        {
            var unresolvedReference = new UnresolvedReference(referencing, propertyName, identifier);

            if (this.reportedReferences.Add(unresolvedReference))
            {
                this.unresolvedReferences.Add(unresolvedReference);
            }
        }

        /// <summary>
        /// Queries the POCO identified by <paramref name="identifier"/> in the cache, then in each used commit in order.
        /// </summary>
        /// <param name="identifier">The identifier of the element</param>
        /// <param name="element">The POCO, or <c>null</c> when no source holds it</param>
        /// <returns><c>true</c> when a source holds the element</returns>
        public bool TryGetElement(Guid identifier, out IElement element)
        {
            if (this.cache.TryGetValue(identifier, out var lazyPoco))
            {
                element = lazyPoco.Value;
                return true;
            }

            element = null;

            if (this.usedElements == null)
            {
                return false;
            }

            foreach (var usedCommitId in this.usedCommitIds)
            {
                if (this.usedElements.TryGetElement(usedCommitId, identifier, out element))
                {
                    this.ResolvedUsedElements.Add((usedCommitId, identifier));
                    return true;
                }
            }

            return false;
        }
    }
}
