// ------------------------------------------------------------------------------------------------
// <copyright file="ViewpointUsageExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Core.POCO.Systems.Views;
    using SysML2.NET.Extensions;

    [TestFixture]
    public class ViewpointUsageExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeViewpointDefinition()
        {
            Assert.That(() => ((IViewpointUsage)null).ComputeViewpointDefinition(), Throws.TypeOf<ArgumentNullException>());

            var viewpointUsage = new ViewpointUsage();

            // Empty: no OwnedRelationship → null.
            Assert.That(viewpointUsage.ComputeViewpointDefinition(), Is.Null);

            // Discrimination: FeatureTyping targets a RequirementDefinition, which is a superclass of
            // IViewpointDefinition and therefore NOT an IViewpointDefinition — filtered out → still null.
            var requirementDefinition = new RequirementDefinition();
            viewpointUsage.AssignOwnership(new FeatureTyping { Type = requirementDefinition });
            Assert.That(viewpointUsage.ComputeViewpointDefinition(), Is.Null);

            // Populated case: FeatureTyping whose Type is an IViewpointDefinition → returned.
            var viewpointDefinition = new ViewpointDefinition();
            viewpointUsage.AssignOwnership(new FeatureTyping { Type = viewpointDefinition });
            Assert.That(viewpointUsage.ComputeViewpointDefinition(), Is.SameAs(viewpointDefinition));

            var secondViewpointDefinition = new ViewpointDefinition();
            viewpointUsage.AssignOwnership(new FeatureTyping { Type = secondViewpointDefinition });
            Assert.That(viewpointUsage.ComputeViewpointDefinition(), Is.SameAs(viewpointDefinition));
        }

        [Test]
        public void VerifyComputeViewpointStakeholder()
        {
            Assert.That(() => ((IViewpointUsage)null).ComputeViewpointStakeholder(), Throws.TypeOf<ArgumentNullException>());

            var viewpointUsage = new ViewpointUsage();

            // Empty: no framedConcern (no FramedConcernMembership in featureMembership) → empty result.
            Assert.That(viewpointUsage.ComputeViewpointStakeholder(), Is.Empty);

            // Populated: a FramedConcernMembership carrying a bare ConcernUsage (no StakeholderMembership
            // inside its featureMembership) → the OCL chain framedConcern.featureMembership
            // .selectByKind(StakeholderMembership).ownedStakeholderParameter projects to empty.
            var framedMembership = new FramedConcernMembership();
            var concernUsage = new ConcernUsage();
            viewpointUsage.AssignOwnership(framedMembership, concernUsage);

            Assert.That(viewpointUsage.ComputeViewpointStakeholder(), Is.Empty);

            ((IContainedElement)concernUsage).OwnedRelationship.Add(new StakeholderMembership());

            Assert.That(viewpointUsage.ComputeViewpointStakeholder(), Is.Empty);
        }
    }
}
