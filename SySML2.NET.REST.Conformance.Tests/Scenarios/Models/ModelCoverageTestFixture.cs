// ------------------------------------------------------------------------------------------------
// <copyright file="ModelCoverageTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Kernel.Packages;

    [TestFixture]
    public class ModelCoverageTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            Assert.That(() => new ModelCoverage(null), Throws.TypeOf<ArgumentNullException>());

            var empty = new ModelCoverage([]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(empty.MissingMetaclasses, Has.Count.EqualTo(DtoMetadata.ConcreteClasses.Count));
                Assert.That(empty.UnsetProperties, Has.Count.EqualTo(DtoMetadata.DeclaredProperties.Count - ModelCoverage.FixedProperties.Count));
                Assert.That(empty.UnchangedProperties, Has.Count.EqualTo(DtoMetadata.DeclaredProperties.Count - ModelCoverage.FixedProperties.Count - ModelCoverage.UnchangeableProperties.Count));
                Assert.That(empty.MissingLiterals, Does.Contain("VisibilityKind.Public"));
            }

            var package = new Package { Id = Guid.NewGuid(), DeclaredName = "first" };
            var renamed = new Package { Id = package.Id, DeclaredName = "second" };
            var single = new ModelCoverage([[package], [renamed]]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(single.MissingMetaclasses, Does.Not.Contain(nameof(Package)).And.Contain("PartDefinition"));
                Assert.That(single.UnsetProperties, Does.Not.Contain("Element.DeclaredName").And.Contain("Element.DeclaredShortName"));
                Assert.That(single.UnchangedProperties, Does.Not.Contain("Element.DeclaredName").And.Contain("Element.DeclaredShortName"));
                Assert.That(single.UnchangedProperties, Does.Not.Contain("Element.ElementId"), "an unchangeable property");
                Assert.That(single.UnsetProperties, Does.Not.Contain("Expose.Visibility"), "a fixed property");
            }

            var scenario = new ModelCoverage(ScenarioCommits.Build().Select(commit => commit.Elements));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(scenario.MissingMetaclasses, Is.Empty, "the scenario sends every concrete metaclass");
                Assert.That(scenario.UnsetProperties, Is.Empty, "the scenario sends every property with another value than its default");
                Assert.That(scenario.UnchangedProperties, Is.Empty, "the scenario changes every property");
                Assert.That(scenario.MissingLiterals, Is.Empty, "the scenario sends every enumeration literal");
                Assert.That(ModelCoverage.FixedProperties.Keys.Concat(ModelCoverage.UnchangeableProperties.Keys), Is.SubsetOf(DtoMetadata.DeclaredProperties.Select(property => property.Name)), "every exemption names a property");
            }
        }
    }
}
