// ------------------------------------------------------------------------------------------------
// <copyright file="RenderingUsageTextualNotationBuilder.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Writers
{
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Metadata;
    using SysML2.NET.Core.POCO.Systems.Views;

    /// <summary>
    /// Hand-coded part of the <see cref="RenderingUsageTextualNotationBuilder" />
    /// </summary>
    public static partial class RenderingUsageTextualNotationBuilder
    {
        /// <summary>
        /// Builds the Textual Notation string for the <c>ViewRenderingUsage</c> rule.
        /// <para><c>ViewRenderingUsage : RenderingUsage =
        /// ownedRelationship += OwnedReferenceSubsetting FeatureSpecializationPart? UsageBody
        /// | ( UsageExtensionKeyword* 'rendering' | UsageExtensionKeyword+ ) Usage</c></para>
        /// <para>Alt 1 terminates with <c>UsageBody</c>; Alt 2 terminates with a full <c>Usage</c>
        /// which already includes its own body, so each alternative emits its own tail.</para>
        /// </summary>
        /// <param name="poco">The <see cref="IRenderingUsage"/> being serialised</param>
        /// <param name="writerContext">The <see cref="ICursorCache"/> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder"/> that contains the entire textual notation</param>
        private static void BuildViewRenderingUsageHandCoded(IRenderingUsage poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, "ownedRelationship", poco.OwnedRelationship);

            if (poco.IsDeclaredByReferenceWithoutValue(writerContext))
            {
                // Alt 1: OwnedReferenceSubsetting FeatureSpecializationPart? UsageBody
                if (ownedRelationshipCursor.Current is IReferenceSubsetting referenceSubsetting)
                {
                    ReferenceSubsettingTextualNotationBuilder.BuildOwnedReferenceSubsetting(referenceSubsetting, writerContext, stringBuilder);
                    ownedRelationshipCursor.Move();
                }

                if (ownedRelationshipCursor.Current is ISpecialization || poco.StartsWithMultiplicityPart(writerContext))
                {
                    FeatureTextualNotationBuilder.BuildFeatureSpecializationPart(poco, writerContext, stringBuilder);
                }

                UsageTextualNotationBuilder.BuildUsageBody(poco, writerContext, stringBuilder);
            }
            else
            {
                // Alt 2: UsageExtensionKeyword* 'rendering' Usage
                while (ownedRelationshipCursor.Current is IOwningMembership membership && membership.IsValidForPrefixMetadataMember(writerContext))
                {
                    UsageTextualNotationBuilder.BuildUsageExtensionKeyword(poco, writerContext, stringBuilder);
                }

                stringBuilder.Append("rendering ");
                UsageTextualNotationBuilder.BuildUsage(poco, writerContext, stringBuilder);
            }
        }
    }
}
