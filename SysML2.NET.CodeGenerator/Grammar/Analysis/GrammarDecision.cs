// ------------------------------------------------------------------------------------------------
// <copyright file="GrammarDecision.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Analysis
{
    using System.Collections.Generic;

    using SysML2.NET.CodeGenerator.Grammar.Model;

    /// <summary>
    /// A point in a grammar rule at which a parser has to choose how to continue, with the tokens
    /// that select each choice.
    /// </summary>
    public class GrammarDecision
    {
        /// <summary>
        /// Gets the rule the decision belongs to.
        /// </summary>
        public TextualNotationRule Rule { get; init; }

        /// <summary>
        /// Gets the kind of decision.
        /// </summary>
        public GrammarDecisionKind Kind { get; init; }

        /// <summary>
        /// Gets the position of the decision inside the rule, as alternative and element indexes
        /// starting at 1; empty for the alternatives of the rule itself.
        /// </summary>
        public string Path { get; init; }

        /// <summary>
        /// Gets the tokens that select each choice, in grammar order; for an
        /// <see cref="GrammarDecisionKind.Optional" /> or <see cref="GrammarDecisionKind.Repetition" />
        /// decision the first entry selects the element and the second what follows it.
        /// </summary>
        public IReadOnlyList<IReadOnlySet<string>> PredictSets { get; init; }

        /// <summary>
        /// Gets the tokens that select more than one choice.
        /// </summary>
        public IReadOnlySet<string> ConflictTokens { get; init; }

        /// <summary>
        /// Gets a value indicating whether one token of lookahead selects exactly one choice.
        /// </summary>
        public bool IsDecidableWithOneToken => this.ConflictTokens.Count == 0;
    }
}
