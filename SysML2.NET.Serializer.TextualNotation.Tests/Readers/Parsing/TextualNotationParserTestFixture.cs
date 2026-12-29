// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationParserTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    [TestFixture]
    public class TextualNotationParserTestFixture
    {
        [Test]
        [TestCaseSource(typeof(LibraryCorpus), nameof(LibraryCorpus.QueryFiles))]
        public void Parse_OnModelLibraryFile_ReportsNoDiagnostic(string text, TextualNotationLanguage language)
        {
            TextualNotationParser parser = language == TextualNotationLanguage.KerML ? new KerMLParser() : new SysMLParser();

            var tree = parser.Parse(text);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tree.Diagnostics.Select(diagnostic => diagnostic.ToString()), Is.Empty);
                Assert.That(tree.Root, Is.Not.Null);
            }
        }

        [Test]
        [TestCaseSource(typeof(LibraryCorpus), nameof(LibraryCorpus.QueryWriterBaselines))]
        public void Parse_OnWriterBaseline_ReportsNoDiagnostic(string text)
        {
            var tree = new SysMLParser().Parse(text);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tree.Diagnostics.Select(diagnostic => diagnostic.ToString()), Is.Empty);
                Assert.That(tree.Root, Is.Not.Null);
            }
        }

        [Test]
        public void VerifyParse()
        {
            var empty = new SysMLParser().Parse(string.Empty);
            var blank = new KerMLParser().Parse("  // a note\n");
            var unknownCharacter = new SysMLParser().Parse("package P; \u00a7");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(empty.IsValid, Is.True);
                Assert.That(empty.Language, Is.EqualTo(TextualNotationLanguage.SysML));
                Assert.That(empty.Source.Text, Is.Empty);
                Assert.That(empty.Root.Metaclass, Is.EqualTo("Namespace"));
                Assert.That(empty.Root.Assignments, Is.Empty);
                Assert.That(empty.Tokens, Has.Count.EqualTo(1));
                Assert.That(blank.IsValid, Is.True);
                Assert.That(blank.Language, Is.EqualTo(TextualNotationLanguage.KerML));
                Assert.That(blank.Root.Assignments, Is.Empty);
                Assert.That(unknownCharacter.IsValid, Is.False);
                Assert.That(unknownCharacter.Root, Is.Null);
                Assert.That(unknownCharacter.Diagnostics, Has.Count.EqualTo(2));
                Assert.That(() => new SysMLParser().Parse(null), Throws.ArgumentNullException);
            }

            var parser = new SysMLParser();
            var rejected = parser.Parse("package P {");
            var accepted = parser.Parse("package P;");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rejected.IsValid, Is.False);
                Assert.That(accepted.IsValid, Is.True);
                Assert.That(accepted.Diagnostics, Is.Empty);
            }
        }

        [Test]
        public void VerifyDescribe()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(TextualNotationParser.Describe(TokenKind.Name), Is.EqualTo("a name"));
                Assert.That(TextualNotationParser.Describe(TokenKind.StringValue), Is.EqualTo("a string"));
                Assert.That(TextualNotationParser.Describe(TokenKind.DecimalValue), Is.EqualTo("a number"));
                Assert.That(TextualNotationParser.Describe(TokenKind.ExponentialValue), Is.EqualTo("a number with an exponent"));
                Assert.That(TextualNotationParser.Describe(TokenKind.RegularComment), Is.EqualTo("a comment body"));
                Assert.That(TextualNotationParser.Describe(TokenKind.EndOfInput), Is.EqualTo("the end of the text"));
                Assert.That(TextualNotationParser.Describe(TokenKind.Keyword), Is.EqualTo("Keyword"));
                Assert.That(TextualNotationParser.Describe(TokenKind.Unknown), Is.EqualTo("Unknown"));
            }
        }
    }
}
