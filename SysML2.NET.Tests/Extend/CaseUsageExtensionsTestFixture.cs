// ------------------------------------------------------------------------------------------------
// <copyright file="CaseUsageExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Systems.Calculations;
    using SysML2.NET.Core.POCO.Systems.Cases;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Extensions;

    [TestFixture]
    public class CaseUsageExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeActorParameter()
        {
            Assert.That(() => ((ICaseUsage)null).ComputeActorParameter(), Throws.TypeOf<ArgumentNullException>());

            var caseUsage = new CaseUsage();

            Assert.That(caseUsage.ComputeActorParameter(), Is.Empty);

            // Discrimination: add a ParameterMembership (not ActorMembership) — must be excluded from result.
            var parameterMembership = new ParameterMembership();
            var parameterUsage = new Usage();
            caseUsage.AssignOwnership(parameterMembership, parameterUsage);

            Assert.That(caseUsage.ComputeActorParameter(), Is.Empty);

            // Populated: an ActorMembership carrying a PartUsage → that PartUsage appears in the result.
            var actorMembership = new ActorMembership();
            var actorPartUsage = new PartUsage();
            caseUsage.AssignOwnership(actorMembership, actorPartUsage);

            Assert.That(caseUsage.ComputeActorParameter(), Is.EqualTo([actorPartUsage]));

            ((IContainedElement)caseUsage).OwnedRelationship.Add(new ActorMembership());

            Assert.That(caseUsage.ComputeActorParameter(), Is.EqualTo([actorPartUsage]));
        }

        [Test]
        public void VerifyComputeCaseDefinition()
        {
            Assert.That(() => ((ICaseUsage)null).ComputeCaseDefinition(), Throws.TypeOf<ArgumentNullException>());

            var caseUsage = new CaseUsage();

            // Empty case: no FeatureTyping whose Type is an ICaseDefinition → null.
            Assert.That(caseUsage.ComputeCaseDefinition(), Is.Null);

            // Discrimination: FeatureTyping targets a CalculationDefinition, which is a superclass of
            // ICaseDefinition and therefore NOT an ICaseDefinition — filtered out → still null.
            var calculationDefinition = new CalculationDefinition();
            caseUsage.AssignOwnership(new FeatureTyping { Type = calculationDefinition });
            Assert.That(caseUsage.ComputeCaseDefinition(), Is.Null);

            // Populated case: FeatureTyping whose Type is an ICaseDefinition → returned.
            var caseDefinition = new CaseDefinition();
            caseUsage.AssignOwnership(new FeatureTyping { Type = caseDefinition });
            Assert.That(caseUsage.ComputeCaseDefinition(), Is.SameAs(caseDefinition));

            var secondCaseDefinition = new CaseDefinition();
            caseUsage.AssignOwnership(new FeatureTyping { Type = secondCaseDefinition });
            Assert.That(caseUsage.ComputeCaseDefinition(), Is.SameAs(caseDefinition));
        }

        [Test]
        public void VerifyComputeObjectiveRequirement()
        {
            Assert.That(() => ((ICaseUsage)null).ComputeObjectiveRequirement(), Throws.TypeOf<ArgumentNullException>());

            var caseUsage = new CaseUsage();

            // Empty case: no ObjectiveMembership in featureMembership → null.
            Assert.That(caseUsage.ComputeObjectiveRequirement(), Is.Null);

            // Discrimination: add a ParameterMembership (not ObjectiveMembership) — still null.
            var parameterMembership = new ParameterMembership();
            var parameterUsage = new Usage();
            caseUsage.AssignOwnership(parameterMembership, parameterUsage);

            Assert.That(caseUsage.ComputeObjectiveRequirement(), Is.Null);

            // Populated case: ObjectiveMembership owns a RequirementUsage → returns the RequirementUsage.
            var objectiveMembership = new ObjectiveMembership();
            var requirementUsage = new RequirementUsage();
            caseUsage.AssignOwnership(objectiveMembership, requirementUsage);

            Assert.That(caseUsage.ComputeObjectiveRequirement(), Is.SameAs(requirementUsage));
        }

        [Test]
        public void VerifyComputeSubjectParameter()
        {
            Assert.That(() => ((ICaseUsage)null).ComputeSubjectParameter(), Throws.TypeOf<ArgumentNullException>());

            var caseUsage = new CaseUsage();

            // Empty case: no SubjectMembership in featureMembership → null.
            Assert.That(caseUsage.ComputeSubjectParameter(), Is.Null);

            // Discrimination: add a ParameterMembership (not SubjectMembership) → still null.
            var parameterMembership = new ParameterMembership();
            var parameterUsage = new Usage();
            caseUsage.AssignOwnership(parameterMembership, parameterUsage);

            Assert.That(caseUsage.ComputeSubjectParameter(), Is.Null);

            // Populated case: SubjectMembership is present alongside the earlier ParameterMembership.
            // OfType<ISubjectMembership> must discriminate — only the subject's ownedSubjectParameter surfaces.
            var subjectMembership = new SubjectMembership();
            var subjectUsage = new Usage();
            caseUsage.AssignOwnership(subjectMembership, subjectUsage);

            Assert.That(caseUsage.ComputeSubjectParameter(), Is.SameAs(subjectUsage));
        }
    }
}
