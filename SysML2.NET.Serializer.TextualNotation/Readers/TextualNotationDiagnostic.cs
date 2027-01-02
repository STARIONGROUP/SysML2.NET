// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationDiagnostic.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers
{
    /// <summary>
    /// A problem found while reading textual notation, located in the source text.
    /// </summary>
    public class TextualNotationDiagnostic
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationDiagnostic" /> class.
        /// </summary>
        /// <param name="severity">The severity of the problem.</param>
        /// <param name="message">The description of the problem.</param>
        /// <param name="source">The source text the problem was found in.</param>
        /// <param name="start">The offset of the first character concerned.</param>
        /// <param name="length">The number of characters concerned.</param>
        public TextualNotationDiagnostic(DiagnosticSeverity severity, string message, SourceText source, int start, int length)
        {
            this.Severity = severity;
            this.Message = message;
            this.Start = start;
            this.Length = length;
            (this.Line, this.Column) = source.QueryLineAndColumn(start);
        }

        /// <summary>
        /// Gets the severity of the problem.
        /// </summary>
        public DiagnosticSeverity Severity { get; }

        /// <summary>
        /// Gets the description of the problem.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Gets the offset of the first character concerned.
        /// </summary>
        public int Start { get; }

        /// <summary>
        /// Gets the number of characters concerned.
        /// </summary>
        public int Length { get; }

        /// <summary>
        /// Gets the line of the first character concerned, starting at 1.
        /// </summary>
        public int Line { get; }

        /// <summary>
        /// Gets the column of the first character concerned, starting at 1.
        /// </summary>
        public int Column { get; }

        /// <summary>
        /// Renders the diagnostic as <c>line:column severity: message</c>.
        /// </summary>
        /// <returns>The rendered diagnostic.</returns>
        public override string ToString() => $"{this.Line}:{this.Column} {this.Severity}: {this.Message}";
    }
}
