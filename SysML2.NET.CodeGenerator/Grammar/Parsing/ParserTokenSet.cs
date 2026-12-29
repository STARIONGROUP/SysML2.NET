// ------------------------------------------------------------------------------------------------
// <copyright file="ParserTokenSet.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Parsing
{
    /// <summary>
    /// A set of tokens a generated parser predicts with, ready to be rendered by the parser template.
    /// </summary>
    public class ParserTokenSet
    {
        /// <summary>
        /// Gets the name of the field that holds the set.
        /// </summary>
        public string Name { get; init; }

        /// <summary>
        /// Gets the arguments that construct the set.
        /// </summary>
        public string Arguments { get; init; }
    }
}
