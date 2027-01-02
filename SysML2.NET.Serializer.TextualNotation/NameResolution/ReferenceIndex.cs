// -------------------------------------------------------------------------------------------------
// <copyright file="ReferenceIndex.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.NameResolution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;

    /// <summary>
    /// Finds, in a model and the other root namespaces available to it, the relationships that refer to an element and
    /// give it another name or another path. What is known of root namespaces that do not change is used again.
    /// </summary>
    internal sealed class ReferenceIndex
    {
        /// <summary>
        /// The root namespaces: that of the model and the other ones.
        /// </summary>
        private readonly HashSet<IElement> roots;

        /// <summary>
        /// The other root namespaces.
        /// </summary>
        private readonly IReadOnlyCollection<INamespace> otherRoots;

        /// <summary>
        /// The references in the root namespaces, in the order of these.
        /// </summary>
        private readonly IReadOnlyList<RootNamespaceReferences> references;

        /// <summary>
        /// The elements of the other root namespaces by their identifier, once a type of another copy of them is asked for.
        /// </summary>
        private Dictionary<Guid, IElement> elementsById;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReferenceIndex" /> class.
        /// </summary>
        /// <param name="root">The root namespace of the model.</param>
        /// <param name="otherRoots">The other available root namespaces.</param>
        /// <param name="fixedReferences">The references in those of the available root namespaces that do not change, or <c>null</c>.</param>
        /// <param name="cancellationToken">The token that cancels the indexing.</param>
        /// <exception cref="OperationCanceledException">The indexing is cancelled.</exception>
        internal ReferenceIndex(INamespace root, IReadOnlyCollection<INamespace> otherRoots, RootNamespaceReferences fixedReferences, CancellationToken cancellationToken)
        {
            this.otherRoots = otherRoots;
            this.roots = [root, ..otherRoots];

            this.references = QueryReferences([root, ..otherRoots], fixedReferences, cancellationToken);
        }

        /// <summary>
        /// Queries the namespaces that import a namespace publicly, which make its public members theirs (KerML §8.2.3.5.3).
        /// </summary>
        /// <param name="imported">The namespace.</param>
        /// <returns>The importing namespaces.</returns>
        internal IEnumerable<INamespace> QueryImporters(INamespace imported)
        {
            return this.references.SelectMany(part => part.QueryImporters(imported)).Distinct();
        }

        /// <summary>
        /// Queries every namespace that brings members of other namespaces in for those outside it: by a public import, or as a
        /// type that specializes one that has such an import.
        /// </summary>
        /// <returns>The namespaces.</returns>
        internal IEnumerable<INamespace> QueryAllImporters()
        {
            return this.references
                .SelectMany(part => part.PublicImporters)
                .SelectMany(importer => importer is IType type ? this.QuerySpecifics(type).Prepend(importer) : [importer])
                .Distinct();
        }

        /// <summary>
        /// Queries the memberships that give an element another name than its own.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The memberships.</returns>
        internal IEnumerable<IMembership> QueryAliases(IElement element)
        {
            return this.references.SelectMany(part => part.QueryAliases(element)).Distinct();
        }

        /// <summary>
        /// Queries the types that specialize a type through a specialization they own, directly or not.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The types without the type itself, those that specialize it directly first.</returns>
        internal IEnumerable<IType> QuerySpecifics(IType type)
        {
            var visited = new HashSet<IType> { type };
            var pending = new Queue<IType>([type]);

            while (pending.Count > 0)
            {
                var general = pending.Dequeue();

                foreach (var specific in this.references.SelectMany(part => part.QueryDirectSpecifics(general)).Where(visited.Add))
                {
                    yield return specific;

                    pending.Enqueue(specific);
                }
            }
        }

        /// <summary>
        /// Finds a type by a type of another copy of the available root namespaces, as an implied relationship can refer to.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The available type with its identifier, or the type itself when there is none.</returns>
        internal IType FindType(IType type)
        {
            if (type == null || this.IsAvailable(type))
            {
                return type;
            }

            if (this.elementsById == null)
            {
                this.elementsById = [];

                foreach (var element in QueryElements(this.otherRoots))
                {
                    this.elementsById.TryAdd(element.Id, element);
                }
            }

            return this.elementsById.TryGetValue(type.Id, out var available) && available is IType availableType ? availableType : type;
        }

        /// <summary>
        /// Queries the elements and the relationships that root namespaces contain.
        /// </summary>
        /// <param name="roots">The root namespaces.</param>
        /// <returns>The elements in the order of the text, an owner before what it owns.</returns>
        internal static IEnumerable<IElement> QueryElements(IEnumerable<IElement> roots)
        {
            var pending = new Stack<IElement>(roots.Reverse());

            while (pending.Count > 0)
            {
                var element = pending.Pop();

                yield return element;

                if (element is IRelationship relationship)
                {
                    Push(relationship.OwnedRelatedElement);
                }

                Push(element.OwnedRelationship);
            }

            void Push<TElement>(IReadOnlyList<TElement> elements) where TElement : IElement
            {
                for (var index = elements.Count - 1; index >= 0; index--)
                {
                    pending.Push(elements[index]);
                }
            }
        }

        /// <summary>
        /// Queries the references in root namespaces, including those that are known already where their root namespaces follow
        /// each other in the same order, since the order decides which of several names is found first.
        /// </summary>
        /// <param name="roots">The root namespaces, that of the model first.</param>
        /// <param name="fixedReferences">The references that are known already, those of the model possibly among them, or <c>null</c>.</param>
        /// <param name="cancellationToken">The token that cancels the indexing.</param>
        /// <returns>The references, in the order of the root namespaces.</returns>
        /// <exception cref="OperationCanceledException">The indexing is cancelled.</exception>
        private static IReadOnlyList<RootNamespaceReferences> QueryReferences(INamespace[] roots, RootNamespaceReferences fixedReferences, CancellationToken cancellationToken)
        {
            var fixedRoots = fixedReferences?.Roots.Where(fixedRoot => !ReferenceEquals(fixedRoot, roots[0])).ToList() ?? [];
            var start = fixedRoots.Count == 0 ? -1 : Array.IndexOf(roots, fixedRoots[0]);

            return start < 0 || !roots.Skip(start).Take(fixedRoots.Count).SequenceEqual(fixedRoots)
                ? [new RootNamespaceReferences(roots, cancellationToken)]
                : [new RootNamespaceReferences(roots[..start], cancellationToken), fixedReferences, new RootNamespaceReferences(roots[(start + fixedRoots.Count)..], cancellationToken)];
        }

        /// <summary>
        /// Queries whether an element is in one of the available root namespaces.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns><c>true</c> when it is.</returns>
        private bool IsAvailable(IElement element)
        {
            var current = element;

            while (((IElement)current.OwningRelationship ?? (current as IRelationship)?.OwningRelatedElement) is { } owner)
            {
                current = owner;
            }

            return this.roots.Contains(current);
        }
    }
}
