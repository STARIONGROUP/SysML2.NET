// ------------------------------------------------------------------------------------------------
// <copyright file="ParserEmitter.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Parsing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security;
    using System.Text;

    using SysML2.NET.CodeGenerator.Grammar.Analysis;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    /// <summary>
    /// Emits the methods of a recursive-descent parser from a textual notation grammar: one method per
    /// rule, with one token of lookahead where that decides and a trial of the alternatives where it does not.
    /// </summary>
    public class ParserEmitter
    {
        /// <summary>
        /// The name of the starting production of the grammars (KerML 8.2.1).
        /// </summary>
        public const string StartRuleName = "RootNamespace";

        /// <summary>
        /// The rules the parser base parses by hand, since the grammar states them left-recursively or
        /// leaves their operator precedence to prose.
        /// </summary>
        public static readonly IReadOnlySet<string> HandCodedRuleNames = new HashSet<string>
        {
            GrammarAnalysis.QualifiedNameRuleName,
            "OwnedExpression",
            "PrimaryExpression",
            "NonFeatureChainPrimaryExpression",
            "SequenceExpressionList",
            "ImportDeclaration",
            "MembershipImport",
            "NamespaceImport"
        };

        /// <summary>
        /// The rules the parser base declares as abstract, since its hand-coded rules call them.
        /// </summary>
        public static readonly IReadOnlySet<string> BaseDeclaredRuleNames = new HashSet<string>
        {
            StartRuleName,
            "ConditionalExpression",
            "ExtentExpression",
            "BaseExpression",
            "SequenceExpression",
            "ArgumentMember",
            "ArgumentExpressionMember",
            "MetadataArgumentMember",
            "TypeReferenceMember",
            "TypeResultMember",
            "EmptyResultMember",
            "OwnedExpressionMember",
            "SequenceExpressionListMember",
            "BodyArgumentMember",
            "FunctionReferenceArgumentMember",
            "InstantiatedTypeMember",
            "ArgumentList",
            "FeatureChainMember",
            "FilterPackageMember"
        };

        /// <summary>
        /// The token kinds of the lexer by the name of the lexical rule or analysis token they stand for.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> TokenKinds = new Dictionary<string, string>
        {
            ["NAME"] = "TokenKind.Name",
            ["STRING_VALUE"] = "TokenKind.StringValue",
            ["DECIMAL_VALUE"] = "TokenKind.DecimalValue",
            ["EXPONENTIAL_VALUE"] = "TokenKind.ExponentialValue",
            ["REGULAR_COMMENT"] = "TokenKind.RegularComment",
            [GrammarAnalysis.EndOfInputToken] = "TokenKind.EndOfInput"
        };

        /// <summary>
        /// Initializes a new instance of the <see cref="ParserEmitter" /> class.
        /// </summary>
        /// <param name="analysis">The analysis of the grammar.</param>
        /// <param name="metaclassNames">The names of the metaclasses of the abstract syntax.</param>
        private ParserEmitter(GrammarAnalysis analysis, IReadOnlySet<string> metaclassNames)
        {
            this.Analysis = analysis;
            this.MetaclassNames = metaclassNames;
            this.RulesByName = analysis.Rules.ToDictionary(rule => rule.RuleName);

            this.Decisions = analysis.Decisions
                .Where(decision => decision.Kind == GrammarDecisionKind.Repetition)
                .ToDictionary(decision => (decision.Rule.RuleName, decision.Path));
        }

        /// <summary>
        /// Gets the methods of the parser, ordered by name.
        /// </summary>
        public IReadOnlyList<ParserMethod> Methods => this.EmittedMethods;

        /// <summary>
        /// Gets the token sets the methods predict with.
        /// </summary>
        public IReadOnlyList<ParserTokenSet> TokenSets => this.EmittedTokenSets;

        /// <summary>
        /// Gets the analysis of the grammar.
        /// </summary>
        private GrammarAnalysis Analysis { get; }

        /// <summary>
        /// Gets the names of the metaclasses of the abstract syntax.
        /// </summary>
        private IReadOnlySet<string> MetaclassNames { get; }

        /// <summary>
        /// Gets the reachable rules of the grammar by name.
        /// </summary>
        private Dictionary<string, TextualNotationRule> RulesByName { get; }

        /// <summary>
        /// Gets the repetitions of the grammar by rule name and position inside the rule.
        /// </summary>
        private Dictionary<(string Rule, string Path), GrammarDecision> Decisions { get; }

        /// <summary>
        /// Gets the names of the group methods emitted so far.
        /// </summary>
        private HashSet<string> EmittedGroups { get; } = [];

        /// <summary>
        /// Gets the methods emitted so far.
        /// </summary>
        private List<ParserMethod> EmittedMethods { get; } = [];

        /// <summary>
        /// Gets the token sets emitted so far.
        /// </summary>
        private List<ParserTokenSet> EmittedTokenSets { get; } = [];

        /// <summary>
        /// Gets the names of the emitted token sets by their content.
        /// </summary>
        private Dictionary<string, string> TokenSetNames { get; } = [];

        /// <summary>
        /// Emits the parser of a grammar.
        /// </summary>
        /// <param name="specification">The grammar.</param>
        /// <param name="metaclassNames">The names of the metaclasses of the abstract syntax.</param>
        /// <returns>The emitter, holding the methods and token sets of the parser.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The grammar has no starting production.</exception>
        /// <exception cref="InvalidOperationException">The grammar has a rule the emitter cannot turn into a method.</exception>
        public static ParserEmitter Emit(TextualNotationSpecification specification, IReadOnlySet<string> metaclassNames)
        {
            ArgumentNullException.ThrowIfNull(specification);
            ArgumentNullException.ThrowIfNull(metaclassNames);

            var emitter = new ParserEmitter(GrammarAnalysis.Analyze(specification, StartRuleName), metaclassNames);
            var rules = emitter.QueryGeneratedRules();

            emitter.VerifyNoLeftRecursion(rules);
            emitter.VerifyTargets(rules);

            foreach (var rule in rules.OrderBy(rule => rule.RuleName, StringComparer.Ordinal))
            {
                emitter.EmitRule(rule);
            }

            return emitter;
        }

        /// <summary>
        /// Queries whether a rule name is that of a lexical rule.
        /// </summary>
        /// <param name="ruleName">The rule name.</param>
        /// <returns><c>true</c> when the lexer recognizes the rule.</returns>
        private static bool QueryIsTokenRule(string ruleName) => GrammarAnalysis.TokenRuleNames.Contains(ruleName);

        /// <summary>
        /// Queries whether a rule consists of a qualified name that refers to an element.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <returns><c>true</c> when the rule is a single <c>[QualifiedName]</c>.</returns>
        private static bool QueryIsReferenceRule(TextualNotationRule rule)
        {
            return rule.Alternatives is [{ Elements: [ValueLiteralElement { Suffix: null } literal] }] && literal.QueryIsQualifiedName();
        }

        /// <summary>
        /// Writes a string as a C# string literal.
        /// </summary>
        /// <param name="value">The string.</param>
        /// <returns>The literal.</returns>
        private static string ToLiteral(string value) => $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

        /// <summary>
        /// Renders elements of a rule in the notation of the grammar.
        /// </summary>
        /// <param name="alternatives">The alternatives to render.</param>
        /// <returns>The rendered text.</returns>
        private static string Render(IEnumerable<Alternatives> alternatives)
        {
            return string.Join(" | ", alternatives.Select(alternative => string.Join(" ", alternative.Elements.Select(Render))));
        }

        /// <summary>
        /// Renders one element of a rule in the notation of the grammar.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The rendered text.</returns>
        private static string Render(RuleElement element)
        {
            return element switch
            {
                TerminalElement terminal => $"'{terminal.Value}'{terminal.Suffix}",
                NonTerminalElement nonTerminal => $"{nonTerminal.Name}{nonTerminal.Suffix}",
                ValueLiteralElement literal => $"{literal.Value}{literal.Suffix}",
                GroupElement group => $"( {Render(group.Alternatives)} ){group.Suffix}",
                AssignmentElement assignment => $"{assignment.Property} {assignment.Operator} {assignment.Prefix}{Render(assignment.Value)}{assignment.Suffix}",
                NonParsingAssignmentElement nonParsing => $"{{ {nonParsing.PropertyName} {nonParsing.Operator} {nonParsing.Value} }}",
                _ => throw new InvalidOperationException($"The element {element.GetType().Name} cannot be rendered.")
            };
        }

        /// <summary>
        /// Queries the rules that become methods: those reachable from the starting production and
        /// from the rules the parser base calls, not passing through a hand-coded rule.
        /// </summary>
        /// <returns>The rules.</returns>
        private List<TextualNotationRule> QueryGeneratedRules()
        {
            var missing = BaseDeclaredRuleNames.Concat(HandCodedRuleNames).Where(name => !this.RulesByName.ContainsKey(name)).ToList();

            if (missing.Count != 0)
            {
                throw new InvalidOperationException($"The grammar has no rule named {string.Join(", ", missing)}.");
            }

            var generated = new Dictionary<string, TextualNotationRule>();
            var pending = new Stack<string>(BaseDeclaredRuleNames);

            while (pending.Count > 0)
            {
                var rule = this.RulesByName[pending.Pop()];

                if (!generated.TryAdd(rule.RuleName, rule))
                {
                    continue;
                }

                foreach (var referenced in rule.Alternatives.SelectMany(alternative => this.QueryReferencedRules(alternative.Elements)))
                {
                    pending.Push(referenced.RuleName);
                }
            }

            return [..generated.Values];
        }

        /// <summary>
        /// Queries the rules that elements refer to and that become methods.
        /// </summary>
        /// <param name="elements">The elements.</param>
        /// <returns>The rules.</returns>
        private IEnumerable<TextualNotationRule> QueryReferencedRules(IEnumerable<RuleElement> elements)
        {
            return elements.SelectMany(element => element switch
            {
                AssignmentElement assignment => this.QueryReferencedRules([assignment.Value]),
                GroupElement group => group.Alternatives.SelectMany(alternative => this.QueryReferencedRules(alternative.Elements)),
                NonTerminalElement nonTerminal when this.QueryIsGenerated(nonTerminal.Name) => [this.RulesByName[nonTerminal.Name]],
                _ => Enumerable.Empty<TextualNotationRule>()
            });
        }

        /// <summary>
        /// Queries whether a rule becomes a method of the generated parser.
        /// </summary>
        /// <param name="ruleName">The rule name.</param>
        /// <returns><c>true</c> when the rule is neither lexical, hand-coded nor a mere qualified name.</returns>
        private bool QueryIsGenerated(string ruleName)
        {
            if (QueryIsTokenRule(ruleName) || HandCodedRuleNames.Contains(ruleName))
            {
                return false;
            }

            if (!this.RulesByName.TryGetValue(ruleName, out var rule))
            {
                throw new InvalidOperationException($"The grammar has no rule named {ruleName}.");
            }

            return !QueryIsReferenceRule(rule);
        }

        /// <summary>
        /// Verifies that every generated rule that assigns properties states a target that is a metaclass.
        /// </summary>
        /// <param name="rules">The generated rules.</param>
        /// <exception cref="InvalidOperationException">When a rule assigns properties of an unknown target.</exception>
        private void VerifyTargets(IReadOnlyList<TextualNotationRule> rules)
        {
            var untyped = rules
                .Where(rule => !this.MetaclassNames.Contains(rule.EffectiveTarget))
                .Where(rule => !string.IsNullOrWhiteSpace(rule.TargetElementName))
                .Where(rule => rule.Alternatives.Any(alternative => QueryAssigns(alternative.Elements)))
                .Select(rule => $"{rule.RuleName} : {rule.TargetElementName}")
                .ToList();

            if (untyped.Count != 0)
            {
                throw new InvalidOperationException($"The rules {string.Join(", ", untyped)} assign properties of a target that is not a metaclass.");
            }
        }

        /// <summary>
        /// Verifies that no rule that becomes a method can call itself before reading a token.
        /// </summary>
        /// <param name="rules">The rules that become methods.</param>
        /// <exception cref="InvalidOperationException">A rule is left-recursive.</exception>
        private void VerifyNoLeftRecursion(IReadOnlyList<TextualNotationRule> rules)
        {
            var leftmost = rules.ToDictionary(
                rule => rule.RuleName,
                rule => rule.Alternatives.SelectMany(alternative => this.QueryLeftmostRules(alternative.Elements)).Select(leftmostRule => leftmostRule.RuleName).ToHashSet());

            var leftRecursive = rules
                .Select(rule => rule.RuleName)
                .Where(ruleName =>
                {
                    var reached = new HashSet<string>();
                    var pending = new Stack<string>(leftmost[ruleName]);

                    while (pending.Count > 0)
                    {
                        var next = pending.Pop();

                        if (reached.Add(next))
                        {
                            foreach (var further in leftmost[next])
                            {
                                pending.Push(further);
                            }
                        }
                    }

                    return reached.Contains(ruleName);
                })
                .ToList();

            if (leftRecursive.Count != 0)
            {
                throw new InvalidOperationException($"The rules {string.Join(", ", leftRecursive)} are left-recursive and have to be hand-coded.");
            }
        }

        /// <summary>
        /// Queries the generated rules a sequence of elements can call before reading a token.
        /// </summary>
        /// <param name="elements">The elements.</param>
        /// <returns>The rules.</returns>
        private IEnumerable<TextualNotationRule> QueryLeftmostRules(IReadOnlyList<RuleElement> elements)
        {
            foreach (var element in elements)
            {
                var leftmost = element switch
                {
                    AssignmentElement { Value: GroupElement valueGroup } => valueGroup.Alternatives.SelectMany(alternative => this.QueryLeftmostRules(alternative.Elements)),
                    GroupElement group => group.Alternatives.SelectMany(alternative => this.QueryLeftmostRules(alternative.Elements)),
                    _ => this.QueryReferencedRules([element])
                };

                foreach (var rule in leftmost)
                {
                    yield return rule;
                }

                this.Analysis.QueryFirst(element, out var isNullable);

                if (!isNullable)
                {
                    yield break;
                }
            }
        }

        /// <summary>
        /// Emits the method of a rule and the methods of its parts.
        /// </summary>
        /// <param name="rule">The rule.</param>
        private void EmitRule(TextualNotationRule rule)
        {
            var name = $"Parse{rule.RuleName}";
            var refinement = this.MetaclassNames.Contains(rule.EffectiveTarget) ? $"this.Refine(node, {ToLiteral(rule.EffectiveTarget)});" : null;

            this.EmittedMethods.Add(new ParserMethod
            {
                Name = name,
                Modifiers = BaseDeclaredRuleNames.Contains(rule.RuleName) ? "protected override" : "private",
                Summary = $"Parses the production <c>{rule.RuleName}</c>.",
                Production = SecurityElement.Escape($"{rule.RuleName}{(rule.TargetElementName == null ? string.Empty : $" : {rule.TargetElementName}")} = {Render(rule.Alternatives)}"),
                Body = WrapAttempt(refinement, this.EmitAlternatives(rule, name, rule.Alternatives, string.Empty))
            });
        }

        /// <summary>
        /// Writes the statements of a method that tries one expression and restores the state when it fails.
        /// </summary>
        /// <param name="preamble">The statement that precedes the attempt, or <c>null</c>.</param>
        /// <param name="expression">The expression to try.</param>
        /// <returns>The statements.</returns>
        private static string WrapAttempt(string preamble, string expression)
        {
            var body = new StringBuilder();

            body.AppendLine("var mark = this.Mark(node);");

            if (preamble != null)
            {
                body.AppendLine(preamble);
            }

            body.AppendLine();
            body.AppendLine($"if ({expression})");
            body.AppendLine("{");
            body.AppendLine("return true;");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine("this.Reset(mark, node);");
            body.AppendLine("return false;");

            return body.ToString();
        }

        /// <summary>
        /// Emits what parses the alternatives of a rule or group and then calls the continuation <c>next</c>.
        /// </summary>
        /// <param name="rule">The rule the alternatives are part of.</param>
        /// <param name="name">The name the methods of the alternatives start with.</param>
        /// <param name="alternatives">The alternatives.</param>
        /// <param name="path">The position of the alternatives inside the rule, as the grammar analysis writes it.</param>
        /// <returns>The expression that parses the alternatives.</returns>
        private string EmitAlternatives(TextualNotationRule rule, string name, IReadOnlyList<Alternatives> alternatives, string path)
        {
            string QueryPath(int index) => string.IsNullOrWhiteSpace(path) ? $"{index + 1}" : $"{path}/{index + 1}";

            if (alternatives.Count == 1)
            {
                return this.EmitSequence(rule, $"{name}_1", alternatives[0].Elements, 0, QueryPath(0));
            }

            var body = new StringBuilder();

            body.AppendLine("var mark = this.Mark(node);");
            body.AppendLine();

            for (var index = 0; index < alternatives.Count; index++)
            {
                var first = this.Analysis.QueryFirst(alternatives[index].Elements, 0, out var isNullable);
                var expression = this.EmitSequence(rule, $"{name}_{index + 1}", alternatives[index].Elements, 0, QueryPath(index));

                body.AppendLine(isNullable ? $"if ({expression})" : $"if (this.Predict({this.QueryTokenSetName(first)}) && {expression})");
                body.AppendLine("{");
                body.AppendLine("return true;");
                body.AppendLine("}");
                body.AppendLine();
                body.AppendLine("this.Reset(mark, node);");
                body.AppendLine();
            }

            body.AppendLine("return false;");

            this.AddPartMethod(rule, $"{name}_Choice", body.ToString());

            return $"this.{name}_Choice(node, next)";
        }

        /// <summary>
        /// Emits what parses the elements of a sequence from a given one on and then calls the continuation <c>next</c>.
        /// </summary>
        /// <param name="rule">The rule the sequence is part of.</param>
        /// <param name="name">The name the methods of the sequence start with.</param>
        /// <param name="elements">The elements of the sequence.</param>
        /// <param name="index">The position of the first element to parse.</param>
        /// <param name="path">The position of the sequence inside the rule, as the grammar analysis writes it.</param>
        /// <returns>The expression that parses the elements.</returns>
        private string EmitSequence(TextualNotationRule rule, string name, IReadOnlyList<RuleElement> elements, int index, string path)
        {
            if (index == elements.Count)
            {
                return "next()";
            }

            var element = elements[index];
            var elementName = $"{name}_{index + 1}";
            var elementPath = $"{path}.{index + 1}";

            if (element is not NonParsingAssignmentElement && (GrammarAnalysis.QueryIsOptional(element) || GrammarAnalysis.QueryIsCollection(element)))
            {
                this.EmitRepeatable(rule, name, elements, index, path);
                return $"this.{elementName}(node, next)";
            }

            if (this.TryEmitAtom(rule, element, out var atom))
            {
                return $"{atom} && {this.EmitSequence(rule, name, elements, index + 1, path)}";
            }

            return this.EmitCall(rule, $"{elementName}_Group", element, elementPath, this.EmitContinuation(rule, name, elements, index + 1, path));
        }

        /// <summary>
        /// Emits the continuation that parses the elements of a sequence from a given one on.
        /// </summary>
        /// <param name="rule">The rule the sequence is part of.</param>
        /// <param name="name">The name the methods of the sequence start with.</param>
        /// <param name="elements">The elements of the sequence.</param>
        /// <param name="index">The position of the first element the continuation parses.</param>
        /// <param name="path">The position of the sequence inside the rule, as the grammar analysis writes it.</param>
        /// <returns>The expression of the continuation.</returns>
        private string EmitContinuation(TextualNotationRule rule, string name, IReadOnlyList<RuleElement> elements, int index, string path)
        {
            return index == elements.Count ? "next" : $"() => {this.EmitRest(rule, name, elements, index, path)}";
        }

        /// <summary>
        /// Emits a method that parses the elements of a sequence from a given one on and restores the
        /// state when they do not match.
        /// </summary>
        /// <param name="rule">The rule the sequence is part of.</param>
        /// <param name="name">The name the methods of the sequence start with.</param>
        /// <param name="elements">The elements of the sequence.</param>
        /// <param name="index">The position of the first element the method parses.</param>
        /// <param name="path">The position of the sequence inside the rule, as the grammar analysis writes it.</param>
        /// <returns>The expression that calls the method.</returns>
        private string EmitRest(TextualNotationRule rule, string name, IReadOnlyList<RuleElement> elements, int index, string path)
        {
            if (index == elements.Count)
            {
                return "next()";
            }

            var element = elements[index];
            var expression = this.EmitSequence(rule, name, elements, index, path);

            if (element is NonParsingAssignmentElement || !(GrammarAnalysis.QueryIsOptional(element) || GrammarAnalysis.QueryIsCollection(element)))
            {
                this.AddPartMethod(rule, $"{name}_{index + 1}", WrapAttempt(null, expression));
            }

            return $"this.{name}_{index + 1}(node, next)";
        }

        /// <summary>
        /// Emits the method of an element with a suffix: it parses the element as often as the suffix
        /// admits, then the rest of the sequence, and gives back what it took when the rest does not follow.
        /// </summary>
        /// <param name="rule">The rule the sequence is part of.</param>
        /// <param name="name">The name the methods of the sequence start with.</param>
        /// <param name="elements">The elements of the sequence.</param>
        /// <param name="index">The position of the element.</param>
        /// <param name="path">The position of the sequence inside the rule, as the grammar analysis writes it.</param>
        /// <exception cref="InvalidOperationException">The grammar analysis holds no decision for a repetition.</exception>
        private void EmitRepeatable(TextualNotationRule rule, string name, IReadOnlyList<RuleElement> elements, int index, string path)
        {
            var element = elements[index];
            var elementName = $"{name}_{index + 1}";
            var elementPath = $"{path}.{index + 1}";
            var isOptional = GrammarAnalysis.QueryIsOptional(element);
            var isCollection = GrammarAnalysis.QueryIsCollection(element);
            var rest = this.EmitRest(rule, name, elements, index + 1, path);
            var first = this.Analysis.QueryFirstIgnoringSuffix(element, out var isNullable);
            var prediction = isNullable || first.Count == 0 ? string.Empty : $"this.Predict({this.QueryTokenSetName(first)}) && ";

            if (!isCollection)
            {
                this.AddPartMethod(rule, elementName, WrapOption(prediction + this.EmitOnce(rule, elementName, element, elementPath, $"() => this.Position > mark.Position && {rest}", rest), rest));
                return;
            }

            var repetitionName = isOptional ? elementName : $"{elementName}_More";
            var repetition = $"this.{repetitionName}(node, next)";

            if (!isOptional)
            {
                this.AddPartMethod(rule, elementName, WrapAttempt(null, this.EmitOnce(rule, elementName, element, elementPath, $"() => {repetition}", repetition)));
            }

            this.Decisions.TryGetValue((rule.RuleName, elementPath), out var decision);

            if (decision is { IsDecidableWithOneToken: true })
            {
                var follow = this.QueryTokenSetName(decision.PredictSets.SelectMany(tokens => tokens).ToHashSet());
                var iteration = this.EmitOnce(rule, elementName, element, elementPath, $"() => this.Position > iteration.Position && this.Predict({follow})", $"this.Predict({follow})");

                this.AddPartMethod(rule, repetitionName, WrapLoop(prediction, iteration, rest));
                return;
            }

            if (decision == null)
            {
                throw new InvalidOperationException($"The grammar analysis has no decision for the repetition {elementPath} of the rule {rule.RuleName}.");
            }

            var admitted = this.QueryTokenSetName(decision.PredictSets.SelectMany(tokens => tokens).ToHashSet());
            var committed = this.EmitOnce(rule, elementName, element, elementPath, $"() => this.Position > iteration.Position && this.Predict({admitted})", $"this.Predict({admitted})");

            this.AddPartMethod(rule, repetitionName, WrapReturningLoop(prediction, committed, rest));
        }

        /// <summary>
        /// Writes the statements of a method that tries an element and, when that fails, what follows without it.
        /// </summary>
        /// <param name="attempt">The expression that parses the element and what follows it.</param>
        /// <param name="rest">The expression that parses what follows.</param>
        /// <returns>The statements.</returns>
        private static string WrapOption(string attempt, string rest)
        {
            var body = new StringBuilder();

            body.AppendLine("var mark = this.Mark(node);");
            body.AppendLine();
            body.AppendLine($"if ({attempt})");
            body.AppendLine("{");
            body.AppendLine("return true;");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine("this.Reset(mark, node);");
            body.AppendLine();
            body.AppendLine($"if ({rest})");
            body.AppendLine("{");
            body.AppendLine("return true;");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine("this.Reset(mark, node);");
            body.AppendLine("return false;");

            return body.ToString();
        }

        /// <summary>
        /// Writes the statements of a method that repeats an element for as long as one token decides
        /// that another one follows, then parses what follows the repetition.
        /// </summary>
        /// <param name="prediction">The condition under which another element follows, ending in <c>&amp;&amp;</c>, or empty.</param>
        /// <param name="iteration">The expression that parses one element.</param>
        /// <param name="rest">The expression that parses what follows the repetition.</param>
        /// <returns>The statements.</returns>
        private static string WrapLoop(string prediction, string iteration, string rest)
        {
            var body = new StringBuilder();

            body.AppendLine("var mark = this.Mark(node);");
            body.AppendLine();
            body.AppendLine(string.IsNullOrWhiteSpace(prediction) ? "while (true)" : $"while ({prediction[..^4]})");
            body.AppendLine("{");
            body.AppendLine("var iteration = this.Mark(node);");
            body.AppendLine();
            body.AppendLine($"if (!({iteration}))");
            body.AppendLine("{");
            body.AppendLine("this.Reset(iteration, node);");
            body.AppendLine("break;");
            body.AppendLine("}");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine($"if ({rest})");
            body.AppendLine("{");
            body.AppendLine("return true;");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine("this.Reset(mark, node);");
            body.AppendLine("return false;");

            return body.ToString();
        }

        /// <summary>
        /// Writes the statements of a method that repeats an element for as long as it matches, then
        /// parses what follows the repetition, giving elements back one at a time until that succeeds.
        /// </summary>
        /// <param name="prediction">The condition under which another element can follow, ending in <c>&amp;&amp;</c>, or empty.</param>
        /// <param name="iteration">The expression that parses one element.</param>
        /// <param name="rest">The expression that parses what follows the repetition.</param>
        /// <returns>The statements.</returns>
        private static string WrapReturningLoop(string prediction, string iteration, string rest)
        {
            var body = new StringBuilder();

            body.AppendLine("var states = new List<ParserMark>();");
            body.AppendLine();
            body.AppendLine(string.IsNullOrWhiteSpace(prediction) ? "while (true)" : $"while ({prediction[..^4]})");
            body.AppendLine("{");
            body.AppendLine("var iteration = this.Mark(node);");
            body.AppendLine();
            body.AppendLine($"if (!({iteration}))");
            body.AppendLine("{");
            body.AppendLine("this.Reset(iteration, node);");
            body.AppendLine("break;");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine("states.Add(iteration);");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine("states.Add(this.Mark(node));");
            body.AppendLine();
            body.AppendLine("for (var kept = states.Count - 1; kept >= 0; kept--)");
            body.AppendLine("{");
            body.AppendLine("this.Reset(states[kept], node);");
            body.AppendLine();
            body.AppendLine($"if ({rest})");
            body.AppendLine("{");
            body.AppendLine("return true;");
            body.AppendLine("}");
            body.AppendLine("}");
            body.AppendLine();
            body.AppendLine("this.Reset(states[0], node);");
            body.AppendLine("return false;");

            return body.ToString();
        }

        /// <summary>
        /// Emits the expression that parses an element once, disregarding its suffix, and then continues.
        /// </summary>
        /// <param name="rule">The rule the element is part of.</param>
        /// <param name="name">The name the methods of the element start with.</param>
        /// <param name="element">The element.</param>
        /// <param name="path">The position of the element inside the rule, as the grammar analysis writes it.</param>
        /// <param name="continuation">The continuation to pass when the element calls a rule.</param>
        /// <param name="rest">The expression to evaluate after the element when it calls no rule.</param>
        /// <returns>The expression.</returns>
        private string EmitOnce(TextualNotationRule rule, string name, RuleElement element, string path, string continuation, string rest)
        {
            return this.TryEmitAtom(rule, element, out var atom) ? $"{atom} && {rest}" : this.EmitCall(rule, $"{name}_Group", element, path, continuation);
        }

        /// <summary>
        /// Emits the expression of an element that is matched without calling a rule.
        /// </summary>
        /// <param name="rule">The rule the element is part of.</param>
        /// <param name="element">The element.</param>
        /// <param name="atom">The expression, of type <see cref="bool" />.</param>
        /// <returns><c>true</c> when the element calls no rule.</returns>
        private bool TryEmitAtom(TextualNotationRule rule, RuleElement element, out string atom)
        {
            atom = element switch
            {
                TerminalElement terminal => $"this.Match({ToLiteral(terminal.Value)})",
                NonTerminalElement nonTerminal when QueryIsTokenRule(nonTerminal.Name) => $"this.MatchToken({TokenKinds[nonTerminal.Name]})",
                NonTerminalElement { Name: GrammarAnalysis.QualifiedNameRuleName } => "this.ParseQualifiedName(node)",
                NonParsingAssignmentElement nonParsing => $"this.AssignValue(node, {ToLiteral(nonParsing.PropertyName)}, {ToBoolean(nonParsing.Operator == "+=")}, {ToValue(nonParsing.Value)})",
                AssignmentElement assignment => this.QueryAssignmentAtom(assignment),
                _ => null
            };

            return atom != null;
        }

        /// <summary>
        /// Queries the expression of an assignment whose value is matched without calling a rule.
        /// </summary>
        /// <param name="assignment">The assignment.</param>
        /// <returns>The expression, or <c>null</c> when the value calls a rule.</returns>
        private string QueryAssignmentAtom(AssignmentElement assignment)
        {
            var target = $"node, {ToLiteral(assignment.Property)}, {ToBoolean(assignment.Operator == "+=")}";
            var isConjugated = ToBoolean(assignment.Prefix == "~");

            return assignment.Value switch
            {
                TerminalElement terminal => $"this.AssignTerminal({target}, {ToLiteral(terminal.Value)}, {ToBoolean(assignment.Operator == "?=")})",
                ValueLiteralElement literal when literal.QueryIsQualifiedName() => $"this.AssignReference({target}, {isConjugated}, null)",
                NonTerminalElement { Name: GrammarAnalysis.QualifiedNameRuleName } => $"this.AssignReference({target}, {isConjugated}, null)",
                NonTerminalElement nonTerminal when QueryIsTokenRule(nonTerminal.Name) => $"this.AssignToken({target}, {TokenKinds[nonTerminal.Name]})",
                NonTerminalElement nonTerminal when QueryIsReferenceRule(this.RulesByName[nonTerminal.Name]) => $"this.AssignReference({target}, {isConjugated}, {this.QueryMetaclassLiteral(nonTerminal.Name)})",
                _ => null
            };
        }

        /// <summary>
        /// Queries the literal of the metaclass a rule synthesizes.
        /// </summary>
        /// <param name="ruleName">The name of the rule.</param>
        /// <returns>The literal, or <c>null</c> as text when the rule synthesizes no metaclass.</returns>
        private string QueryMetaclassLiteral(string ruleName)
        {
            var target = this.RulesByName[ruleName].EffectiveTarget;

            return this.MetaclassNames.Contains(target) ? ToLiteral(target) : "null";
        }

        /// <summary>
        /// Emits the expression of an element that calls a rule or parses a group, passing a continuation.
        /// </summary>
        /// <param name="rule">The rule the element is part of.</param>
        /// <param name="name">The name the methods of a group start with.</param>
        /// <param name="element">The element.</param>
        /// <param name="path">The position of the element inside the rule, as the grammar analysis writes it.</param>
        /// <param name="continuation">The continuation.</param>
        /// <returns>The expression, of type <see cref="bool" />.</returns>
        private string EmitCall(TextualNotationRule rule, string name, RuleElement element, string path, string continuation)
        {
            switch (element)
            {
                case NonTerminalElement { IsCollection: true } nonTerminal when HandCodedRuleNames.Contains(nonTerminal.Name) || this.QueryIsGenerated(nonTerminal.Name):
                    return $"this.ParseRepeated(node, this.Parse{nonTerminal.Name}, {continuation})";

                case NonTerminalElement nonTerminal when HandCodedRuleNames.Contains(nonTerminal.Name) || this.QueryIsGenerated(nonTerminal.Name):
                    return $"this.Parse{nonTerminal.Name}(node, {continuation})";

                case GroupElement group:
                    return this.EmitGroup(rule, name, group, path, "node", continuation);

                case AssignmentElement { Value: NonTerminalElement nonTerminal } assignment:
                    var target = $"node, {ToLiteral(assignment.Property)}, {ToBoolean(assignment.Operator == "+=")}";
                    var metaclass = this.QueryMetaclassLiteral(nonTerminal.Name);

                    if (metaclass != "null")
                    {
                        return $"this.AssignRule({target}, {metaclass}, static (parser, child, then) => parser.Parse{nonTerminal.Name}(child, then), {continuation})";
                    }

                    if (this.RulesByName[nonTerminal.Name].Alternatives.Any(alternative => QueryAssigns(alternative.Elements)))
                    {
                        throw new InvalidOperationException($"The rule {nonTerminal.Name} is assigned as a value by {rule.RuleName}, but synthesizes no metaclass and assigns properties.");
                    }

                    return $"this.AssignText({target}, {ToBoolean(assignment.Operator == "?=")}, static (parser, then) => parser.Parse{nonTerminal.Name}(null, then), {continuation})";

                case AssignmentElement { Value: GroupElement group } assignment:
                    var groupTarget = $"node, {ToLiteral(assignment.Property)}, {ToBoolean(assignment.Operator == "+=")}";

                    return group.Alternatives.All(alternative => alternative.Elements.All(groupElement => groupElement is TerminalElement))
                        ? $"this.AssignText({groupTarget}, {ToBoolean(assignment.Operator == "?=")}, static (parser, then) => {this.EmitGroup(rule, name, group, path, "null", "then").Replace("this.", "parser.")}, {continuation})"
                        : $"this.AssignRule({groupTarget}, null, static (parser, child, then) => {this.EmitGroup(rule, name, group, path, "child", "then").Replace("this.", "parser.")}, {continuation})";

                default:
                    throw new InvalidOperationException($"The rule {rule.RuleName} has an element the parser cannot be generated for: {Render(element)}.");
            }
        }

        /// <summary>
        /// Emits the method of a group and the expression that calls it.
        /// </summary>
        /// <param name="rule">The rule the group is part of.</param>
        /// <param name="name">The name of the method.</param>
        /// <param name="group">The group.</param>
        /// <param name="path">The position of the group inside the rule, as the grammar analysis writes it.</param>
        /// <param name="node">The expression of the element the group assigns to.</param>
        /// <param name="continuation">The continuation.</param>
        /// <returns>The expression, of type <see cref="bool" />.</returns>
        private string EmitGroup(TextualNotationRule rule, string name, GroupElement group, string path, string node, string continuation)
        {
            if (this.EmittedGroups.Add(name))
            {
                this.AddPartMethod(rule, name, WrapAttempt(null, this.EmitAlternatives(rule, name, group.Alternatives, path)));
            }

            return $"this.{name}({node}, {continuation})";
        }

        /// <summary>
        /// Queries whether elements assign a property, at any depth.
        /// </summary>
        /// <param name="elements">The elements.</param>
        /// <returns><c>true</c> when an assignment is among the elements.</returns>
        private static bool QueryAssigns(IEnumerable<RuleElement> elements)
        {
            return elements.Any(element => element switch
            {
                AssignmentElement or NonParsingAssignmentElement => true,
                GroupElement group => group.Alternatives.Any(alternative => QueryAssigns(alternative.Elements)),
                _ => false
            });
        }

        /// <summary>
        /// Writes a value as a C# <see cref="bool" /> literal.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The literal.</returns>
        private static string ToBoolean(bool value) => value ? "true" : "false";

        /// <summary>
        /// Writes the value of a non-parsing assignment as a C# expression.
        /// </summary>
        /// <param name="value">The value as the grammar writes it.</param>
        /// <returns>The expression.</returns>
        private static string ToValue(string value)
        {
            return value switch
            {
                "true" or "false" => value,
                _ when value.StartsWith('\'') => ToLiteral(value.Trim('\'')),
                _ => $"new SyntaxPropertyReference({ToLiteral(value)})"
            };
        }

        /// <summary>
        /// Adds the method of a part of a rule.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <param name="name">The name of the method.</param>
        /// <param name="body">The statements of the method.</param>
        private void AddPartMethod(TextualNotationRule rule, string name, string body)
        {
            this.EmittedMethods.Add(new ParserMethod
            {
                Name = name,
                Modifiers = "private",
                Summary = $"Parses a part of the production <c>{rule.RuleName}</c>.",
                Body = body.TrimEnd()
            });
        }

        /// <summary>
        /// Queries the name of the field that holds a token set, declaring the set on first use.
        /// </summary>
        /// <param name="tokens">The tokens of the set, as the analysis names them.</param>
        /// <returns>The name of the field.</returns>
        private string QueryTokenSetName(IReadOnlySet<string> tokens)
        {
            var ordered = tokens.OrderBy(token => token, StringComparer.Ordinal).ToList();
            var key = string.Join(" ", ordered);

            if (this.TokenSetNames.TryGetValue(key, out var name))
            {
                return name;
            }

            name = $"First{this.TokenSetNames.Count + 1}";
            this.TokenSetNames.Add(key, name);

            var kinds = ordered.Where(TokenKinds.ContainsKey).Select(token => TokenKinds[token]);
            var terminals = ordered.Where(token => !TokenKinds.ContainsKey(token)).Select(token => ToLiteral(token[1..^1]));

            this.EmittedTokenSets.Add(new ParserTokenSet
            {
                Name = name,
                Arguments = string.Join(", ", new[] { $"[{string.Join(", ", kinds)}]" }.Concat(terminals))
            });

            return name;
        }
    }
}
