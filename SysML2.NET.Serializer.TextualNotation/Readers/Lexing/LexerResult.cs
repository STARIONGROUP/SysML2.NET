// ------------------------------------------------------------------------------------------------
// <copyright file="LexerResult.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Lexing
{
    using System.Collections.Generic;

    /// <summary>
    /// The tokens of a text and the problems found while dividing it into tokens.
    /// </summary>
    public class LexerResult
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="LexerResult" /> class.
        /// </summary>
        /// <param name="source">The text the tokens were read from.</param>
        /// <param name="tokens">The tokens, ending with one <see cref="TokenKind.EndOfInput" /> token.</param>
        /// <param name="diagnostics">The problems found.</param>
        public LexerResult(SourceText source, IReadOnlyList<Token> tokens, IReadOnlyList<TextualNotationDiagnostic> diagnostics)
        {
            this.Source = source;
            this.Tokens = tokens;
            this.Diagnostics = diagnostics;
        }

        /// <summary>
        /// Gets the text the tokens were read from.
        /// </summary>
        public SourceText Source { get; }

        /// <summary>
        /// Gets the tokens, ending with one <see cref="TokenKind.EndOfInput" /> token.
        /// </summary>
        public IReadOnlyList<Token> Tokens { get; }

        /// <summary>
        /// Gets the problems found.
        /// </summary>
        public IReadOnlyList<TextualNotationDiagnostic> Diagnostics { get; }
    }
}
