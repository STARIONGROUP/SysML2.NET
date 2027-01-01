// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreTextualNotationBuilderGeneratorTestFixture.cs" company="Starion Group S.A.">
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
    public class UmlCoreTextualNotationBuilderGeneratorTestFixture
    {
        private DirectoryInfo umlPocoDirectoryInfo;
        private UmlCoreTextualNotationBuilderGenerator umlCoreTextualNotationBuilderGenerator;
        private TextualNotationSpecification textualNotationSpecification;

        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            var path = Path.Combine("UML", "_SysML2.NET.Core.UmlCoreTextualNotationBuilderGenerator");

            this.umlPocoDirectoryInfo = directoryInfo.CreateSubdirectory(path);
            this.umlCoreTextualNotationBuilderGenerator = new UmlCoreTextualNotationBuilderGenerator();
            
            var textualRulesFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel");
            var kermlRules = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(textualRulesFolder, "KerML-textual-bnf.kebnf"));
            var sysmlRules = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(textualRulesFolder, "SysML-textual-bnf.kebnf"));

            var kermlVariantRules = GrammarLoader.LoadTextualNotationSpecification(Path.Combine(textualRulesFolder, "KerML-textual-bnf.kebnf"));

            this.textualNotationSpecification = GrammarCombiner.Combine(sysmlRules, kermlRules, kermlVariantRules);
        }

        [Test]
        public async Task VerifyCanGenerateTextualNotation()
        {
            await Assert.ThatAsync(() => this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo), Throws.Nothing);
        }

        [Test]
        public async Task Verify_that_a_repetition_leaves_the_subclasses_a_sibling_alternative_writes()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var generatedSource = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "FeatureTextualNotationBuilder.cs"));

            const string subsettingLoop = "ownedRelationshipCursor.Current is SysML2.NET.Core.POCO.Core.Features.ISubsetting && ownedRelationshipCursor.Current is not SysML2.NET.Core.POCO.Core.Features.ICrossSubsetting && ownedRelationshipCursor.Current is not SysML2.NET.Core.POCO.Core.Features.IRedefinition && ownedRelationshipCursor.Current is not SysML2.NET.Core.POCO.Core.Features.IReferenceSubsetting)";
            const string namedArgumentLoop = "ownedRelationshipCursor.Current is SysML2.NET.Core.POCO.Core.Types.IFeatureMembership && ownedRelationshipCursor.Current is not SysML2.NET.Core.POCO.Kernel.Functions.IReturnParameterMembership)";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(generatedSource, Does.Contain(subsettingLoop));
                Assert.That(generatedSource, Does.Contain(namedArgumentLoop));
            }
        }

        [Test]
        public async Task Verify_that_a_rule_with_a_KerML_variant_has_a_method_for_each_language_and_one_that_chooses()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var namespaceBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "NamespaceTextualNotationBuilder.cs"));
            var specializationBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "SpecializationTextualNotationBuilder.cs"));
            var partUsageBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "PartUsageTextualNotationBuilder.cs"));

            var sharedBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "SharedTextualNotationBuilder.cs"));
            var referenceUsageBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "ReferenceUsageTextualNotationBuilder.cs"));

            var chooser = ExtractMethodBody(namespaceBuilder, "BuildRootNamespace");
            var sysmlMethod = ExtractMethodBody(namespaceBuilder, "BuildSysMLRootNamespace");
            var kermlMethod = ExtractMethodBody(namespaceBuilder, "BuildKerMLRootNamespace");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(chooser, Does.Contain("if (writerContext.Language == SysML2.NET.Serializer.TextualNotation.Readers.TextualNotationLanguage.KerML)"));
                Assert.That(chooser, Does.Contain("BuildKerMLRootNamespace(poco, writerContext, stringBuilder);"));
                Assert.That(chooser, Does.Contain("BuildSysMLRootNamespace(poco, writerContext, stringBuilder);"));
                Assert.That(chooser, Does.Not.Contain("ownedRelationshipCursor"));
                Assert.That(sysmlMethod, Does.Contain("BuildSysMLElementFilterMember(elementFilterMembership, writerContext, stringBuilder);"));
                Assert.That(sysmlMethod, Does.Not.Contain("BuildKerML").And.Not.Contain("writerContext.Language"));
                Assert.That(kermlMethod, Does.Contain("BuildKerMLNamespaceBodyElement(poco, writerContext, stringBuilder);"));
                Assert.That(kermlMethod, Does.Not.Contain("BuildSysML").And.Not.Contain("writerContext.Language"));
                Assert.That(ExtractMethodBody(sharedBuilder, "BuildFeaturePrefix"), Does.Contain("BuildSysMLFeaturePrefix(poco, writerContext, stringBuilder);").And.Contain("BuildKerMLFeaturePrefix(poco, writerContext, stringBuilder);"));
                Assert.That(ExtractMethodBody(sharedBuilder, "BuildKerMLFeaturePrefix"), Does.Contain("BuildFeaturePrefixHandCoded(poco, writerContext, stringBuilder);"), "both languages share the hand-coded code");
                Assert.That(referenceUsageBuilder, Does.Contain("public static void BuildSysMLConnectorEnd(").And.Not.Contain("public static void BuildConnectorEnd("), "the KerML method is in another class");
                Assert.That(Directory.GetFiles(this.umlPocoDirectoryInfo.FullName, "*TextualNotationBuilder.cs").Select(File.ReadAllText), Has.None.Contain("IsValidForKerML"));
                Assert.That(specializationBuilder, Does.Contain("chainedSpecificAsFeatureCursor.Move();"));
                Assert.That(partUsageBuilder, Does.Not.Contain("writerContext.Language"));
                Assert.That(partUsageBuilder, Does.Not.Contain("BuildKerML"));
                Assert.That(partUsageBuilder, Does.Contain("public static void BuildActorUsage("), "a rule of SysML alone keeps its name");
            }
        }

        [Test]
        public async Task Verify_that_a_part_of_the_declaration_is_told_apart_from_a_member_of_the_body()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var usageBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "UsageTextualNotationBuilder.cs"));
            var satisfyBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "SatisfyRequirementUsageTextualNotationBuilder.cs"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ExtractMethodBody(usageBuilder, "BuildEndUsagePrefix"), Does.Contain("(candidate => candidate.IsOwnedCrossFeatureMember()"));
                Assert.That(ExtractMethodBody(usageBuilder, "BuildEndUsagePrefix"), Does.Not.Contain("OfType<SysML2.NET.Core.POCO.Systems.DefinitionAndUsage.IReferenceUsage>"));
                Assert.That(ExtractMethodBody(satisfyBuilder, "BuildSatisfyRequirementUsage"), Does.Contain("(candidate => candidate.IsSatisfactionSubjectMember(writerContext)"));
                Assert.That(ExtractMethodBody(satisfyBuilder, "BuildSatisfyRequirementUsage"), Does.Not.Contain("OfType<SysML2.NET.Core.POCO.Systems.DefinitionAndUsage.IReferenceUsage>"));
            }
        }

        [Test]
        public async Task Verify_that_a_body_with_a_keyword_is_written_with_its_braces()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var definitionBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "StateDefinitionTextualNotationBuilder.cs"));
            var usageBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "StateUsageTextualNotationBuilder.cs"));
            var typeBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "TypeTextualNotationBuilder.cs"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ExtractMethodBody(definitionBuilder, "BuildStateDefBody"), Does.Contain("if (!poco.IsParallel && writerContext.CursorCache"));
                Assert.That(ExtractMethodBody(usageBuilder, "BuildStateUsageBody"), Does.Contain("if (!poco.IsParallel && writerContext.CursorCache"));
                Assert.That(ExtractMethodBody(typeBuilder, "BuildRequirementBody"), Does.Not.Contain("if (!poco."));
            }
        }

        [Test]
        public async Task Verify_that_a_repetition_of_prefix_metadata_asks_a_guard()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var dependencyBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "DependencyTextualNotationBuilder.cs"));
            var featureBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "FeatureTextualNotationBuilder.cs"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ExtractMethodBody(dependencyBuilder, "BuildSysMLDependency"), Does.Contain("prefixMetadataAnnotationGuard0.IsValidForPrefixMetadataAnnotation(writerContext))"));
                Assert.That(ExtractMethodBody(dependencyBuilder, "BuildKerMLDependency"), Does.Contain("kerMLPrefixMetadataAnnotationGuard0.IsValidForPrefixMetadataAnnotation(writerContext))"));
                Assert.That(dependencyBuilder, Does.Not.Contain("while (ownedRelationshipCursor.Current is SysML2.NET.Core.POCO.Root.Annotations.IAnnotation)"));
                Assert.That(ExtractMethodBody(featureBuilder, "BuildTypeFeaturingPart"), Does.Not.Contain("ownedTypeFeaturing"));
            }
        }

        [Test]
        public async Task Verify_that_a_reference_alternative_asks_the_guard_for_its_value()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var assertBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "AssertConstraintUsageTextualNotationBuilder.cs"));
            var performBuilder = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "PerformActionUsageTextualNotationBuilder.cs"));
            var withoutValue = ExtractMethodBody(assertBuilder, "BuildAssertConstraintUsage");
            var withValue = ExtractMethodBody(performBuilder, "BuildPerformActionUsageDeclaration");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(withoutValue, Does.Contain("if (poco.IsDeclaredByReferenceWithoutValue(writerContext))"));
                Assert.That(withValue, Does.Contain("if (poco.IsDeclaredByReference(writerContext))").And.Not.Contain("IsDeclaredByReferenceWithoutValue"));
                Assert.That(new[] { withoutValue, withValue }, Has.None.Contain("OfType<SysML2.NET.Core.POCO.Core.Features.IReferenceSubsetting>().Any()"));
            }
        }

        [Test]
        public async Task Verify_that_a_case_leaves_a_shared_subclass_to_the_later_case_that_writes_it()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var generatedSource = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "OwningMembershipTextualNotationBuilder.cs"));
            var packageMember = ExtractMethodBody(generatedSource, "BuildPackageMember");
            var usageCase = packageMember.IndexOf("IUsage usage when usage is not SysML2.NET.Core.POCO.Systems.Metadata.IMetadataUsage:", StringComparison.Ordinal);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(usageCase, Is.GreaterThanOrEqualTo(0));
                Assert.That(packageMember.IndexOf("ElementTextualNotationBuilder.BuildDefinitionElement(", usageCase, StringComparison.Ordinal), Is.GreaterThan(usageCase));
                Assert.That(packageMember, Does.Not.Contain("IUsage usage:"));
                Assert.That(generatedSource.Split(" when usage is not "), Has.Length.EqualTo(2));
            }
        }

        [Test]
        public async Task Verify_that_an_optional_member_before_a_one_member_group_asks_a_guard()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var generatedSource = await File.ReadAllTextAsync(Path.Combine(this.umlPocoDirectoryInfo.FullName, "OperatorExpressionTextualNotationBuilder.cs"));

            const string guardedArgument = "if (ownedRelationshipCursor.Current is SysML2.NET.Core.POCO.Kernel.Behaviors.IParameterMembership && poco.IsValidForClassificationExpressionArgumentMember(writerContext))";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(generatedSource, Does.Contain(guardedArgument));
                Assert.That(generatedSource.Split("IsValidForClassificationExpressionArgumentMember"), Has.Length.EqualTo(3));
                Assert.That(generatedSource, Does.Not.Contain("IsValidForMetaclassificationExpression"));
            }
        }

        /// <summary>
        /// Regression for the subtype-overlap guard-synthesis fix. The <c>OwnedExpression</c>
        /// dispatch in <c>BuildOwnedExpression</c> groups seven rules that target
        /// <c>OperatorExpression</c> and pairs them with a sibling alternative
        /// (<c>PrimaryExpression</c>) that targets a SUPERTYPE (<c>Expression</c>). Before the
        /// fix, the would-be-default of the duplicate group (<c>ExtentExpression</c>) was emitted
        /// as a bare <c>case IOperatorExpression pocoOperatorExpression:</c> which greedily
        /// swallowed <c>IFeatureChainExpression</c> (an <c>IOperatorExpression</c> subtype)
        /// before it could reach <c>default → BuildPrimaryExpression</c>. The fix synthesises a
        /// <c>when</c>-clause from the rule's parsed assignments — <c>operator = 'all'</c> and
        /// <c>ownedRelationship += TypeReferenceMember</c> — so the case becomes
        /// <c>case IOperatorExpression … when … .Operator == "all" &amp;&amp; … .Current is IParameterMembership:</c>
        /// and <c>FeatureChainExpression</c> falls through to the correct dispatcher. This test
        /// pins both halves of the synthesised guard so future regressions are caught.
        /// </summary>
        [Test]
        public async Task Verify_that_ExtentExpression_case_carries_synthesised_guard()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var generatedExpressionBuilderPath = Path.Combine(this.umlPocoDirectoryInfo.FullName, "ExpressionTextualNotationBuilder.cs");
            Assert.That(File.Exists(generatedExpressionBuilderPath), Is.True, $"Expected generator to emit {generatedExpressionBuilderPath}");

            var generatedSource = await File.ReadAllTextAsync(generatedExpressionBuilderPath);

            Assert.Multiple(() =>
            {
                Assert.That(generatedSource, Does.Not.Contain("case SysML2.NET.Core.POCO.Kernel.Expressions.IOperatorExpression pocoOperatorExpression:" + System.Environment.NewLine + "                    OperatorExpressionTextualNotationBuilder.BuildExtentExpression"),
                    "ExtentExpression's case must not be emitted as the bare unguarded `case IOperatorExpression pocoOperatorExpression:` fall-through — it would swallow IFeatureChainExpression.");
                Assert.That(generatedSource, Does.Contain(".Operator == \"all\""),
                    "Synthesised guard for ExtentExpression must include the parsed scalar literal `operator = 'all'` as `.Operator == \"all\"`.");
                Assert.That(generatedSource, Does.Contain(".Current is SysML2.NET.Core.POCO.Kernel.Behaviors.IParameterMembership"),
                    "Synthesised guard for ExtentExpression must include the parsed `ownedRelationship += TypeReferenceMember` cursor predicate.");
            });
        }

        /// <summary>
        /// Regression for the selective nested-alternation flattening fix. A metaclass reachable only
        /// THROUGH a nested alternation rule used to be captured by an earlier arm typed on one of its
        /// supertypes, because the depth sort ranks a nested-rule arm by the RULE's declared target
        /// (<c>BehaviorUsageElement : Usage</c>, shallow) rather than by the deepest metaclass reachable
        /// through it (<c>PerformActionUsage</c>, deep) — and forces that arm last as <c>default:</c> when
        /// the target IS the generating class. So <c>BuildVariantUsageElement</c> matched every
        /// <c>IPerformActionUsage</c> against <c>case IEventOccurrenceUsage</c> (a supertype per
        /// <c>IPerformActionUsage : IActionUsage, IEventOccurrenceUsage</c>) and emitted
        /// <c>variant event doX;</c> instead of <c>variant perform doX;</c>. The fix hoists one
        /// <c>case</c> arm per genuinely-shadowed class to the top of the switch, delegating to the nested
        /// rule's builder. This test pins both known instances — <c>VariantUsageElement</c> and
        /// <c>OwnedRelatedElement</c> (where <c>IMultiplicity : IFeature</c> was swallowed by
        /// <c>case IFeature</c> before reaching <c>NonFeatureElement</c>).
        /// </summary>
        [Test]
        public async Task Verify_that_shadowed_nested_alternation_targets_are_hoisted()
        {
            await this.umlCoreTextualNotationBuilderGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.textualNotationSpecification, this.umlPocoDirectoryInfo);

            var generatedUsageBuilderPath = Path.Combine(this.umlPocoDirectoryInfo.FullName, "UsageTextualNotationBuilder.cs");
            var generatedElementBuilderPath = Path.Combine(this.umlPocoDirectoryInfo.FullName, "ElementTextualNotationBuilder.cs");

            Assert.That(File.Exists(generatedUsageBuilderPath), Is.True, $"Expected generator to emit {generatedUsageBuilderPath}");
            Assert.That(File.Exists(generatedElementBuilderPath), Is.True, $"Expected generator to emit {generatedElementBuilderPath}");

            var buildVariantUsageElement = ExtractMethodBody(await File.ReadAllTextAsync(generatedUsageBuilderPath), "BuildVariantUsageElement");
            var buildOwnedRelatedElement = ExtractMethodBody(await File.ReadAllTextAsync(generatedElementBuilderPath), "BuildSysMLOwnedRelatedElement");

            var performActionArmIndex = buildVariantUsageElement.IndexOf("case SysML2.NET.Core.POCO.Systems.Actions.IPerformActionUsage pocoPerformActionUsage:", StringComparison.Ordinal);
            var eventOccurrenceArmIndex = buildVariantUsageElement.IndexOf("case SysML2.NET.Core.POCO.Systems.Occurrences.IEventOccurrenceUsage pocoEventOccurrenceUsage:", StringComparison.Ordinal);
            var multiplicityArmIndex = buildOwnedRelatedElement.IndexOf("case SysML2.NET.Core.POCO.Core.Types.IMultiplicity pocoMultiplicity:", StringComparison.Ordinal);
            var featureArmIndex = buildOwnedRelatedElement.IndexOf("case SysML2.NET.Core.POCO.Core.Features.IFeature pocoFeature:", StringComparison.Ordinal);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(performActionArmIndex, Is.GreaterThanOrEqualTo(0),
                    "BuildVariantUsageElement must hoist an IPerformActionUsage arm — PerformActionUsage is only reachable through the nested BehaviorUsageElement rule.");
                Assert.That(performActionArmIndex, Is.LessThan(eventOccurrenceArmIndex),
                    "The hoisted IPerformActionUsage arm must precede case IEventOccurrenceUsage, otherwise the supertype arm swallows it and `variant perform` renders as `variant event`.");
                Assert.That(buildVariantUsageElement, Does.Contain("BuildBehaviorUsageElement(pocoPerformActionUsage, writerContext, stringBuilder);"),
                    "The hoisted arm must delegate to the nested rule's own builder so no builder is bypassed.");
                Assert.That(buildVariantUsageElement, Does.Contain("case SysML2.NET.Core.POCO.Systems.States.IExhibitStateUsage pocoExhibitStateUsage:"),
                    "ExhibitStateUsage (IExhibitStateUsage : IStateUsage, IPerformActionUsage) is shadowed by the same IEventOccurrenceUsage arm and must be hoisted too.");
                Assert.That(buildVariantUsageElement, Does.Contain("case SysML2.NET.Core.POCO.Systems.UseCases.IIncludeUseCaseUsage pocoIncludeUseCaseUsage:"),
                    "IncludeUseCaseUsage (IIncludeUseCaseUsage : IUseCaseUsage, IPerformActionUsage) is shadowed by the same IEventOccurrenceUsage arm and must be hoisted too.");
                Assert.That(multiplicityArmIndex, Is.GreaterThanOrEqualTo(0),
                    "BuildSysMLOwnedRelatedElement must hoist an IMultiplicity arm — Multiplicity is only reachable through the nested NonFeatureElement rule.");
                Assert.That(multiplicityArmIndex, Is.LessThan(featureArmIndex),
                    "The hoisted IMultiplicity arm must precede case IFeature — Multiplicity is a NonFeatureElement alternative but IMultiplicity : IFeature.");
                Assert.That(buildOwnedRelatedElement, Does.Contain("BuildSysMLNonFeatureElement(pocoMultiplicity, writerContext, stringBuilder);"),
                    "The hoisted IMultiplicity arm must delegate to BuildSysMLNonFeatureElement, the rule that lists Multiplicity as an alternative.");
            }
        }

        /// <summary>
        /// Extracts the source of a single generated builder method, so arm-ordering assertions anchor on
        /// the method under test rather than on the first file-wide match of a case label.
        /// </summary>
        /// <param name="generatedSource">The full generated builder source</param>
        /// <param name="methodName">The name of the <c>public static void Build…</c> method to extract</param>
        /// <returns>The method's source, up to the start of the next method</returns>
        private static string ExtractMethodBody(string generatedSource, string methodName)
        {
            var methodStartIndex = generatedSource.IndexOf($"public static void {methodName}(", StringComparison.Ordinal);

            Assert.That(methodStartIndex, Is.GreaterThanOrEqualTo(0), $"Expected the generated source to declare {methodName}");

            var nextMethodIndex = generatedSource.IndexOf("public static void ", methodStartIndex + 1, StringComparison.Ordinal);

            return nextMethodIndex < 0
                ? generatedSource[methodStartIndex..]
                : generatedSource[methodStartIndex..nextMethodIndex];
        }
    }
}
