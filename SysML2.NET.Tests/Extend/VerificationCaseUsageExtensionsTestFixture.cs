// ------------------------------------------------------------------------------------------------
// <copyright file="VerificationCaseUsageExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Systems.Cases;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Core.POCO.Systems.VerificationCases;
    using SysML2.NET.Extensions;

    [TestFixture]
    public class VerificationCaseUsageExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeVerificationCaseDefinition()
        {
            Assert.That(() => ((IVerificationCaseUsage)null).ComputeVerificationCaseDefinition(), Throws.TypeOf<ArgumentNullException>());

            var verificationCaseUsage = new VerificationCaseUsage();

            // Empty case: no FeatureTyping whose Type is an IVerificationCaseDefinition → null.
            Assert.That(verificationCaseUsage.ComputeVerificationCaseDefinition(), Is.Null);

            // Discrimination: FeatureTyping targets a plain CaseDefinition, which is a superclass of
            // IVerificationCaseDefinition and therefore NOT an IVerificationCaseDefinition — filtered out → still null.
            var caseDefinition = new CaseDefinition();
            verificationCaseUsage.AssignOwnership(new FeatureTyping { Type = caseDefinition });
            Assert.That(verificationCaseUsage.ComputeVerificationCaseDefinition(), Is.Null);

            // Populated case: FeatureTyping whose Type is an IVerificationCaseDefinition → returned.
            var verificationCaseDefinition = new VerificationCaseDefinition();
            verificationCaseUsage.AssignOwnership(new FeatureTyping { Type = verificationCaseDefinition });
            Assert.That(verificationCaseUsage.ComputeVerificationCaseDefinition(), Is.SameAs(verificationCaseDefinition));

            var secondVerificationCaseDefinition = new VerificationCaseDefinition();
            verificationCaseUsage.AssignOwnership(new FeatureTyping { Type = secondVerificationCaseDefinition });
            Assert.That(verificationCaseUsage.ComputeVerificationCaseDefinition(), Is.SameAs(verificationCaseDefinition));
        }

        [Test]
        public void VerifyComputeVerifiedRequirement()
        {
            Assert.That(() => ((IVerificationCaseUsage)null).ComputeVerifiedRequirement(), Throws.TypeOf<ArgumentNullException>());

            var verificationCaseUsage = new VerificationCaseUsage();

            // Empty case A: objectiveRequirement is null (no ObjectiveMembership) → empty list.
            Assert.That(verificationCaseUsage.ComputeVerifiedRequirement(), Is.Empty);

            // Empty case B: objectiveRequirement is set but its featureMembership has no
            // RequirementVerificationMembership → empty list.
            var objectiveMembership = new ObjectiveMembership();
            var requirementUsage = new RequirementUsage();
            verificationCaseUsage.AssignOwnership(objectiveMembership, requirementUsage);

            Assert.That(verificationCaseUsage.ComputeVerifiedRequirement(), Is.Empty);

            // Populated: a RequirementVerificationMembership inside objectiveRequirement.featureMembership,
            // carrying a verifiedRequirement RequirementUsage with no ownedReferenceSubsetting →
            // ComputeVerifiedRequirement falls back to ownedRequirement (the verifiedRequirement itself).
            var requirementVerificationMembership = new RequirementVerificationMembership();
            var verifiedRequirement = new RequirementUsage();
            requirementUsage.AssignOwnership(requirementVerificationMembership, verifiedRequirement);

            Assert.That(verificationCaseUsage.ComputeVerifiedRequirement(), Is.EqualTo([verifiedRequirement]));

            ((IContainedElement)requirementUsage).OwnedRelationship.Add(new RequirementVerificationMembership());

            Assert.That(verificationCaseUsage.ComputeVerifiedRequirement(), Is.EqualTo([verifiedRequirement]));
        }
    }
}
