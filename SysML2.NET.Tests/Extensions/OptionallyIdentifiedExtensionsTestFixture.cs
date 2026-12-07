// ------------------------------------------------------------------------------------------------
// <copyright file="OptionallyIdentifiedExtensionsTestFixture.cs" company="Starion Group S.A.">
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

    [TestFixture]
    public class OptionallyIdentifiedExtensionsTestFixture
    {
        [Test]
        public void VerifyAssignNewId()
        {
            Assert.That(() => ((ExternalDataRequest)null).AssignNewId(), Throws.TypeOf<ArgumentNullException>());

            var externalData = new ExternalDataRequest();
            var externalRelationship = new ExternalRelationshipRequest { Id = Guid.Empty };
            var projectUsage = new ProjectUsageRequest();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(externalData.AssignNewId(), Is.SameAs(externalData));
                Assert.That(externalData.Id.ToString()[14], Is.EqualTo('7'));
                Assert.That(externalRelationship.AssignNewId().Id, Is.Not.EqualTo(Guid.Empty));
                Assert.That(projectUsage.AssignNewId().Id, Is.Not.Null.And.Not.EqualTo(externalData.Id));
            }

            var identifier = externalData.Id;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(externalData.AssignNewId, Throws.TypeOf<InvalidOperationException>());
                Assert.That(externalData.Id, Is.EqualTo(identifier));
                Assert.That(new ProjectUsageRequest { Id = identifier }.AssignNewId, Throws.TypeOf<InvalidOperationException>());
            }
        }
    }
}
