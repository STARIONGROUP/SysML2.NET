// ------------------------------------------------------------------------------------------------
// <copyright file="ParserMarkTestFixture.cs" company="Starion Group S.A.">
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
    public class ParserMarkTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var mark = new ParserMark(7, 2, "Usage");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(mark.Position, Is.EqualTo(7));
                Assert.That(mark.AssignmentCount, Is.EqualTo(2));
                Assert.That(mark.Metaclass, Is.EqualTo("Usage"));
                Assert.That(new ParserMark(0, 0, null).Metaclass, Is.Null);
            }
        }
    }
}
