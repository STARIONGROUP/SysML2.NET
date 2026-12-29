// ------------------------------------------------------------------------------------------------
// <copyright file="RelationshipExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Core.POCO.Root.Elements
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Decorators;
    using SysML2.NET.Extensions;

    /// <summary>
    /// The <see cref="RelationshipExtensions" /> class provides extensions methods for
    /// the <see cref="IRelationship" /> interface
    /// </summary>
    internal static class RelationshipExtensions
    {
        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// relatedElement = source-&gt;union(target)
        /// </code>
        /// The relatedElements of a Relationship consist of all of its source Elements followed by all of its target Elements.
        /// </remarks>
        /// <param name="relationshipSubject">
        /// The subject <see cref="IRelationship" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IRelationship.relatedElement))]
        internal static List<IElement> ComputeRelatedElement(this IRelationship relationshipSubject)
        {
            return relationshipSubject == null
                ? throw new ArgumentNullException(nameof(relationshipSubject))
                : [..relationshipSubject.Source.Union(relationshipSubject.Target)];
        }

        /// <summary>
        /// Return whether this Relationship has either an owningRelatedElement or owningRelationship that is a
        /// library element.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if owningRelatedElement &lt;&gt; null then owningRelatedElement.libraryNamespace()
        /// else if owningRelationship &lt;&gt; null then owningRelationship.libraryNamespace()
        /// else null endif endif
        /// </code>
        /// Return whether this Relationship has either an owningRelatedElement or owningRelationship that is a library element. Unlike Element::libraryNamespace which only checks owningRelationship, the Relationship override first checks owningRelatedElement (since a Relationship may be owned by a non-Relationship Element via the owningRelatedElement/ownedRelationship association rather than via owningRelationship).
        /// </remarks>
        /// <param name="relationshipSubject">
        /// The subject <see cref="IRelationship" />
        /// </param>
        /// <returns>
        /// The expected <see cref="INamespace" />
        /// </returns>
        [Operation(nameof(IRelationship.LibraryNamespace))]
        internal static INamespace ComputeRedefinedLibraryNamespaceOperation(this IRelationship relationshipSubject)
        {
            if (relationshipSubject == null)
            {
                throw new ArgumentNullException(nameof(relationshipSubject));
            }

            if (!DerivationGuard.HasSufficientStack)
            {
                return DerivationGuard.ContinueOnNewStack(relationshipSubject, ComputeRedefinedLibraryNamespaceOperation);
            }

            using var activation = DerivationGuard.Enter(typeof(RelationshipExtensions), relationshipSubject);

            if (activation.IsReentrant)
            {
                return null;
            }

            return relationshipSubject.OwningRelatedElement != null
                ? relationshipSubject.OwningRelatedElement.LibraryNamespace()
                : relationshipSubject.OwningRelationship?.LibraryNamespace();
        }

        /// <summary>
        /// If the owningRelationship of the Relationship is null but its owningRelatedElement is non-null,
        /// construct the path using the position of the Relationship in the list of ownedRelationships of its
        /// owningRelatedElement. Otherwise, return the path of the Relationship as specified for an Element in
        /// general.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if owningRelationship = null and owningRelatedElement &lt;&gt; null then
        /// owningRelatedElement.path() + '/' +
        /// owningRelatedElement.ownedRelationship-&gt;indexOf(self).toString()
        /// else self.oclAsType(Element).path()
        /// endif
        /// </code>
        /// If the owningRelationship of the Relationship is null but its owningRelatedElement is non-null, construct the path using the position of the Relationship in the list of ownedRelationships of its owningRelatedElement. Otherwise, return the path of the Relationship as specified for an Element in general.
        /// </remarks>
        /// <param name="relationshipSubject">
        /// The subject <see cref="IRelationship" />
        /// </param>
        /// <returns>
        /// The expected <see cref="string" />
        /// </returns>
        [Operation(nameof(IRelationship.Path))]
        internal static string ComputeRedefinedPathOperation(this IRelationship relationshipSubject)
        {
            if (relationshipSubject == null)
            {
                throw new ArgumentNullException(nameof(relationshipSubject));
            }

            if (!DerivationGuard.HasSufficientStack)
            {
                return DerivationGuard.ContinueOnNewStack(relationshipSubject, ComputeRedefinedPathOperation);
            }

            using var activation = DerivationGuard.Enter(typeof(RelationshipExtensions), relationshipSubject);

            if (activation.IsReentrant)
            {
                return string.Empty;
            }

            if (relationshipSubject.OwningRelationship == null && relationshipSubject.OwningRelatedElement != null)
            {
                var index = ((IContainedElement)relationshipSubject.OwningRelatedElement).OwnedRelationship.IndexOf(relationshipSubject) + 1;
                return $"{relationshipSubject.OwningRelatedElement.Path()}/{index}";
            }

            return relationshipSubject.ComputePathOperation();
        }
    }
}
