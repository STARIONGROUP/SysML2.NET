// ------------------------------------------------------------------------------------------------
// <copyright file="ParserEmitterTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Grammar.Parsing
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using Microsoft.Extensions.Logging.Abstractions;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;
    using SysML2.NET.CodeGenerator.Grammar.Parsing;

    using uml4net.StructuredClassifiers;
    using uml4net.xmi;

    [TestFixture]
    public class ParserEmitterTestFixture
    {
        private IReadOnlySet<string> metaclassNames;

        private string grammarPath;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var dataModelFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel");

            this.grammarPath = Path.Combine(dataModelFolder, "KerML-textual-bnf.kebnf");

            var reader = XmiReaderBuilder.Create()
                .UsingSettings(settings =>
                {
                    settings.PathMaps = new Dictionary<string, string> { ["pathmap://UML_LIBRARIES/UMLPrimitiveTypes.library.uml"] = Path.Combine(dataModelFolder, "PrimitiveTypes.xmi") };
                    settings.LocalReferenceBasePath = dataModelFolder;
                })
                .WithLogger(NullLoggerFactory.Instance)
                .Build();

            this.metaclassNames = reader.Read(Path.Combine(dataModelFolder, "SysML_only_xmi.uml")).QueryContainedAndImported("SysML")
                .SelectMany(package => package.PackagedElement.OfType<IClass>())
                .Select(@class => @class.Name)
                .ToHashSet();
        }

        [Test]
        public void VerifyEmit()
        {
            var emitter = ParserEmitter.Emit(GrammarLoader.LoadReaderTextualNotationSpecification(this.grammarPath), this.metaclassNames);

            var names = emitter.Methods.Select(method => method.Name).ToList();
            var root = emitter.Methods.Single(method => method.Name == "ParseRootNamespace");
            var classifier = emitter.Methods.Single(method => method.Name == "ParseClassifier");
            var bodies = string.Concat(emitter.Methods.Select(method => method.Body));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(root.Modifiers, Is.EqualTo("protected override"));
                Assert.That(root.Body, Does.Contain("this.Refine(node, \"Namespace\");"));
                Assert.That(root.Production, Does.Contain("RootNamespace"));
                Assert.That(classifier.Modifiers, Is.EqualTo("private"));
                Assert.That(classifier.Body, Does.Contain("this.Refine(node, \"Classifier\");"));
                Assert.That(names, Is.Unique);
                Assert.That(names, Does.Contain("ParseArgumentMember").And.Contain("ParseNamespaceBodyElement"));
                Assert.That(names.Intersect(ParserEmitter.HandCodedRuleNames.Select(ruleName => $"Parse{ruleName}")), Is.Empty);
                Assert.That(names, Has.None.EqualTo("ParseFeatureReference"));
                Assert.That(emitter.Methods.All(method => !string.IsNullOrWhiteSpace(method.Summary)), Is.True);
                Assert.That(bodies, Does.Contain("this.Match(\"classifier\")"));
                Assert.That(bodies, Does.Contain("this.AssignToken(node, \"declaredName\", false, TokenKind.Name)"));
                Assert.That(bodies, Does.Contain("this.AssignTerminal(node, \"isAbstract\", false, \"abstract\", true)"));
                Assert.That(bodies, Does.Contain("this.AssignReference(node, \"memberElement\", false, false, \"Feature\")"));
                Assert.That(bodies, Does.Contain("this.AssignRule(node, \"conjugatedType\", false, \"Feature\", static (parser, child, then) => parser.ParseFeatureChain(child, then)"));
                Assert.That(bodies, Does.Contain("this.ParseRepeated(node, this.ParseNamespaceBodyElement, "));
                Assert.That(bodies, Does.Contain("static (parser, child, then) => parser.ParseOwnedExpression(child, then)"));
                Assert.That(emitter.TokenSets, Is.Not.Empty);
                Assert.That(emitter.TokenSets.Select(tokenSet => tokenSet.Name), Is.Unique);
                Assert.That(emitter.TokenSets.Select(tokenSet => tokenSet.Arguments), Has.Some.Contains("\"classifier\""));
            }

            var leftRecursive = GrammarLoader.LoadReaderTextualNotationSpecification(this.grammarPath);
            var identification = leftRecursive.Rules.Single(rule => rule.RuleName == "Identification");
            identification.Alternatives[0].Elements.Insert(0, new NonTerminalElement { Name = "Identification" });

            var untyped = GrammarLoader.LoadReaderTextualNotationSpecification(this.grammarPath);
            untyped.Rules.Single(rule => rule.RuleName == "TypeResultMember").TargetElementName = "ResultParameterMembership";

            var rootOnly = new TextualNotationSpecification();
            rootOnly.Rules.Add(untyped.Rules.Single(rule => rule.RuleName == ParserEmitter.StartRuleName));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => ParserEmitter.Emit(null, this.metaclassNames), Throws.ArgumentNullException);
                Assert.That(() => ParserEmitter.Emit(new TextualNotationSpecification(), null), Throws.ArgumentNullException);
                Assert.That(() => ParserEmitter.Emit(new TextualNotationSpecification(), this.metaclassNames), Throws.ArgumentException);

                Assert.That(
                    () => ParserEmitter.Emit(rootOnly, this.metaclassNames),
                    Throws.TypeOf<InvalidOperationException>().With.Message.Contains("has no rule named").And.Message.Contains("BaseExpression"));

                Assert.That(
                    () => ParserEmitter.Emit(leftRecursive, this.metaclassNames),
                    Throws.TypeOf<InvalidOperationException>().With.Message.Contains("Identification").And.Message.Contains("left-recursive"));

                Assert.That(
                    () => ParserEmitter.Emit(untyped, this.metaclassNames),
                    Throws.TypeOf<InvalidOperationException>().With.Message.Contains("TypeResultMember : ResultParameterMembership"));

                Assert.That(
                    () => ParserEmitter.Emit(GrammarLoader.LoadTextualNotationSpecification(this.grammarPath), this.metaclassNames),
                    Throws.TypeOf<InvalidOperationException>().With.Message.Contains("TypeResultMember : ResultParameterMembership"));
            }
        }
    }
}
