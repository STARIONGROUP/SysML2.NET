// ------------------------------------------------------------------------------------------------
// <copyright file="DataComparisonTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Kernel.Packages;
    using SysML2.NET.Core.DTO.Systems.Parts;
    using SysML2.NET.Dal;
    using SysML2.NET.PSM.DTO;

    [TestFixture]
    public class DataComparisonTestFixture
    {
        [Test]
        public void VerifyQueryDifferences()
        {
            Assert.That(() => DataComparison.QueryDifferences(null, []), Throws.TypeOf<ArgumentNullException>());

            var package = new Package { Id = Guid.NewGuid(), DeclaredName = "Saturn", OwnedRelationship = [Guid.NewGuid(), Guid.NewGuid()] };
            var rocket = new PartDefinition { Id = Guid.NewGuid(), DeclaredName = "Rocket" };

            Assert.That(DataComparison.QueryDifferences([package, rocket], [rocket, package]), Is.Empty);

            var derived = new SysML2.NET.Core.POCO.Kernel.Packages.Package { Id = Guid.NewGuid(), DeclaredName = "Saturn" }.ToDto(true);

            Assert.That(derived.name, Is.EqualTo("Saturn"));
            Assert.That(DataComparison.QueryDifferences([derived], [new Package { Id = derived.Id, DeclaredName = "Saturn", ElementId = derived.ElementId }]), Is.Empty, "derived properties are not compared");

            Assert.That(DataComparison.QueryDifferences([package, rocket], [package]), Is.EqualTo([$"expected 1, got 0: PartDefinition {rocket.Id}"]));
            Assert.That(DataComparison.QueryDifferences([package], [package, rocket]), Is.EqualTo([$"expected 0, got 1: PartDefinition {rocket.Id}"]));
            Assert.That(DataComparison.QueryDifferences([package], [package, package]), Is.EqualTo([$"expected 1, got 2: Package {package.Id}"]));

            Assert.That(DataComparison.QueryDifferences([rocket], [new PartDefinition { Id = rocket.Id, DeclaredName = "Booster" }]), Is.EqualTo([$"PartDefinition.declaredName differs on 1 elements, for example {rocket.Id}: expected \"Rocket\", got \"Booster\""]));
            Assert.That(DataComparison.QueryDifferences([rocket], [new Package { Id = rocket.Id, DeclaredName = "Rocket" }]), Has.Some.StartsWith("PartDefinition.@type differs"));
            Assert.That(DataComparison.QueryDifferences([package], [new Package { Id = package.Id, DeclaredName = "Saturn", OwnedRelationship = [package.OwnedRelationship[1], package.OwnedRelationship[0]] }]), Has.Exactly(1).StartsWith("Package.ownedRelationship differs"), "the order counts");

            var data = new ExternalData { Id = Guid.NewGuid(), ResourceIdentifier = new Uri("https://example.org/R-1") };

            Assert.That(DataComparison.QueryDifferences([data], [new ExternalData { Id = data.Id, ResourceIdentifier = new Uri("https://example.org/R-2") }]), Has.Exactly(1).StartsWith("ExternalData.resourceIdentifier differs"));
        }
    }
}
