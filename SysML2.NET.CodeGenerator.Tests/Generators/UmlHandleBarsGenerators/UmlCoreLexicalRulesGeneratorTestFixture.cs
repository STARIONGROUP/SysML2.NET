// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreLexicalRulesGeneratorTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Generators.UmlHandleBarsGenerators
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators;
    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    [TestFixture]
    public class UmlCoreLexicalRulesGeneratorTestFixture
    {
        private DirectoryInfo outputDirectoryInfo;
        private UmlCoreLexicalRulesGenerator generator;
        private TextualNotationSpecification textualNotationSpecification;

        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            var path = Path.Combine("UML", "_SysML2.NET.Core.UmlCoreLexicalRulesGenerator");

            this.outputDirectoryInfo = directoryInfo.CreateSubdirectory(path);
            this.generator = new UmlCoreLexicalRulesGenerator();

            var textualRulesFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel");

            // The lexical support classes (Keywords, SymbolicKeywordKind, SymbolicKeywordKindExtensions)
            // are built from the SysML grammar only — the KerML grammar is intentionally excluded so
            // the emitted set of tokens matches the SysML v2 specification surface.
            this.textualNotationSpecification = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(textualRulesFolder, "SysML-textual-bnf.kebnf"));
        }

        [Test]
        public async Task VerifyCanGenerateLexicalRules()
        {
            await Assert.ThatAsync(() => this.generator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.outputDirectoryInfo), Throws.Nothing);
        }

        [Test]
        public async Task VerifyGenerateReaderLexicalRulesAsync()
        {
            var kermlSpecification = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel", "KerML-textual-bnf.kebnf"));

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.generator.GenerateReaderLexicalRulesAsync(null, this.textualNotationSpecification, this.outputDirectoryInfo), Throws.TypeOf<ArgumentNullException>());
                await Assert.ThatAsync(() => this.generator.GenerateReaderLexicalRulesAsync(kermlSpecification, null, this.outputDirectoryInfo), Throws.TypeOf<ArgumentNullException>());
                await Assert.ThatAsync(() => this.generator.GenerateReaderLexicalRulesAsync(kermlSpecification, this.textualNotationSpecification, null), Throws.TypeOf<ArgumentNullException>());
            }

            await this.generator.GenerateReaderLexicalRulesAsync(kermlSpecification, this.textualNotationSpecification, this.outputDirectoryInfo);

            var keywords = await File.ReadAllTextAsync(Path.Combine(this.outputDirectoryInfo.FullName, "KerMLKeywords.cs"));
            var symbols = await File.ReadAllTextAsync(Path.Combine(this.outputDirectoryInfo.FullName, "Symbols.cs"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(keywords, Does.Contain("public static class KerMLKeywords"));
                Assert.That(keywords, Does.Contain("\"assoc\""));
                Assert.That(keywords, Does.Not.Contain("\"part\""));
                Assert.That(symbols, Does.Contain("\"@@\""));
                Assert.That(symbols, Does.Contain("\"<=\""));
                Assert.That(symbols, Does.Not.Contain("\"//\""));
                Assert.That(symbols.IndexOf("\":>>\"", StringComparison.Ordinal), Is.LessThan(symbols.IndexOf("\":>\"", StringComparison.Ordinal)));
            }
        }
    }
}
