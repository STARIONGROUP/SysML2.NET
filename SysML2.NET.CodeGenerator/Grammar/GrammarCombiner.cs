// -------------------------------------------------------------------------------------------------
// <copyright file="GrammarCombiner.cs" company="Starion Group S.A.">
//
//   Copyright 2022-2026 Starion Group S.A.
//
//   Licensed under the Apache License, Version 2.0 (the "License");
//   you may not use this file except in compliance with the License.
//   You may obtain a copy of the License at
//
//       http://www.apache.org/licenses/LICENSE-2.0
//
//   Unless required by applicable law or agreed to in writing, software
//   distributed under the License is distributed on an "AS IS" BASIS,
//   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//   See the License for the specific language governing permissions and
//   limitations under the License.
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    /// <summary>
    /// Combines the SysML and the KerML textual notation grammars into the one specification the builders are generated from.
    /// </summary>
    public static class GrammarCombiner
    {
        /// <summary>
        /// The prefix of the name of a KerML rule that is kept beside a SysML rule of the same name.
        /// </summary>
        public const string KerMLVariantPrefix = "KerML";

        /// <summary>
        /// The prefix, in the name of a builder method, of a rule that is kept beside a KerML variant.
        /// </summary>
        public const string SysMLPrefix = "SysML";

        /// <summary>
        /// Combines the two grammars: every SysML rule, every KerML rule that no SysML rule replaces, and a variant of each
        /// KerML rule that differs from the SysML rule of its name or leads to one that does.
        /// </summary>
        /// <param name="sysml">The SysML grammar.</param>
        /// <param name="kerml">The KerML grammar.</param>
        /// <param name="kermlVariants">A second reading of the KerML grammar, the rules of which are renamed in place where they become variants.</param>
        /// <returns>The combined specification.</returns>
        /// <exception cref="InvalidOperationException">A rule of either grammar has a name that starts with <see cref="KerMLVariantPrefix" />.</exception>
        public static TextualNotationSpecification Combine(TextualNotationSpecification sysml, TextualNotationSpecification kerml, TextualNotationSpecification kermlVariants)
        {
            if (sysml.Rules.Concat(kerml.Rules).FirstOrDefault(rule => rule.RuleName.StartsWith(KerMLVariantPrefix, StringComparison.Ordinal)) is { } clashingRule)
            {
                throw new InvalidOperationException($"The rule {clashingRule.RuleName} has the name of a KerML variant.");
            }

            var sysmlRules = sysml.Rules.ToDictionary(rule => rule.RuleName);
            var references = kerml.Rules.ToDictionary(rule => rule.RuleName, rule => QueryNonTerminals(rule.Alternatives).Select(nonTerminal => nonTerminal.Name).ToHashSet());

            var variants = kerml.Rules
                .Where(rule => !rule.RuleName.IsAllUpperSnake() && sysmlRules.TryGetValue(rule.RuleName, out var replacement) && QuerySignature(replacement) != QuerySignature(rule))
                .Select(rule => rule.RuleName)
                .ToHashSet();

            for (var isGrowing = true; isGrowing;)
            {
                var dependents = kerml.Rules
                    .Where(rule => !variants.Contains(rule.RuleName) && references[rule.RuleName].Overlaps(variants))
                    .Select(rule => rule.RuleName)
                    .ToList();

                isGrowing = dependents.Count != 0;
                variants.UnionWith(dependents);
            }

            var combined = new TextualNotationSpecification();
            combined.Rules.AddRange(sysml.Rules);
            combined.Rules.AddRange(kerml.Rules.Where(rule => !sysmlRules.ContainsKey(rule.RuleName)));

            foreach (var rule in kermlVariants.Rules.Where(rule => variants.Contains(rule.RuleName)))
            {
                foreach (var nonTerminal in QueryNonTerminals(rule.Alternatives).Where(nonTerminal => variants.Contains(nonTerminal.Name)))
                {
                    nonTerminal.Name = KerMLVariantPrefix + nonTerminal.Name;
                }

                rule.RuleName = KerMLVariantPrefix + rule.RuleName;
                combined.Rules.Add(rule);
            }

            return combined;
        }

        /// <summary>
        /// Queries the name a rule has in its grammar.
        /// </summary>
        /// <param name="ruleName">The name of the rule in the combined specification.</param>
        /// <returns>The name without the prefix of a KerML variant.</returns>
        public static string QuerySourceRuleName(string ruleName)
        {
            return ruleName != null && ruleName.StartsWith(KerMLVariantPrefix, StringComparison.Ordinal) ? ruleName[KerMLVariantPrefix.Length..] : ruleName;
        }

        /// <summary>
        /// Queries the name of the method that builds a rule.
        /// </summary>
        /// <param name="ruleName">The name of the rule in the combined specification.</param>
        /// <param name="rules">The rules of the combined specification.</param>
        /// <returns>The name of the method, which states the language when each language has a method of its own.</returns>
        public static string QueryBuilderMethodName(string ruleName, IReadOnlyCollection<TextualNotationRule> rules)
        {
            return HasKerMLVariant(ruleName, rules) ? $"Build{SysMLPrefix}{ruleName}" : $"Build{ruleName}";
        }

        /// <summary>
        /// Queries whether a rule is kept beside a KerML variant.
        /// </summary>
        /// <param name="ruleName">The name of the rule in the combined specification.</param>
        /// <param name="rules">The rules to look for the variant in.</param>
        /// <returns><c>true</c> when the rules contain the KerML variant.</returns>
        public static bool HasKerMLVariant(string ruleName, IEnumerable<TextualNotationRule> rules)
        {
            return rules.Any(rule => rule.RuleName == KerMLVariantPrefix + ruleName);
        }

        /// <summary>
        /// Queries the text two rules of one name are compared by.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <returns>The declaration of the rule without white space.</returns>
        private static string QuerySignature(TextualNotationRule rule)
        {
            return $"{rule.TargetElementName}|{string.Concat(rule.RawRule.Where(character => !char.IsWhiteSpace(character)))}";
        }

        /// <summary>
        /// Queries every reference to a rule in a list of alternatives, nested ones included.
        /// </summary>
        /// <param name="alternatives">The alternatives.</param>
        /// <returns>The references.</returns>
        private static IEnumerable<NonTerminalElement> QueryNonTerminals(IEnumerable<Alternatives> alternatives)
        {
            return alternatives.SelectMany(alternative => alternative.Elements).SelectMany(QueryNonTerminals);
        }

        /// <summary>
        /// Queries every reference to a rule in an element of a rule, nested ones included.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The references.</returns>
        private static IEnumerable<NonTerminalElement> QueryNonTerminals(RuleElement element)
        {
            return element switch
            {
                NonTerminalElement nonTerminal => [nonTerminal],
                AssignmentElement { Value: not null } assignment => QueryNonTerminals(assignment.Value),
                GroupElement group => QueryNonTerminals(group.Alternatives),
                _ => []
            };
        }
    }
}
