// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxTreeTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    [TestFixture]
    public class SyntaxTreeTestFixture
    {
        private const string Text = "package P;";

        [Test]
        public void VerifyConstructor()
        {
            var lexed = Lexer.Tokenize(Text, TextualNotationLanguage.SysML);
            var root = new SyntaxNode("Namespace", 0) { EndToken = 3 };

            var tree = new SyntaxTree(TextualNotationLanguage.SysML, lexed.Source, lexed.Tokens, root, []);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tree.Language, Is.EqualTo(TextualNotationLanguage.SysML));
                Assert.That(tree.Source, Is.SameAs(lexed.Source));
                Assert.That(tree.Tokens, Is.SameAs(lexed.Tokens));
                Assert.That(tree.Root, Is.SameAs(root));
                Assert.That(tree.Diagnostics, Is.Empty);
            }
        }

        [Test]
        public void VerifyIsValid()
        {
            var lexed = Lexer.Tokenize(Text, TextualNotationLanguage.SysML);
            var root = new SyntaxNode("Namespace", 0) { EndToken = 3 };
            var error = new TextualNotationDiagnostic(DiagnosticSeverity.Error, "Unexpected ';'.", lexed.Source, 9, 1);
            var warning = new TextualNotationDiagnostic(DiagnosticSeverity.Warning, "Deprecated.", lexed.Source, 0, 7);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(new SyntaxTree(TextualNotationLanguage.SysML, lexed.Source, lexed.Tokens, root, []).IsValid, Is.True);
                Assert.That(new SyntaxTree(TextualNotationLanguage.SysML, lexed.Source, lexed.Tokens, root, [warning]).IsValid, Is.True);
                Assert.That(new SyntaxTree(TextualNotationLanguage.SysML, lexed.Source, lexed.Tokens, root, [warning, error]).IsValid, Is.False);
                Assert.That(new SyntaxTree(TextualNotationLanguage.SysML, lexed.Source, lexed.Tokens, null, []).IsValid, Is.False);
            }
        }

        [Test]
        public void VerifyQuerySpan()
        {
            var lexed = Lexer.Tokenize(Text, TextualNotationLanguage.SysML);
            var tree = new SyntaxTree(TextualNotationLanguage.SysML, lexed.Source, lexed.Tokens, null, []);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tree.QuerySpan(new SyntaxNode("Package", 0) { EndToken = 3 }), Is.EqualTo((0, 10)));
                Assert.That(tree.QuerySpan(new SyntaxNode("Package", 1) { EndToken = 2 }), Is.EqualTo((8, 1)));
                Assert.That(tree.QuerySpan(new SyntaxNode("Feature", 2) { EndToken = 2 }), Is.EqualTo((9, 0)));
            }
        }
    }
}
