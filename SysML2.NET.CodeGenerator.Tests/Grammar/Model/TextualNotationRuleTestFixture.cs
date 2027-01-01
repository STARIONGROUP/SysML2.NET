// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationRuleTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Grammar.Model
{
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Grammar;

    [TestFixture]
    public class TextualNotationRuleTestFixture
    {
        [Test]
        public void VerifyQueryPropertyNamesPinnedToFalse()
        {
            var rules = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel", "SysML-textual-bnf.kebnf")).Rules;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rules.Single(rule => rule.RuleName == "MultiplicityPart").QueryPropertyNamesPinnedToFalse(rules), Is.EqualTo(["isUnique"]));
                Assert.That(rules.Single(rule => rule.RuleName == "UsageDeclaration").QueryPropertyNamesPinnedToFalse(rules), Is.EqualTo(["isUnique"]), "through the rules it refers to");
                Assert.That(rules.Single(rule => rule.RuleName == "Identification").QueryPropertyNamesPinnedToFalse(rules), Is.Empty);
            }
        }
    }
}
