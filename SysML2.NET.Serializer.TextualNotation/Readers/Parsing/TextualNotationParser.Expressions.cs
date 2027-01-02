// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationParser.Expressions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    using System;
    using System.Collections.Generic;

    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;

    /// <summary>
    /// The hand-coded parsing of the expression productions that are left-recursive in the grammar,
    /// grouped by the operator precedence of KerML 8.2.5.8.1, Table 6.
    /// </summary>
    public abstract partial class TextualNotationParser
    {
        /// <summary>
        /// The level at which a conditional expression is admitted.
        /// </summary>
        private const int LowestLevel = 0;

        /// <summary>
        /// The level of the classification operators.
        /// </summary>
        private const int ClassificationLevel = 7;

        /// <summary>
        /// The level of the exponentiation operators, which group to the right.
        /// </summary>
        private const int ExponentiationLevel = 12;

        /// <summary>
        /// The level of the unary operators.
        /// </summary>
        private const int UnaryLevel = 13;

        /// <summary>
        /// The name of the list property that holds owned relationships.
        /// </summary>
        private const string OwnedRelationship = "ownedRelationship";

        /// <summary>
        /// The name of the property that holds the operator of an operator expression.
        /// </summary>
        private const string Operator = "operator";

        /// <summary>
        /// The binary operators by level, from the lowest precedence to the highest.
        /// </summary>
        private static readonly TokenSet[] BinaryOperators =
        [
            new([]),
            new([], "??"),
            new([], "implies"),
            new([], "|", "or"),
            new([], "xor"),
            new([], "&", "and"),
            new([], "==", "!=", "===", "!=="),
            new([], "istype", "hastype", "@", "as"),
            new([], "<", ">", "<=", ">="),
            new([], ".."),
            new([], "+", "-"),
            new([], "*", "/", "%"),
            new([], "^", "**")
        ];

        /// <summary>
        /// The operators whose second operand is evaluated only when needed.
        /// </summary>
        private static readonly TokenSet ConditionalOperators = new([], "??", "implies", "or", "and");

        /// <summary>
        /// The unary operators.
        /// </summary>
        private static readonly TokenSet UnaryOperators = new([], "+", "-", "~", "not");

        /// <summary>
        /// The operators that test or cast the metaclass of an element.
        /// </summary>
        private static readonly TokenSet MetaclassificationOperators = new([], "@@", "meta");

        /// <summary>
        /// The tokens that continue a primary expression.
        /// </summary>
        private static readonly TokenSet PrimarySuffixes = new([], "[", "#", ".?", ".", "->");

        /// <summary>
        /// Gets or sets the level the next expression is parsed at, set by the operator it is an operand of.
        /// </summary>
        private int PendingLevel { get; set; }

        /// <summary>
        /// Parses the production <c>ConditionalExpression</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseConditionalExpression(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>ExtentExpression</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseExtentExpression(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>BaseExpression</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseBaseExpression(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>SequenceExpression</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseSequenceExpression(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>ArgumentMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseArgumentMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>ArgumentExpressionMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseArgumentExpressionMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>MetadataArgumentMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseMetadataArgumentMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>TypeReferenceMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseTypeReferenceMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>TypeResultMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseTypeResultMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>EmptyResultMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseEmptyResultMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>OwnedExpressionMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseOwnedExpressionMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>SequenceExpressionListMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseSequenceExpressionListMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>BodyArgumentMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseBodyArgumentMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>FunctionReferenceArgumentMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseFunctionReferenceArgumentMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>InstantiatedTypeMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseInstantiatedTypeMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>ArgumentList</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseArgumentList(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>FeatureChainMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseFeatureChainMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>OwnedExpression</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected bool ParseOwnedExpression(SyntaxNode node, Func<bool> next)
        {
            var level = this.PendingLevel;
            this.PendingLevel = LowestLevel;

            return this.Complete(node, this.Position, this.ParseOperatorExpression(level), next);
        }

        /// <summary>
        /// Parses the production <c>PrimaryExpression</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected bool ParsePrimaryExpression(SyntaxNode node, Func<bool> next)
        {
            return this.Complete(node, this.Position, this.ParsePrimary(true), next);
        }

        /// <summary>
        /// Parses the production <c>NonFeatureChainPrimaryExpression</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected bool ParseNonFeatureChainPrimaryExpression(SyntaxNode node, Func<bool> next)
        {
            return this.Complete(node, this.Position, this.ParsePrimary(false), next);
        }

        /// <summary>
        /// Parses the production <c>SequenceExpressionList</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected bool ParseSequenceExpressionList(SyntaxNode node, Func<bool> next)
        {
            return this.Complete(node, this.Position, this.ParseSequence(), next);
        }

        /// <summary>
        /// Parses the production <c>SequenceExpressionList</c> without recursing into its right operand:
        /// an expression, or the sequence expressions that commas make of several, nested to the right.
        /// </summary>
        /// <returns>The expression, or <c>null</c> when none is at the cursor.</returns>
        private SyntaxNode ParseSequence()
        {
            var members = new List<SyntaxNode>();
            var separators = new List<int>();

            while (true)
            {
                var member = this.Begin(null);

                if (!this.ParseOwnedExpressionMember(member, Accept))
                {
                    return null;
                }

                member.EndToken = this.Position;
                members.Add(member);

                if (!this.Current.Is(","))
                {
                    break;
                }

                separators.Add(this.Position);
                this.Position++;

                if (this.Current.Is(")") || this.Current.Is("]"))
                {
                    break;
                }
            }

            var end = this.Position;
            var list = QueryOwnedExpression(members[^1]);

            for (var index = members.Count - 2; index >= 0; index--)
            {
                var rest = new SyntaxNode("FeatureMembership", list.StartToken) { EndToken = end };
                rest.Assignments.Add(new SyntaxAssignment("ownedMemberFeature", false, list, list.StartToken));

                var sequence = new SyntaxNode("OperatorExpression", members[index].StartToken) { EndToken = end };
                sequence.Assignments.Add(new SyntaxAssignment(OwnedRelationship, true, members[index], members[index].StartToken));
                sequence.Assignments.Add(new SyntaxAssignment(Operator, false, ",", separators[index]));
                sequence.Assignments.Add(new SyntaxAssignment(OwnedRelationship, true, rest, list.StartToken));

                list = sequence;
            }

            return list;
        }

        /// <summary>
        /// Queries the expression an <c>OwnedExpressionMember</c> owns.
        /// </summary>
        /// <param name="member">The membership.</param>
        /// <returns>The expression.</returns>
        private static SyntaxNode QueryOwnedExpression(SyntaxNode member)
        {
            return (SyntaxNode)member.Assignments[^1].Value;
        }

        /// <summary>
        /// Makes the element being synthesized the expression that was parsed, for as long as the
        /// continuation succeeds.
        /// </summary>
        /// <param name="node">The element being synthesized, which has no assignments yet.</param>
        /// <param name="start">The index of the token the parsing of the expression started at.</param>
        /// <param name="expression">The expression, or <c>null</c> when none was parsed.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when an expression was parsed and the continuation succeeds.</returns>
        private bool Complete(SyntaxNode node, int start, SyntaxNode expression, Func<bool> next)
        {
            var mark = new ParserMark(start, node.Assignments.Count, node.Metaclass);

            if (expression != null)
            {
                node.Adopt(expression);

                if (next())
                {
                    return true;
                }
            }

            this.Reset(mark, node);
            return false;
        }

        /// <summary>
        /// Parses an expression whose operators are all of a given level or higher.
        /// </summary>
        /// <param name="level">The level.</param>
        /// <returns>The expression, or <c>null</c> with the cursor where it was when none is at the cursor.</returns>
        private SyntaxNode ParseOperatorExpression(int level)
        {
            var start = this.Position;
            var expression = level >= UnaryLevel ? this.ParseUnary() : this.ParseBinary(Math.Max(level, LowestLevel + 1));

            if (expression == null)
            {
                this.Position = start;
            }

            return expression;
        }

        /// <summary>
        /// Parses the operands and operators of one binary level, grouping them to the left.
        /// </summary>
        /// <param name="level">The level, which is above the lowest and below the unary one.</param>
        /// <returns>The expression, or <c>null</c> when none is at the cursor.</returns>
        private SyntaxNode ParseBinary(int level)
        {
            var left = level == ClassificationLevel ? this.ParseClassificationOperand() : this.ParseOperatorExpression(level + 1);

            while (left != null && this.Predict(BinaryOperators[level]))
            {
                var expression = new SyntaxNode("OperatorExpression", left.StartToken);
                var operatorToken = this.Current;

                expression.Assignments.Add(new SyntaxAssignment(OwnedRelationship, true, this.WrapArgument(left), left.StartToken));
                expression.Assignments.Add(new SyntaxAssignment(Operator, false, operatorToken.Text, this.Position));
                this.Position++;

                if (!this.ParseSecondOperand(expression, operatorToken, level))
                {
                    return null;
                }

                expression.EndToken = this.Position;
                left = expression;
            }

            return left;
        }

        /// <summary>
        /// Parses what follows a binary operator and the empty result that closes the expression.
        /// </summary>
        /// <param name="expression">The operator expression being synthesized.</param>
        /// <param name="operatorToken">The operator.</param>
        /// <param name="level">The level of the operator.</param>
        /// <returns><c>true</c> when the operand is at the cursor.</returns>
        private bool ParseSecondOperand(SyntaxNode expression, Token operatorToken, int level)
        {
            if (level == ClassificationLevel)
            {
                return (operatorToken.Is("as") ? this.AppendMember(expression, this.ParseTypeResultMember) : this.AppendMember(expression, this.ParseTypeReferenceMember))
                       && this.AppendMember(expression, this.ParseEmptyResultMember);
            }

            this.PendingLevel = level == ExponentiationLevel ? level : level + 1;

            var isOperandParsed = ConditionalOperators.Contains(operatorToken)
                ? this.AppendMember(expression, this.ParseArgumentExpressionMember)
                : this.AppendMember(expression, this.ParseArgumentMember);

            this.PendingLevel = LowestLevel;

            return isOperandParsed && this.AppendMember(expression, this.ParseEmptyResultMember);
        }

        /// <summary>
        /// Parses the first operand of a classification operator, or a whole <c>MetaclassificationExpression</c>.
        /// </summary>
        /// <returns>The expression, or <c>null</c> when none is at the cursor.</returns>
        private SyntaxNode ParseClassificationOperand()
        {
            if (this.Current.Kind != TokenKind.Name && !this.Current.Is("$"))
            {
                return this.ParseOperatorExpression(ClassificationLevel + 1);
            }

            var start = this.Position;
            var expression = new SyntaxNode("OperatorExpression", start);

            if (this.AppendMember(expression, this.ParseMetadataArgumentMember) && MetaclassificationOperators.Contains(this.Current))
            {
                var operatorToken = this.Current;
                expression.Assignments.Add(new SyntaxAssignment(Operator, false, operatorToken.Text, this.Position));
                this.Position++;

                var isTypeParsed = operatorToken.Is("meta") ? this.AppendMember(expression, this.ParseTypeResultMember) : this.AppendMember(expression, this.ParseTypeReferenceMember);

                if (!isTypeParsed || !this.AppendMember(expression, this.ParseEmptyResultMember))
                {
                    this.Position = start;
                    return null;
                }

                expression.EndToken = this.Position;
                return expression;
            }

            this.Position = start;
            return this.ParseOperatorExpression(ClassificationLevel + 1);
        }

        /// <summary>
        /// Parses an expression that starts with its operator, or a primary expression.
        /// </summary>
        /// <returns>The expression, or <c>null</c> with the cursor where it was when none is at the cursor.</returns>
        private SyntaxNode ParseUnary()
        {
            var start = this.Position;
            var expression = this.Begin("OperatorExpression");
            bool isParsed;

            if (this.Current.Is("if"))
            {
                expression.Metaclass = null;
                isParsed = this.ParseConditionalExpression(expression, Accept);
            }
            else if (this.Current.Is("all"))
            {
                isParsed = this.ParseExtentExpression(expression, Accept);
            }
            else if (BinaryOperators[ClassificationLevel].Contains(this.Current))
            {
                isParsed = this.ParseOperatorFirst(expression, false);
            }
            else if (UnaryOperators.Contains(this.Current))
            {
                isParsed = this.ParseOperatorFirst(expression, true);
            }
            else
            {
                return this.ParsePrimary(true);
            }

            if (!isParsed)
            {
                this.Position = start;
                return null;
            }

            expression.EndToken = this.Position;
            return expression;
        }

        /// <summary>
        /// Parses an operator that has no operand before it, what it applies to and the empty result
        /// that closes the expression.
        /// </summary>
        /// <param name="expression">The operator expression being synthesized.</param>
        /// <param name="isUnary">Whether an operand follows the operator; a type follows it otherwise.</param>
        /// <returns><c>true</c> when the operator is followed by what it applies to.</returns>
        private bool ParseOperatorFirst(SyntaxNode expression, bool isUnary)
        {
            var operatorToken = this.Current;

            expression.Assignments.Add(new SyntaxAssignment(Operator, false, operatorToken.Text, this.Position));
            this.Position++;

            if (!isUnary)
            {
                return this.ParseSecondOperand(expression, operatorToken, ClassificationLevel);
            }

            this.PendingLevel = UnaryLevel;

            var isOperandParsed = this.AppendMember(expression, this.ParseArgumentMember);

            this.PendingLevel = LowestLevel;

            return isOperandParsed && this.AppendMember(expression, this.ParseEmptyResultMember);
        }

        /// <summary>
        /// Parses a base or sequence expression and the indexing, selection, collection, feature
        /// chaining and function operations that follow it.
        /// </summary>
        /// <param name="admitsFeatureChain">Whether the result can be a feature chain expression.</param>
        /// <returns>The expression, or <c>null</c> with the cursor where it was when none is at the cursor.</returns>
        private SyntaxNode ParsePrimary(bool admitsFeatureChain)
        {
            var start = this.Position;
            var current = this.Begin("Expression");
            var isSequence = this.Current.Is("(") && !this.Tokens[this.Position + 1].Is(")");

            if (!(isSequence ? this.ParseSequenceExpression(current, Accept) : this.ParseLongest(this.ParseBaseExpression, current)))
            {
                this.Position = start;
                return null;
            }

            current.EndToken = this.Position;

            while (this.Predict(PrimarySuffixes))
            {
                var suffix = this.Current;
                var next = this.Tokens[this.Position + 1];
                var isFeatureChain = suffix.Is(".") && (next.Kind == TokenKind.Name || next.Is("$"));

                if (suffix.Is(".") && !isFeatureChain && !next.Is("{"))
                {
                    break;
                }

                var mark = this.Position;
                var expression = this.ParsePrimarySuffix(current, suffix, isFeatureChain);

                if (expression == null)
                {
                    this.Position = start;
                    return null;
                }

                if (isFeatureChain && !admitsFeatureChain && !PrimarySuffixes.Contains(this.Current))
                {
                    this.Position = mark;
                    break;
                }

                expression.EndToken = this.Position;
                current = expression;
            }

            return current;
        }

        /// <summary>
        /// Parses one operation that follows a primary expression.
        /// </summary>
        /// <param name="operand">The primary expression the operation applies to.</param>
        /// <param name="suffix">The token that starts the operation.</param>
        /// <param name="isFeatureChain">Whether the operation chains a feature.</param>
        /// <returns>The expression of the operation, or <c>null</c> when it does not match.</returns>
        private SyntaxNode ParsePrimarySuffix(SyntaxNode operand, Token suffix, bool isFeatureChain)
        {
            var metaclass = suffix.Text switch
            {
                "[" => "OperatorExpression",
                "#" => "IndexExpression",
                ".?" => "SelectExpression",
                "->" => "InvocationExpression",
                _ => isFeatureChain ? "FeatureChainExpression" : "CollectExpression"
            };

            var expression = new SyntaxNode(metaclass, operand.StartToken);
            expression.Assignments.Add(new SyntaxAssignment(OwnedRelationship, true, this.WrapArgument(operand), operand.StartToken));

            if (suffix.Is("["))
            {
                expression.Assignments.Add(new SyntaxAssignment(Operator, false, "[", this.Position));
            }

            this.Position++;

            var isMatched = suffix.Text switch
            {
                "[" => this.AppendMember(expression, this.ParseSequenceExpressionListMember) && this.Match("]"),
                "#" => this.Match("(") && this.AppendMember(expression, this.ParseSequenceExpressionListMember) && this.Match(")"),
                "->" => this.ParseFunctionOperation(expression),
                _ when isFeatureChain => this.AppendLongestMember(expression, this.ParseFeatureChainMember),
                _ => this.AppendMember(expression, this.ParseBodyArgumentMember)
            };

            return isMatched ? expression : null;
        }

        /// <summary>
        /// Parses what follows the <c>-&gt;</c> of a <c>FunctionOperationExpression</c>.
        /// </summary>
        /// <param name="expression">The invocation expression being synthesized.</param>
        /// <returns><c>true</c> when the function and its argument are at the cursor.</returns>
        private bool ParseFunctionOperation(SyntaxNode expression)
        {
            if (!this.AppendLongestMember(expression, this.ParseInstantiatedTypeMember))
            {
                return false;
            }

            var isArgumentParsed = this.Current.Text switch
            {
                "{" => this.AppendMember(expression, this.ParseBodyArgumentMember),
                "(" => this.ParseArgumentList(expression, Accept),
                _ => this.AppendMember(expression, this.ParseFunctionReferenceArgumentMember)
            };

            return isArgumentParsed && this.AppendMember(expression, this.ParseEmptyResultMember);
        }

        /// <summary>
        /// Parses a membership with a generated rule and adds it to the owned relationships of an element.
        /// </summary>
        /// <param name="owner">The element that owns the membership.</param>
        /// <param name="rule">The rule method of the membership.</param>
        /// <returns><c>true</c> when the rule matches.</returns>
        private bool AppendMember(SyntaxNode owner, Func<SyntaxNode, Func<bool>, bool> rule)
        {
            var member = this.Begin(null);

            if (!rule(member, Accept))
            {
                return false;
            }

            this.AssignNode(owner, OwnedRelationship, true, member);
            return true;
        }

        /// <summary>
        /// Parses a membership the way that reaches furthest and adds it to the owned relationships of an element.
        /// </summary>
        /// <param name="owner">The element that owns the membership.</param>
        /// <param name="rule">The rule method of the membership.</param>
        /// <returns><c>true</c> when the rule matches.</returns>
        private bool AppendLongestMember(SyntaxNode owner, Func<SyntaxNode, Func<bool>, bool> rule)
        {
            var member = this.Begin(null);

            if (!this.ParseLongest(rule, member))
            {
                return false;
            }

            this.AssignNode(owner, OwnedRelationship, true, member);
            return true;
        }

        /// <summary>
        /// Wraps an expression that was parsed before its operator as the <c>ArgumentMember</c> of that operator.
        /// </summary>
        /// <param name="expression">The expression.</param>
        /// <returns>The parameter membership that owns the argument.</returns>
        private SyntaxNode WrapArgument(SyntaxNode expression)
        {
            var value = new SyntaxNode("FeatureValue", expression.StartToken) { EndToken = expression.EndToken };
            value.Assignments.Add(new SyntaxAssignment("value", false, expression, expression.StartToken));

            var argument = new SyntaxNode("Feature", expression.StartToken) { EndToken = expression.EndToken };
            argument.Assignments.Add(new SyntaxAssignment(OwnedRelationship, true, value, expression.StartToken));

            var member = new SyntaxNode("ParameterMembership", expression.StartToken) { EndToken = expression.EndToken };
            member.Assignments.Add(new SyntaxAssignment("ownedMemberParameter", false, argument, expression.StartToken));

            return member;
        }
    }
}
