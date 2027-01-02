// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationParser.cs" company="Starion Group S.A.">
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
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;

    using SysML2.NET.Extensions.Core.DTO.References;
    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;

    /// <summary>
    /// The base of the parsers generated from the KerML and SysML grammars: the token cursor, the
    /// recording of property assignments, and the hand-coded productions.
    /// </summary>
    /// <remarks>
    /// A rule method parses its production and then calls the continuation it is given, which parses
    /// what follows; it returns <c>false</c>, with the cursor and the element as they were, when no way
    /// of matching the production lets the continuation succeed.
    /// </remarks>
    public abstract partial class TextualNotationParser
    {
        /// <summary>
        /// The continuation that accepts whatever follows.
        /// </summary>
        protected static readonly Func<bool> Accept = () => true;

        /// <summary>
        /// The number of statements a parse with recovery leaves out before it gives up.
        /// </summary>
        private const int MaximumRecoveries = 100;

        /// <summary>
        /// The token that cancels the parse under way.
        /// </summary>
        private CancellationToken cancellationToken;

        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationParser" /> class.
        /// </summary>
        /// <param name="language">The language the parser reads.</param>
        protected TextualNotationParser(TextualNotationLanguage language)
        {
            this.Language = language;
        }

        /// <summary>
        /// Gets the language the parser reads.
        /// </summary>
        public TextualNotationLanguage Language { get; }

        /// <summary>
        /// Gets the token at the cursor.
        /// </summary>
        protected Token Current => this.Tokens[this.Position];

        /// <summary>
        /// Gets or sets the index of the next token to read.
        /// </summary>
        protected int Position { get; set; }

        /// <summary>
        /// Gets the tokens of the text being parsed.
        /// </summary>
        protected IReadOnlyList<Token> Tokens { get; private set; }

        /// <summary>
        /// Gets or sets the highest token index at which a match failed.
        /// </summary>
        private int FarthestFailure { get; set; }

        /// <summary>
        /// Gets what the grammar admits at <see cref="FarthestFailure" />.
        /// </summary>
        private HashSet<string> Expected { get; } = [];

        /// <summary>
        /// Names a kind of token in a message.
        /// </summary>
        /// <param name="kind">The kind of token.</param>
        /// <returns>The name.</returns>
        public static string Describe(TokenKind kind)
        {
            return kind switch
            {
                TokenKind.Name => "a name",
                TokenKind.StringValue => "a string",
                TokenKind.DecimalValue => "a number",
                TokenKind.ExponentialValue => "a number with an exponent",
                TokenKind.RegularComment => "a comment body",
                TokenKind.EndOfInput => "the end of the text",
                _ => kind.ToString()
            };
        }

        /// <summary>
        /// Parses a text from the starting production of the grammar.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The syntax tree, with a <c>null</c> root when the text does not conform to the grammar.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        public SyntaxTree Parse(string text)
        {
            return this.Parse(text, this.ParseRootNamespace, 0, CancellationToken.None);
        }

        /// <summary>
        /// Parses a text from the starting production of the grammar, leaving out each statement that does not conform to it.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="cancellationToken">The token that cancels the parse.</param>
        /// <returns>The syntax tree of the statements that conform, with an error for each one left out.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The parse is cancelled.</exception>
        public SyntaxTree ParseWithRecovery(string text, CancellationToken cancellationToken = default)
        {
            return this.Parse(text, this.ParseRootNamespace, MaximumRecoveries, cancellationToken);
        }

        /// <summary>
        /// Parses the starting production <c>RootNamespace</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseRootNamespace(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses a text from a given production, which has to match the whole text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="production">The rule method of the production.</param>
        /// <returns>The syntax tree, with a <c>null</c> root when the text does not match the production.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        protected SyntaxTree Parse(string text, Func<SyntaxNode, Func<bool>, bool> production)
        {
            return this.Parse(text, production, 0, CancellationToken.None);
        }

        /// <summary>
        /// Parses a text from a given production and, after an error, again without the statement that holds it.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="production">The rule method of the production.</param>
        /// <param name="recoveries">The number of statements that may be left out.</param>
        /// <param name="cancellationToken">The token that cancels the parse.</param>
        /// <returns>The syntax tree, with a <c>null</c> root when the text still does not match the production.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The parse is cancelled.</exception>
        private SyntaxTree Parse(string text, Func<SyntaxNode, Func<bool>, bool> production, int recoveries, CancellationToken cancellationToken)
        {
            this.cancellationToken = cancellationToken;

            var lexed = Lexer.Tokenize(text, this.Language);
            var diagnostics = new List<TextualNotationDiagnostic>(lexed.Diagnostics);
            var tokens = lexed.Tokens.ToList();
            var previousCut = -1;

            for (var recovery = 0; ; recovery++)
            {
                this.cancellationToken.ThrowIfCancellationRequested();

                this.Tokens = tokens;
                this.Position = 0;
                this.FarthestFailure = 0;
                this.Expected.Clear();
                this.PendingLevel = LowestLevel;

                var root = new SyntaxNode(null, 0);

                try
                {
                    if (production(root, () => this.MatchToken(TokenKind.EndOfInput)))
                    {
                        root.EndToken = this.Position;
                        return new SyntaxTree(this.Language, lexed.Source, tokens, root, diagnostics);
                    }
                }
                catch (InsufficientExecutionStackException)
                {
                    var deepest = this.Tokens[this.Position];

                    diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, "The text is nested more deeply than can be parsed.", lexed.Source, deepest.Start, deepest.Length));
                    return new SyntaxTree(this.Language, lexed.Source, tokens, null, diagnostics);
                }

                var unexpected = this.Tokens[this.FarthestFailure];
                var found = unexpected.Kind == TokenKind.EndOfInput ? Describe(TokenKind.EndOfInput) : $"'{unexpected.Text}'";
                var message = $"Unexpected {found}; expected {string.Join(", ", this.Expected.OrderBy(description => description, StringComparer.Ordinal))}.";

                diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, message, lexed.Source, unexpected.Start, unexpected.Length));

                var (skipStart, skipCount) = this.FarthestFailure == previousCut
                    ? QueryStatementBefore(tokens, previousCut)
                    : QueryStatement(tokens, this.FarthestFailure);

                if (recovery >= recoveries || skipCount == 0)
                {
                    return new SyntaxTree(this.Language, lexed.Source, tokens, null, diagnostics);
                }

                tokens = [..tokens.Take(skipStart), ..tokens.Skip(skipStart + skipCount)];
                previousCut = skipStart;
            }
        }

        /// <summary>
        /// Queries the tokens of the statement that holds a token: from the token after the preceding <c>;</c>,
        /// <c>{</c>, <c>}</c> or comment body up to its own <c>;</c> or the end of its body.
        /// </summary>
        /// <param name="tokens">The tokens, the last of which is the end of the input.</param>
        /// <param name="tokenIndex">The index of the token.</param>
        /// <returns>The index of the first token and the number of tokens; the token alone when no statement holds it.</returns>
        private static (int Start, int Count) QueryStatement(List<Token> tokens, int tokenIndex)
        {
            var start = QueryStatementStart(tokens, tokenIndex);
            var end = tokenIndex;
            var depth = 0;

            for (; tokens[end].Kind != TokenKind.EndOfInput; end++)
            {
                if (tokens[end].Is("{"))
                {
                    depth++;
                }
                else if (tokens[end].Is("}"))
                {
                    if (depth == 0)
                    {
                        break;
                    }

                    depth--;

                    if (depth == 0 && !QueryContinuesStatement(tokens[end + 1]))
                    {
                        end += tokens[end + 1].Is(";") ? 2 : 1;
                        break;
                    }
                }
                else if (depth == 0 && tokens[end].Is(";"))
                {
                    end++;
                    break;
                }
            }

            if (end > start)
            {
                return (start, end - start);
            }

            return tokens[tokenIndex].Kind == TokenKind.EndOfInput ? (tokenIndex, 0) : (tokenIndex, 1);
        }

        /// <summary>
        /// Queries the tokens of the statement that ends in a body just before a token, for when leaving out the
        /// statement at that token did not help.
        /// </summary>
        /// <param name="tokens">The tokens, the last of which is the end of the input.</param>
        /// <param name="tokenIndex">The index of the token.</param>
        /// <returns>The index of the first token and the number of tokens; those of <see cref="QueryStatement" /> when no body ends there.</returns>
        private static (int Start, int Count) QueryStatementBefore(List<Token> tokens, int tokenIndex)
        {
            if (tokenIndex == 0 || !tokens[tokenIndex - 1].Is("}"))
            {
                return QueryStatement(tokens, tokenIndex);
            }

            var opening = tokenIndex - 1;
            var depth = 0;

            for (; opening >= 0; opening--)
            {
                if (tokens[opening].Is("}"))
                {
                    depth++;
                }
                else if (tokens[opening].Is("{") && --depth == 0)
                {
                    break;
                }
            }

            if (opening < 0)
            {
                return QueryStatement(tokens, tokenIndex);
            }

            var start = QueryStatementStart(tokens, opening);

            return (start, tokenIndex - start);
        }

        /// <summary>
        /// Queries the index of the first token after the <c>;</c>, <c>{</c>, <c>}</c> or comment body that precedes a token.
        /// </summary>
        /// <param name="tokens">The tokens.</param>
        /// <param name="tokenIndex">The index of the token.</param>
        /// <returns>The index of the first token of the statement.</returns>
        private static int QueryStatementStart(List<Token> tokens, int tokenIndex)
        {
            var start = tokenIndex;

            while (start > 0 && tokens[start - 1].Kind != TokenKind.RegularComment && !tokens[start - 1].Is(";") && !tokens[start - 1].Is("{") && !tokens[start - 1].Is("}"))
            {
                start--;
            }

            return start;
        }

        /// <summary>
        /// Queries whether the token after the body of a statement shows that the statement goes on.
        /// </summary>
        /// <param name="token">The token after the closing <c>}</c>.</param>
        /// <returns><c>true</c> for a token that cannot start a statement.</returns>
        private static bool QueryContinuesStatement(Token token)
        {
            return token.Is("else") || token.Kind == TokenKind.Symbol && token.Text is ")" or "]" or "," or "." or "->" or "+" or "-" or "*" or "/" or "%" or "^" or "**" or "==" or "!=" or "===" or "!==" or "<" or ">" or "<=" or ">=" or "&" or "|" or "?" or "??" or "..";
        }

        /// <summary>
        /// Records the state to return to when what follows does not match.
        /// </summary>
        /// <param name="node">The element being synthesized, or <c>null</c>.</param>
        /// <returns>The state.</returns>
        /// <exception cref="OperationCanceledException">The parse is cancelled.</exception>
        protected ParserMark Mark(SyntaxNode node)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            this.cancellationToken.ThrowIfCancellationRequested();

            return new ParserMark(this.Position, node?.Assignments.Count ?? 0, node?.Metaclass);
        }

        /// <summary>
        /// Returns to a recorded state, dropping the assignments made since.
        /// </summary>
        /// <param name="mark">The state to return to.</param>
        /// <param name="node">The element being synthesized, or <c>null</c>.</param>
        protected void Reset(ParserMark mark, SyntaxNode node)
        {
            this.Position = mark.Position;

            if (node != null)
            {
                node.Assignments.RemoveRange(mark.AssignmentCount, node.Assignments.Count - mark.AssignmentCount);
                node.Metaclass = mark.Metaclass;
            }
        }

        /// <summary>
        /// Queries whether the token at the cursor can start what a token set stands for.
        /// </summary>
        /// <param name="first">The token set.</param>
        /// <returns><c>true</c> when the token is in the set.</returns>
        protected bool Predict(TokenSet first)
        {
            if (first.Contains(this.Current))
            {
                return true;
            }

            if (this.Position >= this.FarthestFailure)
            {
                this.RecordFailure(first.QueryDescriptions());
            }

            return false;
        }

        /// <summary>
        /// Matches a keyword or symbol and moves past it.
        /// </summary>
        /// <param name="terminal">The keyword or symbol.</param>
        /// <returns><c>true</c> when the token at the cursor is the terminal.</returns>
        protected bool Match(string terminal)
        {
            if (this.Current.Is(terminal))
            {
                this.Position++;
                return true;
            }

            if (this.Position >= this.FarthestFailure)
            {
                this.RecordFailure([$"'{terminal}'"]);
            }

            return false;
        }

        /// <summary>
        /// Matches a token of a given kind and moves past it.
        /// </summary>
        /// <param name="kind">The kind of token.</param>
        /// <returns><c>true</c> when the token at the cursor is of the kind.</returns>
        protected bool MatchToken(TokenKind kind)
        {
            if (this.Current.Kind == kind)
            {
                if (kind != TokenKind.EndOfInput)
                {
                    this.Position++;
                }

                return true;
            }

            if (this.Position >= this.FarthestFailure)
            {
                this.RecordFailure([Describe(kind)]);
            }

            return false;
        }

        /// <summary>
        /// Narrows the metaclass of an element to the one a rule states, when that is more specific.
        /// </summary>
        /// <param name="node">The element being synthesized, or <c>null</c>.</param>
        /// <param name="metaclass">The metaclass the rule states.</param>
        protected void Refine(SyntaxNode node, string metaclass)
        {
            if (node != null && (node.Metaclass == null || QueryIsKindOf(metaclass, node.Metaclass)))
            {
                node.Metaclass = metaclass;
            }
        }

        /// <summary>
        /// Parses one occurrence of a rule that its caller repeats on the same element, which
        /// leaves the metaclass of that element as the caller states it.
        /// </summary>
        /// <param name="node">The element being synthesized, or <c>null</c>.</param>
        /// <param name="rule">The repeated rule.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the rule matches and the continuation succeeds.</returns>
        protected bool ParseRepeated(SyntaxNode node, Func<SyntaxNode, Func<bool>, bool> rule, Func<bool> next)
        {
            if (node == null)
            {
                return rule(null, next);
            }

            var metaclass = node.Metaclass;

            return rule(node, () =>
            {
                node.Metaclass = metaclass;

                return next();
            });
        }

        /// <summary>
        /// Starts the synthesis of an element at the cursor.
        /// </summary>
        /// <param name="metaclass">The metaclass stated by the rule that synthesizes the element.</param>
        /// <returns>The element.</returns>
        protected SyntaxNode Begin(string metaclass) => new(metaclass, this.Position);

        /// <summary>
        /// Assigns a synthesized element to a property of its parent.
        /// </summary>
        /// <param name="node">The parent element.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="child">The synthesized element.</param>
        protected void AssignNode(SyntaxNode node, string property, bool isAddition, SyntaxNode child)
        {
            child.EndToken = this.Position;
            node.Assignments.Add(new SyntaxAssignment(property, isAddition, child, child.StartToken));
        }

        /// <summary>
        /// Assigns a synthesized element to a property of its parent, for as long as the continuation succeeds.
        /// </summary>
        /// <param name="node">The parent element.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="child">The synthesized element.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the continuation succeeds.</returns>
        protected bool AssignNode(SyntaxNode node, string property, bool isAddition, SyntaxNode child, Func<bool> next)
        {
            var mark = this.Mark(node);
            this.AssignNode(node, property, isAddition, child);

            if (next())
            {
                return true;
            }

            this.Reset(mark, node);
            return false;
        }

        /// <summary>
        /// Matches a token of a given kind and assigns its value to a property.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="kind">The kind of token.</param>
        /// <returns><c>true</c> when the token at the cursor is of the kind.</returns>
        protected bool AssignToken(SyntaxNode node, string property, bool isAddition, TokenKind kind)
        {
            var token = this.Current;

            if (!this.MatchToken(kind))
            {
                return false;
            }

            node.Assignments.Add(new SyntaxAssignment(property, isAddition, token.Value, this.Position - 1));
            return true;
        }

        /// <summary>
        /// Matches a keyword or symbol and assigns it, or <c>true</c>, to a property.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="terminal">The keyword or symbol.</param>
        /// <param name="isBoolean">Whether the property is set to <c>true</c> instead of to the terminal.</param>
        /// <returns><c>true</c> when the token at the cursor is the terminal.</returns>
        protected bool AssignTerminal(SyntaxNode node, string property, bool isAddition, string terminal, bool isBoolean)
        {
            if (!this.Match(terminal))
            {
                return false;
            }

            node.Assignments.Add(new SyntaxAssignment(property, isAddition, isBoolean ? true : terminal, this.Position - 1));
            return true;
        }

        /// <summary>
        /// Assigns the text matched since a given token to a property, for as long as the continuation succeeds.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="isBoolean">Whether the property is set to <c>true</c> in place of the text.</param>
        /// <param name="startToken">The index of the first token of the text.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the continuation succeeds.</returns>
        protected bool AssignText(SyntaxNode node, string property, bool isAddition, bool isBoolean, int startToken, Func<bool> next)
        {
            var mark = this.Mark(node);
            var text = string.Concat(Enumerable.Range(startToken, this.Position - startToken).Select(index => this.Tokens[index].Text));
            node.Assignments.Add(new SyntaxAssignment(property, isAddition, isBoolean ? true : text, startToken));

            if (next())
            {
                return true;
            }

            this.Reset(mark, node);
            return false;
        }

        /// <summary>
        /// Matches a production the way that reaches furthest, where the choice is not left to what follows.
        /// </summary>
        /// <param name="rule">The rule method of the production.</param>
        /// <param name="node">The element being synthesized.</param>
        /// <returns><c>true</c> when the production matches.</returns>
        [SuppressMessage("Major Bug", "S2583:Conditionally executed code should be reachable", Justification = "The continuation passed to the rule assigns the variable that is compared with null.")]
        protected bool ParseLongest(Func<SyntaxNode, Func<bool>, bool> rule, SyntaxNode node)
        {
            var end = -1;
            SyntaxNode longest = null;

            rule(node, () =>
            {
                if (this.Position > end)
                {
                    end = this.Position;
                    longest = node.Clone();
                }

                return false;
            });

            if (longest == null)
            {
                return false;
            }

            node.Adopt(longest);
            this.Position = end;

            return true;
        }

        /// <summary>
        /// Assigns a value the grammar states without parsing any input.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="value">The value.</param>
        /// <returns><c>true</c>, since no input is parsed.</returns>
        protected bool AssignValue(SyntaxNode node, string property, bool isAddition, object value)
        {
            node.Assignments.Add(new SyntaxAssignment(property, isAddition, value, this.Position));
            return true;
        }

        /// <summary>
        /// Parses a qualified name and assigns it to a property as a reference still to be resolved.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="isConjugated">Whether the grammar writes the reference as <c>~[QualifiedName]</c>.</param>
        /// <param name="expectedMetaclass">The metaclass the grammar states for the referenced element, or <c>null</c>.</param>
        /// <returns><c>true</c> when a qualified name is at the cursor.</returns>
        protected bool AssignReference(SyntaxNode node, string property, bool isAddition, bool isConjugated, string expectedMetaclass)
        {
            var qualifiedName = this.ReadQualifiedName(isConjugated, expectedMetaclass);

            if (qualifiedName == null)
            {
                return false;
            }

            node.Assignments.Add(new SyntaxAssignment(property, isAddition, qualifiedName, qualifiedName.StartToken));
            return true;
        }

        /// <summary>
        /// Parses the production <c>QualifiedName</c> without assigning it.
        /// </summary>
        /// <param name="node">The element being synthesized; not used.</param>
        /// <returns><c>true</c> when a qualified name is at the cursor.</returns>
        protected bool ParseQualifiedName(SyntaxNode node) => this.ReadQualifiedName(false, null) != null;

        /// <summary>
        /// Reads a qualified name, leaving a <c>::</c> that no name follows to the caller.
        /// </summary>
        /// <param name="isConjugated">Whether the grammar writes the reference as <c>~[QualifiedName]</c>.</param>
        /// <param name="expectedMetaclass">The metaclass the grammar states for the referenced element, or <c>null</c>.</param>
        /// <returns>The qualified name, or <c>null</c> when none is at the cursor.</returns>
        private QualifiedNameSyntax ReadQualifiedName(bool isConjugated, string expectedMetaclass)
        {
            var start = this.Position;
            var isGlobal = this.Current.Is("$") && this.Tokens[this.Position + 1].Is("::");

            if (isGlobal)
            {
                this.Position += 2;
            }

            var segments = new List<string>();

            while (true)
            {
                var token = this.Current;

                if (!this.MatchToken(TokenKind.Name))
                {
                    return null;
                }

                segments.Add(token.Value);

                if (!this.Current.Is("::") || this.Tokens[this.Position + 1].Kind != TokenKind.Name)
                {
                    return new QualifiedNameSyntax(segments, isGlobal, isConjugated, expectedMetaclass, start, this.Position);
                }

                this.Position++;
            }
        }

        /// <summary>
        /// Queries whether a metaclass is another metaclass or specializes it.
        /// </summary>
        /// <param name="metaclass">The name of the metaclass.</param>
        /// <param name="general">The name of the other metaclass.</param>
        /// <returns><c>true</c> when every concrete kind of the metaclass is a kind of the other.</returns>
        private static bool QueryIsKindOf(string metaclass, string general)
        {
            var kinds = MetaclassCatalog.ConcreteKindsOf(metaclass);

            return kinds.Count != 0 && kinds.IsSubsetOf(MetaclassCatalog.ConcreteKindsOf(general));
        }

        /// <summary>
        /// Records what the grammar admits at the cursor, when no match failed further on.
        /// </summary>
        /// <param name="descriptions">The descriptions of what is admitted.</param>
        private void RecordFailure(IEnumerable<string> descriptions)
        {
            if (this.Position > this.FarthestFailure)
            {
                this.FarthestFailure = this.Position;
                this.Expected.Clear();
            }

            this.Expected.UnionWith(descriptions);
        }
    }
}
