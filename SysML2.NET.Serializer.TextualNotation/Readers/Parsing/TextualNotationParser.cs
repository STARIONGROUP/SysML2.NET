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
    using System.Linq;
    using System.Runtime.CompilerServices;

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
            return this.Parse(text, this.ParseRootNamespace);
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
            var lexed = Lexer.Tokenize(text, this.Language);
            var diagnostics = new List<TextualNotationDiagnostic>(lexed.Diagnostics);

            this.Tokens = lexed.Tokens;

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
                    return new SyntaxTree(this.Language, lexed.Source, lexed.Tokens, root, diagnostics);
                }
            }
            catch (InsufficientExecutionStackException)
            {
                var deepest = this.Tokens[this.Position];

                diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, "The text is nested more deeply than can be parsed.", lexed.Source, deepest.Start, deepest.Length));
                return new SyntaxTree(this.Language, lexed.Source, lexed.Tokens, null, diagnostics);
            }

            var unexpected = this.Tokens[this.FarthestFailure];
            var found = unexpected.Kind == TokenKind.EndOfInput ? Describe(TokenKind.EndOfInput) : $"'{unexpected.Text}'";
            var message = $"Unexpected {found}; expected {string.Join(", ", this.Expected.OrderBy(description => description, StringComparer.Ordinal))}.";

            diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, message, lexed.Source, unexpected.Start, unexpected.Length));

            return new SyntaxTree(this.Language, lexed.Source, lexed.Tokens, null, diagnostics);
        }

        /// <summary>
        /// Records the state to return to when what follows does not match.
        /// </summary>
        /// <param name="node">The element being synthesized, or <c>null</c>.</param>
        /// <returns>The state.</returns>
        protected ParserMark Mark(SyntaxNode node)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();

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
