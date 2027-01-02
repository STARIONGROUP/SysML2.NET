// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxPropertyReferenceTestFixture.cs" company="Starion Group S.A.">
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
    public class SyntaxPropertyReferenceTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(new SyntaxPropertyReference("importedNamespace").Property, Is.EqualTo("importedNamespace"));
                Assert.That(new SyntaxPropertyReference(SyntaxPropertyReference.This).Property, Is.EqualTo("this"));
                Assert.That(new SyntaxPropertyReference(null).Property, Is.Null);
            }
        }
    }
}
