// -------------------------------------------------------------------------------------------------
// <copyright file="ElementIdentityCarrier.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Workspace
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// Carries the identifiers of the elements of a model over to the elements of a model read later.
    /// </summary>
    /// <remarks>
    /// Models of one syntax tree correspond element by element. Otherwise two elements correspond when their owners
    /// correspond and they are the n-th owned element of one metaclass and one name; an unnamed element goes by the
    /// name of what it owns or by the name it refers to as written, so that the key does not depend on name resolution.
    /// </remarks>
    public static class ElementIdentityCarrier
    {
        /// <summary>
        /// Gives each element of a model the identifier of the element it corresponds to in a previous model.
        /// </summary>
        /// <param name="previous">The model read before.</param>
        /// <param name="current">The model read later.</param>
        /// <returns>The number of elements that took an identifier.</returns>
        /// <exception cref="ArgumentNullException">A model is <c>null</c>.</exception>
        public static int Carry(SyntaxModel previous, SyntaxModel current)
        {
            if (previous == null)
            {
                throw new ArgumentNullException(nameof(previous));
            }

            if (current == null)
            {
                throw new ArgumentNullException(nameof(current));
            }

            if (ReferenceEquals(previous.Tree, current.Tree) && previous.Elements.Count == current.Elements.Count)
            {
                for (var elementIndex = 0; elementIndex < current.Elements.Count; elementIndex++)
                {
                    Carry(previous.Elements[elementIndex], current.Elements[elementIndex]);
                }

                return current.Elements.Count;
            }

            if (previous.Root == null || current.Root == null)
            {
                return 0;
            }

            var previousNames = QueryWrittenNames(previous);
            var currentNames = QueryWrittenNames(current);

            var carried = 0;
            var pending = new Stack<(IElement Previous, IElement Current)>();
            pending.Push((previous.Root, current.Root));

            while (pending.Count != 0)
            {
                var (previousElement, currentElement) = pending.Pop();

                Carry(previousElement, currentElement);
                carried++;

                var previousOwned = QueryOwnedElements(previousElement)
                    .GroupBy(owned => QueryKey(owned, previousNames))
                    .ToDictionary(group => group.Key, group => group.ToList());

                var currentOwned = QueryOwnedElements(currentElement).GroupBy(owned => QueryKey(owned, currentNames));

                foreach (var group in currentOwned.Where(group => previousOwned.ContainsKey(group.Key)))
                {
                    foreach (var pair in previousOwned[group.Key].Zip(group, (previousOwnedElement, currentOwnedElement) => (previousOwnedElement, currentOwnedElement)))
                    {
                        pending.Push(pair);
                    }
                }
            }

            return carried;
        }

        /// <summary>
        /// Gives an element the identifiers of another.
        /// </summary>
        /// <param name="previous">The element that has the identifiers.</param>
        /// <param name="current">The element that takes them.</param>
        private static void Carry(IElement previous, IElement current)
        {
            current.Id = previous.Id;
            current.ElementId = previous.ElementId;
        }

        /// <summary>
        /// Queries, for each element that refers to another by name, the last segment of the first such name as written.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <returns>The written name by element.</returns>
        private static Dictionary<IElement, string> QueryWrittenNames(SyntaxModel model)
        {
            return model.References
                .Where(reference => reference.Name.Segments.Count != 0)
                .GroupBy(reference => reference.Owner)
                .ToDictionary(group => group.Key, group => group.First().Name.Segments[group.First().Name.Segments.Count - 1]);
        }

        /// <summary>
        /// Queries the elements an element owns: its owned relationships and, for a relationship, its owned related elements.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The owned elements, in order.</returns>
        private static IEnumerable<IElement> QueryOwnedElements(IElement element)
        {
            var ownedRelationships = element.OwnedRelationship.Cast<IElement>();

            return element is IRelationship relationship ? ownedRelationships.Concat(relationship.OwnedRelatedElement) : ownedRelationships;
        }

        /// <summary>
        /// Queries what tells an owned element from the other elements of its owner: its metaclass and its name.
        /// </summary>
        /// <param name="element">The owned element.</param>
        /// <param name="writtenNames">The written name by element.</param>
        /// <returns>The metaclass and the name, which is empty for an element that has none.</returns>
        private static (System.Type Metaclass, string Name) QueryKey(IElement element, Dictionary<IElement, string> writtenNames)
        {
            var name = QueryName(element, writtenNames)
                       ?? (element as IRelationship)?.OwnedRelatedElement.Select(owned => QueryName(owned, writtenNames)).FirstOrDefault(ownedName => ownedName != null);

            return (element.GetType(), name ?? string.Empty);
        }

        /// <summary>
        /// Queries the name an element states: its own, the one an alias gives, the name it refers to, or for a feature
        /// the name its first owned redefinition or reference subsetting refers to.
        /// </summary>
        /// <remarks>
        /// The name is taken from the text alone, so that it is the same whether the names in it resolve.
        /// </remarks>
        /// <param name="element">The element.</param>
        /// <param name="writtenNames">The written name by element.</param>
        /// <returns>The name, or <c>null</c> when the element states none.</returns>
        private static string QueryName(IElement element, Dictionary<IElement, string> writtenNames)
        {
            var name = element.DeclaredName ?? element.DeclaredShortName;

            if (name == null && element is IMembership alias and not IOwningMembership)
            {
                name = alias.MemberName ?? alias.MemberShortName;
            }

            if (name != null || writtenNames.TryGetValue(element, out name))
            {
                return name;
            }

            return element switch
            {
                IFeature feature => feature.OwnedRelationship
                                        .Where(relationship => relationship is IRedefinition or IReferenceSubsetting)
                                        .Select(relationship => QueryName(relationship, writtenNames))
                                        .FirstOrDefault(referredName => referredName != null)
                                    ?? feature.OwnedRelationship
                                        .OfType<IFeatureChaining>()
                                        .Select(chaining => writtenNames.GetValueOrDefault(chaining))
                                        .LastOrDefault(chainedName => chainedName != null),
                IRedefinition or IReferenceSubsetting => ((IRelationship)element).OwnedRelatedElement
                    .OfType<IFeature>()
                    .Select(chain => QueryName(chain, writtenNames))
                    .FirstOrDefault(chainName => chainName != null),
                _ => null
            };
        }
    }
}
