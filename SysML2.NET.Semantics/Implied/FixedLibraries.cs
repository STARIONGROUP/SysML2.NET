// ------------------------------------------------------------------------------------------------
// <copyright file="FixedLibraries.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Implied
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;

    /// <summary>
    /// Model libraries that do not change as long as this object is used, so that what is computed about them for one reading or
    /// writing of a model can be used for the next one.
    /// </summary>
    /// <remarks>
    /// The application decides which libraries these are and creates the object once they are completely read. A library that is
    /// edited, and every library that refers to it, is left out; another version of a library needs another object.
    /// <para>The object can be used from several threads at the same time.</para>
    /// </remarks>
    public sealed class FixedLibraries
    {
        /// <summary>
        /// Every Element of the libraries.
        /// </summary>
        private readonly HashSet<IElement> elements;

        /// <summary>
        /// Initializes a new instance of the <see cref="FixedLibraries" /> class.
        /// </summary>
        /// <param name="rootNamespaces">The root Namespaces of the libraries, completely read.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="rootNamespaces" /> is null.</exception>
        /// <exception cref="ArgumentException">Thrown when a Namespace is null or is not a root, or an Element of the libraries refers to one outside them.</exception>
        public FixedLibraries(IEnumerable<INamespace> rootNamespaces)
        {
            if (rootNamespaces == null)
            {
                throw new ArgumentNullException(nameof(rootNamespaces));
            }

            this.RootNamespaces = [..rootNamespaces.Distinct()];

            if (this.RootNamespaces.Any(rootNamespace => rootNamespace is not { OwningRelationship: null }))
            {
                throw new ArgumentException("A fixed library is a root Namespace.", nameof(rootNamespaces));
            }

            this.elements = QueryElements(this.RootNamespaces);
            this.RequireSelfContained(nameof(rootNamespaces));

            this.TypeIndex = OwnershipTreeLibraryTypeIndex.Build(this.RootNamespaces);
        }

        /// <summary>
        /// Gets the root Namespaces of the libraries.
        /// </summary>
        public IReadOnlyList<INamespace> RootNamespaces { get; }

        /// <summary>
        /// Gets the index of the Types of the libraries by their qualified names.
        /// </summary>
        public ILibraryTypeIndex TypeIndex { get; }

        /// <summary>
        /// Asserts whether an Element is part of the libraries.
        /// </summary>
        /// <param name="element">The Element, or <c>null</c>.</param>
        /// <returns>True when it is.</returns>
        public bool Contains(IElement element) => element != null && this.elements.Contains(element);

        /// <summary>
        /// Queries the Elements that root Namespaces contain.
        /// </summary>
        /// <param name="rootNamespaces">The root Namespaces.</param>
        /// <returns>The Elements, the root Namespaces and the Relationships included.</returns>
        private static HashSet<IElement> QueryElements(IEnumerable<INamespace> rootNamespaces)
        {
            var contained = new HashSet<IElement>();
            var pending = new Stack<IElement>(rootNamespaces);

            while (pending.Count > 0)
            {
                var element = pending.Pop();

                if (!contained.Add(element))
                {
                    continue;
                }

                foreach (var relationship in element.OwnedRelationship)
                {
                    pending.Push(relationship);
                }

                foreach (var relatedElement in (element as IRelationship)?.OwnedRelatedElement ?? [])
                {
                    pending.Push(relatedElement);
                }
            }

            return contained;
        }

        /// <summary>
        /// Queries a name by which a reader finds an Element.
        /// </summary>
        /// <param name="element">The Element, or <c>null</c>.</param>
        /// <returns>The qualified name of the Element, or else that of the closest owner that has one; <c>null</c> when none has.</returns>
        private static string QueryName(IElement element) => element == null ? null : element.qualifiedName ?? QueryName(element.owner);

        /// <summary>
        /// Requires every Element the libraries refer to to be part of them, since what is computed about a Type would otherwise
        /// change with an Element outside. A Relationship that is a Type relates Elements through Features it owns, whose own
        /// Relationships refer to them.
        /// </summary>
        /// <param name="parameterName">The name of the parameter the libraries are given by.</param>
        /// <exception cref="ArgumentException">Thrown when an Element refers to one outside the libraries.</exception>
        private void RequireSelfContained(string parameterName)
        {
            foreach (var relationship in this.elements.OfType<IRelationship>().Where(relationship => relationship is not IType))
            {
                var outside = relationship.Source.Concat(relationship.Target).FirstOrDefault(related => related != null && !this.elements.Contains(related));

                if (outside != null)
                {
                    throw new ArgumentException($"A {relationship.GetType().Name} in '{QueryName(relationship.OwningRelatedElement)}' refers to '{QueryName(outside)}', which is not part of the fixed libraries.", parameterName);
                }
            }
        }
    }
}
