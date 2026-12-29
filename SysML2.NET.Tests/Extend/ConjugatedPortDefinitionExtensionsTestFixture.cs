// ------------------------------------------------------------------------------------------------
// <copyright file="ConjugatedPortDefinitionExtensionsTestFixture.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Extensions;

    [TestFixture]
    public class ConjugatedPortDefinitionExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeOriginalPortDefinition()
        {
            // Null Subject:
            Assert.That(() => ((IConjugatedPortDefinition)null).ComputeOriginalPortDefinition(), Throws.TypeOf<ArgumentNullException>());

            // Missing Owning Membership:
            var emptyConjugatedPortDefinition = new ConjugatedPortDefinition();
            Assert.That(emptyConjugatedPortDefinition.ComputeOriginalPortDefinition(), Is.Null);

            // With Original Port Definition:
            var originalPortDefinition = new PortDefinition();
            var conjugatedPortDefinition = new ConjugatedPortDefinition();
            originalPortDefinition.AssignOwnership(new OwningMembership(), conjugatedPortDefinition);
            Assert.That(conjugatedPortDefinition.ComputeOriginalPortDefinition(), Is.SameAs(originalPortDefinition));

            // Wrong Owner Type:
            var nonPortDefinitionOwner = new Namespace();
            var conjugatedWithNonPortDefinitionOwner = new ConjugatedPortDefinition();
            nonPortDefinitionOwner.AssignOwnership(new OwningMembership(), conjugatedWithNonPortDefinitionOwner);
            Assert.That(conjugatedWithNonPortDefinitionOwner.ComputeOriginalPortDefinition(), Is.Null);
        }

        [Test]
        public void VerifyComputeOwnedPortConjugator()
        {
            // Null Subject:
            Assert.That(() => ((IConjugatedPortDefinition)null).ComputeOwnedPortConjugator(), Throws.TypeOf<ArgumentNullException>());

            // Missing Port Conjugation:
            var emptyConjugatedPortDefinition = new ConjugatedPortDefinition();
            Assert.That(emptyConjugatedPortDefinition.ComputeOwnedPortConjugator(), Is.Null);

            // With Owned Port Conjugator:
            var conjugatedPortDefinition = new ConjugatedPortDefinition();
            var portConjugation = new PortConjugation();
            ((IContainedElement)conjugatedPortDefinition).OwnedRelationship.Add(portConjugation);
            Assert.That(conjugatedPortDefinition.ComputeOwnedPortConjugator(), Is.SameAs(portConjugation));

            // Multiple Port Conjugations:
            ((IContainedElement)conjugatedPortDefinition).OwnedRelationship.Add(new PortConjugation());
            Assert.That(conjugatedPortDefinition.ComputeOwnedPortConjugator(), Is.SameAs(portConjugation));
        }
        
        [Test]
        public void VerifyComputeRedefinedEffectiveNameOperation()
        {
            // Null subject:
            Assert.That(() => ((IConjugatedPortDefinition)null).ComputeRedefinedEffectiveNameOperation(), Throws.TypeOf<ArgumentNullException>());

            // Missing original port definition:
            var emptyConjugatedPortDefinition = new ConjugatedPortDefinition();
            Assert.That(emptyConjugatedPortDefinition.ComputeRedefinedEffectiveNameOperation(), Is.Null);

            // Original name is null:
            var originalPortDefinitionWithoutName = new PortDefinition();
            var conjugatedPortDefinitionWithoutOriginalName = new ConjugatedPortDefinition();
            originalPortDefinitionWithoutName.AssignOwnership(new OwningMembership(), conjugatedPortDefinitionWithoutOriginalName);
            Assert.That(conjugatedPortDefinitionWithoutOriginalName.ComputeRedefinedEffectiveNameOperation(), Is.Null);

            // Original name exists:
            var originalPortDefinition = new PortDefinition { DeclaredName = "port" };
            var conjugatedPortDefinition = new ConjugatedPortDefinition();
            originalPortDefinition.AssignOwnership(new OwningMembership(), conjugatedPortDefinition);
            Assert.That(conjugatedPortDefinition.ComputeRedefinedEffectiveNameOperation(), Is.EqualTo("~port"));
        }

        [Test]
        public void ComputeRedefinedEffectiveNameOperation_WithNestedOrCircularConjugatedPortDefinitions_ReturnsNameOfOriginal()
        {
            var portDefinition = new PortDefinition { DeclaredName = "port" };
            var outerDefinition = new ConjugatedPortDefinition();
            var innerDefinition = new ConjugatedPortDefinition();
            portDefinition.AssignOwnership(new OwningMembership(), outerDefinition);
            outerDefinition.AssignOwnership(new OwningMembership(), innerDefinition);

            Assert.That(innerDefinition.ComputeRedefinedEffectiveNameOperation(), Is.EqualTo("~~port"));

            var membership = new OwningMembership();
            var circularDefinition = new ConjugatedPortDefinition();
            SysML2.NET.Extensions.ElementExtensions.SynchronizeOwnedRelationships(circularDefinition, [membership]);
            SysML2.NET.Extensions.ElementExtensions.SynchronizeOwnedRelatedElements(membership, [circularDefinition]);

            Assert.That(circularDefinition.ComputeRedefinedEffectiveNameOperation(), Is.Null);
        }
    }
}
