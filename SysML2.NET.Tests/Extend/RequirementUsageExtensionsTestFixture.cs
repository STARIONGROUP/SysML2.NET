// ------------------------------------------------------------------------------------------------
// <copyright file="RequirementUsageExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extend
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Systems.Constraints;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Core.Systems.Requirements;
    using SysML2.NET.Extensions;

    [TestFixture]
    public class RequirementUsageExtensionsTestFixture
    {
        private static readonly string[] ExpectedSingleComputedText = ["The requirement text."];
        private static readonly string[] ExpectedMultipleComputedText = ["The requirement text.", "Additional context."];

        [Test]
        public void VerifyComputeActorParameter()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeActorParameter(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            Assert.That(requirementUsage.ComputeActorParameter(), Is.Empty);

            // Discrimination: add a ParameterMembership (not ActorMembership) — must be excluded from result.
            var parameterMembership = new ParameterMembership();
            var parameterUsage = new Usage();
            requirementUsage.AssignOwnership(parameterMembership, parameterUsage);

            Assert.That(requirementUsage.ComputeActorParameter(), Is.Empty);

            // Populated: an ActorMembership carrying a PartUsage → that PartUsage appears in the result.
            var actorMembership = new ActorMembership();
            var actorPartUsage = new PartUsage();
            requirementUsage.AssignOwnership(actorMembership, actorPartUsage);

            Assert.That(requirementUsage.ComputeActorParameter(), Is.EqualTo([actorPartUsage]));

            ((IContainedElement)requirementUsage).OwnedRelationship.Add(new ActorMembership());

            Assert.That(requirementUsage.ComputeActorParameter(), Is.EqualTo([actorPartUsage]));
        }

        [Test]
        public void VerifyComputeAssumedConstraint()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeAssumedConstraint(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            Assert.That(requirementUsage.ComputeAssumedConstraint(), Is.Empty);

            // Type discrimination: add a FeatureMembership (not IRequirementConstraintMembership) — excluded.
            var featureMembership = new FeatureMembership();
            var featureUsage = new Usage();
            requirementUsage.AssignOwnership(featureMembership, featureUsage);

            Assert.That(requirementUsage.ComputeAssumedConstraint(), Is.Empty);

            // Kind discrimination: add a RequirementConstraintMembership with Kind = Requirement — excluded.
            var requiredMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Requirement };
            var requiredConstraintUsage = new ConstraintUsage();
            requirementUsage.AssignOwnership(requiredMembership, requiredConstraintUsage);

            Assert.That(requirementUsage.ComputeAssumedConstraint(), Is.Empty);

            // Populated case: RequirementConstraintMembership with Kind = Assumption — the Kind
            // filter selects it, and ownedConstraint surfaces the wired ConstraintUsage.
            var assumedMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Assumption };
            var assumedConstraintUsage = new ConstraintUsage();
            requirementUsage.AssignOwnership(assumedMembership, assumedConstraintUsage);

            Assert.That(requirementUsage.ComputeAssumedConstraint(), Is.EqualTo([assumedConstraintUsage]));

            ((IContainedElement)requirementUsage).OwnedRelationship.Add(new RequirementConstraintMembership { Kind = RequirementConstraintKind.Assumption });

            Assert.That(requirementUsage.ComputeAssumedConstraint(), Is.EqualTo([assumedConstraintUsage]));
        }

        [Test]
        public void VerifyComputeFramedConcern()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeFramedConcern(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            Assert.That(requirementUsage.ComputeFramedConcern(), Is.Empty);

            // Discrimination cannot be tested at this layer: any IFeatureMembership subtype (including
            // RequirementConstraintMembership) causes subject.featureMembership to traverse
            // RemoveRedefinedFeatures → IFeatureMembership.ownedMemberFeature, which dispatches to the
            // stubbed RequirementConstraintMembershipExtensions.ComputeOwnedConstraint and throws
            // NotSupportedException — identical to the populated stub-blocker case below.
            // The discrimination block is omitted until upstream stubs are implemented.

            // Populated: a FramedConcernMembership carrying a ConcernUsage → that ConcernUsage appears in the result.
            var framedMembership = new FramedConcernMembership();
            var concernUsage = new ConcernUsage();
            requirementUsage.AssignOwnership(framedMembership, concernUsage);

            Assert.That(requirementUsage.ComputeFramedConcern(), Is.EqualTo([concernUsage]));

            ((IContainedElement)requirementUsage).OwnedRelationship.Add(new FramedConcernMembership());

            Assert.That(requirementUsage.ComputeFramedConcern(), Is.EqualTo([concernUsage]));
        }

        [Test]
        public void VerifyComputeRequiredConstraint()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeRequiredConstraint(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            Assert.That(requirementUsage.ComputeRequiredConstraint(), Is.Empty);

            // Type discrimination: add a FeatureMembership (not IRequirementConstraintMembership) — excluded.
            var featureMembership = new FeatureMembership();
            var featureUsage = new Usage();
            requirementUsage.AssignOwnership(featureMembership, featureUsage);

            Assert.That(requirementUsage.ComputeRequiredConstraint(), Is.Empty);

            // Kind discrimination: add a RequirementConstraintMembership with Kind = Assumption — excluded.
            var assumedMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Assumption };
            var assumedConstraintUsage = new ConstraintUsage();
            requirementUsage.AssignOwnership(assumedMembership, assumedConstraintUsage);

            Assert.That(requirementUsage.ComputeRequiredConstraint(), Is.Empty);

            // Populated case: RequirementConstraintMembership with Kind = Requirement — the Kind
            // filter selects it, and ownedConstraint surfaces the wired ConstraintUsage.
            var requiredMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Requirement };
            var requiredConstraintUsage = new ConstraintUsage();
            requirementUsage.AssignOwnership(requiredMembership, requiredConstraintUsage);

            Assert.That(requirementUsage.ComputeRequiredConstraint(), Is.EqualTo([requiredConstraintUsage]));

            ((IContainedElement)requirementUsage).OwnedRelationship.Add(new RequirementConstraintMembership { Kind = RequirementConstraintKind.Requirement });

            Assert.That(requirementUsage.ComputeRequiredConstraint(), Is.EqualTo([requiredConstraintUsage]));
        }

        [Test]
        public void VerifyComputeRequirementDefinition()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeRequirementDefinition(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            // Empty case: no OwnedRelationship → returns null.
            Assert.That(requirementUsage.ComputeRequirementDefinition(), Is.Null);

            // Discrimination: FeatureTyping targets a ConstraintDefinition, which is a superclass of
            // IRequirementDefinition and therefore NOT an IRequirementDefinition — filtered out → still null.
            var constraintDefinition = new ConstraintDefinition();
            requirementUsage.AssignOwnership(new FeatureTyping { Type = constraintDefinition });
            Assert.That(requirementUsage.ComputeRequirementDefinition(), Is.Null);

            // Populated case: FeatureTyping whose Type is an IRequirementDefinition → returned.
            var requirementDefinition = new RequirementDefinition();
            requirementUsage.AssignOwnership(new FeatureTyping { Type = requirementDefinition });
            Assert.That(requirementUsage.ComputeRequirementDefinition(), Is.SameAs(requirementDefinition));

            var secondRequirementDefinition = new RequirementDefinition();
            requirementUsage.AssignOwnership(new FeatureTyping { Type = secondRequirementDefinition });
            Assert.That(requirementUsage.ComputeRequirementDefinition(), Is.SameAs(requirementDefinition));
        }

        [Test]
        public void VerifyComputeStakeholderParameter()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeStakeholderParameter(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            Assert.That(requirementUsage.ComputeStakeholderParameter(), Is.Empty);

            // Discrimination cannot be tested at this layer: any IFeatureMembership subtype (including
            // ActorMembership) causes subject.featureMembership to traverse RemoveRedefinedFeatures →
            // IFeatureMembership.ownedMemberFeature, which dispatches to the stubbed
            // ActorMembershipExtensions.ComputeOwnedActorParameter and throws NotSupportedException —
            // identical to the populated stub-blocker case below.
            // The discrimination block is omitted until upstream stubs are implemented.

            // Populated case: StakeholderMembership is present — ownedStakeholderParameter surfaces
            // the wired PartUsage and ComputeStakeholderParameter returns it.
            var stakeholderMembership = new StakeholderMembership();
            var stakeholderPartUsage = new PartUsage();
            requirementUsage.AssignOwnership(stakeholderMembership, stakeholderPartUsage);

            Assert.That(requirementUsage.ComputeStakeholderParameter(), Is.EqualTo([stakeholderPartUsage]));

            ((IContainedElement)requirementUsage).OwnedRelationship.Add(new StakeholderMembership());

            Assert.That(requirementUsage.ComputeStakeholderParameter(), Is.EqualTo([stakeholderPartUsage]));
        }

        [Test]
        public void VerifyComputeSubjectParameter()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeSubjectParameter(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            // Empty case: no SubjectMembership in featureMembership → null.
            Assert.That(requirementUsage.ComputeSubjectParameter(), Is.Null);

            // Discrimination: add a ParameterMembership (not SubjectMembership) → still null.
            var parameterMembership = new ParameterMembership();
            var parameterUsage = new Usage();
            requirementUsage.AssignOwnership(parameterMembership, parameterUsage);

            Assert.That(requirementUsage.ComputeSubjectParameter(), Is.Null);

            // Populated case: SubjectMembership is present alongside the earlier ParameterMembership.
            // OfType<ISubjectMembership> must discriminate — only the subject's ownedSubjectParameter surfaces.
            // This also covers the mixed-state discrimination: both a ParameterMembership and a SubjectMembership
            // are wired; the result must be the subject usage, not the parameter usage.
            var subjectMembership = new SubjectMembership();
            var subjectUsage = new Usage();
            requirementUsage.AssignOwnership(subjectMembership, subjectUsage);

            Assert.That(requirementUsage.ComputeSubjectParameter(), Is.SameAs(subjectUsage));
        }

        [Test]
        public void VerifyComputeText()
        {
            Assert.That(() => ((IRequirementUsage)null).ComputeText(), Throws.TypeOf<ArgumentNullException>());

            var requirementUsage = new RequirementUsage();

            // Empty case: no Documentation elements → empty list.
            Assert.That(requirementUsage.ComputeText(), Is.Empty);

            // One Documentation with a body.
            var firstDocumentation = new Documentation { Body = "The requirement text." };
            var firstAnnotation = new Annotation();
            requirementUsage.AssignOwnership(firstAnnotation, firstDocumentation);

            Assert.That(requirementUsage.ComputeText(), Is.EqualTo(ExpectedSingleComputedText));

            // Two Documentation elements — both bodies appear in order.
            var secondDocumentation = new Documentation { Body = "Additional context." };
            var secondAnnotation = new Annotation();
            requirementUsage.AssignOwnership(secondAnnotation, secondDocumentation);

            Assert.That(requirementUsage.ComputeText(), Is.EqualTo(ExpectedMultipleComputedText));

            requirementUsage.AssignOwnership(new Annotation(), new Documentation());

            Assert.That(requirementUsage.ComputeText(), Is.EqualTo(ExpectedMultipleComputedText));
        }
    }
}
