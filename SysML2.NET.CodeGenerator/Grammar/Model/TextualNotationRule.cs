// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationRule.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Model
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Describe the content of a rule 
    /// </summary>
    public class TextualNotationRule
    {
        /// <summary>
        /// Get or set rule's name
        /// </summary>
        public string RuleName { get; set; }

        /// <summary>
        /// Gets or set the name of the KerML Element that the rule target
        /// </summary>
        public string TargetElementName { get; set; }

        /// <summary>
        /// Gets the effective target name for this rule: <see cref="TargetElementName" /> when
        /// explicitly declared, or <see cref="RuleName" /> as a fallback.
        /// </summary>
        public string EffectiveTarget => this.TargetElementName ?? GrammarCombiner.QuerySourceRuleName(this.RuleName);
        
        /// <summary>
        /// Gets or set an optional <see cref="RuleParameter"/> 
        /// </summary>
        public RuleParameter Parameter { get; set; }
        
        /// <summary>
        /// Gets or sets the raw string that declares the rule
        /// </summary>
        public string RawRule { get; set; }

        /// <summary>
        /// Gets or the collection of <see cref="Alternatives"/> defined by the rule
        /// </summary>
        public List<Alternatives> Alternatives { get; } = [];
        
        /// <summary>
        /// Asserts that the current Rule acts has a dispatcher or not. A dispatcher needs to have index access to access element into a collection.
        /// </summary>
        public bool IsDispatcherRule => this.ComputeIsDispatcherRule();

        /// <summary>
        /// Asserts that the rule described assignment of multiple collection
        /// </summary>
        public bool IsMultiCollectionAssignment => this.ComputeIsMultiCollectionAssigment();

        /// <summary>
        /// Gets names of property that a multicollection assignment defines
        /// </summary>
        /// <returns>The collection of property names</returns>
        public IReadOnlyCollection<string> QueryMultiCollectionPropertiesName()
        {
            if (!this.IsMultiCollectionAssignment)
            {
                return Enumerable.Empty<string>().ToList();
            }
            
            var assignments = this.Alternatives.SelectMany(x => x.Elements).OfType<AssignmentElement>();
            return assignments.Where(x => x.Operator == "+=").DistinctBy(x => x.Property).Select(x => x.Property).ToList();
        }

        /// <summary>
        /// Computes the value of the <see cref="IsMultiCollectionAssignment"/> 
        /// </summary>
        /// <returns>The result of the assertion computation</returns>
        private bool ComputeIsMultiCollectionAssigment()
        {
            if (this.Alternatives.Count == 1)
            {
                return false;
            }

            var assignments = this.Alternatives.SelectMany(x => x.Elements).OfType<AssignmentElement>();
            return assignments.Where(x => x.Operator == "+=").DistinctBy(x => x.Property).Count() > 1;
        }

        /// <summary>
        /// Computes the assertion that the <see cref="TextualNotationRule"/> is a dispatcher or not
        /// </summary>
        /// <returns>The result of the assertion computation</returns>
        private bool ComputeIsDispatcherRule()
        {
            return this.Alternatives.Count > 1 && this.Alternatives.Any(x => x.Elements.OfType<AssignmentElement>().Any(a => a.Operator == "+="))
                   || this.Alternatives.Count == 1 && this.Alternatives[0].Elements.Count == 1 && this.Alternatives[0].Elements[0] is AssignmentElement { Operator: "+="};
        }

        /// <summary>
        /// Gets the <see cref="AssignmentElement"/> that requires a dispatcher
        /// </summary>
        /// <returns>The <see cref="AssignmentElement"/></returns>
        public AssignmentElement GetAssignmentElementNeedingDispatcher()
        {
            if (!this.IsDispatcherRule)
            {
                return null;
            }

            if (this.Alternatives.Count == 1)
            {
                return this.Alternatives[0].Elements[0] as AssignmentElement;
            }

            return this.Alternatives.SelectMany(x => x.Elements).OfType<AssignmentElement>().FirstOrDefault(x => x.Operator == "+=");
        }

        /// <summary>
        /// Recursively resolves the collection property names (properties used with the <c>+=</c> operator)
        /// that this rule and any referenced NonTerminal rules ultimately consume.
        /// </summary>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <returns>A distinct set of collection property names (e.g., <c>{"ownedRelationship"}</c>)</returns>
        public IReadOnlyCollection<string> QueryCollectionPropertyNames(IReadOnlyList<TextualNotationRule> allRules)
        {
            var result = new HashSet<string>();
            var visited = new HashSet<string>();
            CollectCollectionPropertyNames(this, allRules, result, visited);
            return result;
        }

        /// <summary>
        /// Recursively collects collection property names from a rule and its referenced NonTerminal rules
        /// </summary>
        /// <param name="rule">The rule to inspect</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="result">The accumulated set of property names</param>
        /// <param name="visited">Set of already-visited rule names to prevent infinite recursion</param>
        private static void CollectCollectionPropertyNames(TextualNotationRule rule, IReadOnlyList<TextualNotationRule> allRules, HashSet<string> result, HashSet<string> visited)
        {
            if (!visited.Add(rule.RuleName))
            {
                return;
            }

            foreach (var alternative in rule.Alternatives)
            {
                CollectCollectionPropertyNamesFromElements(alternative.Elements, allRules, result, visited);
            }
        }

        /// <summary>
        /// Recursively collects collection property names from a list of <see cref="RuleElement"/>
        /// </summary>
        /// <param name="elements">The elements to inspect</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="result">The accumulated set of property names</param>
        /// <param name="visited">Set of already-visited rule names to prevent infinite recursion</param>
        private static void CollectCollectionPropertyNamesFromElements(IEnumerable<RuleElement> elements, IReadOnlyList<TextualNotationRule> allRules, HashSet<string> result, HashSet<string> visited)
        {
            foreach (var element in elements)
            {
                switch (element)
                {
                    case AssignmentElement { Operator: "+=" } assignmentElement:
                        result.Add(assignmentElement.Property);
                        break;
                    case NonTerminalElement nonTerminalElement:
                        var referencedRule = allRules.SingleOrDefault(x => x.RuleName == nonTerminalElement.Name);
                        if (referencedRule != null)
                        {
                            CollectCollectionPropertyNames(referencedRule, allRules, result, visited);
                        }

                        break;
                    case GroupElement groupElement:
                        foreach (var groupAlternative in groupElement.Alternatives)
                        {
                            CollectCollectionPropertyNamesFromElements(groupAlternative.Elements, allRules, result, visited);
                        }

                        break;
                }
            }
        }

        /// <summary>
        /// Recursively resolves all property names (both scalar <c>=</c> and collection <c>+=</c> assignments)
        /// that this rule and any referenced NonTerminal rules consume.
        /// </summary>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <returns>A distinct set of property names referenced by this rule tree</returns>
        public IReadOnlyCollection<string> QueryAllReferencedPropertyNames(IReadOnlyList<TextualNotationRule> allRules)
        {
            var result = new HashSet<string>();
            var visited = new HashSet<string>();
            CollectAllReferencedPropertyNames(this, allRules, result, visited);
            return result;
        }

        /// <summary>
        /// Queries the names of the properties of the matched element that this rule sets to <c>false</c>,
        /// as in <c>{ isUnique = false } 'nonunique'</c>, in its own body or in that of a rule it refers to.
        /// </summary>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <returns>The distinct property names, in the order of the grammar</returns>
        public IReadOnlyList<string> QueryPropertyNamesPinnedToFalse(IReadOnlyList<TextualNotationRule> allRules)
        {
            return
            [
                ..QueryOwnElements(this.Alternatives, allRules, [this.RuleName])
                    .OfType<NonParsingAssignmentElement>()
                    .Where(assignment => assignment.Operator == "=" && string.Equals(assignment.Value, "false", StringComparison.OrdinalIgnoreCase))
                    .Select(assignment => assignment.PropertyName)
                    .Distinct(StringComparer.Ordinal)
            ];
        }

        /// <summary>
        /// Queries the elements that apply to the matched element itself: through groups and rule references, not through assigned values.
        /// </summary>
        /// <param name="alternatives">The alternatives to inspect</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="visited">The names of the rules already visited, which prevents infinite recursion</param>
        /// <returns>The elements, in the order of the grammar</returns>
        private static IEnumerable<RuleElement> QueryOwnElements(IEnumerable<Alternatives> alternatives, IReadOnlyList<TextualNotationRule> allRules, HashSet<string> visited)
        {
            return alternatives
                .SelectMany(alternative => alternative.Elements)
                .SelectMany(element => element switch
                {
                    GroupElement groupElement => QueryOwnElements(groupElement.Alternatives, allRules, visited),
                    NonTerminalElement nonTerminalElement when visited.Add(nonTerminalElement.Name) =>
                        QueryOwnElements(allRules.SingleOrDefault(rule => rule.RuleName == nonTerminalElement.Name)?.Alternatives ?? [], allRules, visited),
                    _ => [element]
                });
        }

        /// <summary>
        /// Recursively collects all property names from a rule and its referenced NonTerminal rules
        /// </summary>
        /// <param name="rule">The rule to inspect</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="result">The accumulated set of property names</param>
        /// <param name="visited">Set of already-visited rule names to prevent infinite recursion</param>
        private static void CollectAllReferencedPropertyNames(TextualNotationRule rule, IReadOnlyList<TextualNotationRule> allRules, HashSet<string> result, HashSet<string> visited)
        {
            if (!visited.Add(rule.RuleName))
            {
                return;
            }

            foreach (var alternative in rule.Alternatives)
            {
                CollectAllReferencedPropertyNamesFromElements(alternative.Elements, allRules, result, visited);
            }
        }

        /// <summary>
        /// Recursively collects all property names from a list of <see cref="RuleElement"/>
        /// </summary>
        /// <param name="elements">The elements to inspect</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="result">The accumulated set of property names</param>
        /// <param name="visited">Set of already-visited rule names to prevent infinite recursion</param>
        private static void CollectAllReferencedPropertyNamesFromElements(IEnumerable<RuleElement> elements, IReadOnlyList<TextualNotationRule> allRules, HashSet<string> result, HashSet<string> visited)
        {
            foreach (var element in elements)
            {
                switch (element)
                {
                    case AssignmentElement assignmentElement:
                        result.Add(assignmentElement.Property);

                        if (assignmentElement.Value is NonTerminalElement valueNonTerminal)
                        {
                            var valueRule = allRules.SingleOrDefault(x => x.RuleName == valueNonTerminal.Name);

                            if (valueRule != null)
                            {
                                CollectAllReferencedPropertyNames(valueRule, allRules, result, visited);
                            }
                        }

                        break;
                    case NonTerminalElement nonTerminalElement:
                        var referencedRule = allRules.SingleOrDefault(x => x.RuleName == nonTerminalElement.Name);

                        if (referencedRule != null)
                        {
                            CollectAllReferencedPropertyNames(referencedRule, allRules, result, visited);
                        }

                        break;
                    case GroupElement groupElement:
                        foreach (var groupAlternative in groupElement.Alternatives)
                        {
                            CollectAllReferencedPropertyNamesFromElements(groupAlternative.Elements, allRules, result, visited);
                        }

                        break;
                }
            }
        }

        /// <summary>
        /// Recursively collects the <c>+=</c> <see cref="AssignmentElement"/> items targeting
        /// <paramref name="propertyName"/> declared by this rule and any transitively-referenced
        /// NonTerminal rules. Used by the generator to resolve the runtime type(s) an optional
        /// non-terminal reference will consume from the named cursor, so the caller can emit a
        /// type-strict <c>cursor.Current is T</c> guard.
        /// </summary>
        /// <param name="propertyName">The property name whose <c>+=</c> consumptions are collected</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <returns>The collected <c>+=</c> <see cref="AssignmentElement"/> items</returns>
        public IReadOnlyList<AssignmentElement> QueryAllReferencedCollectionAssignments(string propertyName, IReadOnlyList<TextualNotationRule> allRules)
        {
            var result = new List<AssignmentElement>();
            var visited = new HashSet<string>();
            CollectAllReferencedCollectionAssignments(this, propertyName, allRules, result, visited);
            return result;
        }

        /// <summary>
        /// Recursively collects <c>+=</c> <see cref="AssignmentElement"/> items targeting
        /// <paramref name="propertyName"/> from a rule and its referenced NonTerminal rules.
        /// </summary>
        /// <param name="rule">The rule to inspect</param>
        /// <param name="propertyName">The property name to match</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="result">The accumulated list of <c>+=</c> assignments</param>
        /// <param name="visited">Set of already-visited rule names to prevent infinite recursion</param>
        private static void CollectAllReferencedCollectionAssignments(TextualNotationRule rule, string propertyName, IReadOnlyList<TextualNotationRule> allRules, List<AssignmentElement> result, HashSet<string> visited)
        {
            if (!visited.Add(rule.RuleName))
            {
                return;
            }

            foreach (var alternative in rule.Alternatives)
            {
                CollectAllReferencedCollectionAssignmentsFromElements(alternative.Elements, propertyName, allRules, result, visited);
            }
        }

        /// <summary>
        /// Recursively collects <c>+=</c> <see cref="AssignmentElement"/> items targeting
        /// <paramref name="propertyName"/> from a list of <see cref="RuleElement"/>.
        /// </summary>
        /// <param name="elements">The elements to inspect</param>
        /// <param name="propertyName">The property name to match</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="result">The accumulated list of <c>+=</c> assignments</param>
        /// <param name="visited">Set of already-visited rule names to prevent infinite recursion</param>
        private static void CollectAllReferencedCollectionAssignmentsFromElements(IEnumerable<RuleElement> elements, string propertyName, IReadOnlyList<TextualNotationRule> allRules, List<AssignmentElement> result, HashSet<string> visited)
        {
            foreach (var element in elements)
            {
                switch (element)
                {
                    case AssignmentElement { Operator: "+=" } assignmentElement
                        when string.Equals(assignmentElement.Property, propertyName, StringComparison.OrdinalIgnoreCase):
                        result.Add(assignmentElement);
                        break;

                    case NonTerminalElement nonTerminalElement:
                        var referencedRule = allRules.SingleOrDefault(x => x.RuleName == nonTerminalElement.Name);

                        if (referencedRule != null)
                        {
                            CollectAllReferencedCollectionAssignments(referencedRule, propertyName, allRules, result, visited);
                        }

                        break;

                    case GroupElement groupElement:
                        foreach (var groupAlternative in groupElement.Alternatives)
                        {
                            CollectAllReferencedCollectionAssignmentsFromElements(groupAlternative.Elements, propertyName, allRules, result, visited);
                        }

                        break;
                }
            }
        }

        /// <summary>
        /// Recursively resolves the names of all rules transitively reachable from this rule via
        /// NonTerminal references, including this rule itself.
        /// </summary>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <returns>The set of reachable rule names</returns>
        public IReadOnlySet<string> QueryReachableRuleNames(IReadOnlyList<TextualNotationRule> allRules)
        {
            var visited = new HashSet<string>();
            CollectReachableRuleNames(this, allRules, visited);
            return visited;
        }

        /// <summary>
        /// Recursively collects the names of rules reachable from <paramref name="rule"/>
        /// </summary>
        /// <param name="rule">The rule to inspect</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="visited">The accumulated set of reachable rule names</param>
        private static void CollectReachableRuleNames(TextualNotationRule rule, IReadOnlyList<TextualNotationRule> allRules, HashSet<string> visited)
        {
            if (!visited.Add(rule.RuleName))
            {
                return;
            }

            foreach (var alternative in rule.Alternatives)
            {
                CollectReachableRuleNamesFromElements(alternative.Elements, allRules, visited);
            }
        }

        /// <summary>
        /// Recursively collects reachable rule names from a list of <see cref="RuleElement"/>
        /// </summary>
        /// <param name="elements">The elements to inspect</param>
        /// <param name="allRules">All available rules for resolving NonTerminal references</param>
        /// <param name="visited">The accumulated set of reachable rule names</param>
        private static void CollectReachableRuleNamesFromElements(IEnumerable<RuleElement> elements, IReadOnlyList<TextualNotationRule> allRules, HashSet<string> visited)
        {
            foreach (var element in elements)
            {
                switch (element)
                {
                    case AssignmentElement { Value: NonTerminalElement valueNonTerminal }:
                        var valueRule = allRules.SingleOrDefault(x => x.RuleName == valueNonTerminal.Name);

                        if (valueRule != null)
                        {
                            CollectReachableRuleNames(valueRule, allRules, visited);
                        }

                        break;

                    case AssignmentElement { Value: GroupElement valueGroupElement }:
                        foreach (var valueGroupAlternative in valueGroupElement.Alternatives)
                        {
                            CollectReachableRuleNamesFromElements(valueGroupAlternative.Elements, allRules, visited);
                        }

                        break;

                    case NonTerminalElement nonTerminalElement:
                        var referencedRule = allRules.SingleOrDefault(x => x.RuleName == nonTerminalElement.Name);

                        if (referencedRule != null)
                        {
                            CollectReachableRuleNames(referencedRule, allRules, visited);
                        }

                        break;

                    case GroupElement groupElement:
                        foreach (var groupAlternative in groupElement.Alternatives)
                        {
                            CollectReachableRuleNamesFromElements(groupAlternative.Elements, allRules, visited);
                        }

                        break;
                }
            }
        }
    }
}
