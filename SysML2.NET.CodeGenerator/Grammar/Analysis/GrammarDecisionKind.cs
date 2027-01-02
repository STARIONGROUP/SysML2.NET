// ------------------------------------------------------------------------------------------------
// <copyright file="GrammarDecisionKind.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Analysis
{
    /// <summary>
    /// The kinds of point in a grammar at which a parser has to choose how to continue.
    /// </summary>
    public enum GrammarDecisionKind
    {
        /// <summary>
        /// The choice between the alternatives of a rule.
        /// </summary>
        RuleAlternatives,

        /// <summary>
        /// The choice between the alternatives of a group.
        /// </summary>
        GroupAlternatives,

        /// <summary>
        /// The choice between parsing and skipping an element carrying the <c>?</c> suffix.
        /// </summary>
        Optional,

        /// <summary>
        /// The choice between parsing another occurrence of an element carrying the <c>*</c> or <c>+</c>
        /// suffix and leaving the repetition.
        /// </summary>
        Repetition
    }
}
