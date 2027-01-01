// ------------------------------------------------------------------------------------------------
// <copyright file="FeatureTextualNotationBuilder.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Kernel.Metadata;
    using SysML2.NET.Core.POCO.Systems.Metadata;

    /// <summary>
    /// Hand-coded part of the <see cref="FeatureTextualNotationBuilder" />
    /// </summary>
    public static partial class FeatureTextualNotationBuilder
    {
        /// <summary>
        /// Builds the Textual Notation string for the rule BasicFeaturePrefix
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        /// <remarks>Trailing alternative of BasicFeaturePrefix: (isVariable?='var'|isConstant?='const'{isVariable=true})?. Note: 'const' implies isVariable=true, so check isConstant first.</remarks>
        private static void BuildBasicFeaturePrefixHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            if (poco.IsConstant)
            {
                stringBuilder.Append("const ");
            }
            else if (poco.IsVariable)
            {
                stringBuilder.Append("var ");
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule FeatureDeclaration
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        /// <remarks>
        /// FeatureDeclaration : Feature =
        ///     ( isSufficient ?= 'all' )?    — handled by auto-gen, NOT here
        ///     ( FeatureIdentification ( FeatureSpecializationPart | ConjugationPart )?
        ///     | FeatureSpecializationPart
        ///     | ConjugationPart
        ///     )
        ///     FeatureRelationshipPart*
        ///
        /// </remarks>
        private static void BuildFeatureDeclarationHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, "ownedRelationship", poco.OwnedRelationship);

            var hasIdentification = !string.IsNullOrWhiteSpace(poco.DeclaredShortName) || !string.IsNullOrWhiteSpace(poco.DeclaredName);

            var startsWithMultiplicityPart = poco.StartsWithMultiplicityPart(writerContext);

            if (hasIdentification)
            {
                BuildFeatureIdentification(poco, writerContext, stringBuilder);

                if (ownedRelationshipCursor.Current is ISpecialization || startsWithMultiplicityPart)
                {
                    BuildFeatureSpecializationPart(poco, writerContext, stringBuilder);
                }
                else if (ownedRelationshipCursor.Current is IConjugation)
                {
                    TypeTextualNotationBuilder.BuildConjugationPart(poco, writerContext, stringBuilder);
                }
            }
            else if (ownedRelationshipCursor.Current is ISpecialization || startsWithMultiplicityPart)
            {
                BuildFeatureSpecializationPart(poco, writerContext, stringBuilder);
            }
            else if (ownedRelationshipCursor.Current is IConjugation)
            {
                TypeTextualNotationBuilder.BuildConjugationPart(poco, writerContext, stringBuilder);
            }

            // FeatureRelationshipPart* — zero or more, dispatched by cursor type.
            // FeatureRelationshipPart = TypeRelationshipPart | ChainingPart | InvertingPart | TypeFeaturingPart
            while (ownedRelationshipCursor.Current is IDisjoining
                   || ownedRelationshipCursor.Current is IUnioning
                   || ownedRelationshipCursor.Current is IIntersecting
                   || ownedRelationshipCursor.Current is IDifferencing
                   || ownedRelationshipCursor.Current is IFeatureChaining
                   || ownedRelationshipCursor.Current is IFeatureInverting
                   || ownedRelationshipCursor.Current is ITypeFeaturing)
            {
                switch (ownedRelationshipCursor.Current)
                {
                    case IFeatureChaining:
                        BuildChainingPart(poco, writerContext, stringBuilder);
                        break;
                    case IFeatureInverting:
                        BuildInvertingPart(poco, writerContext, stringBuilder);
                        break;
                    case ITypeFeaturing:
                        BuildTypeFeaturingPart(poco, writerContext, stringBuilder);
                        break;
                    default:
                        TypeTextualNotationBuilder.BuildTypeRelationshipPart(poco, writerContext, stringBuilder);
                        break;
                }
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule Feature
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        /// <remarks>
        /// Feature =
        ///     ( FeaturePrefix ( 'feature' | ownedRelationship += PrefixMetadataMember ) FeatureDeclaration?
        ///     | ( EndFeaturePrefix | BasicFeaturePrefix ) FeatureDeclaration )
        ///     ValuePart? TypeBody
        ///
        /// Auto-gen handles ValuePart and TypeBody after this method.
        /// This method emits: prefix + optional 'feature' keyword + declaration.
        ///
        /// SharedTextualNotationBuilder.BuildFeaturePrefix dispatches to EndFeaturePrefix
        /// or BasicFeaturePrefix and consumes PrefixMetadataMember* from the cursor.
        /// BuildFeatureDeclaration is then called to emit the identification, specialization,
        /// conjugation, and relationship parts.
        /// </remarks>
        private static void BuildFeatureHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var hasCrossFeature = poco.IsEnd && poco.OwnedRelationship.Count != 0 && poco.OwnedRelationship[0] is IOwningMembership crossFeatureMember && crossFeatureMember.IsOwnedCrossFeatureMember();
            var prefixMetadataIndex = hasCrossFeature ? 1 : 0;
            var hasPrefixMetadata = poco.OwnedRelationship.Count > prefixMetadataIndex && poco.OwnedRelationship[prefixMetadataIndex].IsValidForPrefixMetadataMember(writerContext);

            if (hasCrossFeature || hasPrefixMetadata || !poco.HasFeatureDeclaration(writerContext) || (!poco.IsEnd && (poco.IsAbstract || poco.IsDerived)))
            {
                // Alt 1: FeaturePrefix ('feature' | ownedRelationship += PrefixMetadataMember) FeatureDeclaration?
                SharedTextualNotationBuilder.BuildFeaturePrefix(poco, writerContext, stringBuilder);

                var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, "ownedRelationship", poco.OwnedRelationship);

                if (ownedRelationshipCursor.Current is IOwningMembership prefixMetadata
                    && prefixMetadata.IsValidForPrefixMetadataMember(writerContext))
                {
                    // PrefixMetadataMember alternative — consume a single metadata annotation
                    OwningMembershipTextualNotationBuilder.BuildPrefixMetadataMember(prefixMetadata, writerContext, stringBuilder);
                    ownedRelationshipCursor.Move();
                }
                else
                {
                    // 'feature' keyword alternative
                    stringBuilder.Append("feature ");
                }

                // FeatureDeclaration is optional in Alt 1
                BuildFeatureDeclaration(poco, writerContext, stringBuilder);
            }
            else
            {
                // Alt 2: (EndFeaturePrefix | BasicFeaturePrefix) FeatureDeclaration
                SharedTextualNotationBuilder.BuildFeaturePrefix(poco, writerContext, stringBuilder);
                BuildFeatureDeclaration(poco, writerContext, stringBuilder);
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule FeatureIdentification
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        /// <remarks>FeatureIdentification:Feature='&lt;'declaredShortName=NAME'&gt;'(declaredName=NAME)?|declaredName=NAME</remarks>
        private static void BuildFeatureIdentificationHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            if (!string.IsNullOrWhiteSpace(poco.DeclaredShortName))
            {
                stringBuilder.Append('<');
                SharedTextualNotationBuilder.AppendName(stringBuilder, poco.DeclaredShortName, writerContext);
                stringBuilder.Append('>');

                if (!string.IsNullOrWhiteSpace(poco.DeclaredName))
                {
                    stringBuilder.Append(' ');
                    SharedTextualNotationBuilder.AppendName(stringBuilder, poco.DeclaredName, writerContext);
                }

                stringBuilder.Append(' ');
            }
            else if (!string.IsNullOrWhiteSpace(poco.DeclaredName))
            {
                SharedTextualNotationBuilder.AppendName(stringBuilder, poco.DeclaredName, writerContext);
                stringBuilder.Append(' ');
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule FeatureSpecializationPart.
        /// <para><c>FeatureSpecializationPart : Feature =
        /// FeatureSpecialization+ MultiplicityPart? FeatureSpecialization*
        /// | MultiplicityPart FeatureSpecialization*</c></para>
        /// <para>Branches on whether the cursor starts on a specialization or not, mirroring the grammar's
        /// two alternatives. <c>while</c>-loops on <c>cursor.Current is ISpecialization</c> drive the
        /// <c>+</c>/<c>*</c> quantifiers; <see cref="BuildFeatureSpecialization"/> is the existing dispatcher
        /// that consumes a contiguous run of one specialization category per call.</para>
        /// <para><see cref="BuildMultiplicityPart"/> matches when any of {an <see cref="IOwningMembership"/>
        /// wrapping an <see cref="IMultiplicity"/> at the cursor, <c>poco.IsOrdered</c>, <c>!poco.IsUnique</c>}
        /// is present — see the rule's own grammar in <c>BuildMultiplicityPartHandCoded</c>'s remarks.</para>
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        private static void BuildFeatureSpecializationPartHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            SharedTextualNotationBuilder.BuildFeatureSpecializationPartHandCoded(poco, writerContext, stringBuilder);
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule MultiplicityPart
        /// <remarks>MultiplicityPart:Feature=ownedRelationship+=OwnedMultiplicity|(ownedRelationship+=OwnedMultiplicity)?(isOrdered?='ordered'({isUnique=false}'nonunique')?|{isUnique=false}'nonunique'(isOrdered?='ordered')?)</remarks>
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        private static void BuildMultiplicityPartHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            // Emit the OwnedMultiplicity if present (cursor advances on += processing)
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, "ownedRelationship", poco.OwnedRelationship);

            if (ownedRelationshipCursor.Current is SysML2.NET.Core.POCO.Root.Namespaces.IOwningMembership multiplicityMember
                && multiplicityMember.IsOwnedMultiplicity(writerContext))
            {
                OwningMembershipTextualNotationBuilder.BuildOwnedMultiplicity(multiplicityMember, writerContext, stringBuilder);
                ownedRelationshipCursor.Move();
            }

            // Emit the ordered/nonunique modifiers based on the Feature's flags.
            // IsUnique defaults to true; 'nonunique' is emitted when IsUnique == false.
            if (poco.IsOrdered)
            {
                stringBuilder.Append("ordered ");
            }

            if (!poco.IsUnique)
            {
                stringBuilder.Append("nonunique ");
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule PayloadFeature
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        /// <remarks>
        /// PayloadFeature : Feature =
        ///     Identification? PayloadFeatureSpecializationPart ValuePart?
        ///   | ownedRelationship += OwnedFeatureTyping ( ownedRelationship += OwnedMultiplicity )?
        ///   | ownedRelationship += OwnedMultiplicity ownedRelationship += OwnedFeatureTyping
        /// </remarks>
        internal static void BuildPayloadFeatureHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, "ownedRelationship", poco.OwnedRelationship);

            var hasIdentification = !string.IsNullOrWhiteSpace(poco.DeclaredShortName) || !string.IsNullOrWhiteSpace(poco.DeclaredName);

            // Alternatives 2 and 3 hold a typing and at most a multiplicity; whatever else the payload has needs alternative 1.
            var isPlain = !hasIdentification && poco is { IsOrdered: false, IsUnique: true };
            var next = ownedRelationshipCursor.GetNext(1);
            var hasNoThird = ownedRelationshipCursor.GetNext(2) == null;

            var isBareTypedPayload = isPlain
                                     && ownedRelationshipCursor.Current is IFeatureTyping
                                     && (next == null || (next.IsOwnedMultiplicity(writerContext) && hasNoThird));

            var isMultiplicityThenTyping = isPlain
                                           && ownedRelationshipCursor.Current.IsOwnedMultiplicity(writerContext)
                                           && next is IFeatureTyping
                                           && hasNoThird;

            if (!isBareTypedPayload && !isMultiplicityThenTyping
                && (hasIdentification || ownedRelationshipCursor.Current is ISpecialization or IFeatureValue || poco.StartsWithMultiplicityPart(writerContext)))
            {
                // Alt 1: Identification? PayloadFeatureSpecializationPart ValuePart?
                if (hasIdentification)
                {
                    ElementTextualNotationBuilder.BuildIdentification(poco, writerContext, stringBuilder);
                }

                if (ownedRelationshipCursor.Current is ISpecialization
                    || ownedRelationshipCursor.Current is IOwningMembership multiplicityCheck
                       && multiplicityCheck.OwnedRelatedElement.OfType<IMultiplicity>().Any())
                {
                    BuildPayloadFeatureSpecializationPart(poco, writerContext, stringBuilder);
                }

                BuildValuePart(poco, writerContext, stringBuilder);
            }
            else if (ownedRelationshipCursor.Current is IFeatureTyping featureTyping)
            {
                // Alt 2: OwnedFeatureTyping (OwnedMultiplicity)?
                FeatureTypingTextualNotationBuilder.BuildOwnedFeatureTyping(featureTyping, writerContext, stringBuilder);
                ownedRelationshipCursor.Move();

                if (ownedRelationshipCursor.Current is IOwningMembership owningMembership
                    && owningMembership.OwnedRelatedElement.OfType<IMultiplicity>().Any())
                {
                    OwningMembershipTextualNotationBuilder.BuildOwnedMultiplicity(owningMembership, writerContext, stringBuilder);
                    ownedRelationshipCursor.Move();
                }
            }
            else if (ownedRelationshipCursor.Current is IOwningMembership multiplicityMember
                     && multiplicityMember.OwnedRelatedElement.OfType<IMultiplicity>().Any())
            {
                // Alt 3: OwnedMultiplicity OwnedFeatureTyping — the typing is MANDATORY, but a
                // writer can only emit what the model carries, so it stays guarded: a model missing it
                // yields invalid text that no writer-side default could repair.
                OwningMembershipTextualNotationBuilder.BuildOwnedMultiplicity(multiplicityMember, writerContext, stringBuilder);
                ownedRelationshipCursor.Move();

                if (ownedRelationshipCursor.Current is IFeatureTyping featureTypingAfterMult)
                {
                    FeatureTypingTextualNotationBuilder.BuildOwnedFeatureTyping(featureTypingAfterMult, writerContext, stringBuilder);
                    ownedRelationshipCursor.Move();
                }
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule PayloadFeatureSpecializationPart
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Features.IFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        /// <remarks>
        /// PayloadFeatureSpecializationPart : Feature =
        ///     FeatureSpecialization+ MultiplicityPart? FeatureSpecialization*
        ///   | MultiplicityPart FeatureSpecialization+
        ///
        /// Structurally identical to FeatureSpecializationPart; the only grammar difference
        /// (Alt 2 uses '+' instead of '*') is a parse-time validation concern, not a
        /// serialization difference.
        /// </remarks>
        private static void BuildPayloadFeatureSpecializationPartHandCoded(IFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            SharedTextualNotationBuilder.BuildFeatureSpecializationPartHandCoded(poco, writerContext, stringBuilder);
        }
    }
}
