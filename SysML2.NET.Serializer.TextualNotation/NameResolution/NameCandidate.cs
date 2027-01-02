// -------------------------------------------------------------------------------------------------
// <copyright file="NameCandidate.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.NameResolution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    /// <summary>
    /// A name that may be written for an element.
    /// </summary>
    internal sealed class NameCandidate
    {
        /// <summary>
        /// The names of the segments, outermost first.
        /// </summary>
        private readonly IReadOnlyList<string> segments;

        /// <summary>
        /// Initializes a new instance of the <see cref="NameCandidate" /> class.
        /// </summary>
        /// <param name="segments">The names of the segments, outermost first.</param>
        /// <param name="isGlobal">Whether the name starts at the global namespace.</param>
        internal NameCandidate(IReadOnlyList<string> segments, bool isGlobal = false)
        {
            this.segments = segments;
            this.IsGlobal = isGlobal;
        }

        /// <summary>
        /// Gets a value indicating whether the name starts at the global namespace.
        /// </summary>
        internal bool IsGlobal { get; }

        /// <summary>
        /// Gets the number of segments, that of the global scope qualifier included.
        /// </summary>
        internal int Length => this.segments.Count + (this.IsGlobal ? 1 : 0);

        /// <summary>
        /// Gets a value indicating whether the name has more than one segment, that of the global scope qualifier included.
        /// </summary>
        internal bool IsPath => this.Length > 1;

        /// <summary>
        /// Queries whether another candidate is the same name.
        /// </summary>
        /// <param name="other">The other candidate.</param>
        /// <returns><c>true</c> when it is.</returns>
        internal bool IsSameAs(NameCandidate other)
        {
            return this.IsGlobal == other.IsGlobal && this.segments.SequenceEqual(other.segments);
        }

        /// <summary>
        /// Queries whether the first name looked up for the candidate is one of the given ones.
        /// </summary>
        /// <param name="names">The names.</param>
        /// <returns><c>true</c> when it is.</returns>
        internal bool StartsWithAnyOf(params string[] names)
        {
            return !this.IsGlobal && names.Contains(this.segments[0], StringComparer.Ordinal);
        }

        /// <summary>
        /// Qualifies a member by this candidate.
        /// </summary>
        /// <param name="names">The names of the members on the path, outermost first.</param>
        /// <returns>The candidate that names the last member.</returns>
        internal NameCandidate Append(IEnumerable<string> names)
        {
            return new NameCandidate([..this.segments, ..names], this.IsGlobal);
        }

        /// <summary>
        /// Queries the name as the parser gives it.
        /// </summary>
        /// <returns>The qualified name.</returns>
        internal QualifiedNameSyntax QuerySyntax()
        {
            return new QualifiedNameSyntax(this.segments, this.IsGlobal, false, null, 0, 0);
        }

        /// <summary>
        /// Writes the name in a language.
        /// </summary>
        /// <param name="language">The language by whose reserved keywords the segments are escaped.</param>
        /// <returns>The text.</returns>
        internal string Write(TextualNotationLanguage language)
        {
            return (this.IsGlobal ? "$::" : string.Empty) + string.Join("::", this.segments.Select(segment => SegmentNaming.Escape(segment, language)));
        }
    }
}
