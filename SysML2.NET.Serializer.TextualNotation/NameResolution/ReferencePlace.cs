// -------------------------------------------------------------------------------------------------
// <copyright file="ReferencePlace.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Associations;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Connectors;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Interactions;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Actions;
    using SysML2.NET.Core.POCO.Systems.Ports;

    /// <summary>
    /// Queries what the place of a reference says about the form of name to prefer there.
    /// </summary>
    internal static class ReferencePlace
    {
        /// <summary>
        /// Queries the elements that a relationship refers to by name: its ends, without the one that owns it and those that it
        /// owns, such as a feature chain. A connector and an association name their ends through the features they own.
        /// </summary>
        /// <param name="relationship">The relationship.</param>
        /// <returns>The elements in the order of the text, none for a relationship that is not written.</returns>
        internal static IEnumerable<IElement> QueryNamedElements(IRelationship relationship)
        {
            var ends = relationship switch
            {
                { IsImplied: true } or IOwningMembership or IConnector or IAssociation => [],
                IConjugatedPortTyping conjugatedPortTyping => [conjugatedPortTyping.portDefinition],
                IMembership or IImport => relationship.Target,
                _ when relationship.Source.Contains(relationship.OwningRelatedElement) => relationship.Target,
                _ => relationship.Source.Concat(relationship.Target.Where(target => !ReferenceEquals(target, relationship.OwningRelatedElement)))
            };

            return ends.Where(end => end is not null and not IMembership { MemberElement: null } && !ReferenceEquals(end.OwningRelationship, relationship));
        }

        /// <summary>
        /// Queries whether a name follows the dot of a chain, so that it is resolved relative to the feature before it
        /// (KerML §8.2.3.5.2).
        /// </summary>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns><c>true</c> when the name follows a dot.</returns>
        internal static bool IsAfterDot(IElement source)
        {
            return source switch
            {
                IMembership { OwningRelatedElement: { } membershipOwner } and not IParameterMembership when HasFeatureBeforeDot(membershipOwner) => true,
                IRedefinition { OwningRelatedElement: IFeature { OwningRelationship: IFeatureMembership { OwningRelatedElement: IFlowEnd flowEnd } } } => flowEnd.OwnedRelationship.OfType<IReferenceSubsetting>().Any(),
                IFeatureChaining { OwningRelatedElement: IFeature chained } chaining => !ReferenceEquals(chained.OwnedRelationship.OfType<IFeatureChaining>().FirstOrDefault(), chaining)
                                                                                        || (chained.OwningRelationship is IMembership { OwningRelatedElement: { } chainOwner } and not IParameterMembership && HasFeatureBeforeDot(chainOwner)),
                _ => false
            };
        }

        /// <summary>
        /// Queries the types that contain a name.
        /// </summary>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The types, the innermost first.</returns>
        internal static IEnumerable<IType> QueryEnclosingTypes(IElement source)
        {
            return QueryOwners(source).OfType<IType>();
        }

        /// <summary>
        /// Queries whether a name is in the value of a feature.
        /// </summary>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns><c>true</c> when it is.</returns>
        internal static bool IsInValue(IElement source)
        {
            return QueryOwners(source).OfType<IFeatureValue>().Any();
        }

        /// <summary>
        /// Queries whether the name of a redefined feature is clearer to the reader of the text as a path: its simple name is
        /// also the declared name of the redefining feature, or the name of another feature that the redefining one refers to.
        /// </summary>
        /// <param name="source">The relationship that holds the name.</param>
        /// <param name="target">The element to name.</param>
        /// <returns><c>true</c> when a path is preferred.</returns>
        internal static bool IsPathPreferred(IElement source, IElement target)
        {
            if (source is not IRedefinition { OwningRelatedElement: IFeature redefiningFeature } redefinition || !ReferenceEquals(redefinition.RedefinedFeature, target))
            {
                return false;
            }

            var referencedNames = redefiningFeature.OwnedRelationship
                .OfType<IReferenceSubsetting>()
                .Select(referenceSubsetting => referenceSubsetting.ReferencedFeature)
                .Where(referenced => referenced != null && !ReferenceEquals(referenced, target))
                .Take(1)
                .SelectMany(referenced => new[] { referenced.name, referenced.shortName });

            return new List<string> { redefiningFeature.DeclaredName, redefiningFeature.DeclaredShortName }
                .Concat(referencedNames)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Intersect([target.name, target.shortName], StringComparer.Ordinal)
                .Any();
        }

        /// <summary>
        /// Queries the elements and the relationships that contain a relationship.
        /// </summary>
        /// <param name="source">The relationship.</param>
        /// <returns>The relationship itself, then what contains it, the innermost first.</returns>
        private static IEnumerable<IElement> QueryOwners(IElement source)
        {
            for (var current = source; current != null; current = (current as IRelationship)?.OwningRelatedElement ?? current.OwningRelationship)
            {
                yield return current;
            }
        }

        /// <summary>
        /// Queries whether an element places a feature before a dot: a feature chain expression always, an assignment only when
        /// its target is stated (SysML §7.17.9).
        /// </summary>
        /// <param name="owner">The element that owns the membership of the name after the dot.</param>
        /// <returns><c>true</c> when it does.</returns>
        private static bool HasFeatureBeforeDot(IElement owner)
        {
            return owner is IFeatureChainExpression or IAssignmentActionUsage { targetArgument: not null };
        }
    }
}
