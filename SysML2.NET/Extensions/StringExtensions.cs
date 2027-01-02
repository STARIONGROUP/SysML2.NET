// ------------------------------------------------------------------------------------------------
// <copyright file="StringExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System;
    using System.Linq;
    using System.Text;

    using SysML2.NET.LexicalRules;

    /// <summary>
    /// Provides extensions methods for the <see cref="string"/> class
    /// </summary>
    public static class StringExtensions
    {
        /// <summary>
        /// Verifies that a name can be qualified as basic name. cfr. Section 7.2.2 of the SysML 2 Specification for the full definition
        /// </summary>
        /// <param name="name">The name to verifies</param>
        /// <returns><c>true</c> if the name is a basic name, <c>false</c> otherwise</returns>
        public static bool QueryIsValidBasicName(this string name)
        {
            return name.QueryHasBasicNameForm() && !Keywords.ReservedKeywords.Contains(name);
        }

        /// <summary>
        /// Queries whether a name has the form of a basic name (KerML §8.2.2.3), which a reserved keyword has as well.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns><c>true</c> when the name consists of letters, digits and underscores and does not start with a digit.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name" /> is <c>null</c>.</exception>
        public static bool QueryHasBasicNameForm(this string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            return name.Length > 0 && name[0] is not (>= '0' and <= '9') && name.All(IsBasicNameCharacter);
        }

        /// <summary>
        /// Converts a non-basic name to an unrestricted name. cfr. Section 8.2.2.3 of KerML specification
        /// </summary>
        /// <param name="name">A non-basic name</param>
        /// <returns>The unrestricted name</returns>
        public static string ToUnrestrictedName(this string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "''";
            }

            var stringBuilder = new StringBuilder();
            
            stringBuilder.Append("'");
            
            foreach (var character in name)
            {
                switch (character)
                {
                    case '\'': stringBuilder.Append(@"\'"); break;
                    case '\"': stringBuilder.Append(@"\"""); break;
                    case '\b': stringBuilder.Append(@"\b"); break;
                    case '\f': stringBuilder.Append(@"\f"); break;
                    case '\t': stringBuilder.Append(@"\t"); break;
                    case '\n': stringBuilder.Append(@"\n"); break;
                    case '\\': stringBuilder.Append(@"\\"); break;
                    default:
                        stringBuilder.Append(character);
                        break;
                }
            }

            stringBuilder.Append("'");
            return stringBuilder.ToString();
        }
        
        /// <summary>
        /// Finds the index of the last <c>::</c> separator in a qualified name that is not inside
        /// an unrestricted name (single-quoted segment).
        /// </summary>
        /// <param name="qualifiedName">
        /// The qualified name string
        /// </param>
        /// <returns>
        /// The index of the last <c>::</c> separator, or -1 if the name has only one segment
        /// </returns>
        public static int FindLastQualifiedNameSeparatorIndex(this string qualifiedName)
        {
            var lastSeparatorIndex = -1;
            var inQuote = false;

            var charIndex = 0;

            while (charIndex < qualifiedName.Length)
            {
                var currentChar = qualifiedName[charIndex];

                switch (currentChar)
                {
                    case '\\' when inQuote && charIndex + 1 < qualifiedName.Length:
                        charIndex += 2;
                        continue;
                    case '\'':
                        inQuote = !inQuote;
                        charIndex++;
                        continue;
                }

                if (!inQuote && currentChar == ':' && charIndex + 1 < qualifiedName.Length && qualifiedName[charIndex + 1] == ':')
                {
                    lastSeparatorIndex = charIndex;
                    charIndex += 2;
                }
                else
                {
                    charIndex++;
                }
            }

            return lastSeparatorIndex;
        }

        /// <summary>
        /// If the given name segment is an unrestricted name (surrounded by single quotes),
        /// unescape it by removing the quotes and replacing escape sequences. Otherwise,
        /// return the name as-is.
        /// </summary>
        /// <param name="nameSegment">
        /// A single name segment from a qualified name
        /// </param>
        /// <returns>
        /// The unescaped name
        /// </returns>
        public static string UnescapeUnrestrictedName(this string nameSegment)
        {
            if (nameSegment.Length < 2 || nameSegment[0] != '\'' || nameSegment[^1] != '\'')
            {
                return nameSegment;
            }

            var inner = nameSegment.Substring(1, nameSegment.Length - 2);

            var sb = new StringBuilder(inner.Length);

            var innerCharIndex = 0;

            while (innerCharIndex < inner.Length)
            {
                if (inner[innerCharIndex] == '\\' && innerCharIndex + 1 < inner.Length)
                {
                    innerCharIndex++;

                    switch (inner[innerCharIndex])
                    {
                        case '\'': sb.Append('\''); break;
                        case '"': sb.Append('"'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 't': sb.Append('\t'); break;
                        case 'n': sb.Append('\n'); break;
                        case '\\': sb.Append('\\'); break;
                        default: sb.Append(inner[innerCharIndex]); break;
                    }
                }
                else
                {
                    sb.Append(inner[innerCharIndex]);
                }

                innerCharIndex++;
            }

            return sb.ToString();
        }

        /// <summary>
        /// Queries whether a character can occur in a basic name (KerML §8.2.2.3).
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> when the character is an ASCII letter, a digit or an underscore.</returns>
        private static bool IsBasicNameCharacter(char character)
        {
            return character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_';
        }
    }
}
