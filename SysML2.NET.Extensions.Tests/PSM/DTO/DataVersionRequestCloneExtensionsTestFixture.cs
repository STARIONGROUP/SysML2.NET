// ------------------------------------------------------------------------------------------------
// <copyright file="DataVersionRequestCloneExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    public class DataVersionRequestCloneExtensionsTestFixture
    {
        [Test]
        public void VerifyClone()
        {
            Assert.That(() => ((DataVersionRequest)null).Clone(), Throws.TypeOf<ArgumentNullException>());

            var dataVersionRequest = new DataVersionRequest();

            var clone = dataVersionRequest.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone, Is.Not.SameAs(dataVersionRequest));
                Assert.That(clone.Identity, Is.Null);
                Assert.That(clone.Payload, Is.Null);
                Assert.That(clone.Original, Is.SameAs(dataVersionRequest));
            }

            var element = new PartDefinition { Id = Guid.NewGuid() };

            dataVersionRequest.Identity = new DataIdentityRequest { Id = Guid.NewGuid() };
            dataVersionRequest.Payload = element;

            clone = dataVersionRequest.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Identity, Is.Not.SameAs(dataVersionRequest.Identity));
                Assert.That(clone.Identity.Id, Is.EqualTo(dataVersionRequest.Identity.Id));
                Assert.That(clone.Payload, Is.TypeOf<PartDefinition>().And.Not.SameAs(element));
                Assert.That(((PartDefinition)clone.Payload).Id, Is.EqualTo(element.Id));
                Assert.That(((PartDefinition)clone.Payload).Original, Is.SameAs(element));
            }

            var externalDataRequest = new ExternalDataRequest { Id = Guid.NewGuid() };

            dataVersionRequest.Payload = externalDataRequest;

            clone = dataVersionRequest.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Payload, Is.TypeOf<ExternalDataRequest>().And.Not.SameAs(externalDataRequest));
                Assert.That(((ExternalDataRequest)clone.Payload).Id, Is.EqualTo(externalDataRequest.Id));
                Assert.That(((ExternalDataRequest)clone.Payload).Original, Is.SameAs(externalDataRequest));
            }
        }
    }
}
