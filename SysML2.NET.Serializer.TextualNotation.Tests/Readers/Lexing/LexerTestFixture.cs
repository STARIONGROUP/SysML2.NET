// ------------------------------------------------------------------------------------------------
// <copyright file="LexerTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Lexing
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;

    [TestFixture]
    public class LexerTestFixture
    {
        [Test]
        public void VerifyTokenize()
        {
            Assert.That(() => Lexer.Tokenize(null, TextualNotationLanguage.SysML), Throws.TypeOf<ArgumentNullException>());

            var empty = Lexer.Tokenize(string.Empty, TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(empty.Tokens, Has.Count.EqualTo(1));
                Assert.That(empty.Tokens[0].Kind, Is.EqualTo(TokenKind.EndOfInput));
                Assert.That(empty.Diagnostics, Has.Count.EqualTo(0));
            }

            const string text = "part def 'my \\'part\\'' :>> a::b; // note\n//* multi\nline */ /* body */ x = 1..2 + 3e-4 * 5E6 @@ \"s\\t\" 7e";
            var result = Lexer.Tokenize(text, TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Diagnostics, Has.Count.EqualTo(0));
                Assert.That(result.Source.Text, Is.EqualTo(text));

                Assert.That(result.Tokens.Select(token => token.Kind), Is.EqualTo(new[]
                {
                    TokenKind.Keyword, TokenKind.Keyword, TokenKind.Name, TokenKind.Symbol, TokenKind.Name, TokenKind.Symbol, TokenKind.Name, TokenKind.Symbol,
                    TokenKind.RegularComment, TokenKind.Name, TokenKind.Symbol, TokenKind.DecimalValue, TokenKind.Symbol, TokenKind.DecimalValue, TokenKind.Symbol,
                    TokenKind.ExponentialValue, TokenKind.Symbol, TokenKind.ExponentialValue, TokenKind.Symbol, TokenKind.StringValue, TokenKind.DecimalValue,
                    TokenKind.Name, TokenKind.EndOfInput
                }));

                Assert.That(result.Tokens[2].Text, Is.EqualTo("'my \\'part\\''"));
                Assert.That(result.Tokens[2].Value, Is.EqualTo("my 'part'"));
                Assert.That(result.Tokens[2].Start, Is.EqualTo(9));
                Assert.That(result.Tokens[3].Text, Is.EqualTo(":>>"));
                Assert.That(result.Tokens[5].Text, Is.EqualTo("::"));
                Assert.That(result.Tokens[8].Text, Is.EqualTo("/* body */"));
                Assert.That(result.Tokens[12].Text, Is.EqualTo(".."));
                Assert.That(result.Tokens[15].Text, Is.EqualTo("3e-4"));
                Assert.That(result.Tokens[17].Text, Is.EqualTo("5E6"));
                Assert.That(result.Tokens[18].Text, Is.EqualTo("@@"));
                Assert.That(result.Tokens[19].Value, Is.EqualTo("s\t"));
                Assert.That(result.Tokens[21].Text, Is.EqualTo("e"));
                Assert.That(result.Tokens[^1].Start, Is.EqualTo(text.Length));
            }

            var kerml = Lexer.Tokenize("part assoc", TextualNotationLanguage.KerML);
            var sysml = Lexer.Tokenize("part assoc", TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(kerml.Tokens.Select(token => token.Kind), Is.EqualTo(new[] { TokenKind.Name, TokenKind.Keyword, TokenKind.EndOfInput }));
                Assert.That(sysml.Tokens.Select(token => token.Kind), Is.EqualTo(new[] { TokenKind.Keyword, TokenKind.Name, TokenKind.EndOfInput }));
            }

            var invalid = Lexer.Tokenize("'open\n\"bad \\q\" \u00e9 ` /* open", TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(invalid.Diagnostics, Has.Count.EqualTo(5));
                Assert.That(invalid.Diagnostics.Select(diagnostic => diagnostic.Severity), Is.All.EqualTo(DiagnosticSeverity.Error));
                Assert.That(invalid.Diagnostics[0].Message, Does.Contain("unrestricted name"));
                Assert.That(invalid.Diagnostics[1].Message, Does.Contain("escape sequence"));
                Assert.That(invalid.Diagnostics[1].Line, Is.EqualTo(2));
                Assert.That(invalid.Diagnostics[4].Message, Does.Contain("comment"));

                Assert.That(invalid.Tokens.Select(token => token.Kind), Is.EqualTo(new[]
                {
                    TokenKind.Unknown, TokenKind.StringValue, TokenKind.Unknown, TokenKind.Unknown, TokenKind.Unknown, TokenKind.EndOfInput
                }));

                Assert.That(invalid.Tokens[1].Value, Is.EqualTo("bad q"));
            }

            var openNote = Lexer.Tokenize("a //* open\nb", TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(openNote.Diagnostics, Has.Count.EqualTo(0));
                Assert.That(openNote.Tokens.Select(token => token.Text), Is.EqualTo(["a", "b", string.Empty]));
            }

            var continued = Lexer.Tokenize("'a\\\nb'", TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(continued.Diagnostics, Has.Count.EqualTo(2));
                Assert.That(continued.Tokens[0].Kind, Is.EqualTo(TokenKind.Unknown));
                Assert.That(continued.Tokens[0].Text, Is.EqualTo("'a\\"));
            }
        }

        [Test]
        [TestCaseSource(typeof(LibraryCorpus), nameof(LibraryCorpus.QueryFiles))]
        public void Tokenize_OnModelLibraryFile_ReportsNoDiagnostic(string text, TextualNotationLanguage language)
        {
            var result = Lexer.Tokenize(text, language);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Diagnostics.Select(diagnostic => diagnostic.ToString()), Is.Empty);
                Assert.That(result.Tokens.Where(token => token.Kind == TokenKind.Unknown), Is.Empty);
                Assert.That(result.Tokens, Has.Count.GreaterThan(1));
            }
        }
    }
}
