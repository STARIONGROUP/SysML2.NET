// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxAssignmentTestFixture.cs" company="Starion Group S.A.">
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
    public class SyntaxAssignmentTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var value = new SyntaxNode("OwningMembership", 2);
            var addition = new SyntaxAssignment("ownedRelationship", true, value, 2);
            var flag = new SyntaxAssignment("isAbstract", false, true, 0);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(addition.Property, Is.EqualTo("ownedRelationship"));
                Assert.That(addition.IsAddition, Is.True);
                Assert.That(addition.Value, Is.SameAs(value));
                Assert.That(addition.TokenIndex, Is.EqualTo(2));
                Assert.That(flag.IsAddition, Is.False);
                Assert.That(flag.Value, Is.True);
                Assert.That(default(SyntaxAssignment).Property, Is.Null);
            }
        }
    }
}
