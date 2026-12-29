// ------------------------------------------------------------------------------------------------
// <copyright file="TokenKind.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Lexing
{
    /// <summary>
    /// The kinds of lexical token of the textual notation (KerML 8.2.2).
    /// </summary>
    public enum TokenKind
    {
        /// <summary>
        /// A basic or unrestricted name that is not a reserved keyword.
        /// </summary>
        Name,

        /// <summary>
        /// A reserved keyword of the language being read.
        /// </summary>
        Keyword,

        /// <summary>
        /// A symbol.
        /// </summary>
        Symbol,

        /// <summary>
        /// A string value in double quotes.
        /// </summary>
        StringValue,

        /// <summary>
        /// A sequence of decimal digits.
        /// </summary>
        DecimalValue,

        /// <summary>
        /// A decimal value followed by an exponent.
        /// </summary>
        ExponentialValue,

        /// <summary>
        /// A regular comment, which is the body of a comment or documentation element.
        /// </summary>
        RegularComment,

        /// <summary>
        /// Text that forms no lexical element.
        /// </summary>
        Unknown,

        /// <summary>
        /// The end of the text.
        /// </summary>
        EndOfInput
    }
}
