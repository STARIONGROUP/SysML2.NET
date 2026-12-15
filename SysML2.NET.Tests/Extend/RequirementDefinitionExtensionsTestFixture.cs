// ------------------------------------------------------------------------------------------------
// <copyright file="RequirementDefinitionExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    public class RequirementDefinitionExtensionsTestFixture
    {
        private static readonly string[] ExpectedSingleComputedText = ["The requirement text."];
        private static readonly string[] ExpectedMultipleComputedText = ["The requirement text.", "Additional context."];

        [Test]
        public void VerifyComputeActorParameter()
        {
            Assert.That(() => ((IRequirementDefinition)null).ComputeActorParameter(), Throws.TypeOf<ArgumentNullException>());

            var requirementDefinition = new RequirementDefinition();

            Assert.That(requirementDefinition.ComputeActorParameter(), Is.Empty);

            // Discrimination: add a ParameterMembership (not ActorMembership) — must be excluded from result.
            var parameterMembership = new ParameterMembership();
            var parameterUsage = new Usage();
            requirementDefinition.AssignOwnership(parameterMembership, parameterUsage);

            Assert.That(requirementDefinition.ComputeActorParameter(), Is.Empty);

            // Populated: an ActorMembership carrying a PartUsage → that PartUsage appears in the result.
            var actorMembership = new ActorMembership();
            var actorPartUsage = new PartUsage();
            requirementDefinition.AssignOwnership(actorMembership, actorPartUsage);

            Assert.That(requirementDefinition.ComputeActorParameter(), Is.EqualTo([actorPartUsage]));

            ((IContainedElement)requirementDefinition).OwnedRelationship.Add(new ActorMembership());

            Assert.That(requirementDefinition.ComputeActorParameter(), Is.EqualTo([actorPartUsage]));
        }

        [Test]
        public void VerifyComputeAssumedConstraint()
        {
            Assert.That(() => ((IRequirementDefinition)null).ComputeAssumedConstraint(), Throws.TypeOf<ArgumentNullException>());

            var requirementDefinition = new RequirementDefinition();

            Assert.That(requirementDefinition.ComputeAssumedConstraint(), Is.Empty);

            // Type discrimination: add a FeatureMembership (not IRequirementConstraintMembership) — excluded.
            var featureMembership = new FeatureMembership();
            var featureUsage = new Usage();
            requirementDefinition.AssignOwnership(featureMembership, featureUsage);

            Assert.That(requirementDefinition.ComputeAssumedConstraint(), Is.Empty);

            // Kind discrimination: add a RequirementConstraintMembership with Kind = Requirement — excluded.
            var requiredMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Requirement };
            var requiredConstraintUsage = new ConstraintUsage();
            requirementDefinition.AssignOwnership(requiredMembership, requiredConstraintUsage);

            Assert.That(requirementDefinition.ComputeAssumedConstraint(), Is.Empty);

            // Populated case: RequirementConstraintMembership with Kind = Assumption — the Kind
            // filter selects it, and ownedConstraint surfaces the wired ConstraintUsage.
            var assumedMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Assumption };
            var assumedConstraintUsage = new ConstraintUsage();
            requirementDefinition.AssignOwnership(assumedMembership, assumedConstraintUsage);

            Assert.That(requirementDefinition.ComputeAssumedConstraint(), Is.EqualTo([assumedConstraintUsage]));

            ((IContainedElement)requirementDefinition).OwnedRelationship.Add(new RequirementConstraintMembership { Kind = RequirementConstraintKind.Assumption });

            Assert.That(requirementDefinition.ComputeAssumedConstraint(), Is.EqualTo([assumedConstraintUsage]));
        }

        [Test]
        public void VerifyComputeFramedConcern()
        {
            Assert.That(() => ((IRequirementDefinition)null).ComputeFramedConcern(), Throws.TypeOf<ArgumentNullException>());

            var requirementDefinition = new RequirementDefinition();

            Assert.That(requirementDefinition.ComputeFramedConcern(), Is.Empty);

            // Discrimination cannot be tested at this layer: any IFeatureMembership subtype (including
            // RequirementConstraintMembership) causes subject.featureMembership to traverse
            // RemoveRedefinedFeatures → IFeatureMembership.ownedMemberFeature, which dispatches to the
            // stubbed RequirementConstraintMembershipExtensions.ComputeOwnedConstraint and throws
            // NotSupportedException — identical to the populated stub-blocker case below.
            // The discrimination block is omitted until upstream stubs are implemented.

            // Populated: a FramedConcernMembership carrying a ConcernUsage → that ConcernUsage appears in the result.
            var framedMembership = new FramedConcernMembership();
            var concernUsage = new ConcernUsage();
            requirementDefinition.AssignOwnership(framedMembership, concernUsage);

            Assert.That(requirementDefinition.ComputeFramedConcern(), Is.EqualTo([concernUsage]));

            ((IContainedElement)requirementDefinition).OwnedRelationship.Add(new FramedConcernMembership());

            Assert.That(requirementDefinition.ComputeFramedConcern(), Is.EqualTo([concernUsage]));
        }

        [Test]
        public void VerifyComputeRequiredConstraint()
        {
            Assert.That(() => ((IRequirementDefinition)null).ComputeRequiredConstraint(), Throws.TypeOf<ArgumentNullException>());

            var requirementDefinition = new RequirementDefinition();

            Assert.That(requirementDefinition.ComputeRequiredConstraint(), Is.Empty);

            // Type discrimination: add a FeatureMembership (not IRequirementConstraintMembership) — excluded.
            var featureMembership = new FeatureMembership();
            var featureUsage = new Usage();
            requirementDefinition.AssignOwnership(featureMembership, featureUsage);

            Assert.That(requirementDefinition.ComputeRequiredConstraint(), Is.Empty);

            // Kind discrimination: add a RequirementConstraintMembership with Kind = Assumption — excluded.
            var assumedMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Assumption };
            var assumedConstraintUsage = new ConstraintUsage();
            requirementDefinition.AssignOwnership(assumedMembership, assumedConstraintUsage);

            Assert.That(requirementDefinition.ComputeRequiredConstraint(), Is.Empty);

            // Populated case: RequirementConstraintMembership with Kind = Requirement — the Kind
            // filter selects it, and ownedConstraint surfaces the wired ConstraintUsage.
            var requiredMembership = new RequirementConstraintMembership { Kind = RequirementConstraintKind.Requirement };
            var requiredConstraintUsage = new ConstraintUsage();
            requirementDefinition.AssignOwnership(requiredMembership, requiredConstraintUsage);

            Assert.That(requirementDefinition.ComputeRequiredConstraint(), Is.EqualTo([requiredConstraintUsage]));

            ((IContainedElement)requirementDefinition).OwnedRelationship.Add(new RequirementConstraintMembership { Kind = RequirementConstraintKind.Requirement });

            Assert.That(requirementDefinition.ComputeRequiredConstraint(), Is.EqualTo([requiredConstraintUsage]));
        }

        [Test]
        public void VerifyComputeStakeholderParameter()
        {
            Assert.That(() => ((IRequirementDefinition)null).ComputeStakeholderParameter(), Throws.TypeOf<ArgumentNullException>());

            var requirementDefinition = new RequirementDefinition();

            Assert.That(requirementDefinition.ComputeStakeholderParameter(), Is.Empty);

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
            requirementDefinition.AssignOwnership(stakeholderMembership, stakeholderPartUsage);

            Assert.That(requirementDefinition.ComputeStakeholderParameter(), Is.EqualTo([stakeholderPartUsage]));

            ((IContainedElement)requirementDefinition).OwnedRelationship.Add(new StakeholderMembership());

            Assert.That(requirementDefinition.ComputeStakeholderParameter(), Is.EqualTo([stakeholderPartUsage]));
        }

        [Test]
        public void VerifyComputeSubjectParameter()
        {
            Assert.That(() => ((IRequirementDefinition)null).ComputeSubjectParameter(), Throws.TypeOf<ArgumentNullException>());

            var requirementDefinition = new RequirementDefinition();

            // Empty case: no SubjectMembership in featureMembership → null.
            Assert.That(requirementDefinition.ComputeSubjectParameter(), Is.Null);

            // Discrimination: add a ParameterMembership (not SubjectMembership) → still null.
            var parameterMembership = new ParameterMembership();
            var parameterUsage = new Usage();
            requirementDefinition.AssignOwnership(parameterMembership, parameterUsage);

            Assert.That(requirementDefinition.ComputeSubjectParameter(), Is.Null);

            // Populated case: SubjectMembership is present alongside the earlier ParameterMembership.
            // OfType<ISubjectMembership> must discriminate — only the subject's ownedSubjectParameter surfaces.
            // This also covers the mixed-state discrimination: both a ParameterMembership and a SubjectMembership
            // are wired; the result must be the subject usage, not the parameter usage.
            var subjectMembership = new SubjectMembership();
            var subjectUsage = new Usage();
            requirementDefinition.AssignOwnership(subjectMembership, subjectUsage);

            Assert.That(requirementDefinition.ComputeSubjectParameter(), Is.SameAs(subjectUsage));
        }

        [Test]
        public void VerifyComputeText()
        {
            Assert.That(() => ((IRequirementDefinition)null).ComputeText(), Throws.TypeOf<ArgumentNullException>());

            var requirementDefinition = new RequirementDefinition();

            // Empty case: no Documentation elements → empty list.
            Assert.That(requirementDefinition.ComputeText(), Is.Empty);

            // One Documentation with a body.
            var firstDocumentation = new Documentation { Body = "The requirement text." };
            var firstAnnotation = new Annotation();
            requirementDefinition.AssignOwnership(firstAnnotation, firstDocumentation);

            Assert.That(requirementDefinition.ComputeText(), Is.EqualTo(ExpectedSingleComputedText));

            // Two Documentation elements — both bodies appear in order.
            var secondDocumentation = new Documentation { Body = "Additional context." };
            var secondAnnotation = new Annotation();
            requirementDefinition.AssignOwnership(secondAnnotation, secondDocumentation);

            Assert.That(requirementDefinition.ComputeText(), Is.EqualTo(ExpectedMultipleComputedText));

            requirementDefinition.AssignOwnership(new Annotation(), new Documentation());

            Assert.That(requirementDefinition.ComputeText(), Is.EqualTo(ExpectedMultipleComputedText));
        }
    }
}
