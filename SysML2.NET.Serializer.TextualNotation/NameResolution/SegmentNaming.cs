// ------------------------------------------------------------------------------------------------
// <copyright file="SegmentNaming.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.NameResolution
{
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Extensions;
    using SysML2.NET.LexicalRules;
    using SysML2.NET.Serializer.TextualNotation.Readers;

    /// <summary>
    /// The lexical form of one qualified-name segment: which of an Element's names a segment prefers, and
    /// how that name is escaped when it is not a basic NAME (KerML §8.2.2.3).
    /// </summary>
    internal static class SegmentNaming
    {
        /// <summary>
        /// Escapes <paramref name="rawName" /> per KEBNF: unchanged when it is a basic name that is no reserved
        /// keyword of <paramref name="language" />, otherwise quoted as an unrestricted name.
        /// </summary>
        /// <param name="rawName">The raw name; must be non-blank.</param>
        /// <param name="language">The language that is written.</param>
        /// <returns>The escaped form.</returns>
        internal static string Escape(string rawName, TextualNotationLanguage language)
        {
            return rawName.QueryHasBasicNameForm() && !IsReservedKeyword(rawName, language) ? rawName : rawName.ToUnrestrictedName();
        }

        /// <summary>
        /// Queries whether a word is a reserved keyword of a language (KerML §8.2.2.6, SysML §8.2.2.1.2).
        /// </summary>
        /// <param name="word">The word.</param>
        /// <param name="language">The language that is written.</param>
        /// <returns><c>true</c> when a name of that spelling has to be written as an unrestricted name.</returns>
        internal static bool IsReservedKeyword(string word, TextualNotationLanguage language)
        {
            return (language == TextualNotationLanguage.KerML ? KerMLKeywords.ReservedKeywords : Keywords.ReservedKeywords).Contains(word);
        }

        /// <summary>
        /// Returns the first non-blank candidate, or <see langword="null" /> when every one is blank.
        /// </summary>
        /// <param name="candidates">The candidate forms, most preferred first.</param>
        /// <returns>The first non-blank candidate, or <see langword="null" />.</returns>
        internal static string FirstNonBlank(params string[] candidates)
        {
            return candidates.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate));
        }

    }
}
