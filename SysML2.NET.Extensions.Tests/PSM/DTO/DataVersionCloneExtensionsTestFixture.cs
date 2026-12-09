// ------------------------------------------------------------------------------------------------
// <copyright file="DataVersionCloneExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Tests.PSM.DTO
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Systems.Parts;
    using SysML2.NET.Extensions.Core.DTO;
    using SysML2.NET.Extensions.PSM.DTO;
    using SysML2.NET.PSM.DTO;

    [TestFixture]
    public class DataVersionCloneExtensionsTestFixture
    {
        [Test]
        public void VerifyClone()
        {
            Assert.That(() => ((DataVersion)null).Clone(), Throws.TypeOf<ArgumentNullException>());

            var dataVersion = new DataVersion { Alias = null };

            var clone = dataVersion.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone, Is.Not.SameAs(dataVersion));
                Assert.That(clone.Alias, Is.Null);
                Assert.That(clone.Identity, Is.Null);
                Assert.That(clone.Payload, Is.Null);
            }

            var element = new PartDefinition { Id = Guid.NewGuid() };
            var externalData = new ExternalData { Id = Guid.NewGuid(), ResourceIdentifier = new Uri("https://www.example.com/resource") };

            dataVersion.Id = Guid.NewGuid();
            dataVersion.Name = "the name";
            dataVersion.Description = "the description";
            dataVersion.Alias = ["first", "second"];
            dataVersion.Identity = new DataIdentity { Id = Guid.NewGuid(), Alias = ["identity"] };
            dataVersion.Payload = element;

            clone = dataVersion.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Id, Is.EqualTo(dataVersion.Id));
                Assert.That(clone.Name, Is.EqualTo("the name"));
                Assert.That(clone.Description, Is.EqualTo("the description"));
                Assert.That(clone.Alias, Is.Not.SameAs(dataVersion.Alias));
                Assert.That(clone.Alias, Is.EqualTo(["first", "second"]));
                Assert.That(clone.Identity, Is.Not.SameAs(dataVersion.Identity));
                Assert.That(clone.Identity.Id, Is.EqualTo(dataVersion.Identity.Id));
                Assert.That(clone.Identity.Alias, Is.Not.SameAs(dataVersion.Identity.Alias));
                Assert.That(clone.Identity.Original, Is.SameAs(dataVersion.Identity));
                Assert.That(clone.Payload, Is.Not.SameAs(element));
                Assert.That(clone.Payload, Is.TypeOf<PartDefinition>());
                Assert.That(clone.Payload.Id, Is.EqualTo(element.Id));
                Assert.That(((PartDefinition)clone.Payload).Original, Is.SameAs(element));
                Assert.That(dataVersion.Original, Is.Null);
                Assert.That(clone.Original, Is.SameAs(dataVersion));
            }

            dataVersion.Payload = externalData;

            clone = dataVersion.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Payload, Is.Not.SameAs(externalData));
                Assert.That(clone.Payload, Is.TypeOf<ExternalData>());
                Assert.That(clone.Payload.Id, Is.EqualTo(externalData.Id));
                Assert.That(((ExternalData)clone.Payload).ResourceIdentifier, Is.SameAs(externalData.ResourceIdentifier));
                Assert.That(((ExternalData)clone.Payload).Original, Is.SameAs(externalData));
            }

            dataVersion.Payload = new SysML2.NET.PIM.DTO.ExternalData { Id = Guid.NewGuid() };

            Assert.That(dataVersion.Clone, Throws.TypeOf<NotSupportedException>().With.Message.Contains(typeof(SysML2.NET.PIM.DTO.ExternalData).FullName));
        }
    }
}
