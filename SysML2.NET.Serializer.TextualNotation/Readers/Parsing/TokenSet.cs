// ------------------------------------------------------------------------------------------------
// <copyright file="TokenSet.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;

    /// <summary>
    /// The tokens an alternative, option or repetition of the grammar can start with.
    /// </summary>
    public class TokenSet
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TokenSet" /> class.
        /// </summary>
        /// <param name="kinds">The token kinds in the set, other than keywords and symbols.</param>
        /// <param name="terminals">The keywords and symbols in the set.</param>
        public TokenSet(TokenKind[] kinds, params string[] terminals)
        {
            this.Kinds = kinds;
            this.Terminals = new HashSet<string>(terminals);
        }

        /// <summary>
        /// Gets the token kinds in the set, other than keywords and symbols.
        /// </summary>
        private TokenKind[] Kinds { get; }

        /// <summary>
        /// Gets the keywords and symbols in the set.
        /// </summary>
        private HashSet<string> Terminals { get; }

        /// <summary>
        /// Queries whether a token is in the set.
        /// </summary>
        /// <param name="token">The token.</param>
        /// <returns><c>true</c> when the token is in the set.</returns>
        public bool Contains(Token token)
        {
            return token.Kind switch
            {
                TokenKind.Keyword or TokenKind.Symbol => this.Terminals.Contains(token.Text),
                TokenKind.Name => this.Kinds.Contains(TokenKind.Name) || this.Terminals.Contains(token.Text),
                _ => this.Kinds.Contains(token.Kind)
            };
        }

        /// <summary>
        /// Queries the tokens of the set as they are named in a message.
        /// </summary>
        /// <returns>The descriptions.</returns>
        public IEnumerable<string> QueryDescriptions()
        {
            return this.Kinds.Select(TextualNotationParser.Describe).Concat(this.Terminals.Select(terminal => $"'{terminal}'"));
        }
    }
}
