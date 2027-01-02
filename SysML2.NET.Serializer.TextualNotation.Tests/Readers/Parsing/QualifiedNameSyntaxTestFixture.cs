// ------------------------------------------------------------------------------------------------
// <copyright file="QualifiedNameSyntaxTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    [TestFixture]
    public class QualifiedNameSyntaxTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var name = new QualifiedNameSyntax(["ISQ", "mass"], false, true, "Feature", 3, 6);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(name.Segments, Is.EqualTo(new[] { "ISQ", "mass" }));
                Assert.That(name.IsGlobal, Is.False);
                Assert.That(name.IsConjugated, Is.True);
                Assert.That(name.ExpectedMetaclass, Is.EqualTo("Feature"));
                Assert.That(name.StartToken, Is.EqualTo(3));
                Assert.That(name.EndToken, Is.EqualTo(6));
                Assert.That(new QualifiedNameSyntax(["a"], true, false, null, 0, 1).ExpectedMetaclass, Is.Null);
            }
        }

        [Test]
        public void VerifyToString()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(new QualifiedNameSyntax(["ISQ", "mass"], false, false, null, 0, 3).ToString(), Is.EqualTo("ISQ::mass"));
                Assert.That(new QualifiedNameSyntax(["Base"], true, false, null, 0, 3).ToString(), Is.EqualTo("$::Base"));
                Assert.That(new QualifiedNameSyntax([], false, false, null, 0, 0).ToString(), Is.Empty);
            }
        }
    }
}
