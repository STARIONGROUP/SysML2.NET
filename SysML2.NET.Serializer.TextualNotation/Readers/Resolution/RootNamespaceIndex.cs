// -------------------------------------------------------------------------------------------------
// <copyright file="RootNamespaceIndex.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Resolution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Core.POCO.Root.Namespaces;

    /// <summary>
    /// A global namespace over a fixed set of root namespaces, indexed by the names of their public owned memberships.
    /// </summary>
    public class RootNamespaceIndex : IGlobalNamespace
    {
        /// <summary>
        /// The public owned memberships of the root namespaces by name and short name.
        /// </summary>
        private readonly Dictionary<string, IMembership> memberships = new(StringComparer.Ordinal);

        /// <summary>
        /// Initializes a new instance of the <see cref="RootNamespaceIndex" /> class.
        /// </summary>
        /// <param name="rootNamespaces">The root namespaces; of two memberships with one name, the first is kept.</param>
        /// <exception cref="ArgumentNullException"><paramref name="rootNamespaces" /> is <c>null</c>.</exception>
        public RootNamespaceIndex(IEnumerable<INamespace> rootNamespaces) : this(rootNamespaces, false)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RootNamespaceIndex" /> class.
        /// </summary>
        /// <param name="rootNamespaces">The root namespaces; of two memberships with one name, the first is kept.</param>
        /// <param name="isDeclaredNameRequired">
        /// Whether a member without a declared name is left out, as it is when its root namespace is read together with the
        /// references to it.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="rootNamespaces" /> is <c>null</c>.</exception>
        internal RootNamespaceIndex(IEnumerable<INamespace> rootNamespaces, bool isDeclaredNameRequired)
        {
            if (rootNamespaces == null)
            {
                throw new ArgumentNullException(nameof(rootNamespaces));
            }

            var visibleMemberships = rootNamespaces
                .Where(rootNamespace => rootNamespace != null)
                .SelectMany(rootNamespace => rootNamespace.OwnedRelationship.OfType<IMembership>())
                .Where(membership => membership.Visibility == VisibilityKind.Public)
                .Where(membership => !isDeclaredNameRequired || membership is not IOwningMembership || membership.MemberElement is not { DeclaredName: null, DeclaredShortName: null });

            foreach (var membership in visibleMemberships)
            {
                foreach (var name in new[] { membership.MemberName, membership.MemberShortName }.Where(name => !string.IsNullOrWhiteSpace(name)))
                {
                    this.memberships.TryAdd(name, membership);
                }
            }
        }

        /// <summary>
        /// Gets the number of names the index resolves.
        /// </summary>
        public int Count => this.memberships.Count;

        /// <summary>
        /// Resolves a simple name among the public owned memberships of the root namespaces.
        /// </summary>
        /// <param name="name">The name or short name.</param>
        /// <returns>The membership, or <c>null</c> when no root namespace has a public member of that name.</returns>
        public IMembership Resolve(string name)
        {
            return name != null && this.memberships.TryGetValue(name, out var membership) ? membership : null;
        }
    }
}
