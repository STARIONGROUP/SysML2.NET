// ------------------------------------------------------------------------------------------------
// <copyright file="IdentifierExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extensions
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Extensions;
    using SysML2.NET.PSM.DTO;

    using DtoPartUsage = SysML2.NET.Core.DTO.Systems.Parts.PartUsage;
    using PimCommit = SysML2.NET.PIM.DTO.Commit;
    using PimDataVersion = SysML2.NET.PIM.DTO.DataVersion;
    using PocoPartUsage = SysML2.NET.Core.POCO.Systems.Parts.PartUsage;

    [TestFixture]
    public class IdentifierExtensionsTestFixture
    {
        [Test]
        public void VerifyAssignNewId()
        {
            Assert.That(() => ((PimCommit)null).AssignNewId(), Throws.TypeOf<ArgumentNullException>());

            var commit = new PimCommit();
            var project = new Project();
            var pocoPart = new PocoPartUsage();
            var dtoPart = new DtoPartUsage();
            var pimVersion = new PimDataVersion();
            var psmVersion = new DataVersion();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(commit.AssignNewId(), Is.SameAs(commit));
                Assert.That(commit.Id.ToString()[14], Is.EqualTo('7'));
                Assert.That(project.AssignNewId().Id, Is.Not.EqualTo(Guid.Empty));
                Assert.That(pocoPart.AssignNewId().ElementId, Is.EqualTo(pocoPart.Id.ToString()));
                Assert.That(pocoPart.Id.ToString()[14], Is.EqualTo('7'));
                Assert.That(dtoPart.AssignNewId().ElementId, Is.EqualTo(dtoPart.Id.ToString()));
                Assert.That(pocoPart.Id, Is.Not.EqualTo(dtoPart.Id));
                Assert.That(pimVersion.AssignNewId().Id.ToString()[14], Is.EqualTo('4'));
                Assert.That(psmVersion.AssignNewId().Id.ToString()[14], Is.EqualTo('4'));
            }

            var identifier = commit.Id;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(commit.AssignNewId, Throws.TypeOf<InvalidOperationException>());
                Assert.That(commit.Id, Is.EqualTo(identifier));
                Assert.That(new PocoPartUsage { Id = identifier }.AssignNewId, Throws.TypeOf<InvalidOperationException>());
            }
        }
    }
}
