// ------------------------------------------------------------------------------------------------
// <copyright file="EffectiveNaming.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.NameResolution
{
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Systems.Actions;
    using SysML2.NET.Core.POCO.Systems.Constraints;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Core.POCO.Systems.Views;

    /// <summary>
    /// States which relationship gives a member without a declared name its effective name, as <c>Feature::namingFeature</c>
    /// (KerML §8.3.3.3.4) and its redefinitions do, without navigating to the naming feature.
    /// </summary>
    internal static class EffectiveNaming
    {
        /// <summary>
        /// Queries whether the naming feature of a member is the feature it refers to, and not one it redefines
        /// (SysML §8.3.6.4, §8.3.17.14, §8.3.20.4, §8.3.26.6).
        /// </summary>
        /// <param name="member">The member without a declared name.</param>
        /// <returns><c>true</c> when the reference subsetting of the member gives it its name.</returns>
        internal static bool IsNamedByReference(IElement member)
        {
            return member.OwnedRelationship.OfType<IReferenceSubsetting>().Any()
                && (member, member.OwningRelationship) is (IPerformActionUsage, _)
                    or (_, IVariantMembership)
                    or (IConstraintUsage, IRequirementConstraintMembership)
                    or (IRenderingUsage, IViewRenderingMembership);
        }

        /// <summary>
        /// Queries the specialization that gives a member its name: its reference subsetting or its first redefinition. A
        /// variant takes its name from its reference subsetting only (SysML §8.3.6.4).
        /// </summary>
        /// <param name="member">The member without a declared name.</param>
        /// <returns>The specialization, or none when no owned relationship gives the member a name.</returns>
        internal static IEnumerable<ISpecialization> QueryNamingSpecialization(IElement member)
        {
            return IsNamedByReference(member) || member.OwningRelationship is IVariantMembership
                ? member.OwnedRelationship.OfType<IReferenceSubsetting>().Take(1)
                : member.OwnedRelationship.OfType<IRedefinition>().Take(1);
        }
    }
}
