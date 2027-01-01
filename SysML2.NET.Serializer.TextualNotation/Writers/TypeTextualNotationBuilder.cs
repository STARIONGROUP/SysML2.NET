// ------------------------------------------------------------------------------------------------
// <copyright file="TypeTextualNotationBuilder.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Writers
{
    using System;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Connectors;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.States;

    /// <summary>
    /// Hand-coded part of the <see cref="TypeTextualNotationBuilder" />
    /// </summary>
    public static partial class TypeTextualNotationBuilder
    {
        /// <summary>
         /// Name of the <c>ownedRelationship</c> collection, used as the cursor cache key.
        /// </summary>
        private const string OwnedRelationshipCollection = "ownedRelationship";

        /// <summary>
        /// Builds the Textual Notation string for the rule ActionBodyItem
        /// <remarks>ActionBodyItem:Type=NonBehaviorBodyItem|ownedRelationship+=InitialNodeMember(ownedRelationship+=ActionTargetSuccessionMember)*|(ownedRelationship+=SourceSuccessionMember)?ownedRelationship+=ActionBehaviorMember(ownedRelationship+=ActionTargetSuccessionMember)*|ownedRelationship+=GuardedSuccessionMember</remarks>
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Types.IType" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        private static void BuildActionBodyItemHandCoded(IType poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, OwnedRelationshipCollection, poco.OwnedRelationship);

            // ActionBodyItem is a SINGLE item; the repetition belongs to the body rules that call it, and
            // every caller supplies that loop. Draining the cursor here would run past the terminator a
            // caller is waiting for — CalculationBodyPart stops its own loop at the ResultExpressionMember,
            // so a greedy sweep consumed the constraint's result expression through the generic member path
            // and the expression never reached BuildResultExpressionMember.
            if (ownedRelationshipCursor.Current is SysML2.NET.Core.POCO.Root.Elements.IRelationship actionBodyItem
                && actionBodyItem.IsValidForActionBodyItem(writerContext))
            {
                switch (ownedRelationshipCursor.Current)
                {
                    // Action-specific cases.
                    // Matched on IMembership, not IFeatureMembership: InitialNodeMember cross-references an
                    // element owned elsewhere (`first start` names Actions::Action::start), which an
                    // OwningMembership such as FeatureMembership cannot express, so the construct arrives as
                    // a plain Membership. See IsValidForInitialNodeMember for the full reasoning.
                    case IMembership membershipForInitialNode when membershipForInitialNode.IsValidForInitialNodeMember(writerContext):
                    {
                        MembershipTextualNotationBuilder.BuildInitialNodeMemberFromReference(membershipForInitialNode, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();

                        // ( ownedRelationship += ActionTargetSuccessionMember )* belongs to THIS alternative,
                        // so the trailing loop stays inside the item.
                        EmitActionTargetSuccessionRun(membershipForInitialNode.MemberElement as IFeature, ownedRelationshipCursor, writerContext, stringBuilder);

                        break;
                    }

                    case IFeatureMembership featureMembershipForSuccession when featureMembershipForSuccession.IsValidForSourceSuccessionMember(writerContext):
                    {
                        var nextElement = ownedRelationshipCursor.GetNext(1);

                        if (nextElement is IFeatureMembership nextForActionBehavior && nextForActionBehavior.IsValidForActionBehaviorMember(writerContext))
                        {
                            FeatureMembershipTextualNotationBuilder.BuildSourceSuccessionMember(featureMembershipForSuccession, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();
                            var anchoredActionMember = (IFeatureMembership)ownedRelationshipCursor.Current;
                            FeatureMembershipTextualNotationBuilder.BuildActionBehaviorMember(anchoredActionMember, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();

                            EmitActionTargetSuccessionRun(anchoredActionMember.OwnedRelatedElement.OfType<IFeature>().FirstOrDefault(), ownedRelationshipCursor, writerContext, stringBuilder);
                        }
                        else if (nextElement is IFeatureMembership nextForStructure && nextForStructure.IsValidForStructureUsageMember(writerContext))
                        {
                            FeatureMembershipTextualNotationBuilder.BuildSourceSuccessionMember(featureMembershipForSuccession, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();
                            FeatureMembershipTextualNotationBuilder.BuildStructureUsageMember((IFeatureMembership)ownedRelationshipCursor.Current, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();
                        }
                        else
                        {
                            ownedRelationshipCursor.Move();
                        }

                        break;
                    }

                    // Tested BEFORE ActionBehaviorMember: a guard-carrying TransitionUsage IS an
                    // IActionUsage, so the broader behavior guard would otherwise claim it.
                    case IFeatureMembership featureMembershipForGuarded when featureMembershipForGuarded.IsValidForGuardedSuccessionMember(writerContext):
                        TakeEmptyParameterAfterSource(featureMembershipForGuarded, writerContext);
                        FeatureMembershipTextualNotationBuilder.BuildGuardedSuccessionMember(featureMembershipForGuarded, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();
                        break;

                    case IFeatureMembership featureMembershipForActionBehavior when featureMembershipForActionBehavior.IsValidForActionBehaviorMember(writerContext):
                    {
                        FeatureMembershipTextualNotationBuilder.BuildActionBehaviorMember(featureMembershipForActionBehavior, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();

                        EmitActionTargetSuccessionRun(featureMembershipForActionBehavior.OwnedRelatedElement.OfType<IFeature>().FirstOrDefault(), ownedRelationshipCursor, writerContext, stringBuilder);

                        break;
                    }

                    // NonBehaviorBodyItem cases — shared with StateBodyItem; see Shared helper.
                    default:
                        SharedTextualNotationBuilder.BuildActionOrStateBodyItemNonBehaviorTailHandCoded(poco, writerContext, stringBuilder);
                        break;
                }
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule DefinitionBodyItem
        /// <remarks>DefinitionBodyItem:Type=ownedRelationship+=DefinitionMember|ownedRelationship+=VariantUsageMember|ownedRelationship+=NonOccurrenceUsageMember|(ownedRelationship+=SourceSuccessionMember)?ownedRelationship+=OccurrenceUsageMember|ownedRelationship+=AliasMember|ownedRelationship+=Import</remarks>
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Types.IType" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        private static void BuildDefinitionBodyItemHandCoded(IType poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            // DefinitionBodyItem shares its body with InterfaceBodyItem; the two rules differ only in the
            // Occurrence / NonOccurrence membership builders, supplied here as method-group delegates.
            SharedTextualNotationBuilder.BuildDefinitionOrInterfaceBodyItemHandCoded(
                poco,
                writerContext,
                stringBuilder,
                FeatureMembershipTextualNotationBuilder.BuildOccurrenceUsageMember,
                FeatureMembershipTextualNotationBuilder.BuildNonOccurrenceUsageMember);
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule TypeDeclaration
        /// <remarks>TypeDeclaration:Type=(isSufficient?='all')?Identification(ownedRelationship+=OwnedMultiplicity)?(SpecializationPart|ConjugationPart)+TypeRelationshipPart*</remarks>
        /// </summary>
        /// <param name="poco">The <see cref="IType" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        private static void BuildTypeDeclarationHandCoded(IType poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, OwnedRelationshipCollection, poco.OwnedRelationship);

            // (SpecializationPart | ConjugationPart)+ — delegate to the existing Part builders.
            // OwnedSpecialization:Specialization and OwnedConjugation:Conjugation — cursor elements ARE
            // ISpecialization / IConjugation directly (not wrapped in IOwningMembership).
            // The Part builders now include a type-guarded trailing while loop, so interleaved
            // Specializations/Conjugations are safely handled by the outer while here.
            while (ownedRelationshipCursor.Current is ISpecialization || ownedRelationshipCursor.Current is IConjugation)
            {
                if (ownedRelationshipCursor.Current is ISpecialization)
                {
                    BuildSpecializationPart(poco, writerContext, stringBuilder);
                }
                else
                {
                    BuildConjugationPart(poco, writerContext, stringBuilder);
                }
            }

            // TypeRelationshipPart* — zero or more. Dispatch directly on concrete cursor types because
            // BuildTypeRelationshipPart uses IsValidFor* guards that currently throw NotSupportedException.
            while (ownedRelationshipCursor.Current is IDisjoining
                   || ownedRelationshipCursor.Current is IUnioning
                   || ownedRelationshipCursor.Current is IIntersecting
                   || ownedRelationshipCursor.Current is IDifferencing)
            {
                if (ownedRelationshipCursor.Current is IDisjoining)
                {
                    BuildDisjoiningPart(poco, writerContext, stringBuilder);
                }
                else if (ownedRelationshipCursor.Current is IUnioning)
                {
                    BuildUnioningPart(poco, writerContext, stringBuilder);
                }
                else if (ownedRelationshipCursor.Current is IIntersecting)
                {
                    BuildIntersectingPart(poco, writerContext, stringBuilder);
                }
                else
                {
                    BuildDifferencingPart(poco, writerContext, stringBuilder);
                }
            }
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule InterfaceBodyItem
        /// <remarks>InterfaceBodyItem:Type=ownedRelationship+=DefinitionMember|ownedRelationship+=VariantUsageMember|ownedRelationship+=InterfaceNonOccurrenceUsageMember|(ownedRelationship+=SourceSuccessionMember)?ownedRelationship+=InterfaceOccurrenceUsageMember|ownedRelationship+=AliasMember|ownedRelationship+=Import</remarks>
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Types.IType" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        private static void BuildInterfaceBodyItemHandCoded(IType poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            // InterfaceBodyItem shares its body with DefinitionBodyItem; the two rules differ only in the
            // Occurrence / NonOccurrence membership builders, supplied here as method-group delegates.
            SharedTextualNotationBuilder.BuildDefinitionOrInterfaceBodyItemHandCoded(
                poco,
                writerContext,
                stringBuilder,
                FeatureMembershipTextualNotationBuilder.BuildInterfaceOccurrenceUsageMember,
                FeatureMembershipTextualNotationBuilder.BuildInterfaceNonOccurrenceUsageMember);
        }

        /// <summary>
        /// Builds the Textual Notation string for the rule StateBodyItem
        /// <remarks>StateBodyItem:Type=NonBehaviorBodyItem|(ownedRelationship+=SourceSuccessionMember)?ownedRelationship+=BehaviorUsageMember(ownedRelationship+=TargetTransitionUsageMember)*|ownedRelationship+=TransitionUsageMember|ownedRelationship+=EntryActionMember(ownedRelationship+=EntryTransitionMember)*|ownedRelationship+=DoActionMember|ownedRelationship+=ExitActionMember</remarks>
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Core.Types.IType" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="ICursorCache" /> used to get access to CursorCollection for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        /// <remarks>
        /// StateBodyItem : Type =
        ///     NonBehaviorBodyItem
        ///   | ( ownedRelationship += SourceSuccessionMember )?
        ///     ownedRelationship += BehaviorUsageMember
        ///     ( ownedRelationship += TargetTransitionUsageMember )*
        ///   | ownedRelationship += TransitionUsageMember
        ///   | ownedRelationship += EntryActionMember
        ///     ( ownedRelationship += EntryTransitionMember )*
        ///   | ownedRelationship += DoActionMember
        ///   | ownedRelationship += ExitActionMember
        /// </remarks>
        private static void BuildStateBodyItemHandCoded(IType poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var ownedRelationshipCursor = writerContext.CursorCache.GetOrCreateCursor(poco.Id, OwnedRelationshipCollection, poco.OwnedRelationship);

            while (ownedRelationshipCursor.Current != null)
            {
                switch (ownedRelationshipCursor.Current)
                {
                    // State-specific cases: Entry/Do/Exit action members
                    case IStateSubactionMembership { Kind: SysML2.NET.Core.Systems.States.StateSubactionKind.Entry } entryActionMember:
                    {
                        StateSubactionMembershipTextualNotationBuilder.BuildEntryActionMember(entryActionMember, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();

                        var entryAction = entryActionMember.OwnedRelatedElement.OfType<IFeature>().FirstOrDefault();

                        while (ownedRelationshipCursor.Current is IFeatureMembership entryTransition
                               && entryTransition.IsValidForEntryTransitionMemberRule(writerContext)
                               && CanLeaveSourceImplicit(entryTransition, entryAction, ownedRelationshipCursor, writerContext))
                        {
                            FeatureMembershipTextualNotationBuilder.BuildEntryTransitionMember(entryTransition, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();
                        }

                        break;
                    }

                    case IStateSubactionMembership { Kind: SysML2.NET.Core.Systems.States.StateSubactionKind.Do } doActionMember:
                        StateSubactionMembershipTextualNotationBuilder.BuildDoActionMember(doActionMember, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();
                        break;

                    case IStateSubactionMembership { Kind: SysML2.NET.Core.Systems.States.StateSubactionKind.Exit } exitActionMember:
                        StateSubactionMembershipTextualNotationBuilder.BuildExitActionMember(exitActionMember, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();
                        break;

                    // SourceSuccessionMember? + BehaviorUsageMember + TargetTransitionUsageMember*
                    case IFeatureMembership featureMembershipForSuccession when featureMembershipForSuccession.IsValidForSourceSuccessionMember(writerContext):
                    {
                        var nextElement = ownedRelationshipCursor.GetNext(1);

                        if (nextElement is IFeatureMembership nextForBehavior && nextForBehavior.IsValidForBehaviorUsageMember(writerContext))
                        {
                            FeatureMembershipTextualNotationBuilder.BuildSourceSuccessionMember(featureMembershipForSuccession, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();
                            var anchoredBehaviorMember = (IFeatureMembership)ownedRelationshipCursor.Current;
                            FeatureMembershipTextualNotationBuilder.BuildBehaviorUsageMember(anchoredBehaviorMember, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();

                            EmitTargetTransitionRun(anchoredBehaviorMember, ownedRelationshipCursor, writerContext, stringBuilder);
                        }
                        else if (nextElement is IFeatureMembership nextForStructure && nextForStructure.IsValidForStructureUsageMember(writerContext))
                        {
                            FeatureMembershipTextualNotationBuilder.BuildSourceSuccessionMember(featureMembershipForSuccession, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();
                            FeatureMembershipTextualNotationBuilder.BuildStructureUsageMember((IFeatureMembership)ownedRelationshipCursor.Current, writerContext, stringBuilder);
                            ownedRelationshipCursor.Move();
                        }
                        else
                        {
                            ownedRelationshipCursor.Move();
                        }

                        break;
                    }

                    // BehaviorUsageMember without preceding SourceSuccessionMember
                    case IFeatureMembership featureMembershipForBehavior when featureMembershipForBehavior.IsValidForBehaviorUsageMember(writerContext):
                    {
                        FeatureMembershipTextualNotationBuilder.BuildBehaviorUsageMember(featureMembershipForBehavior, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();

                        EmitTargetTransitionRun(featureMembershipForBehavior, ownedRelationshipCursor, writerContext, stringBuilder);

                        break;
                    }

                    // TransitionUsageMember
                    case IFeatureMembership featureMembershipForTransition when featureMembershipForTransition.IsValidForTransitionUsageMember(writerContext):
                        FeatureMembershipTextualNotationBuilder.BuildTransitionUsageMember(featureMembershipForTransition, writerContext, stringBuilder);
                        ownedRelationshipCursor.Move();
                        break;

                    // NonBehaviorBodyItem cases — shared with ActionBodyItem; see Shared helper.
                    default:
                        SharedTextualNotationBuilder.BuildActionOrStateBodyItemNonBehaviorTailHandCoded(poco, writerContext, stringBuilder);
                        break;
                }
            }
        }

        /// <summary>
        /// Queries whether an <c>EntryTransitionMember</c>, which has no notation for a source or a declaration, can write a
        /// membership after the entry action of a state.
        /// </summary>
        /// <param name="entryTransition">The <see cref="IFeatureMembership"/> that owns the succession or the transition.</param>
        /// <param name="entryAction">The entry action; may be <see langword="null"/>.</param>
        /// <param name="ownedRelationshipCursor">The body cursor, positioned at <paramref name="entryTransition" />.</param>
        /// <param name="writerContext">The <see cref="TextualNotationWriterContext" /> for the current write.</param>
        /// <returns>False when the membership has to be written as a <c>TransitionUsageMember</c>.</returns>
        private static bool CanLeaveSourceImplicit(IFeatureMembership entryTransition, IFeature entryAction, CollectionCursor<IElement> ownedRelationshipCursor, TextualNotationWriterContext writerContext)
        {
            if (entryTransition.OwnedRelatedElement.OfType<ITransitionUsage>().FirstOrDefault() is not { } transitionUsage
                || StatesNoSource(entryTransition)
                || !RecordsWritableSource(entryTransition))
            {
                return true;
            }

            return QueryImpliedSourceTransition(entryTransition, entryAction) != null
                && !((writerContext.TransitionSourceNotation == TransitionSourceNotation.AsRecorded || transitionUsage.IsDeclared() || !HoldsOnlyAGuard(transitionUsage))
                     && QueryRunHoldsOnly(ownedRelationshipCursor, candidate => candidate.IsValidForEntryTransitionMemberRule(writerContext), RecordsWritableSource));
        }

        /// <summary>
        /// Queries whether a transition with a stated source has nothing more than a guard and a target, which is all that
        /// <c>GuardedTargetSuccession</c> writes.
        /// </summary>
        /// <param name="transitionUsage">The <see cref="ITransitionUsage"/>.</param>
        /// <returns>False when the transition has a trigger, an effect or a body.</returns>
        private static bool HoldsOnlyAGuard(ITransitionUsage transitionUsage)
        {
            return transitionUsage.OwnedRelationship.Skip(1).All(relationship => relationship switch
            {
                ITransitionFeatureMembership transitionFeature => transitionFeature.Kind == SysML2.NET.Core.Systems.States.TransitionFeatureKind.Guard,
                IParameterMembership parameterMembership => parameterMembership.IsEmptyParameterMember(),
                IOwningMembership owningMembership => owningMembership.OwnedRelatedElement.OfType<ISuccession>().Any(),
                _ => false
            });
        }

        /// <summary>
        /// Emits the <c>( ownedRelationship += TargetTransitionUsageMember )*</c> run that may follow a
        /// <c>BehaviorUsageMember</c>, using the shorthand form (<c>accept X then Y;</c>) whose source is
        /// implied by <paramref name="anchorMember" />.
        /// </summary>
        /// <param name="anchorMember">The <see cref="IFeatureMembership"/> just emitted as the BehaviorUsageMember.</param>
        /// <param name="ownedRelationshipCursor">The body cursor, positioned after <paramref name="anchorMember" />.</param>
        /// <param name="writerContext">The <see cref="TextualNotationWriterContext" /> for the current write.</param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> accumulating the notation.</param>
        private static void EmitTargetTransitionRun(IFeatureMembership anchorMember, CollectionCursor<IElement> ownedRelationshipCursor, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            var anchorFeature = anchorMember.OwnedRelatedElement.OfType<IFeature>().FirstOrDefault();

            while (ownedRelationshipCursor.Current is IFeatureMembership targetTransition
                   && targetTransition.IsValidForTargetTransitionUsageMember(writerContext)
                   && (StatesNoSource(targetTransition)
                       || (QueryImpliedSourceTransition(targetTransition, anchorFeature) != null
                           && !(writerContext.TransitionSourceNotation == TransitionSourceNotation.AsRecorded
                                && QueryRunHoldsOnly(ownedRelationshipCursor, candidate => candidate.IsValidForTargetTransitionUsageMember(writerContext), RecordsWritableSource)))))
            {
                // TargetTransitionUsage has NO notation for the source; a model that records it must have the
                // cursor step past it unemitted before the generated builder reads the EmptyParameterMember.
                if (QueryImpliedSourceTransition(targetTransition, anchorFeature) is { } transitionUsage)
                {
                    writerContext.CursorCache
                        .GetOrCreateCursor(transitionUsage.Id, OwnedRelationshipCollection, transitionUsage.OwnedRelationship)
                        .Move();
                }

                FeatureMembershipTextualNotationBuilder.BuildTargetTransitionUsageMember(targetTransition, writerContext, stringBuilder);
                ownedRelationshipCursor.Move();
            }
        }

        /// <summary>
        /// Emits the <c>( ownedRelationship += ActionTargetSuccessionMember )*</c> run that may follow an
        /// <c>InitialNodeMember</c> or <c>ActionBehaviorMember</c>, using the shorthand forms
        /// (<c>if g then t;</c> / <c>else t;</c> / <c>then t;</c>) whose source is implied by the anchor.
        /// </summary>
        /// <param name="anchorFeature">The feature the run's implied sources must reference; may be <see langword="null"/>.</param>
        /// <param name="ownedRelationshipCursor">The body cursor, positioned after the anchor member.</param>
        /// <param name="writerContext">The <see cref="TextualNotationWriterContext" /> for the current write.</param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> accumulating the notation.</param>
        /// <remarks>
        /// <c>GuardedTargetSuccession</c> and <c>DefaultTargetSuccession</c> have no notation for the
        /// implied source membership NOR for the empty payload parameter, but the model records both, so
        /// the transition's own cursor steps past them unemitted — the same Golden-Rule exception as
        /// <see cref="EmitTargetTransitionRun" />, conditional on <see cref="QueryImpliedSourceTransition" />
        /// confirming position 0 is the implied source. A transition whose source is NOT the anchor must
        /// keep the explicit <c>GuardedSuccessionMember</c> form (<c>succession S first A1 if g then t;</c>),
        /// so it terminates the run and re-dispatches through <c>BuildActionBodyItemHandCoded</c>.
        /// </remarks>
        private static void EmitActionTargetSuccessionRun(IFeature anchorFeature, CollectionCursor<IElement> ownedRelationshipCursor, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            while (ownedRelationshipCursor.Current is IFeatureMembership targetSuccession
                   && targetSuccession.IsValidForActionTargetSuccessionMember(writerContext))
            {
                var impliedTransition = QueryImpliedSourceTransition(targetSuccession, anchorFeature);

                // A member that leaves the run ends it, so the GuardedSuccession form needs every later member to take it as well.
                if (impliedTransition != null
                    && (writerContext.TransitionSourceNotation == TransitionSourceNotation.AsRecorded || impliedTransition.IsDeclared())
                    && QueryRunHoldsOnly(ownedRelationshipCursor, candidate => candidate.IsValidForActionTargetSuccessionMember(writerContext), candidate => RecordsWritableSource(candidate) && candidate.IsValidForGuardedSuccessionMember(writerContext)))
                {
                    break;
                }

                if (impliedTransition == null && targetSuccession.OwnedRelatedElement.OfType<ITransitionUsage>().Any() && !StatesNoSource(targetSuccession))
                {
                    // A guard-carrying transition re-dispatches to the explicit GuardedSuccessionMember
                    // form. A NON-guarded transition with a foreign source has no explicit production at
                    // ActionBodyItem level — the grammar cannot express it, so the re-dispatch renders it
                    // through the broader behavior arm as the least-wrong available notation.
                    break;
                }

                if (impliedTransition != null)
                {
                    var transitionCursor = writerContext.CursorCache.GetOrCreateCursor(impliedTransition.Id, OwnedRelationshipCollection, impliedTransition.OwnedRelationship);
                    transitionCursor.Move();

                    if (transitionCursor.Current is IParameterMembership parameterMembership && parameterMembership.IsEmptyParameterMember())
                    {
                        transitionCursor.Move();
                    }
                }

                FeatureMembershipTextualNotationBuilder.BuildActionTargetSuccessionMember(targetSuccession, writerContext, stringBuilder);
                ownedRelationshipCursor.Move();
            }
        }

        /// <summary>
        /// Takes the empty parameter that a model may record right after the source of a guarded succession, for which
        /// <c>GuardedSuccession</c> has no notation, so that the body of the transition is still reached.
        /// </summary>
        /// <param name="guardedSuccessionMember">The <see cref="IFeatureMembership"/> that owns the transition.</param>
        /// <param name="writerContext">The <see cref="TextualNotationWriterContext" /> for the current write.</param>
        private static void TakeEmptyParameterAfterSource(IFeatureMembership guardedSuccessionMember, TextualNotationWriterContext writerContext)
        {
            var transitionUsage = guardedSuccessionMember.OwnedRelatedElement.OfType<ITransitionUsage>().FirstOrDefault();

            if (transitionUsage?.OwnedRelationship.SkipWhile(IsPartOfDeclaration).Skip(1).FirstOrDefault() is IParameterMembership parameterMembership && parameterMembership.IsEmptyParameterMember())
            {
                writerContext.CursorCache
                    .GetOrCreateCursor(transitionUsage.Id, OwnedRelationshipCollection, transitionUsage.OwnedRelationship)
                    .TryTake<IParameterMembership>(candidate => ReferenceEquals(candidate, parameterMembership), out _);
            }
        }

        /// <summary>
        /// Determines whether every member of the run that starts at the cursor satisfies <paramref name="predicate" />.
        /// </summary>
        /// <param name="ownedRelationshipCursor">The body cursor, positioned at the first member of the run.</param>
        /// <param name="isRunMember">Tells whether a membership belongs to the run.</param>
        /// <param name="predicate">The condition each member of the run has to meet.</param>
        /// <returns>True when no member of the run fails <paramref name="predicate" />.</returns>
        private static bool QueryRunHoldsOnly(CollectionCursor<IElement> ownedRelationshipCursor, Func<IFeatureMembership, bool> isRunMember, Func<IFeatureMembership, bool> predicate)
        {
            for (var offset = 0; ownedRelationshipCursor.GetNext(offset) is IFeatureMembership candidate && isRunMember(candidate); offset++)
            {
                if (!predicate(candidate))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Determines whether the transition owned by <paramref name="candidate" /> leads with a source that has a notation:
        /// a membership of an element that has an effective name, or an owned feature chain.
        /// </summary>
        /// <param name="candidate">The candidate <see cref="IFeatureMembership"/>.</param>
        /// <returns>True when the explicit form can name the source of the transition.</returns>
        private static bool RecordsWritableSource(IFeatureMembership candidate)
        {
            return candidate.OwnedRelatedElement.OfType<ITransitionUsage>().FirstOrDefault()?.OwnedRelationship.FirstOrDefault(relationship => !IsPartOfDeclaration(relationship)) switch
            {
                IFeatureMembership => false,
                IOwningMembership owningMembership => owningMembership.OwnedRelatedElement.OfType<IFeature>().Any(feature => feature.OwnedRelationship.OfType<IFeatureChaining>().Any()),
                IMembership membership => !string.IsNullOrWhiteSpace(membership.MemberElement?.name) || !string.IsNullOrWhiteSpace(membership.MemberElement?.shortName),
                _ => false
            };
        }

        /// <summary>
        /// Queries whether a relationship of a transition belongs to its <c>UsageDeclaration</c>, which comes before the source.
        /// </summary>
        /// <param name="relationship">The <see cref="IRelationship"/>.</param>
        /// <returns>True for a specialization and for the membership of a multiplicity.</returns>
        private static bool IsPartOfDeclaration(IRelationship relationship)
        {
            return relationship is ISpecialization
                || (relationship is IOwningMembership owningMembership && owningMembership.OwnedRelatedElement.OfType<IMultiplicity>().Any());
        }

        /// <summary>
        /// Determines whether the transition owned by <paramref name="candidate" /> records no source, which is the
        /// shape the shorthand productions (<c>TargetTransitionUsage</c>, <c>GuardedTargetSuccession</c>,
        /// <c>DefaultTargetSuccession</c>) synthesize: none of them assigns a <c>FeatureChainMember</c>.
        /// </summary>
        /// <param name="candidate">The candidate <see cref="IFeatureMembership"/>.</param>
        /// <returns>True when the transition leads with a feature membership or with the membership of its succession.</returns>
        private static bool StatesNoSource(IFeatureMembership candidate)
        {
            return candidate.OwnedRelatedElement.OfType<ITransitionUsage>().FirstOrDefault() is { } transitionUsage
                   && transitionUsage.OwnedRelationship.FirstOrDefault() switch
                   {
                       IFeatureMembership => true,
                       IOwningMembership owningMembership => owningMembership.OwnedRelatedElement.OfType<ISuccession>().FirstOrDefault() != null,
                       _ => false
                   };
        }

        /// <summary>
        /// Returns the transition owned by <paramref name="candidate" /> when its source is exactly
        /// <paramref name="anchorFeature" /> — the condition under which the source may be left implicit.
        /// A source naming anything else must keep the explicit <c>transition &lt;source&gt;</c> form, or the
        /// shorthand would re-parse against the preceding state and denote a different element.
        /// </summary>
        /// <param name="candidate">The candidate <see cref="IFeatureMembership"/>.</param>
        /// <param name="anchorFeature">The feature whose name the shorthand implies; may be <see langword="null"/>.</param>
        /// <returns>The transition eligible for the shorthand, or <see langword="null" />.</returns>
        private static ITransitionUsage QueryImpliedSourceTransition(IFeatureMembership candidate, IFeature anchorFeature)
        {
            if (anchorFeature == null)
            {
                return null;
            }

            var transitionUsage = candidate.OwnedRelatedElement.OfType<ITransitionUsage>().FirstOrDefault();

            if (transitionUsage == null || transitionUsage.OwnedRelationship.Count == 0)
            {
                return null;
            }

            // The source is the FeatureChainMember: a non-owning Membership cross-referencing the state.
            return transitionUsage.OwnedRelationship[0] is IMembership sourceMembership
                   && sourceMembership is not IOwningMembership
                   && ReferenceEquals(sourceMembership.MemberElement, anchorFeature)
                ? transitionUsage
                : null;
        }
    }
}
