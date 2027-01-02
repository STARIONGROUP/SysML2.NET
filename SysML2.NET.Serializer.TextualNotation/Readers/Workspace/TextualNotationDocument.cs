// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationDocument.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Workspace
{
    using System;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// A text of a <see cref="TextualNotationWorkspace" /> together with the model read from it.
    /// </summary>
    public class TextualNotationDocument
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationDocument" /> class.
        /// </summary>
        /// <param name="name">The name of the document.</param>
        /// <param name="language">The language of the text.</param>
        internal TextualNotationDocument(string name, TextualNotationLanguage language)
        {
            this.Name = name;
            this.Language = language;
        }

        /// <summary>
        /// Gets the name of the document.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the language of the text.
        /// </summary>
        public TextualNotationLanguage Language { get; }

        /// <summary>
        /// Gets the model read from the text.
        /// </summary>
        public SyntaxModel Model { get; internal set; }

        /// <summary>
        /// Gets the text the model is read from.
        /// </summary>
        public string Text => this.Model.Tree.Source.Text;

        /// <summary>
        /// Queries the extent in the text of an element of the model.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="start">The offset of the first character of the element.</param>
        /// <param name="length">The number of characters the element spans.</param>
        /// <returns><c>true</c> when the element is read from the text of this document and spans at least one character.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="element" /> is <c>null</c>.</exception>
        public bool TryQuerySpan(IElement element, out int start, out int length)
        {
            if (element == null)
            {
                throw new ArgumentNullException(nameof(element));
            }

            if (!this.Model.Origins.TryGetValue(element, out var node))
            {
                start = 0;
                length = 0;

                return false;
            }

            (start, length) = this.Model.Tree.QuerySpan(node);

            return length != 0;
        }

        /// <summary>
        /// Queries the innermost element whose text holds a position.
        /// </summary>
        /// <param name="offset">The offset of a character of the text.</param>
        /// <returns>The element with the shortest extent that holds the position, of several with that extent the one owned by the others, or <c>null</c> when none does.</returns>
        public IElement QueryElementAt(int offset)
        {
            var tree = this.Model.Tree;

            return this.Model.Elements
                .Where(this.Model.Origins.ContainsKey)
                .Select(element => (Element: element, Span: tree.QuerySpan(this.Model.Origins[element])))
                .Where(candidate => candidate.Span.Length != 0 && offset >= candidate.Span.Start && offset < candidate.Span.Start + candidate.Span.Length)
                .Reverse()
                .OrderBy(candidate => candidate.Span.Length)
                .Select(candidate => candidate.Element)
                .FirstOrDefault();
        }
    }
}
