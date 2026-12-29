// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreTextualNotationParserGeneratorTestFixture.cs" company="Starion Group S.A.">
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
    using System.Linq;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators;
    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    [TestFixture]
    public class UmlCoreTextualNotationParserGeneratorTestFixture
    {
        private DirectoryInfo outputDirectory;

        private UmlCoreTextualNotationParserGenerator generator;

        private TextualNotationSpecification kermlSpecification;

        private TextualNotationSpecification sysmlSpecification;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var testDirectory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            this.outputDirectory = testDirectory.CreateSubdirectory(Path.Combine("UML", "_SysML2.NET.Core.UmlCoreTextualNotationParserGenerator"));
            this.generator = new UmlCoreTextualNotationParserGenerator();

            var grammarFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel");
            this.kermlSpecification = GrammarLoader.LoadReaderTextualNotationSpecification(Path.Combine(grammarFolder, "KerML-textual-bnf.kebnf"));

            var sysmlRules = GrammarLoader.LoadReaderTextualNotationSpecification(Path.Combine(grammarFolder, "SysML-textual-bnf.kebnf"));
            this.sysmlSpecification = new TextualNotationSpecification();
            this.sysmlSpecification.Rules.AddRange(sysmlRules.Rules);
            this.sysmlSpecification.Rules.AddRange(this.kermlSpecification.Rules.Where(rule => sysmlRules.Rules.All(sysmlRule => sysmlRule.RuleName != rule.RuleName)));
        }

        [Test]
        public async Task VerifyGenerateAsync()
        {
            await Assert.ThatAsync(
                () => this.generator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.kermlSpecification, this.sysmlSpecification, this.outputDirectory),
                Throws.Nothing);

            var kermlParser = await File.ReadAllTextAsync(Path.Combine(this.outputDirectory.FullName, "KerMLParser.cs"));
            var sysmlParser = await File.ReadAllTextAsync(Path.Combine(this.outputDirectory.FullName, "SysMLParser.cs"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(kermlParser, Does.Contain("protected override bool ParseRootNamespace(SyntaxNode node, Func<bool> next)"));
                Assert.That(kermlParser, Does.Contain("private bool ParseClassifier(SyntaxNode node, Func<bool> next)"));
                Assert.That(kermlParser, Does.Not.Contain("ParsePartUsage"));
                Assert.That(kermlParser, Does.Not.Contain("bool ParseOwnedExpression(SyntaxNode node, Func<bool> next)"));
                Assert.That(sysmlParser, Does.Contain("private bool ParsePartUsage(SyntaxNode node, Func<bool> next)"));
                Assert.That(sysmlParser, Does.Contain("this.Refine(node, \"PartUsage\");"));
                Assert.That(sysmlParser, Does.Contain("protected override bool ParseFilterPackageMember(SyntaxNode node, Func<bool> next)"));
            }

            await Assert.ThatAsync(
                () => this.generator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.kermlSpecification, null, this.outputDirectory),
                Throws.TypeOf<ArgumentNullException>());

            Assert.That(
                () => this.generator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.outputDirectory),
                Throws.TypeOf<NotSupportedException>());
        }
    }
}
