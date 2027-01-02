// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreTextualNotationBuilderGenerator.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;
    using SysML2.NET.CodeGenerator.HandleBarHelpers;

    using uml4net.CommonStructure;
    using uml4net.Extensions;
    using uml4net.HandleBars;
    using uml4net.StructuredClassifiers;
    using uml4net.xmi.Readers;

    using NamedElementHelper = SysML2.NET.CodeGenerator.HandleBarHelpers.NamedElementHelper;

    /// <summary>
    /// An <see cref="UmlHandleBarsGenerator"/> to generate Textual Notation Builder
    /// </summary>
    public class UmlCoreTextualNotationBuilderGenerator: UmlHandleBarsGenerator
    {
        /// <summary>
        /// Gets the name of template for builder classes
        /// </summary>
        private const string BuilderTemplateName = "core-textual-notation-builder-template";

        /// <summary>
        /// Gets the name of template for builder facade class
        /// </summary>
        private const string BuilderFacadeTemplateName = "core-textual-notation-builder-facade-template";

        /// <summary>
        /// Gets the name of template for the shared builder class that hosts no-target rules
        /// without a matching UML class (e.g. <c>FeaturePrefix</c>).
        /// </summary>
        private const string SharedBuilderTemplateName = "core-textual-notation-shared-builder-template";

        /// <summary>
        /// The root rule from which grammar reachability is computed to flag
        /// <see cref="SysML2.NET.Serializer.TextualNotation.Writers.GrammarUnreachableAttribute" /> methods.
        /// </summary>
        private const string RootRuleName = "RootNamespace";

        /// <summary>
        /// Register the custom helpers
        /// </summary>
        protected override void RegisterHelpers()
        {
            NamedElementHelper.RegisterNamedElementHelper(this.Handlebars);
            this.Handlebars.RegisterStringHelper();
            this.Handlebars.RegisterRulesHelper();
        }

        /// <summary>
        /// Register the code templates
        /// </summary>
        protected override void RegisterTemplates()
        {
            this.RegisterTemplate(BuilderTemplateName);
            this.RegisterTemplate(BuilderFacadeTemplateName);
            this.RegisterTemplate(SharedBuilderTemplateName);
        }

        /// <summary>
        /// Generates code specific to the concrete implementation
        /// </summary>
        /// <param name="xmiReaderResult">
        /// the <see cref="XmiReaderResult"/> that contains the UML model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <exception cref="NotSupportedException">This method cannot be used since it requires to have <see cref="TextualNotationSpecification"/>. Uses <see cref="GenerateAsync(uml4net.xmi.Readers.XmiReaderResult,TextualNotationSpecification, System.IO.DirectoryInfo)"/></exception>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        public override Task GenerateAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            throw new NotSupportedException("The generator needs TextualNotationSpecification access");
        }

        /// <summary>
        /// Generates code specific to the concrete implementation
        /// </summary>
        /// <param name="xmiReaderResult">
        /// the <see cref="XmiReaderResult"/> that contains the UML model to generate from
        /// </param>
        /// <param name="textualNotationSpecification">The <see cref="TextualNotationSpecification"/> that contains specific grammar rules to produce textual notation</param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        public async Task GenerateAsync(XmiReaderResult xmiReaderResult, TextualNotationSpecification textualNotationSpecification, DirectoryInfo outputDirectory)
        {
            // Every rule has now been read, so a correction that matched nothing is stale: the grammar no
            // longer carries the defect it repairs. Reported rather than thrown, since a fix upstream must
            // not break generation.
            foreach (var stale in GrammarErrata.QueryUnappliedErrata())
            {
                Console.WriteLine($"[GrammarErrata] STALE — {stale.RuleName} matched no grammar rule and should be pruned. Recorded reason: {stale.Justification}");
            }

            await this.GenerateBuilderClasses(xmiReaderResult, textualNotationSpecification, outputDirectory);
            await this.GenerateSharedBuilder(xmiReaderResult, textualNotationSpecification, outputDirectory);
           // await this.GenerateBuilderFacade(xmiReaderResult, outputDirectory);

            // Every rule has now been generated, so an invariant whose OMG name resolved against nothing is
            // no longer being applied. Reported rather than thrown: the emission rule it backs is off, which
            // is a defect to re-anchor, but it must not stop generation.
            foreach (var unresolved in NotationInvariants.QueryUnresolvedInvariants())
            {
                Console.WriteLine($"[NotationInvariants] UNRESOLVED — {unresolved.Name} is anchored to '{unresolved.MetamodelName}', which the metamodel no longer carries, so the rule it backs is NOT applied. Recorded reason: {unresolved.Justification}");
            }
        }

        /// <summary>
        /// Generates Textual Notation builder classes for each <see cref="IClass"/> targeted by a rule
        /// </summary>
        /// <param name="xmiReaderResult">
        /// the <see cref="XmiReaderResult"/> that contains the UML model to generate from
        /// </param>
        /// <param name="textualNotationSpecification">The <see cref="TextualNotationSpecification"/> that contains specific grammar rules to produce textual notation</param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <exception cref="ArgumentNullException">If one of the given parameters is null</exception>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        private Task GenerateBuilderClasses(XmiReaderResult xmiReaderResult, TextualNotationSpecification textualNotationSpecification, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(xmiReaderResult);
            ArgumentNullException.ThrowIfNull(textualNotationSpecification);
            ArgumentNullException.ThrowIfNull(outputDirectory);
            
            return this.GenerateBuilderClassesInternal(xmiReaderResult, textualNotationSpecification, outputDirectory);
        }

        /// <summary>
        /// Generates Textual Notation builder classes for each <see cref="IClass"/> targeted by a rule
        /// </summary>
        /// <param name="xmiReaderResult">
        /// the <see cref="XmiReaderResult"/> that contains the UML model to generate from
        /// </param>
        /// <param name="textualNotationSpecification">The <see cref="TextualNotationSpecification"/> that contains specific grammar rules to produce textual notation</param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        private async Task GenerateBuilderClassesInternal(XmiReaderResult xmiReaderResult, TextualNotationSpecification textualNotationSpecification, DirectoryInfo outputDirectory)
        {
            var template = this.Templates[BuilderTemplateName];

            var unreachableRuleNames = QueryUnreachableRuleNames(textualNotationSpecification);

            var namedElements = xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(x => x.PackagedElement.OfType<INamedElement>())
                .ToList();

            var rulesGroupedByType = textualNotationSpecification.Rules
                .Where(x => !string.IsNullOrWhiteSpace(x.TargetElementName) && namedElements.Any(n => n.Name == x.TargetElementName))
                .GroupBy(x => x.TargetElementName).ToDictionary(x => x.Key, x => x.ToList());

            foreach (var nonTargetingRule in textualNotationSpecification.Rules.Where(x => string.IsNullOrWhiteSpace(x.TargetElementName)))
            {
                var matchingClass = namedElements.SingleOrDefault(x => x.Name == GrammarCombiner.QuerySourceRuleName(nonTargetingRule.RuleName));

                if (matchingClass != null)
                {
                    if (rulesGroupedByType.TryGetValue(matchingClass.Name, out var existingRules))
                    {
                        existingRules.Add(nonTargetingRule);
                    }
                    else
                    {
                        rulesGroupedByType[matchingClass.Name] = [nonTargetingRule];
                    }
                }
            }
            
            foreach (var rulesPerType in rulesGroupedByType)
            {
                var targetClassContext = namedElements.Single(x => x.Name == rulesPerType.Key);

                var generatedBuilder = template(new {Context = targetClassContext, Rules = rulesPerType.Value, AllRules = textualNotationSpecification.Rules, UnreachableRuleNames = unreachableRuleNames});
                generatedBuilder = this.CodeCleanup(generatedBuilder);

                var fileName = $"{targetClassContext.Name.CapitalizeFirstLetter()}TextualNotationBuilder.cs";

                await WriteAsync(generatedBuilder, outputDirectory, fileName);
            }
        }

        /// <summary>
        /// Queries the names of the rules that neither the SysML root rule nor its KerML variant leads to.
        /// </summary>
        /// <param name="textualNotationSpecification">The combined specification.</param>
        /// <returns>The names of the unreachable rules.</returns>
        private static HashSet<string> QueryUnreachableRuleNames(TextualNotationSpecification textualNotationSpecification)
        {
            var unreachableRuleNames = textualNotationSpecification.ComputeUnreachableRuleNames(RootRuleName).ToHashSet();
            var kermlRootRuleName = GrammarCombiner.KerMLVariantPrefix + RootRuleName;

            if (textualNotationSpecification.Rules.Any(rule => rule.RuleName == kermlRootRuleName))
            {
                unreachableRuleNames.IntersectWith(textualNotationSpecification.ComputeUnreachableRuleNames(kermlRootRuleName));
            }

            unreachableRuleNames.ExceptWith(RulesHelper.HandCodedReachableRuleNames);

            return unreachableRuleNames;
        }

        /// <summary>
        /// Generates the shared builder class for grammar rules that declare no target type and
        /// do not share a name with any UML class (e.g. <c>FeaturePrefix</c>). Each such rule is
        /// emitted as a single static method whose POCO parameter is the narrowest UML class that
        /// owns every property the rule assigns.
        /// </summary>
        /// <param name="xmiReaderResult">the <see cref="XmiReaderResult"/> that contains the UML model to generate from</param>
        /// <param name="textualNotationSpecification">The <see cref="TextualNotationSpecification"/> that contains specific grammar rules to produce textual notation</param>
        /// <param name="outputDirectory">The target <see cref="DirectoryInfo"/></param>
        /// <exception cref="ArgumentNullException">If one of the given parameters is null</exception>
        /// <returns>an awaitable <see cref="Task"/></returns>
        private Task GenerateSharedBuilder(XmiReaderResult xmiReaderResult, TextualNotationSpecification textualNotationSpecification, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(xmiReaderResult);
            ArgumentNullException.ThrowIfNull(textualNotationSpecification);
            ArgumentNullException.ThrowIfNull(outputDirectory);

            return this.GenerateSharedBuilderInternal(xmiReaderResult, textualNotationSpecification, outputDirectory);
        }

        /// <summary>
        /// Internal implementation of <see cref="GenerateSharedBuilder"/>.
        /// </summary>
        /// <param name="xmiReaderResult">the <see cref="XmiReaderResult"/> that contains the UML model to generate from</param>
        /// <param name="textualNotationSpecification">The <see cref="TextualNotationSpecification"/> that contains specific grammar rules to produce textual notation</param>
        /// <param name="outputDirectory">The target <see cref="DirectoryInfo"/></param>
        /// <returns>an awaitable <see cref="Task"/></returns>
        private async Task GenerateSharedBuilderInternal(XmiReaderResult xmiReaderResult, TextualNotationSpecification textualNotationSpecification, DirectoryInfo outputDirectory)
        {
            var template = this.Templates[SharedBuilderTemplateName];

            var namedElements = xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(x => x.PackagedElement.OfType<INamedElement>())
                .ToList();

            var cacheSource = namedElements.OfType<IClass>().FirstOrDefault();

            if (cacheSource == null)
            {
                return;
            }

            var sharedRules = textualNotationSpecification.Rules
                .Where(rule => RulesHelper.IsSharedNoTargetRule(rule, cacheSource))
                .OrderBy(rule => rule.RuleName, StringComparer.Ordinal)
                .ToList();

            if (sharedRules.Count == 0)
            {
                return;
            }

            var entries = new List<object>();

            foreach (var rule in sharedRules)
            {
                var effectiveTarget = RulesHelper.ResolveNoTargetRuleEffectiveTarget(rule, textualNotationSpecification.Rules, cacheSource);

                if (effectiveTarget == null)
                {
                    continue;
                }

                entries.Add(new { Rule = rule, TargetClass = (INamedElement)effectiveTarget });
            }

            if (entries.Count == 0)
            {
                return;
            }

            var unreachableRuleNames = QueryUnreachableRuleNames(textualNotationSpecification);

            var generatedBuilder = template(new { Entries = entries, Rules = sharedRules, AllRules = textualNotationSpecification.Rules, UnreachableRuleNames = unreachableRuleNames });
            generatedBuilder = this.CodeCleanup(generatedBuilder);

            await WriteAsync(generatedBuilder, outputDirectory, $"{RulesHelper.SharedBuilderClassName}.cs");
        }


        /// <summary>
        /// Generates the Textual Notation builder facade
        /// </summary>
        /// <param name="xmiReaderResult">the <see cref="XmiReaderResult"/> that contains the UML model to generate from</param>
        /// <param name="outputDirectory">The target <see cref="DirectoryInfo"/></param>
        /// <exception cref="ArgumentNullException">If one of the given parameters is null</exception>
        /// <returns>an awaitable <see cref="Task"/></returns>
        private Task GenerateBuilderFacade(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(xmiReaderResult);
            ArgumentNullException.ThrowIfNull(outputDirectory);
            return this.GenerateBuilderFacadeInternal(xmiReaderResult, outputDirectory);
        }

        /// <summary>
        /// Generates the Textual Notation builder facade
        /// </summary>
        /// <param name="xmiReaderResult">the <see cref="XmiReaderResult"/> that contains the UML model to generate from</param>
        /// <param name="outputDirectory">The target <see cref="DirectoryInfo"/></param>
        /// <returns>an awaitable <see cref="Task"/></returns>
        private async Task GenerateBuilderFacadeInternal(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            var template = this.Templates[BuilderFacadeTemplateName];

            var classes = xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(x => x.PackagedElement.OfType<IClass>())
                .Where(x => !x.IsAbstract)
                .ToList();
            
            var generatedFacade = template(classes);
            generatedFacade = this.CodeCleanup(generatedFacade);
            
            await WriteAsync(generatedFacade, outputDirectory, "TextualNotationBuilderFacade.cs");
        }
    }
}
