// ------------------------------------------------------------------------------------------------
// <copyright file="NamespaceExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal.Tests
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Dal;
    using SysML2.NET.Extensions;

    [TestFixture]
    public class NamespaceExtensionsTestFixture
    {
        [Test]
        public void VerifyToDto()
        {
            var subject = new Namespace { Id = Guid.NewGuid() };
            var unresolved = new Membership { Id = Guid.NewGuid() };
            subject.AssignOwnership(unresolved);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(subject.member, Is.Empty);
                Assert.That(() => subject.ToDto(includeDerivedProperties: true), Throws.Nothing);
            }

            var element = new Definition { Id = Guid.NewGuid() };
            var resolved = new OwningMembership { Id = Guid.NewGuid() };
            subject.AssignOwnership(resolved, element);

            var dto = subject.ToDto(includeDerivedProperties: true);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dto.member, Is.EqualTo([element.Id]));
                Assert.That(dto.ownedMember, Is.EqualTo([element.Id]));
                Assert.That(dto.membership, Is.EquivalentTo([unresolved.Id, resolved.Id]));
            }
        }
    }
}
