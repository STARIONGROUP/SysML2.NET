// ------------------------------------------------------------------------------------------------
// <copyright file="ParserMethod.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Parsing
{
    /// <summary>
    /// One method of a generated parser, ready to be rendered by the parser template.
    /// </summary>
    public class ParserMethod
    {
        /// <summary>
        /// Gets the name of the method.
        /// </summary>
        public string Name { get; init; }

        /// <summary>
        /// Gets the modifiers of the method.
        /// </summary>
        public string Modifiers { get; init; }

        /// <summary>
        /// Gets the sentence that summarizes the method.
        /// </summary>
        public string Summary { get; init; }

        /// <summary>
        /// Gets the production the method parses, escaped for an XML documentation comment, or <c>null</c>.
        /// </summary>
        public string Production { get; init; }

        /// <summary>
        /// Gets the statements of the method.
        /// </summary>
        public string Body { get; init; }
    }
}
