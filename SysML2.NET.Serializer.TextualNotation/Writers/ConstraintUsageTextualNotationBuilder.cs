// ------------------------------------------------------------------------------------------------
// <copyright file="ConstraintUsageTextualNotationBuilder.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.POCO.Systems.Constraints;
    using SysML2.NET.Core.POCO.Systems.Metadata;

    /// <summary>
    /// Hand-coded part of the <see cref="ConstraintUsageTextualNotationBuilder" />
    /// </summary>
    public static partial class ConstraintUsageTextualNotationBuilder
    {
        /// <summary>
        /// Builds the Textual Notation string for the <c>RequirementConstraintUsage</c> rule.
        /// <para><c>RequirementConstraintUsage : ConstraintUsage =
        /// ownedRelationship += OwnedReferenceSubsetting FeatureSpecializationPart? RequirementBody
        /// | ( UsageExtensionKeyword* 'constraint' | UsageExtensionKeyword+ )
        /// ConstraintUsageDeclaration CalculationBody</c></para>
        /// <para>Uses the shared <c>ownedRelationship</c> cursor so each child element is consumed
        /// exactly once. Alt 1 consumes one <see cref="IReferenceSubsetting"/>, then a run of
        /// <see cref="ISpecialization"/>. Alt 2 consumes a run of
        /// <c>UsageExtensionKeyword</c> (a <see cref="IOwningMembership"/> wrapping an
        /// <see cref="IMetadataUsage"/>), emits the <c>'constraint'</c> keyword, then the inline
        /// <c>ConstraintUsageDeclaration</c>. The trailing body differs per alternative
        /// (<c>RequirementBody</c> vs. <c>CalculationBody</c>), so each alternative emits its
        /// own body.</para>
        /// </summary>
        /// <param name="poco">The <see cref="IConstraintUsage"/> being serialised</param>
        /// <param name="writerContext">The <see cref="ICursorCache"/> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder"/> that contains the entire textual notation</param>
        private static void BuildRequirementConstraintUsageHandCoded(IConstraintUsage poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, "ownedRelationship", poco.OwnedRelationship);

            if (poco.IsDeclaredByReferenceWithoutValue(writerContext) && !poco.HoldsCalculationBodyItem(writerContext))
            {
                // Alt 1: OwnedReferenceSubsetting FeatureSpecializationPart? RequirementBody
                if (ownedRelationshipCursor.Current is IReferenceSubsetting referenceSubsetting)
                {
                    ReferenceSubsettingTextualNotationBuilder.BuildOwnedReferenceSubsetting(referenceSubsetting, writerContext, stringBuilder);
                    ownedRelationshipCursor.Move();
                }

                if (ownedRelationshipCursor.Current is ISpecialization || poco.StartsWithMultiplicityPart(writerContext))
                {
                    FeatureTextualNotationBuilder.BuildFeatureSpecializationPart(poco, writerContext, stringBuilder);
                }

                TypeTextualNotationBuilder.BuildRequirementBody(poco, writerContext, stringBuilder);
            }
            else
            {
                // Alt 2: UsageExtensionKeyword* 'constraint' ConstraintUsageDeclaration CalculationBody
                while (ownedRelationshipCursor.Current is IOwningMembership membership && membership.IsValidForPrefixMetadataMember(writerContext))
                {
                    UsageTextualNotationBuilder.BuildUsageExtensionKeyword(poco, writerContext, stringBuilder);
                }

                stringBuilder.Append("constraint ");
                BuildConstraintUsageDeclaration(poco, writerContext, stringBuilder);
                TypeTextualNotationBuilder.BuildCalculationBody(poco, writerContext, stringBuilder);
            }
        }
    }
}
