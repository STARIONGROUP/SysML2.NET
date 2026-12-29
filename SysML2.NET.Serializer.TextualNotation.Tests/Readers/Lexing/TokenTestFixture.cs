// ------------------------------------------------------------------------------------------------
// <copyright file="TokenTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Lexing
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;

    [TestFixture]
    public class TokenTestFixture
    {
        [Test]
        public void VerifyIs()
        {
            var keyword = new Token(TokenKind.Keyword, 4, "part", "part");
            var symbol = new Token(TokenKind.Symbol, 0, ":>", ":>");
            var name = new Token(TokenKind.Name, 9, "'part'", "part");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(keyword.Is("part"), Is.True);
                Assert.That(keyword.Is("port"), Is.False);
                Assert.That(symbol.Is(":>"), Is.True);
                Assert.That(symbol.Is(":"), Is.False);
                Assert.That(name.Is("part"), Is.False);
                Assert.That(new Token(TokenKind.Name, 0, "typed", "typed").Is("typed"), Is.True);
                Assert.That(new Token(TokenKind.StringValue, 0, "\"typed\"", "typed").Is("typed"), Is.False);
                Assert.That(name.Length, Is.EqualTo(6));
                Assert.That(name.End, Is.EqualTo(15));
                Assert.That(keyword.ToString(), Is.EqualTo("Keyword part"));
            }
        }
    }
}
