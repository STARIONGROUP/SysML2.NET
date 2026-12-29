// ------------------------------------------------------------------------------------------------
// <copyright file="QualifiedNameSyntax.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    using System.Collections.Generic;

    /// <summary>
    /// A qualified name parsed from the text, still to be resolved to an element (KerML 8.2.3.5).
    /// </summary>
    public class QualifiedNameSyntax
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="QualifiedNameSyntax" /> class.
        /// </summary>
        /// <param name="segments">The segment names, with quotes removed and escape sequences replaced.</param>
        /// <param name="isGlobal">Whether the name starts with the global scope qualifier.</param>
        /// <param name="isConjugated">Whether the name is resolved to the conjugate of the element it names.</param>
        /// <param name="expectedMetaclass">The metaclass the grammar states for the element, or <c>null</c>.</param>
        /// <param name="startToken">The index of the first token of the name.</param>
        /// <param name="endToken">The index of the first token after the name.</param>
        public QualifiedNameSyntax(IReadOnlyList<string> segments, bool isGlobal, bool isConjugated, string expectedMetaclass, int startToken, int endToken)
        {
            this.Segments = segments;
            this.IsGlobal = isGlobal;
            this.IsConjugated = isConjugated;
            this.ExpectedMetaclass = expectedMetaclass;
            this.StartToken = startToken;
            this.EndToken = endToken;
        }

        /// <summary>
        /// Gets the segment names, with quotes removed and escape sequences replaced.
        /// </summary>
        public IReadOnlyList<string> Segments { get; }

        /// <summary>
        /// Gets a value indicating whether the name starts with the global scope qualifier <c>$</c>.
        /// </summary>
        public bool IsGlobal { get; }

        /// <summary>
        /// Gets a value indicating whether the grammar writes the reference as <c>~[QualifiedName]</c>.
        /// </summary>
        public bool IsConjugated { get; }

        /// <summary>
        /// Gets the metaclass the grammar states for the referenced element, or <c>null</c> when it states none.
        /// </summary>
        public string ExpectedMetaclass { get; }

        /// <summary>
        /// Gets the index of the first token of the name.
        /// </summary>
        public int StartToken { get; }

        /// <summary>
        /// Gets the index of the first token after the name.
        /// </summary>
        public int EndToken { get; }

        /// <summary>
        /// Renders the name as its segments joined by <c>::</c>.
        /// </summary>
        /// <returns>The rendered name.</returns>
        public override string ToString() => (this.IsGlobal ? "$::" : string.Empty) + string.Join("::", this.Segments);
    }
}
