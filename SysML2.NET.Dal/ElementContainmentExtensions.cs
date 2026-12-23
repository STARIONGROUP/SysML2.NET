// ------------------------------------------------------------------------------------------------
// <copyright file="ElementContainmentExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Extensions;

    using ContainmentExtensions = SysML2.NET.Extensions.ElementExtensions;

    /// <summary>
    /// Extension methods that bring the containment of a POCO in line with its DTO.
    /// </summary>
    public static class ElementContainmentExtensions
    {
        /// <param name="poco">The POCO whose containment is updated</param>
        extension(IElement poco)
        {
            /// <summary>
            /// Updates the owned relationships, owned related elements and owner of the <paramref name="poco"/> from the <paramref name="dto"/>,
            /// resolving identifiers through the <paramref name="lookup"/>; elements no longer owned are detached, never deleted.
            /// </summary>
            /// <param name="dto">The DTO the <paramref name="poco"/> is updated from</param>
            /// <param name="lookup">The lookup that resolves identifiers to POCOs; identifiers it does not hold are reported to it and skipped</param>
            /// <remarks>
            /// An owner named by the DTO takes the <paramref name="poco"/> over from its current owner. A DTO without an owner only
            /// detaches the <paramref name="poco"/> from an owner the <paramref name="lookup"/> no longer holds: an owner still held
            /// keeps the <paramref name="poco"/> until its own DTO drops it, so the result does not depend on the order the DTOs are applied in.
            /// The DTO is mirrored without the containment checks of <see cref="ElementOwnershipExtensions"/>, so a model the source holds is never refused.
            /// </remarks>
            /// <exception cref="ArgumentNullException">Thrown when <paramref name="poco"/>, <paramref name="dto"/> or <paramref name="lookup"/> is null</exception>
            /// <exception cref="InvalidOperationException">Thrown when an identifier of the <paramref name="dto"/> resolves to a POCO of the wrong kind</exception>
            public void UpdateContainment(Core.DTO.Root.Elements.IElement dto, IElementLookup lookup)
            {
#if NET6_0_OR_GREATER
                ArgumentNullException.ThrowIfNull(poco);
                ArgumentNullException.ThrowIfNull(dto);
                ArgumentNullException.ThrowIfNull(lookup);
#else
                if (poco == null)
                {
                    throw new ArgumentNullException(nameof(poco));
                }

                if (dto == null)
                {
                    throw new ArgumentNullException(nameof(dto));
                }

                if (lookup == null)
                {
                    throw new ArgumentNullException(nameof(lookup));
                }
#endif

                ContainmentExtensions.SynchronizeOwnedRelationships(poco, lookup.ResolveAll<IRelationship>(poco, "ownedRelationship", dto.OwnedRelationship));

                if (poco is IRelationship relationship && dto is Core.DTO.Root.Elements.IRelationship relationshipDto)
                {
                    ContainmentExtensions.SynchronizeOwnedRelatedElements(relationship, lookup.ResolveAll<IElement>(relationship, "ownedRelatedElement", relationshipDto.OwnedRelatedElement));
                    UpdateOwningRelatedElement(relationship, relationshipDto.OwningRelatedElement, lookup);
                }

                UpdateOwningRelationship(poco, dto.OwningRelationship, lookup);
            }
        }

        /// <summary>
        /// Applies the <c>owningRelatedElement</c> held by a relationship DTO to its POCO.
        /// </summary>
        /// <param name="relationship">The relationship POCO</param>
        /// <param name="owningRelatedElementId">The identifier of the owner held by the DTO, if any</param>
        /// <param name="lookup">The lookup that resolves identifiers to POCOs</param>
        private static void UpdateOwningRelatedElement(IRelationship relationship, Guid? owningRelatedElementId, IElementLookup lookup)
        {
            var currentOwner = relationship.OwningRelatedElement;

            if (owningRelatedElementId.HasValue)
            {
                var owner = lookup.Resolve<IElement>(relationship, "owningRelatedElement", owningRelatedElementId.Value);

                if (owner != null && owner != currentOwner)
                {
                    ContainmentExtensions.AppendOwnedRelationship(owner, relationship);
                }

                return;
            }

            if (currentOwner != null && !lookup.TryGetElement(currentOwner.Id, out _))
            {
                currentOwner.RemoveOwnedRelationship(relationship);
            }
        }

        /// <summary>
        /// Applies the <c>owningRelationship</c> held by a DTO to its POCO.
        /// </summary>
        /// <param name="element">The POCO</param>
        /// <param name="owningRelationshipId">The identifier of the owning relationship held by the DTO, if any</param>
        /// <param name="lookup">The lookup that resolves identifiers to POCOs</param>
        private static void UpdateOwningRelationship(IElement element, Guid? owningRelationshipId, IElementLookup lookup)
        {
            var currentOwner = element.OwningRelationship;

            if (owningRelationshipId.HasValue)
            {
                var owner = lookup.Resolve<IRelationship>(element, "owningRelationship", owningRelationshipId.Value);

                if (owner != null && owner != currentOwner)
                {
                    ContainmentExtensions.AppendOwnedRelatedElement(owner, element);
                }

                return;
            }

            if (currentOwner != null && !lookup.TryGetElement(currentOwner.Id, out _))
            {
                currentOwner.RemoveOwnedRelatedElement(element);
            }
        }
    }
}
