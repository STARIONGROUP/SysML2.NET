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
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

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
        public void VerifyParseWithRecovery()
        {
            using var cancellation = new CancellationTokenSource();
            var parser = new SysMLParser();

            var valid = parser.ParseWithRecovery("package P { part def A; }");
            var wrongStatement = parser.ParseWithRecovery("package P { part def A; part 5 x; part def B; }");
            var missingSemicolon = parser.ParseWithRecovery("package P { part def A; part def B }");
            var nested = parser.ParseWithRecovery("package P { part def A { attribute x = ; attribute y; } part def B; }");
            var strayBrace = parser.ParseWithRecovery("package P { part def A; } }");
            var twoErrors = parser.ParseWithRecovery("package P { part def 5; part def A; part def B { ) } }");
            var unclosed = parser.ParseWithRecovery("package P { part def A;");
            var bodyWithoutSemicolon = parser.ParseWithRecovery("package P { attribute total = items.{in i; i.mass} part a; part b; } part def Kept;");
            var documented = parser.ParseWithRecovery("package P { doc /* Explains P */ part 5 x; part def B; }");
            var bodyThenSemicolon = parser.ParseWithRecovery("package P { attribute x = = items->select{in i; i > 0}; part def B; }");
            var bodyThenOperator = parser.ParseWithRecovery("package P { attribute x = = items->select{in i; i > 0} + 3; part def B; }");
            var textWithBraces = parser.ParseWithRecovery("package P { attribute s = \"a; } b\"; part 5; part def B; }");
            var kerml = new KerMLParser().ParseWithRecovery("package P { classifier A; classifier 5; feature f : A; }");
            var secondError = parser.ParseWithRecovery("part 5;\npart def A;\npart 6;");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(valid.IsValid, Is.True);
                Assert.That(valid.Diagnostics, Is.Empty);
                Assert.That(QueryDeclaredNames(valid), Is.EqualTo(new[] { "P", "A" }));

                Assert.That(wrongStatement.IsValid, Is.False);
                Assert.That(wrongStatement.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(wrongStatement.Diagnostics[0].Start, Is.EqualTo(29));
                Assert.That(QueryDeclaredNames(wrongStatement), Is.EqualTo(new[] { "P", "A", "B" }));

                Assert.That(missingSemicolon.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(QueryDeclaredNames(missingSemicolon), Is.EqualTo(new[] { "P", "A" }));

                Assert.That(nested.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(QueryDeclaredNames(nested), Is.EqualTo(new[] { "P", "A", "y", "B" }));

                Assert.That(strayBrace.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(QueryDeclaredNames(strayBrace), Is.EqualTo(new[] { "P", "A" }));

                Assert.That(twoErrors.Diagnostics, Has.Count.EqualTo(2));
                Assert.That(QueryDeclaredNames(twoErrors), Is.EqualTo(new[] { "P", "A", "B" }));

                Assert.That(bodyWithoutSemicolon.Root, Is.Not.Null);
                Assert.That(QueryDeclaredNames(bodyWithoutSemicolon), Is.EqualTo(new[] { "P", "b", "Kept" }));
                Assert.That(bodyWithoutSemicolon.Diagnostics, Has.Count.EqualTo(2));

                Assert.That(documented.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(documented.Root.QueryChildren().Single().QueryChildren().Single().QueryChildren().ToList(), Has.Count.EqualTo(2));
                Assert.That(QueryDeclaredNames(documented), Is.EqualTo(new[] { "P", "B" }));

                Assert.That(bodyThenSemicolon.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(bodyThenSemicolon.Root.QueryChildren().Single().QueryChildren().Single().QueryChildren().ToList(), Has.Count.EqualTo(1));
                Assert.That(bodyThenOperator.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(QueryDeclaredNames(bodyThenOperator), Is.EqualTo(new[] { "P", "B" }));

                Assert.That(textWithBraces.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(QueryDeclaredNames(textWithBraces), Is.EqualTo(new[] { "P", "s", "B" }));

                Assert.That(kerml.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(QueryDeclaredNames(kerml), Is.EqualTo(new[] { "P", "A", "f" }));

                Assert.That(secondError.Diagnostics.Select(diagnostic => (diagnostic.Line, diagnostic.Column)), Is.EqualTo(new[] { (1, 6), (3, 6) }));
                Assert.That(QueryDeclaredNames(secondError), Is.EqualTo(new[] { "A" }));

                Assert.That(unclosed.Root, Is.Null);
                Assert.That(unclosed.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(() => parser.ParseWithRecovery(null), Throws.ArgumentNullException);
                Assert.That(() => parser.ParseWithRecovery("package P { part def A; }", new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => new CancellingParser(cancellation).ParseWithRecovery("package P { part def A; }", cancellation.Token), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(new CancellingParser(cancellation).ParseWithRecovery("package P { part def A; }").IsValid, Is.True);
                Assert.That(parser.Parse("package P { part def A; }").IsValid, Is.True);
                Assert.That(parser.ParseWithRecovery("package P { part def A; }").IsValid, Is.True);
            }
        }

        private static List<string> QueryDeclaredNames(SyntaxTree tree)
        {
            var names = new List<string>();
            var pending = new Stack<SyntaxNode>();
            pending.Push(tree.Root);

            while (pending.Count != 0)
            {
                var node = pending.Pop();

                names.AddRange(node.QueryValues("declaredName").OfType<string>());

                foreach (var child in node.QueryChildren().Reverse())
                {
                    pending.Push(child);
                }
            }

            return names;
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

        private sealed class CancellingParser : SysMLParser
        {
            private readonly CancellationTokenSource cancellation;

            public CancellingParser(CancellationTokenSource cancellation)
            {
                this.cancellation = cancellation;
            }

            protected override bool ParseRootNamespace(SyntaxNode node, Func<bool> next)
            {
                this.cancellation.Cancel();

                return base.ParseRootNamespace(node, next);
            }
        }
    }
}
