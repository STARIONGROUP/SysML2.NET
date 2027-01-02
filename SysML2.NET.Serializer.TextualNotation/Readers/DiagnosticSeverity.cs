// ------------------------------------------------------------------------------------------------
// <copyright file="DiagnosticSeverity.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers
{
    /// <summary>
    /// The severities of a <see cref="TextualNotationDiagnostic" />.
    /// </summary>
    public enum DiagnosticSeverity
    {
        /// <summary>
        /// The text cannot be read as the model it is meant to express.
        /// </summary>
        Error,

        /// <summary>
        /// The text can be read, and the reader reports something the author should know.
        /// </summary>
        Warning
    }
}
