// ------------------------------------------------------------------------------------------------
// <copyright file="Token.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Lexing
{
    /// <summary>
    /// A lexical token with its position in the source text.
    /// </summary>
    public readonly struct Token
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Token" /> struct.
        /// </summary>
        /// <param name="kind">The kind of token.</param>
        /// <param name="start">The offset of the first character of the token.</param>
        /// <param name="text">The token as written.</param>
        /// <param name="value">The token with quotes removed and escape sequences replaced.</param>
        public Token(TokenKind kind, int start, string text, string value)
        {
            this.Kind = kind;
            this.Start = start;
            this.Text = text;
            this.Value = value;
        }

        /// <summary>
        /// Gets the kind of token.
        /// </summary>
        public TokenKind Kind { get; }

        /// <summary>
        /// Gets the offset of the first character of the token.
        /// </summary>
        public int Start { get; }

        /// <summary>
        /// Gets the token as written.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Gets the name or string the token represents, with the surrounding quotes removed and escape
        /// sequences replaced; for every other kind of token the same as <see cref="Text" />.
        /// </summary>
        public string Value { get; }

        /// <summary>
        /// Gets the number of characters of the token.
        /// </summary>
        public int Length => this.Text.Length;

        /// <summary>
        /// Gets the offset of the first character after the token.
        /// </summary>
        public int End => this.Start + this.Text.Length;

        /// <summary>
        /// Queries whether the token is the given terminal of the grammar.
        /// </summary>
        /// <param name="terminal">The keyword or symbol.</param>
        /// <returns><c>true</c> when the token is written as the terminal.</returns>
        /// <remarks>
        /// A basic name matches as well, since the grammars use terminals their reserved words leave out.
        /// </remarks>
        public bool Is(string terminal) => this.Kind is TokenKind.Keyword or TokenKind.Symbol or TokenKind.Name && this.Text == terminal;

        /// <summary>
        /// Renders the token as its kind and text.
        /// </summary>
        /// <returns>The rendered token.</returns>
        public override string ToString() => $"{this.Kind} {this.Text}";
    }
}
