// -------------------------------------------------------------------------------------------------
// <copyright file="TokenText.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Lexing
{
    using System;
    using System.Text;

    /// <summary>
    /// Converts the text of a token to the value it represents, where <see cref="Token.Value" /> does not.
    /// </summary>
    public static class TokenText
    {
        /// <summary>
        /// Queries the body that the text of a <c>REGULAR_COMMENT</c> token represents (KerML §8.2.3.3.2, note 1),
        /// in which each line terminator, whose character sequence KerML §8.2.2.1 leaves to the implementation, is a line feed.
        /// </summary>
        /// <param name="text">The text of the token.</param>
        /// <returns>The body.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        public static string QueryCommentBody(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            var start = text.StartsWith("/*", StringComparison.Ordinal) ? 2 : 0;
            var end = text.Length - start >= 2 && text.EndsWith("*/", StringComparison.Ordinal) ? text.Length - 2 : text.Length;

            while (start < end && IsBlank(text[start]))
            {
                start++;
            }

            var firstTerminatorLength = QueryLineTerminatorLength(text, start, end);
            var index = firstTerminatorLength == 0 ? start : SkipLinePrefix(text, start + firstTerminatorLength, end);
            var body = new StringBuilder(end - index);

            while (index < end)
            {
                var terminatorLength = QueryLineTerminatorLength(text, index, end);

                if (terminatorLength == 0)
                {
                    body.Append(text[index]);
                    index++;
                    continue;
                }

                body.Append('\n');
                index = SkipLinePrefix(text, index + terminatorLength, end);
            }

            return body.ToString();
        }

        /// <summary>
        /// Skips what KerML §8.2.3.3.2 removes from the start of a line after the first: white space, an asterisk, a space.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="index">The position the line starts at.</param>
        /// <param name="end">The position the text ends before.</param>
        /// <returns>The position of the first character of the line that is kept.</returns>
        private static int SkipLinePrefix(string text, int index, int end)
        {
            while (index < end && IsBlank(text[index]))
            {
                index++;
            }

            if (index < end && text[index] == '*')
            {
                index++;
            }

            if (index < end && text[index] == ' ')
            {
                index++;
            }

            return index;
        }

        /// <summary>
        /// Queries whether a character is white space other than a line terminator.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> for such white space.</returns>
        private static bool IsBlank(char character) => character != '\n' && character != '\r' && char.IsWhiteSpace(character);

        /// <summary>
        /// Queries the length of the line terminator at a position.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="index">The position.</param>
        /// <param name="end">The position the text ends before.</param>
        /// <returns>2 for a carriage return and line feed, 1 for either alone, 0 when no line ends there.</returns>
        private static int QueryLineTerminatorLength(string text, int index, int end)
        {
            if (index >= end)
            {
                return 0;
            }

            return text[index] switch
            {
                '\r' => index + 1 < end && text[index + 1] == '\n' ? 2 : 1,
                '\n' => 1,
                _ => 0
            };
        }
    }
}
