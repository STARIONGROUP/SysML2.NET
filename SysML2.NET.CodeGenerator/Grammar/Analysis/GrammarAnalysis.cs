// ------------------------------------------------------------------------------------------------
// <copyright file="GrammarAnalysis.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Analysis
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.CodeGenerator.Grammar.Model;

    /// <summary>
    /// The lookahead properties of a textual notation grammar: which rules can derive the empty
    /// string, the tokens each rule can start with and be followed by, the left-recursive rules, and
    /// every decision a parser has to take.
    /// </summary>
    public class GrammarAnalysis
    {
        /// <summary>
        /// The name of the rule a <c>[QualifiedName]</c> cross-reference parses.
        /// </summary>
        public const string QualifiedNameRuleName = "QualifiedName";

        /// <summary>
        /// The token that marks the end of the input.
        /// </summary>
        public const string EndOfInputToken = "EOF";

        /// <summary>
        /// The lexical rules a lexer delivers as one token (KerML 8.2.2).
        /// </summary>
        public static readonly IReadOnlySet<string> TokenRuleNames = new HashSet<string>
        {
            "NAME", "STRING_VALUE", "DECIMAL_VALUE", "EXPONENTIAL_VALUE", "REGULAR_COMMENT"
        };

        /// <summary>
        /// Initializes a new instance of the <see cref="GrammarAnalysis" /> class.
        /// </summary>
        /// <param name="specification">The grammar to analyse.</param>
        /// <param name="startRuleName">The name of the starting production.</param>
        /// <exception cref="ArgumentException">The grammar has no rule named <paramref name="startRuleName" />.</exception>
        private GrammarAnalysis(TextualNotationSpecification specification, string startRuleName)
        {
            this.RulesByName = specification.Rules.GroupBy(rule => rule.RuleName).ToDictionary(rules => rules.Key, rules => rules.First());

            if (!this.RulesByName.TryGetValue(startRuleName, out var startRule))
            {
                throw new ArgumentException($"No rule named '{startRuleName}' exists in this specification.", nameof(startRuleName));
            }

            this.StartRule = startRule;
        }

        /// <summary>
        /// Gets the starting production.
        /// </summary>
        public TextualNotationRule StartRule { get; }

        /// <summary>
        /// Gets the rules that can be reached from the starting production, in grammar order.
        /// </summary>
        public IReadOnlyList<TextualNotationRule> Rules { get; private set; }

        /// <summary>
        /// Gets the names referenced by a reachable rule for which the grammar holds no rule.
        /// </summary>
        public IReadOnlySet<string> UnresolvedRuleNames => this.Unresolved;

        /// <summary>
        /// Gets the names of the reachable rules that can derive themselves as their first symbol.
        /// </summary>
        public IReadOnlySet<string> LeftRecursiveRuleNames { get; private set; }

        /// <summary>
        /// Gets every decision of the reachable rules, in grammar order.
        /// </summary>
        public IReadOnlyList<GrammarDecision> Decisions => this.RecordedDecisions;

        /// <summary>
        /// Gets the rules of the grammar by name.
        /// </summary>
        private Dictionary<string, TextualNotationRule> RulesByName { get; }

        /// <summary>
        /// Gets the names of the rules that can derive the empty string.
        /// </summary>
        private HashSet<string> NullableRuleNames { get; } = [];

        /// <summary>
        /// Gets the tokens each rule can start with.
        /// </summary>
        private Dictionary<string, HashSet<string>> FirstSets { get; } = [];

        /// <summary>
        /// Gets the tokens that can follow each rule.
        /// </summary>
        private Dictionary<string, HashSet<string>> FollowSets { get; } = [];

        /// <summary>
        /// Gets the referenced names that resolve to no rule.
        /// </summary>
        private HashSet<string> Unresolved { get; } = [];

        /// <summary>
        /// Gets the decisions recorded so far.
        /// </summary>
        private List<GrammarDecision> RecordedDecisions { get; } = [];

        /// <summary>
        /// Analyses a grammar from its starting production.
        /// </summary>
        /// <param name="specification">The grammar to analyse.</param>
        /// <param name="startRuleName">The name of the starting production.</param>
        /// <returns>The analysis of the rules reachable from the starting production.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="specification" /> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The grammar has no rule named <paramref name="startRuleName" />.</exception>
        public static GrammarAnalysis Analyze(TextualNotationSpecification specification, string startRuleName)
        {
            if (specification == null)
            {
                throw new ArgumentNullException(nameof(specification));
            }

            var analysis = new GrammarAnalysis(specification, startRuleName);
            analysis.ComputeReachableRules();
            analysis.ComputeFirstSets();
            analysis.ComputeFollowSets();
            analysis.ComputeLeftRecursiveRules();

            foreach (var rule in analysis.Rules)
            {
                analysis.WalkRule(rule, true);
            }

            return analysis;
        }

        /// <summary>
        /// Queries whether a rule can derive the empty string.
        /// </summary>
        /// <param name="ruleName">The name of the rule.</param>
        /// <returns><c>true</c> when the rule can derive the empty string.</returns>
        public bool QueryIsNullable(string ruleName) => this.NullableRuleNames.Contains(ruleName);

        /// <summary>
        /// Queries the tokens a rule can start with.
        /// </summary>
        /// <param name="ruleName">The name of the rule.</param>
        /// <returns>The tokens, empty for a rule that is not reachable.</returns>
        public IReadOnlySet<string> QueryFirst(string ruleName) => this.FirstSets.TryGetValue(ruleName, out var first) ? first : new HashSet<string>();

        /// <summary>
        /// Queries the tokens that can follow a rule.
        /// </summary>
        /// <param name="ruleName">The name of the rule.</param>
        /// <returns>The tokens, empty for a rule that is not reachable.</returns>
        public IReadOnlySet<string> QueryFollow(string ruleName) => this.FollowSets.TryGetValue(ruleName, out var follow) ? follow : new HashSet<string>();

        /// <summary>
        /// Queries the tokens an element can start with, its suffix included.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="isNullable">Whether the element can derive the empty string.</param>
        /// <returns>The tokens.</returns>
        public IReadOnlySet<string> QueryFirst(RuleElement element, out bool isNullable)
        {
            var first = this.QueryFirstIgnoringSuffix(element, out isNullable);
            isNullable = isNullable || QueryIsOptional(element);
            return first;
        }

        /// <summary>
        /// Queries the tokens a sequence of elements can start with.
        /// </summary>
        /// <param name="elements">The elements.</param>
        /// <param name="startIndex">The index of the first element of the sequence.</param>
        /// <param name="isNullable">Whether the sequence can derive the empty string.</param>
        /// <returns>The tokens.</returns>
        public IReadOnlySet<string> QueryFirst(IReadOnlyList<RuleElement> elements, int startIndex, out bool isNullable)
        {
            var first = new HashSet<string>();
            isNullable = true;

            for (var elementIndex = startIndex; elementIndex < elements.Count; elementIndex++)
            {
                first.UnionWith(this.QueryFirst(elements[elementIndex], out var isElementNullable));

                if (!isElementNullable)
                {
                    isNullable = false;
                    break;
                }
            }

            return first;
        }

        /// <summary>
        /// Queries the name of the rule an element refers to.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The rule name, or <c>null</c> when the element is not a reference to a rule.</returns>
        public static string QueryReferencedRuleName(RuleElement element)
        {
            return element switch
            {
                NonTerminalElement nonTerminalElement when !TokenRuleNames.Contains(nonTerminalElement.Name) => nonTerminalElement.Name,
                ValueLiteralElement valueLiteralElement when valueLiteralElement.QueryIsQualifiedName() => QualifiedNameRuleName,
                _ => null
            };
        }

        /// <summary>
        /// Queries whether an element, or the value it assigns, carries the <c>?</c> or <c>*</c> suffix.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns><c>true</c> when the element may be absent.</returns>
        public static bool QueryIsOptional(RuleElement element) => element.IsOptional || element is AssignmentElement { Value.IsOptional: true };

        /// <summary>
        /// Queries whether an element, or the value it assigns, carries the <c>*</c> or <c>+</c> suffix.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns><c>true</c> when the element may be repeated.</returns>
        public static bool QueryIsCollection(RuleElement element) => element.IsCollection || element is AssignmentElement { Value.IsCollection: true };

        /// <summary>
        /// Spells a terminal as a token.
        /// </summary>
        /// <param name="terminal">The terminal text.</param>
        /// <returns>The token.</returns>
        public static string ToToken(string terminal) => $"'{terminal}'";

        /// <summary>
        /// Collects the rules reachable from the starting production.
        /// </summary>
        private void ComputeReachableRules()
        {
            var reachable = new HashSet<string>();
            var pending = new Stack<TextualNotationRule>();
            pending.Push(this.StartRule);

            while (pending.Count > 0)
            {
                var rule = pending.Pop();

                if (!reachable.Add(rule.RuleName))
                {
                    continue;
                }

                foreach (var referencedRuleName in rule.Alternatives.SelectMany(alternative => QueryReferencedRuleNames(alternative.Elements)))
                {
                    if (this.RulesByName.TryGetValue(referencedRuleName, out var referencedRule))
                    {
                        pending.Push(referencedRule);
                    }
                    else
                    {
                        this.Unresolved.Add(referencedRuleName);
                    }
                }
            }

            this.Rules = this.RulesByName.Values.Where(rule => reachable.Contains(rule.RuleName)).ToList();

            foreach (var rule in this.Rules)
            {
                this.FirstSets[rule.RuleName] = [];
                this.FollowSets[rule.RuleName] = [];
            }
        }

        /// <summary>
        /// Queries the names of the rules a sequence of elements refers to, at any depth.
        /// </summary>
        /// <param name="elements">The elements.</param>
        /// <returns>The rule names.</returns>
        private static IEnumerable<string> QueryReferencedRuleNames(IEnumerable<RuleElement> elements)
        {
            foreach (var element in elements)
            {
                switch (element)
                {
                    case AssignmentElement assignmentElement:
                        foreach (var referencedRuleName in QueryReferencedRuleNames([assignmentElement.Value]))
                        {
                            yield return referencedRuleName;
                        }

                        break;

                    case GroupElement groupElement:
                        foreach (var referencedRuleName in groupElement.Alternatives.SelectMany(alternative => QueryReferencedRuleNames(alternative.Elements)))
                        {
                            yield return referencedRuleName;
                        }

                        break;

                    default:
                        var ruleName = QueryReferencedRuleName(element);

                        if (ruleName != null)
                        {
                            yield return ruleName;
                        }

                        break;
                }
            }
        }

        /// <summary>
        /// Computes, to a fixed point, which rules are nullable and the tokens each rule starts with.
        /// </summary>
        private void ComputeFirstSets()
        {
            var hasChanged = true;

            while (hasChanged)
            {
                hasChanged = false;

                foreach (var rule in this.Rules)
                {
                    foreach (var alternative in rule.Alternatives)
                    {
                        var first = this.QueryFirst(alternative.Elements, 0, out var isNullable);
                        var firstSet = this.FirstSets[rule.RuleName];
                        var countBefore = firstSet.Count;
                        firstSet.UnionWith(first);

                        hasChanged |= firstSet.Count != countBefore;
                        hasChanged |= isNullable && this.NullableRuleNames.Add(rule.RuleName);
                    }
                }
            }
        }

        /// <summary>
        /// Computes, to a fixed point, the tokens that can follow each rule.
        /// </summary>
        private void ComputeFollowSets()
        {
            this.FollowSets[this.StartRule.RuleName].Add(EndOfInputToken);

            var hasChanged = true;

            while (hasChanged)
            {
                var sizeBefore = this.FollowSets.Values.Sum(follow => follow.Count);

                foreach (var rule in this.Rules)
                {
                    this.WalkRule(rule, false);
                }

                hasChanged = this.FollowSets.Values.Sum(follow => follow.Count) != sizeBefore;
            }
        }

        /// <summary>
        /// Collects the rules that can derive themselves as their first symbol.
        /// </summary>
        private void ComputeLeftRecursiveRules()
        {
            var leftmost = this.Rules.ToDictionary(
                rule => rule.RuleName,
                rule => rule.Alternatives.SelectMany(alternative => this.QueryLeftmostRuleNames(alternative.Elements)).ToHashSet());

            var leftRecursive = new HashSet<string>();

            foreach (var rule in this.Rules)
            {
                var visited = new HashSet<string>();
                var pending = new Stack<string>(leftmost[rule.RuleName]);

                while (pending.Count > 0)
                {
                    var ruleName = pending.Pop();

                    if (!visited.Add(ruleName) || !leftmost.TryGetValue(ruleName, out var next))
                    {
                        continue;
                    }

                    foreach (var nextRuleName in next)
                    {
                        pending.Push(nextRuleName);
                    }
                }

                if (visited.Contains(rule.RuleName))
                {
                    leftRecursive.Add(rule.RuleName);
                }
            }

            this.LeftRecursiveRuleNames = leftRecursive;
        }

        /// <summary>
        /// Queries the rules that can be the first symbol of a sequence of elements.
        /// </summary>
        /// <param name="elements">The elements.</param>
        /// <returns>The rule names.</returns>
        private IEnumerable<string> QueryLeftmostRuleNames(IReadOnlyList<RuleElement> elements)
        {
            foreach (var element in elements)
            {
                var core = element is AssignmentElement assignmentElement ? assignmentElement.Value : element;

                if (core is GroupElement groupElement)
                {
                    foreach (var ruleName in groupElement.Alternatives.SelectMany(alternative => this.QueryLeftmostRuleNames(alternative.Elements)))
                    {
                        yield return ruleName;
                    }
                }
                else
                {
                    var ruleName = QueryReferencedRuleName(core);

                    if (ruleName != null)
                    {
                        yield return ruleName;
                    }
                }

                this.QueryFirst(element, out var isNullable);

                if (!isNullable)
                {
                    yield break;
                }
            }
        }

        /// <summary>
        /// Queries the tokens an element can start with, disregarding its suffix.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="isNullable">Whether the element can derive the empty string.</param>
        /// <returns>The tokens.</returns>
        public IReadOnlySet<string> QueryFirstIgnoringSuffix(RuleElement element, out bool isNullable)
        {
            switch (element)
            {
                case TerminalElement terminalElement:
                    isNullable = false;
                    return new HashSet<string> { ToToken(terminalElement.Value) };

                case NonTerminalElement nonTerminalElement when TokenRuleNames.Contains(nonTerminalElement.Name):
                    isNullable = false;
                    return new HashSet<string> { nonTerminalElement.Name };

                case AssignmentElement assignmentElement:
                    return this.QueryFirstIgnoringSuffix(assignmentElement.Value, out isNullable);

                case GroupElement groupElement:
                    var first = new HashSet<string>();
                    isNullable = false;

                    foreach (var alternative in groupElement.Alternatives)
                    {
                        first.UnionWith(this.QueryFirst(alternative.Elements, 0, out var isAlternativeNullable));
                        isNullable |= isAlternativeNullable;
                    }

                    return first;
            }

            var ruleName = QueryReferencedRuleName(element);

            if (ruleName != null && this.FirstSets.TryGetValue(ruleName, out var ruleFirst))
            {
                isNullable = this.NullableRuleNames.Contains(ruleName);
                return ruleFirst;
            }

            isNullable = true;
            return new HashSet<string>();
        }

        /// <summary>
        /// Walks a rule, extending the follow sets and optionally recording its decisions.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <param name="recordDecisions">Whether to record the decisions of the rule.</param>
        private void WalkRule(TextualNotationRule rule, bool recordDecisions)
        {
            this.WalkAlternatives(rule, rule.Alternatives, this.FollowSets[rule.RuleName], string.Empty, GrammarDecisionKind.RuleAlternatives, recordDecisions);
        }

        /// <summary>
        /// Walks the alternatives of a rule or group.
        /// </summary>
        /// <param name="rule">The rule the alternatives belong to.</param>
        /// <param name="alternatives">The alternatives.</param>
        /// <param name="follow">The tokens that can follow the alternatives.</param>
        /// <param name="path">The position of the alternatives inside the rule.</param>
        /// <param name="kind">The kind of decision the alternatives form.</param>
        /// <param name="recordDecisions">Whether to record decisions.</param>
        private void WalkAlternatives(TextualNotationRule rule, IReadOnlyList<Alternatives> alternatives, IReadOnlySet<string> follow, string path, GrammarDecisionKind kind, bool recordDecisions)
        {
            if (recordDecisions && alternatives.Count > 1)
            {
                var predictSets = alternatives.Select(alternative =>
                {
                    var predict = new HashSet<string>(this.QueryFirst(alternative.Elements, 0, out var isNullable));

                    if (isNullable)
                    {
                        predict.UnionWith(follow);
                    }

                    return (IReadOnlySet<string>)predict;
                }).ToList();

                this.RecordDecision(rule, kind, path, predictSets);
            }

            for (var alternativeIndex = 0; alternativeIndex < alternatives.Count; alternativeIndex++)
            {
                var elements = alternatives[alternativeIndex].Elements;
                var alternativePath = string.IsNullOrWhiteSpace(path) ? $"{alternativeIndex + 1}" : $"{path}/{alternativeIndex + 1}";

                for (var elementIndex = 0; elementIndex < elements.Count; elementIndex++)
                {
                    var rest = new HashSet<string>(this.QueryFirst(elements, elementIndex + 1, out var isRestNullable));

                    if (isRestNullable)
                    {
                        rest.UnionWith(follow);
                    }

                    this.WalkElement(rule, elements[elementIndex], rest, $"{alternativePath}.{elementIndex + 1}", recordDecisions);
                }
            }
        }

        /// <summary>
        /// Walks one element of a rule.
        /// </summary>
        /// <param name="rule">The rule the element belongs to.</param>
        /// <param name="element">The element.</param>
        /// <param name="rest">The tokens that can follow the element once it is left.</param>
        /// <param name="path">The position of the element inside the rule.</param>
        /// <param name="recordDecisions">Whether to record decisions.</param>
        private void WalkElement(TextualNotationRule rule, RuleElement element, HashSet<string> rest, string path, bool recordDecisions)
        {
            var first = this.QueryFirstIgnoringSuffix(element, out _);

            var isCollection = QueryIsCollection(element);

            if (recordDecisions && (isCollection || QueryIsOptional(element)))
            {
                var kind = isCollection ? GrammarDecisionKind.Repetition : GrammarDecisionKind.Optional;
                this.RecordDecision(rule, kind, path, [first, rest]);
            }

            var follow = rest;

            if (isCollection)
            {
                follow = [..rest, ..first];
            }

            var core = element is AssignmentElement assignmentElement ? assignmentElement.Value : element;

            if (core is GroupElement groupElement)
            {
                this.WalkAlternatives(rule, groupElement.Alternatives, follow, path, GrammarDecisionKind.GroupAlternatives, recordDecisions);
                return;
            }

            var ruleName = QueryReferencedRuleName(core);

            if (ruleName != null && this.FollowSets.TryGetValue(ruleName, out var ruleFollow))
            {
                ruleFollow.UnionWith(follow);
            }
        }

        /// <summary>
        /// Records a decision with the tokens that select more than one of its choices.
        /// </summary>
        /// <param name="rule">The rule the decision belongs to.</param>
        /// <param name="kind">The kind of decision.</param>
        /// <param name="path">The position of the decision inside the rule.</param>
        /// <param name="predictSets">The tokens that select each choice.</param>
        private void RecordDecision(TextualNotationRule rule, GrammarDecisionKind kind, string path, IReadOnlyList<IReadOnlySet<string>> predictSets)
        {
            var conflictTokens = predictSets
                .SelectMany(predict => predict)
                .GroupBy(token => token)
                .Where(tokens => tokens.Count() > 1)
                .Select(tokens => tokens.Key)
                .ToHashSet();

            this.RecordedDecisions.Add(new GrammarDecision
            {
                Rule = rule,
                Kind = kind,
                Path = path,
                PredictSets = predictSets.Select(predict => (IReadOnlySet<string>)new HashSet<string>(predict)).ToList(),
                ConflictTokens = conflictTokens
            });
        }
    }
}
