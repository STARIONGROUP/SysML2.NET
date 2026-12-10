// ------------------------------------------------------------------------------------------------
// <copyright file="MetaclassCatalogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Tests.Core.DTO.References
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Extensions.Core.DTO.References;

    [TestFixture]
    public class MetaclassCatalogTestFixture
    {
        [Test]
        public void VerifyConcreteKindsOf()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(MetaclassCatalog.ConcreteKindsOf(null), Is.Empty);
                Assert.That(MetaclassCatalog.ConcreteKindsOf("Unknown"), Is.Empty);
                Assert.That(MetaclassCatalog.ConcreteKindsOf("connector"), Is.Empty);
            }

            var dtoTypes = typeof(IElement).Assembly.GetTypes()
                .Where(type => type.Namespace?.StartsWith("SysML2.NET.Core.DTO.", StringComparison.Ordinal) == true && typeof(IElement).IsAssignableFrom(type))
                .ToList();

            var concreteDtoTypes = dtoTypes.Where(type => type.IsClass && !type.IsAbstract).ToList();
            var metaclassInterfaces = dtoTypes.Where(type => type.IsInterface).ToList();

            Assert.That(metaclassInterfaces, Has.Count.GreaterThan(concreteDtoTypes.Count));

            using (Assert.EnterMultipleScope())
            {
                foreach (var metaclassInterface in metaclassInterfaces)
                {
                    var expectedConcreteKinds = concreteDtoTypes.Where(metaclassInterface.IsAssignableFrom).Select(type => type.Name);

                    Assert.That(MetaclassCatalog.ConcreteKindsOf(metaclassInterface.Name[1..]), Is.EquivalentTo(expectedConcreteKinds), metaclassInterface.Name);
                }
            }

            var relationshipsWithDerivedEnds = concreteDtoTypes
                .Where(typeof(IRelationship).IsAssignableFrom)
                .Where(type => ((IRelationship)Activator.CreateInstance(type)).GetDerivedRelationshipEnds().Count != 0)
                .Select(type => type.Name);

            Assert.That(relationshipsWithDerivedEnds, Is.EquivalentTo(MetaclassCatalog.ConcreteKindsOf("Connector").Union(MetaclassCatalog.ConcreteKindsOf("Association"))));
        }
    }
}
