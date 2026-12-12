// ------------------------------------------------------------------------------------------------
// <copyright file="AssemblerExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal.Tests
{
    using System;
    using System.Collections.Generic;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Kernel.Packages;
    using SysML2.NET.PIM.DTO;

    using PocoPackage = SysML2.NET.Core.POCO.Kernel.Packages.Package;
    using WireDataVersion = SysML2.NET.PSM.DTO.DataVersion;
    using WireDataIdentity = SysML2.NET.PSM.DTO.DataIdentity;

    [TestFixture]
    public class AssemblerExtensionsTestFixture
    {
        [Test]
        public void VerifySynchronize()
        {
            var assembler = new Assembler();
            IReadOnlyList<DataVersion> noPimVersions = null;
            IReadOnlyList<WireDataVersion> noWireVersions = null;
            Assert.That(() => AssemblerExtensions.Synchronize(null, Array.Empty<DataVersion>()), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => AssemblerExtensions.Synchronize(null, Array.Empty<WireDataVersion>()), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => assembler.Synchronize(noPimVersions), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => assembler.Synchronize(noWireVersions), Throws.TypeOf<ArgumentNullException>());

            assembler.Synchronize(Array.Empty<DataVersion>());
            assembler.Synchronize(Array.Empty<WireDataVersion>());
            Assert.That(assembler.Cache, Has.Count.EqualTo(0));

            var identity = Guid.NewGuid();
            var payload = new Package { Id = identity, ElementId = identity.ToString(), DeclaredName = "initial" };
            var version = new DataVersion { Identity = new DataIdentity { Id = identity }, Payload = payload };
            IReadOnlyList<DataVersion> versions = [version];
            assembler.Synchronize(versions);
            var original = (PocoPackage)assembler.Cache[identity].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(assembler.Cache, Has.Count.EqualTo(1));
                Assert.That(original.DeclaredName, Is.EqualTo("initial"));
                Assert.That(versions, Has.Count.EqualTo(1));
                Assert.That(version.Payload, Is.SameAs(payload));
            }

            var changed = new Package { Id = identity, ElementId = identity.ToString(), DeclaredName = "changed" };
            DataVersion[] invalidVersions =
            [
                null,
                new(),
                new() { Identity = new DataIdentity() },
                new() { Identity = new DataIdentity { Id = Guid.NewGuid() }, Payload = changed },
                new() { Identity = new DataIdentity { Id = identity }, Payload = changed }
            ];

            foreach (var invalid in invalidVersions)
            {
                Assert.That(() => assembler.Synchronize((DataVersion[])
                    [new() { Identity = new DataIdentity { Id = identity }, Payload = changed }, invalid]), Throws.TypeOf<ArgumentException>());
                Assert.That(original.DeclaredName, Is.EqualTo("initial"));
            }

            var unsupported = new DataVersion
            {
                Identity = new DataIdentity { Id = identity },
                Payload = new ExternalData { Id = identity }
            };
            Assert.That(() => assembler.Synchronize((DataVersion[])[unsupported]), Throws.TypeOf<NotSupportedException>());
            Assert.That(original.DeclaredName, Is.EqualTo("initial"));

            var wireVersion = new WireDataVersion { Identity = new WireDataIdentity { Id = identity }, Payload = changed };
            IReadOnlyList<WireDataVersion> wireVersions = [wireVersion];
            assembler.Synchronize(wireVersions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(assembler.Cache[identity].Value, Is.SameAs(original));
                Assert.That(original.DeclaredName, Is.EqualTo("changed"));
                Assert.That(wireVersions, Has.Count.EqualTo(1));
                Assert.That(wireVersion.Payload, Is.SameAs(changed));
            }

            Assert.That(() => assembler.Synchronize((WireDataVersion[])[null]), Throws.TypeOf<ArgumentException>());
            Assert.That(() => assembler.Synchronize((WireDataVersion[])[new()]), Throws.TypeOf<ArgumentException>());
            assembler.Synchronize((WireDataVersion[])[new() { Identity = new WireDataIdentity { Id = identity } }]);
            Assert.That(assembler.Cache, Has.Count.EqualTo(0));

            var ownerId = Guid.NewGuid();
            var membershipId = Guid.NewGuid();
            var childId = Guid.NewGuid();
            var owner = new Package { Id = ownerId, ElementId = ownerId.ToString(), OwnedRelationship = [membershipId] };
            var membership = new SysML2.NET.Core.DTO.Root.Namespaces.OwningMembership
            {
                Id = membershipId, OwningRelatedElement = ownerId, OwnedRelatedElement = [childId]
            };
            var child = new Package { Id = childId, ElementId = childId.ToString(), OwningRelationship = membershipId };
            assembler.Synchronize([owner, membership, child]);
            var survivingOwner = (PocoPackage)assembler.Cache[ownerId].Value;
            assembler.Synchronize((DataVersion[])
            [
                new() { Identity = new DataIdentity { Id = childId } },
                new() { Identity = new DataIdentity { Id = membershipId } }
            ]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(assembler.Cache, Has.Count.EqualTo(1));
                Assert.That(assembler.Cache[ownerId].Value, Is.SameAs(survivingOwner));
                Assert.That(survivingOwner.OwnedRelationship, Has.Count.EqualTo(0));
            }

            assembler.Synchronize((DataVersion[])[new() { Identity = new DataIdentity { Id = ownerId } }]);
            Assert.That(assembler.Cache, Has.Count.EqualTo(0));
        }
    }
}
