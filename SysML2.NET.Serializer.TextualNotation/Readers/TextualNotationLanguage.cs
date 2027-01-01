// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationLanguage.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers
{
    /// <summary>
    /// The languages whose textual notation can be read and written.
    /// </summary>
    public enum TextualNotationLanguage
    {
        /// <summary>
        /// The Kernel Modeling Language, with the KerML reserved keywords and grammar.
        /// </summary>
        KerML,

        /// <summary>
        /// The Systems Modeling Language, with the SysML reserved keywords and grammar.
        /// </summary>
        SysML
    }
}
