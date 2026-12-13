// ------------------------------------------------------------------------------------------------
// <copyright file="SeedModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Kernel.Packages;
    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Core.DTO.Root.Namespaces;
    using SysML2.NET.Core.DTO.Systems.Parts;

    [TestFixture]
    public class SeedModelTestFixture
    {
        [Test]
        public void VerifyCreateCommitRequest()
        {
            var commitRequest = SeedModel.Default.CreateCommitRequest();
            var payloads = commitRequest.Change.Select(change => change.Payload).Cast<IElement>().ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(commitRequest.Change.Select(change => change.Identity.Id), Is.EqualTo(SeedModel.Default.ElementIds));
                Assert.That(payloads.Select(payload => payload.Id), Is.EqualTo(SeedModel.Default.ElementIds));
                Assert.That(SeedModel.Resolve(payloads), Is.Not.Null);
            }

            var package = (Package)payloads[0];
            var membership = (OwningMembership)payloads[1];
            var partDefinition = (PartDefinition)payloads[2];
            var seed = SeedModel.Default;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(package.owner, Is.Null);
                Assert.That(package.ownedMember, Is.EqualTo([seed.PartDefinitionId]));
                Assert.That(membership.membershipOwningNamespace, Is.EqualTo(seed.PackageId));
                Assert.That(membership.ownedMemberElement, Is.EqualTo(seed.PartDefinitionId));
                Assert.That(membership.relatedElement, Is.EqualTo([seed.PackageId, seed.PartDefinitionId]));
                Assert.That(partDefinition.owner, Is.EqualTo(seed.PackageId));
                Assert.That(partDefinition.owningNamespace, Is.EqualTo(seed.PackageId));
                Assert.That(partDefinition.owningMembership, Is.EqualTo(seed.MembershipId));
            }

            var renameRequest = SeedModel.Default.CreateRenameRequest("Truck");

            Assert.That(renameRequest.Change.Select(change => change.Payload), Has.Exactly(1).TypeOf<PartDefinition>()
                .With.Property(nameof(PartDefinition.DeclaredName)).EqualTo("Truck")
                .And.Property(nameof(PartDefinition.owner)).EqualTo(seed.PackageId));
        }

        [Test]
        public void VerifyResolve()
        {
            var package = new Package { Id = Guid.NewGuid(), DeclaredName = SeedModel.PackageName };
            var membership = new OwningMembership { Id = Guid.NewGuid(), OwningRelatedElement = package.Id };
            var partDefinition = new PartDefinition { Id = Guid.NewGuid(), DeclaredName = SeedModel.PartDefinitionName, OwningRelationship = membership.Id };

            Assert.That(SeedModel.Resolve([]), Is.Null);
            Assert.That(SeedModel.Resolve([package, membership, partDefinition]), Is.Null);

            membership.OwnedRelatedElement.Add(partDefinition.Id);

            Assert.That(SeedModel.Resolve([package, membership, partDefinition]), Is.Null);

            package.OwnedRelationship.Add(membership.Id);

            var seed = SeedModel.Resolve([package, membership, partDefinition]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(seed.PackageId, Is.EqualTo(package.Id));
                Assert.That(seed.MembershipId, Is.EqualTo(membership.Id));
                Assert.That(seed.PartDefinitionId, Is.EqualTo(partDefinition.Id));
                Assert.That(SeedModel.Resolve([package, membership, partDefinition, new PartDefinition { Id = Guid.NewGuid(), DeclaredName = SeedModel.PartDefinitionName }]), Is.Null);
                Assert.That(SeedModel.Resolve([new Package { Id = Guid.NewGuid(), DeclaredName = "other" }, membership, partDefinition]), Is.Null);
            }
        }

        [Test]
        public void VerifySeedFile()
        {
            var seedFile = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Scenarios", "Data", "seed.sysml"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(seedFile, Does.Contain($"package '{SeedModel.PackageName}' {{"));
                Assert.That(seedFile, Does.Contain($"part def {SeedModel.PartDefinitionName};"));
            }
        }
    }
}
