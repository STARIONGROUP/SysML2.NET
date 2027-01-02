// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxReferenceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Synthesis
{
    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    [TestFixture]
    public class SyntaxReferenceTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var typing = new FeatureTyping();
            var name = new QualifiedNameSyntax(["Vehicles", "Engine"], false, false, null, 3, 6);

            var reference = new SyntaxReference(typing, "type", name);
            var empty = new SyntaxReference(null, null, null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(reference.Owner, Is.SameAs(typing));
                Assert.That(reference.Property, Is.EqualTo("type"));
                Assert.That(reference.Name, Is.SameAs(name));
                Assert.That(empty.Owner, Is.Null);
                Assert.That(empty.Property, Is.Null);
                Assert.That(empty.Name, Is.Null);
            }
        }
    }
}
