// ------------------------------------------------------------------------------------------------
// <copyright file="TokenSetTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    [TestFixture]
    public class TokenSetTestFixture
    {
        [Test]
        public void VerifyContains()
        {
            var terminals = new TokenSet([TokenKind.StringValue], "part", ";", "new");
            var names = new TokenSet([TokenKind.Name]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(terminals.Contains(new Token(TokenKind.Keyword, 0, "part", "part")), Is.True);
                Assert.That(terminals.Contains(new Token(TokenKind.Symbol, 0, ";", ";")), Is.True);
                Assert.That(terminals.Contains(new Token(TokenKind.StringValue, 0, "\"a\"", "a")), Is.True);
                Assert.That(terminals.Contains(new Token(TokenKind.Name, 0, "new", "new")), Is.True);
                Assert.That(terminals.Contains(new Token(TokenKind.Keyword, 0, "item", "item")), Is.False);
                Assert.That(terminals.Contains(new Token(TokenKind.Name, 0, "vehicle", "vehicle")), Is.False);
                Assert.That(terminals.Contains(new Token(TokenKind.DecimalValue, 0, "1", "1")), Is.False);
                Assert.That(terminals.Contains(new Token(TokenKind.EndOfInput, 0, string.Empty, string.Empty)), Is.False);
                Assert.That(names.Contains(new Token(TokenKind.Name, 0, "vehicle", "vehicle")), Is.True);
                Assert.That(names.Contains(new Token(TokenKind.Keyword, 0, "part", "part")), Is.False);
            }
        }

        [Test]
        public void VerifyQueryDescriptions()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(new TokenSet([TokenKind.Name, TokenKind.EndOfInput], "part", ";").QueryDescriptions(), Is.EquivalentTo(new[] { "a name", "the end of the text", "'part'", "';'" }));
                Assert.That(new TokenSet([]).QueryDescriptions(), Is.Empty);
            }
        }
    }
}
