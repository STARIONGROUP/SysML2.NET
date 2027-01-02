// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxTree.cs" company="Starion Group S.A.">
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
    /// The result of parsing a text: the root element as the grammar synthesizes it, the tokens it
    /// was parsed from and the problems found.
    /// </summary>
    public class SyntaxTree
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxTree" /> class.
        /// </summary>
        /// <param name="language">The language the text was parsed as.</param>
        /// <param name="source">The text.</param>
        /// <param name="tokens">The tokens of the text.</param>
        /// <param name="root">The root element, or <c>null</c> when the text could not be parsed.</param>
        /// <param name="diagnostics">The lexical and syntactic problems found.</param>
        public SyntaxTree(TextualNotationLanguage language, SourceText source, IReadOnlyList<Token> tokens, SyntaxNode root, IReadOnlyList<TextualNotationDiagnostic> diagnostics)
        {
            this.Language = language;
            this.Source = source;
            this.Tokens = tokens;
            this.Root = root;
            this.Diagnostics = diagnostics;
        }

        /// <summary>
        /// Gets the language the text was parsed as.
        /// </summary>
        public TextualNotationLanguage Language { get; }

        /// <summary>
        /// Gets the text.
        /// </summary>
        public SourceText Source { get; }

        /// <summary>
        /// Gets the tokens of the text, ending with an end-of-input token.
        /// </summary>
        public IReadOnlyList<Token> Tokens { get; }

        /// <summary>
        /// Gets the root element, or <c>null</c> when the text could not be parsed.
        /// </summary>
        public SyntaxNode Root { get; }

        /// <summary>
        /// Gets the lexical and syntactic problems found.
        /// </summary>
        public IReadOnlyList<TextualNotationDiagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets a value indicating whether the text was parsed without any error.
        /// </summary>
        public bool IsValid => this.Root != null && this.Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error);

        /// <summary>
        /// Queries the extent of an element in the text.
        /// </summary>
        /// <param name="node">The element.</param>
        /// <returns>The offset of its first character and the number of characters it spans.</returns>
        public (int Start, int Length) QuerySpan(SyntaxNode node)
        {
            var start = this.Tokens[node.StartToken].Start;
            var end = node.EndToken > node.StartToken ? this.Tokens[node.EndToken - 1].End : start;

            return (start, end - start);
        }
    }
}
