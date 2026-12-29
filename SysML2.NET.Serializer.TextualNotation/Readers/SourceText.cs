// ------------------------------------------------------------------------------------------------
// <copyright file="SourceText.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A text in textual notation, with the offsets at which its lines start.
    /// </summary>
    public class SourceText
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SourceText" /> class.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        public SourceText(string text)
        {
            this.Text = text ?? throw new ArgumentNullException(nameof(text));

            var lineStarts = new List<int> { 0 };

            for (var offset = 0; offset < text.Length; offset++)
            {
                var character = text[offset];

                if (character == '\n' || (character == '\r' && (offset + 1 == text.Length || text[offset + 1] != '\n')))
                {
                    lineStarts.Add(offset + 1);
                }
            }

            this.LineStarts = lineStarts;
        }

        /// <summary>
        /// Gets the text.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Gets the offset at which each line starts, in ascending order.
        /// </summary>
        private List<int> LineStarts { get; }

        /// <summary>
        /// Queries the line and column of an offset, both starting at 1.
        /// </summary>
        /// <param name="offset">The offset into the text.</param>
        /// <returns>The line and column.</returns>
        public (int Line, int Column) QueryLineAndColumn(int offset)
        {
            var lineIndex = this.LineStarts.BinarySearch(offset);

            if (lineIndex < 0)
            {
                lineIndex = ~lineIndex - 1;
            }

            return (lineIndex + 1, offset - this.LineStarts[lineIndex] + 1);
        }
    }
}
