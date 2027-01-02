// -------------------------------------------------------------------------------------------------
// <copyright file="RootNamespaceIndexTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Resolution
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    [TestFixture]
    public class RootNamespaceIndexTestFixture
    {
        private INamespace firstRoot;

        private INamespace secondRoot;

        [SetUp]
        public void SetUp()
        {
            this.firstRoot = new ModelSynthesizer().Synthesize(new SysMLParser().Parse("part def <V> Vehicle; private part def Hidden; package Nested { part def Inner; }")).Root;
            this.secondRoot = new ModelSynthesizer().Synthesize(new SysMLParser().Parse("part def Vehicle; part def Engine;")).Root;
        }

        [Test]
        public void VerifyConstructor()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new RootNamespaceIndex(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(new RootNamespaceIndex([]).Count, Is.Zero);
                Assert.That(new RootNamespaceIndex([null, this.firstRoot]).Count, Is.EqualTo(3));
                Assert.That(new RootNamespaceIndex([this.firstRoot, this.secondRoot]).Count, Is.EqualTo(4));
            }
        }

        [Test]
        public void VerifyResolve()
        {
            var index = new RootNamespaceIndex([this.firstRoot, this.secondRoot]);
            var firstVehicle = this.firstRoot.OwnedRelationship.OfType<IMembership>().ToList()[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(index.Resolve("Vehicle"), Is.SameAs(firstVehicle));
                Assert.That(index.Resolve("V"), Is.SameAs(firstVehicle));
                Assert.That(index.Resolve("Engine").OwnedRelatedElement[0], Is.InstanceOf<IPartDefinition>());
                Assert.That(index.Resolve("Nested"), Is.Not.Null);
                Assert.That(index.Resolve("Hidden"), Is.Null);
                Assert.That(index.Resolve("Inner"), Is.Null);
                Assert.That(index.Resolve("Missing"), Is.Null);
                Assert.That(index.Resolve(null), Is.Null);
            }
        }
    }
}
