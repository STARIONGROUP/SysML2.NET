// -------------------------------------------------------------------------------------------------
// <copyright file="NameBasedIdentifierAssigner.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Identification
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Extensions;
    using SysML2.NET.Identifiers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// Gives the elements of a model the name-based identifiers of KerML §9.1, which are the same each time the same text is read.
    /// </summary>
    public class NameBasedIdentifierAssigner
    {
        /// <summary>
        /// The qualified name of each element asked so far, <c>null</c> when it has none.
        /// </summary>
        private readonly Dictionary<IElement, string> qualifiedNames = [];

        /// <summary>
        /// The first owned member of each name, per namespace.
        /// </summary>
        private readonly Dictionary<INamespace, Dictionary<string, IElement>> firstMembers = [];

        /// <summary>
        /// The names that name resolution derived for features without one.
        /// </summary>
        private Dictionary<IElement, string> impliedNames = [];

        /// <summary>
        /// The URL prefix of the Kernel Model Libraries (KerML §9.1).
        /// </summary>
        public const string KernelLibraryUrl = "https://www.omg.org/spec/KerML/";

        /// <summary>
        /// The URL prefix of the Systems and Domain Model Libraries (SysML §9.1).
        /// </summary>
        public const string SystemsLibraryUrl = "https://www.omg.org/spec/SysML/";

        /// <summary>
        /// Assigns name-based identifiers to the elements of a model whose names are resolved: a named top-level element is identified
        /// by its URL, and each element it contains by its path, in which a feature without a name of its own goes by the name
        /// recorded in <see cref="SyntaxModel.ImpliedNames" />. The root namespace, and what no named top-level element contains,
        /// is identified by its path relative to the first named top-level element, a choice that KerML §9.1 leaves open.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <param name="url">The URL that the name of a top-level element is appended to, unique to the model.</param>
        /// <returns>The number of elements without the identifier of KerML §9.1: all when no top-level element is named, else those whose path another element has, which are identified by hashing the path again.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="model" /> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException"><paramref name="url" /> is <c>null</c> or white space.</exception>
        public int Assign(SyntaxModel model, string url)
        {
            if (model == null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                throw new ArgumentException("The URL of the model is required.", nameof(url));
            }

            if (model.Root == null)
            {
                return 0;
            }

            this.impliedNames = model.ImpliedNames;
            this.qualifiedNames.Clear();
            this.firstMembers.Clear();

            var memberships = model.Root.OwnedRelationship.ToList();

            var topLevelElements = memberships
                .OfType<IOwningMembership>()
                .SelectMany(membership => membership.OwnedRelatedElement)
                .Where(element => QueryName(element) != null)
                .GroupBy(QueryName)
                .Select(group => group.First())
                .ToList();

            if (topLevelElements.Count == 0)
            {
                return model.Elements.Count;
            }

            var topLevelIdentifiers = topLevelElements.ToDictionary(element => element, element => Identifier.CreateVersion5(Identifier.UrlNamespace, url + QueryName(element)));
            var assigned = new HashSet<Guid>();
            var firstIdentifier = topLevelIdentifiers[topLevelElements[0]];
            var kept = 0;

            foreach (var topLevel in topLevelElements)
            {
                kept += Identify(topLevel, Identifier.UrlNamespace, url + QueryName(topLevel), assigned);
            }

            kept += Identify(model.Root, firstIdentifier, this.QueryPath(model.Root), assigned);

            foreach (var membership in memberships)
            {
                var namespaceIdentifier = membership.OwnedRelatedElement
                    .Where(topLevelIdentifiers.ContainsKey)
                    .Select(element => topLevelIdentifiers[element])
                    .DefaultIfEmpty(firstIdentifier)
                    .First();

                var pending = new Stack<IElement>();
                pending.Push(membership);

                while (pending.Count > 0)
                {
                    var element = pending.Pop();

                    if (!topLevelIdentifiers.ContainsKey(element))
                    {
                        kept += Identify(element, namespaceIdentifier, this.QueryPath(element), assigned);
                    }

                    var owned = element is IRelationship relationship
                        ? relationship.OwnedRelatedElement.Concat(relationship.OwnedRelationship)
                        : element.OwnedRelationship;

                    foreach (var ownedElement in owned)
                    {
                        pending.Push(ownedElement);
                    }
                }
            }

            return kept;
        }

        /// <summary>
        /// Queries the path of an element as the operation Element::path and its redefinitions state it (KerML §8.3.2.1.2).
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The path.</returns>
        private string QueryPath(IElement element)
        {
            var steps = new Stack<string>();

            while (true)
            {
                if (this.QueryQualifiedName(element) is { } qualifiedName)
                {
                    steps.Push(qualifiedName);
                    break;
                }

                if (element is IOwningMembership owningMembership
                    && owningMembership.OwnedRelatedElement.Count != 0
                    && this.QueryQualifiedName(owningMembership.OwnedRelatedElement[0]) is { } memberQualifiedName)
                {
                    steps.Push($"{memberQualifiedName}/owningMembership");
                    break;
                }

                if (element is IRelationship { OwningRelationship: null, OwningRelatedElement: { } owningRelatedElement } relationship)
                {
                    steps.Push($"/{QueryPosition(owningRelatedElement.OwnedRelationship, relationship)}");
                    element = owningRelatedElement;
                    continue;
                }

                if (element.OwningRelationship == null)
                {
                    steps.Push(string.Empty);
                    break;
                }

                steps.Push($"/{QueryPosition(element.OwningRelationship.OwnedRelatedElement, element)}");
                element = element.OwningRelationship;
            }

            return string.Concat(steps);
        }

        /// <summary>
        /// Queries the one-based position of an element in a list.
        /// </summary>
        /// <typeparam name="T">The type of the listed elements.</typeparam>
        /// <param name="elements">The list.</param>
        /// <param name="element">The element.</param>
        /// <returns>The position, zero when the list does not hold the element.</returns>
        private static int QueryPosition<T>(IReadOnlyList<T> elements, IElement element) where T : IElement
        {
            for (var position = 0; position < elements.Count; position++)
            {
                if (ReferenceEquals(elements[position], element))
                {
                    return position + 1;
                }
            }

            return 0;
        }

        /// <summary>
        /// Queries the qualified name of an element as Element::qualifiedName derives it (KerML §8.3.2.1.2), with a name that is
        /// a reserved keyword unquoted, since it has the form of a basic name.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The qualified name, or <c>null</c>.</returns>
        private string QueryQualifiedName(IElement element)
        {
            if (this.qualifiedNames.TryGetValue(element, out var known))
            {
                return known;
            }

            var owningNamespace = element.owningNamespace;
            var name = this.QueryEffectiveName(element);
            string qualifiedName = null;

            if (owningNamespace != null && (name == null || ReferenceEquals(this.QueryFirstMembers(owningNamespace).GetValueOrDefault(name), element)))
            {
                var simpleName = name ?? element.shortName;
                var escapedName = simpleName == null || simpleName.QueryHasBasicNameForm() ? simpleName : simpleName.ToUnrestrictedName();

                if (owningNamespace.owner == null)
                {
                    qualifiedName = escapedName;
                }
                else if (escapedName != null && this.QueryQualifiedName(owningNamespace) is { } namespaceQualifiedName)
                {
                    qualifiedName = $"{namespaceQualifiedName}::{escapedName}";
                }
            }

            this.qualifiedNames[element] = qualifiedName;

            return qualifiedName;
        }

        /// <summary>
        /// Queries the first owned member of each name in a namespace.
        /// </summary>
        /// <param name="owningNamespace">The namespace.</param>
        /// <returns>The members by name.</returns>
        private Dictionary<string, IElement> QueryFirstMembers(INamespace owningNamespace)
        {
            if (!this.firstMembers.TryGetValue(owningNamespace, out var members))
            {
                members = [];

                foreach (var member in owningNamespace.ownedMember)
                {
                    if (this.QueryEffectiveName(member) is { } memberName)
                    {
                        members.TryAdd(memberName, member);
                    }
                }

                this.firstMembers[owningNamespace] = members;
            }

            return members;
        }

        /// <summary>
        /// Queries the name of an element, which for a feature without one is the name that name resolution derived.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The name, or <c>null</c>.</returns>
        private string QueryEffectiveName(IElement element)
        {
            return element.name ?? this.impliedNames.GetValueOrDefault(element);
        }

        /// <summary>
        /// Queries the name that identifies a top-level element.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The declared name, else the declared short name, or <c>null</c>.</returns>
        private static string QueryName(IElement element)
        {
            return element.DeclaredName ?? element.DeclaredShortName;
        }

        /// <summary>
        /// Gives an element the name-based identifier of its path, hashed again for as long as another element has the outcome.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="namespaceIdentifier">The identifier of the name space.</param>
        /// <param name="path">The path of the element within the name space.</param>
        /// <param name="assigned">The identifiers given so far.</param>
        /// <returns>Zero when the element has the identifier of its path, one otherwise.</returns>
        private static int Identify(IElement element, Guid namespaceIdentifier, string path, HashSet<Guid> assigned)
        {
            var identifier = Identifier.CreateVersion5(namespaceIdentifier, path);
            var isRepeated = false;

            while (!assigned.Add(identifier))
            {
                identifier = Identifier.CreateVersion5(identifier, path);
                isRepeated = true;
            }

            element.Id = identifier;
            element.ElementId = identifier.ToString();

            return isRepeated ? 1 : 0;
        }
    }
}
