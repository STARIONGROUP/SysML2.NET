// ------------------------------------------------------------------------------------------------
// <copyright file="GrammarCombinerTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Grammar
{
    using System;
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    [TestFixture]
    public class GrammarCombinerTestFixture
    {
        private string sysmlGrammarPath;

        private string kermlGrammarPath;

        [SetUp]
        public void SetUp()
        {
            var grammarFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel");

            this.sysmlGrammarPath = Path.Combine(grammarFolder, "SysML-textual-bnf.kebnf");
            this.kermlGrammarPath = Path.Combine(grammarFolder, "KerML-textual-bnf.kebnf");
        }

        [Test]
        public void VerifyCombine()
        {
            var sysml = GrammarLoader.LoadTextualNotationSpecification(this.sysmlGrammarPath);
            var kerml = GrammarLoader.LoadTextualNotationSpecification(this.kermlGrammarPath);

            var combined = GrammarCombiner.Combine(sysml, kerml, GrammarLoader.LoadTextualNotationSpecification(this.kermlGrammarPath));

            var ruleNames = combined.Rules.Select(rule => rule.RuleName).ToList();
            var kermlRoot = combined.Rules.Single(rule => rule.RuleName == "KerMLRootNamespace");
            var sysmlRoot = combined.Rules.Single(rule => rule.RuleName == "RootNamespace");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ruleNames, Is.Unique);
                Assert.That(ruleNames, Is.SupersetOf(sysml.Rules.Select(rule => rule.RuleName)));
                Assert.That(sysmlRoot, Is.SameAs(sysml.Rules.Single(rule => rule.RuleName == "RootNamespace")));
                Assert.That(kermlRoot.Alternatives[0].Elements.OfType<NonTerminalElement>().Select(element => element.Name), Is.EqualTo(["KerMLNamespaceBodyElement"]));
                Assert.That(sysmlRoot.Alternatives[0].Elements.OfType<NonTerminalElement>().Select(element => element.Name), Is.EqualTo(["PackageBodyElement"]));
                Assert.That(ruleNames, Has.Member("KerMLMultiplicityPart"), "the same text in both grammars, and leads to a rule that differs");
                Assert.That(ruleNames, Has.Member("Namespace").And.Member("KerMLNamespace"), "a rule of KerML alone that leads to a rule that differs");
                Assert.That(ruleNames, Has.Member("ConjugationPart").And.No.Member("KerMLConjugationPart"), "a rule of KerML alone that leads to no rule that differs");
                Assert.That(ruleNames, Has.Member("Identification").And.No.Member("KerMLIdentification"), "the same text in both grammars");
                Assert.That(ruleNames, Has.Member("RESERVED_KEYWORD").And.No.Member("KerMLRESERVED_KEYWORD"), "a lexical rule");
                Assert.That(ruleNames.Where(ruleName => ruleName.StartsWith(GrammarCombiner.KerMLVariantPrefix, StringComparison.Ordinal)), Has.Exactly(197).Items);
            }

            kerml.Rules.Add(new TextualNotationRule { RuleName = "KerMLish" });

            Assert.That(
                () => GrammarCombiner.Combine(sysml, kerml, GrammarLoader.LoadTextualNotationSpecification(this.kermlGrammarPath)),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("KerMLish"));
        }

        [Test]
        public void VerifyQuerySourceRuleName()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(GrammarCombiner.QuerySourceRuleName("KerMLFeatureMember"), Is.EqualTo("FeatureMember"));
                Assert.That(GrammarCombiner.QuerySourceRuleName("FeatureMember"), Is.EqualTo("FeatureMember"));
                Assert.That(GrammarCombiner.QuerySourceRuleName(null), Is.Null);
            }
        }

        [Test]
        public void VerifyQueryBuilderMethodName()
        {
            TextualNotationRule[] rules = [new() { RuleName = "Step" }, new() { RuleName = "KerMLStep" }, new() { RuleName = "ActorUsage" }];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(GrammarCombiner.QueryBuilderMethodName("Step", rules), Is.EqualTo("BuildSysMLStep"));
                Assert.That(GrammarCombiner.QueryBuilderMethodName("KerMLStep", rules), Is.EqualTo("BuildKerMLStep"));
                Assert.That(GrammarCombiner.QueryBuilderMethodName("ActorUsage", rules), Is.EqualTo("BuildActorUsage"));
            }
        }

        [Test]
        public void VerifyHasKerMLVariant()
        {
            TextualNotationRule[] rules = [new() { RuleName = "Step" }, new() { RuleName = "KerMLStep" }, new() { RuleName = "ActorUsage" }];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(GrammarCombiner.HasKerMLVariant("Step", rules), Is.True);
                Assert.That(GrammarCombiner.HasKerMLVariant("KerMLStep", rules), Is.False);
                Assert.That(GrammarCombiner.HasKerMLVariant("ActorUsage", rules), Is.False);
            }
        }
    }
}
