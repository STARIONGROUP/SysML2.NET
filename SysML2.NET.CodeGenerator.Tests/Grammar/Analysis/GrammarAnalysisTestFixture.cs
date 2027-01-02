// ------------------------------------------------------------------------------------------------
// <copyright file="GrammarAnalysisTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Grammar.Analysis
{
    using System;
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Analysis;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    [TestFixture]
    public class GrammarAnalysisTestFixture
    {
        private const string Grammar = """
            Root =
                items += Item* Tail

            Item =
                'a' name = NAME | 'a' 'b' | Expr ';'

            Tail =
                Opt ( 'x' )? 'x' 'end'

            Opt =
                ( 'o' )?

            Expr =
                Expr '+' NAME | NAME

            Unreachable =
                'z'

            """;

        [Test]
        public void VerifyAnalyze()
        {
            var filePath = Path.Combine(TestContext.CurrentContext.WorkDirectory, "grammar-analysis.kebnf");
            File.WriteAllText(filePath, Grammar);
            var specification = GrammarLoader.LoadTextualNotationSpecification(filePath);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => GrammarAnalysis.Analyze(null, "Root"), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => GrammarAnalysis.Analyze(specification, "Missing"), Throws.TypeOf<ArgumentException>());
            }

            var analysis = GrammarAnalysis.Analyze(specification, "Root");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(analysis.Rules.Select(rule => rule.RuleName), Is.EqualTo(["Root", "Item", "Tail", "Opt", "Expr"]));
                Assert.That(analysis.UnresolvedRuleNames, Has.Count.EqualTo(0));
                Assert.That(analysis.LeftRecursiveRuleNames, Is.EquivalentTo(["Expr"]));
                Assert.That(analysis.QueryIsNullable("Opt"), Is.True);
                Assert.That(analysis.QueryIsNullable("Tail"), Is.False);
                Assert.That(analysis.QueryFirst("Root"), Is.EquivalentTo(["'a'", "NAME", "'o'", "'x'"]));
                Assert.That(analysis.QueryFirst("Unreachable"), Has.Count.EqualTo(0));
                Assert.That(analysis.QueryFollow("Root"), Is.EquivalentTo([GrammarAnalysis.EndOfInputToken]));
                Assert.That(analysis.QueryFollow("Item"), Is.EquivalentTo(["'a'", "NAME", "'o'", "'x'"]));
                Assert.That(analysis.QueryFollow("Expr"), Is.EquivalentTo(["'+'", "';'"]));
                Assert.That(analysis.Decisions, Has.Count.EqualTo(5));
            }

            var repetition = analysis.Decisions.Single(decision => decision.Rule.RuleName == "Root");
            var itemAlternatives = analysis.Decisions.Single(decision => decision.Rule.RuleName == "Item");
            var optional = analysis.Decisions.Single(decision => decision.Rule.RuleName == "Tail");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(repetition.Kind, Is.EqualTo(GrammarDecisionKind.Repetition));
                Assert.That(repetition.Path, Is.EqualTo("1.1"));
                Assert.That(repetition.IsDecidableWithOneToken, Is.True);
                Assert.That(repetition.PredictSets[1], Is.EquivalentTo(["'o'", "'x'"]));
                Assert.That(itemAlternatives.Kind, Is.EqualTo(GrammarDecisionKind.RuleAlternatives));
                Assert.That(itemAlternatives.ConflictTokens, Is.EquivalentTo(["'a'"]));
                Assert.That(optional.Kind, Is.EqualTo(GrammarDecisionKind.Optional));
                Assert.That(optional.Path, Is.EqualTo("1.2"));
                Assert.That(optional.ConflictTokens, Is.EquivalentTo(["'x'"]));
            }
        }

        [Test]
        [TestCase(false)]
        [TestCase(true)]
        public void Analyze_OnSpecificationGrammar_ResolvesEveryReferencedRule(bool includeSysml)
        {
            var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel");
            var specification = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(folder, "KerML-textual-bnf.kebnf"));

            if (includeSysml)
            {
                var sysml = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(folder, "SysML-textual-bnf.kebnf"));
                var kermlOnly = specification.Rules.Where(rule => sysml.Rules.All(other => other.RuleName != rule.RuleName)).ToList();
                specification = new TextualNotationSpecification();
                specification.Rules.AddRange(sysml.Rules);
                specification.Rules.AddRange(kermlOnly);
            }

            var analysis = GrammarAnalysis.Analyze(specification, "RootNamespace");
            var undecided = analysis.Decisions.Where(decision => !decision.IsDecidableWithOneToken).ToList();

            TestContext.Out.WriteLine($"{analysis.Rules.Count} reachable rules, {analysis.Decisions.Count} decisions, {undecided.Count} not decidable with one token");
            TestContext.Out.WriteLine($"left recursive: {string.Join(", ", analysis.LeftRecursiveRuleNames.Order())}");

            foreach (var decision in undecided)
            {
                TestContext.Out.WriteLine($"{decision.Rule.RuleName} [{decision.Kind} {decision.Path}] {string.Join(' ', decision.ConflictTokens.Order())}");
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(analysis.UnresolvedRuleNames, Has.Count.EqualTo(0));
                Assert.That(analysis.LeftRecursiveRuleNames, Does.Contain("OwnedExpression"));
                Assert.That(analysis.LeftRecursiveRuleNames, Does.Not.Contain("RootNamespace"));
            }
        }
    }
}
