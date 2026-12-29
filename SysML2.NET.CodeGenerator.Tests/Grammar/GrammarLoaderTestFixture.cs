// ------------------------------------------------------------------------------------------------
// <copyright file="GrammarLoaderTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Grammar
{
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Grammar;

    [TestFixture]
    public class GrammarLoaderTestFixture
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
        public void VerifyLoadTextualNotationSpecification()
        {
            var specification = GrammarLoader.LoadTextualNotationSpecification(this.sysmlGrammarPath);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(specification.Rules.Single(rule => rule.RuleName == "SatisfyRequirementUsage").RawRule, Does.Contain("'assert'(isNegated?='not')'satisfy'"));
                Assert.That(specification.Rules.Select(rule => rule.RuleName), Has.No.Member("ExpressionBody"));
                Assert.That(() => GrammarLoader.LoadTextualNotationSpecification(this.sysmlGrammarPath + ".missing"), Throws.TypeOf<FileNotFoundException>());
            }
        }

        [Test]
        public void VerifyLoadReaderTextualNotationSpecification()
        {
            var sysml = GrammarLoader.LoadReaderTextualNotationSpecification(this.sysmlGrammarPath);
            var kerml = GrammarLoader.LoadReaderTextualNotationSpecification(this.kermlGrammarPath);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sysml.Rules.Single(rule => rule.RuleName == "SatisfyRequirementUsage").RawRule, Does.Contain("'assert'?(isNegated?='not')?'satisfy'"));
                Assert.That(sysml.Rules.Single(rule => rule.RuleName == "ExpressionBody").TargetElementName, Is.EqualTo("Expression"));
                Assert.That(sysml.Rules.Single(rule => rule.RuleName == "CaseBodyItem").RawRule, Does.Contain("CalculationBodyItem"));
                Assert.That(kerml.Rules.Single(rule => rule.RuleName == "TypeResultMember").TargetElementName, Is.EqualTo("ReturnParameterMembership"));
                Assert.That(kerml.Rules.Single(rule => rule.RuleName == "Invariant").RawRule, Does.Contain("FeatureDeclaration?ValuePart?"));
                Assert.That(() => GrammarLoader.LoadReaderTextualNotationSpecification(this.kermlGrammarPath + ".missing"), Throws.TypeOf<FileNotFoundException>());
            }
        }
    }
}
