// -------------------------------------------------------------------------------------------------
// <copyright file="RootNamespaceReferences.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.Root.Namespaces;

    /// <summary>
    /// The relationships that root namespaces contain and that give the element they refer to another name or another path.
    /// </summary>
    internal sealed class RootNamespaceReferences
    {
        /// <summary>
        /// The namespaces that import a namespace publicly, by that namespace.
        /// </summary>
        private readonly Dictionary<INamespace, List<INamespace>> importers = [];

        /// <summary>
        /// The namespaces that own a public import.
        /// </summary>
        private readonly HashSet<INamespace> publicImporters = [];

        /// <summary>
        /// The memberships that give an element another name, by that element.
        /// </summary>
        private readonly Dictionary<IElement, List<IMembership>> aliases = [];

        /// <summary>
        /// The types that specialize a type directly, by that type.
        /// </summary>
        private readonly Dictionary<IType, List<IType>> specifics = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="RootNamespaceReferences" /> class.
        /// </summary>
        /// <param name="roots">The root namespaces, which do not change as long as this object is used.</param>
        /// <param name="cancellationToken">The token that cancels the indexing.</param>
        /// <exception cref="OperationCanceledException">The indexing is cancelled.</exception>
        internal RootNamespaceReferences(IEnumerable<INamespace> roots, CancellationToken cancellationToken = default)
        {
            this.Roots = [..roots];

            foreach (var relationship in ReferenceIndex.QueryElements(this.Roots).OfType<IRelationship>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                this.Add(relationship.OwningRelatedElement, relationship);
            }
        }

        /// <summary>
        /// Gets the root namespaces.
        /// </summary>
        internal IReadOnlyList<INamespace> Roots { get; }

        /// <summary>
        /// Gets the namespaces that own a public import.
        /// </summary>
        internal IReadOnlyCollection<INamespace> PublicImporters => this.publicImporters;

        /// <summary>
        /// Queries the memberships that give an element another name than its own.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The memberships.</returns>
        internal IReadOnlyList<IMembership> QueryAliases(IElement element)
        {
            return this.aliases.TryGetValue(element, out var known) ? known : [];
        }

        /// <summary>
        /// Queries the types that specialize a type directly, through a specialization they own.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The types.</returns>
        internal IReadOnlyList<IType> QueryDirectSpecifics(IType type)
        {
            return this.specifics.TryGetValue(type, out var known) ? known : [];
        }

        /// <summary>
        /// Queries the namespaces that import a namespace publicly.
        /// </summary>
        /// <param name="imported">The namespace.</param>
        /// <returns>The importing namespaces.</returns>
        internal IReadOnlyList<INamespace> QueryImporters(INamespace imported)
        {
            return this.importers.TryGetValue(imported, out var known) ? known : [];
        }

        /// <summary>
        /// Adds a relationship.
        /// </summary>
        /// <param name="owner">The element that owns the relationship.</param>
        /// <param name="relationship">The relationship.</param>
        private void Add(IElement owner, IRelationship relationship)
        {
            if (relationship is IImport { Visibility: VisibilityKind.Public } && owner is INamespace publicImporter)
            {
                this.publicImporters.Add(publicImporter);
            }

            switch (relationship)
            {
                case INamespaceImport { Visibility: VisibilityKind.Public, ImportedNamespace: { } imported } when owner is INamespace importer:
                    Add(this.importers, imported, importer);
                    break;

                case ISpecialization { General: { } general } when owner is IType specific:
                    Add(this.specifics, general, specific);
                    break;

                case IMembership { MemberElement: { } member } membership and not IOwningMembership when !string.IsNullOrWhiteSpace(membership.MemberName) || !string.IsNullOrWhiteSpace(membership.MemberShortName):
                    Add(this.aliases, member, membership);
                    break;
            }

            static void Add<TKey, TValue>(Dictionary<TKey, List<TValue>> index, TKey key, TValue value)
            {
                if (!index.TryGetValue(key, out var values))
                {
                    values = [];
                    index[key] = values;
                }

                if (!values.Contains(value))
                {
                    values.Add(value);
                }
            }
        }
    }
}
