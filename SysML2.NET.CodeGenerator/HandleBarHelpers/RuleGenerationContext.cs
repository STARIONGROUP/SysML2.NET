// ------------------------------------------------------------------------------------------------
// <copyright file="RuleGenerationContext.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.HandleBarHelpers
{
    using System.Collections.Generic;

    using System.Linq;

    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    using uml4net.CommonStructure;

    /// <summary>
    /// Provides context over the rule generation history
    /// </summary>
    internal class RuleGenerationContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RuleGenerationContext" /> class.
        /// </summary>
        /// <param name="namedElementToGenerate">The <see cref="INamedElement" /> used in the current generation</param>
        public RuleGenerationContext(INamedElement namedElementToGenerate)
        {
            this.NamedElementToGenerate = namedElementToGenerate;
        }

        /// <summary>
        /// Gets or sets the collection of <see cref="CursorDefinition" />
        /// </summary>
        public List<CursorDefinition> DefinedCursors { get; set; }

        /// <summary>
        /// Gets the collection of all available <see cref="TextualNotationRule" />
        /// </summary>
        public List<TextualNotationRule> AllRules { get; } = [];

        /// <summary>
        /// Gets or sets the <see cref="RuleElement" /> that called other rule
        /// </summary>
        public RuleElement CallerRule { get; set; }

        /// <summary>
        /// Gets the <see cref="INamedElement" /> that is used in the current generation
        /// </summary>
        public INamedElement NamedElementToGenerate { get; }

        /// <summary>
        /// Looks up a <see cref="TextualNotationRule" /> by name from <see cref="AllRules" />.
        /// </summary>
        /// <param name="ruleName">The grammar rule name to find</param>
        /// <returns>The matching rule, or <c>null</c> if not found</returns>
        public TextualNotationRule FindRule(string ruleName)
        {
            return this.AllRules.SingleOrDefault(x => x.RuleName == ruleName);
        }

        /// <summary>
        /// Queries the name of the method that builds a rule.
        /// </summary>
        /// <param name="ruleName">The name of the rule in the combined specification.</param>
        /// <returns>The name of the method, which states the language when each language has a method of its own.</returns>
        public string QueryBuilderMethodName(string ruleName)
        {
            return GrammarCombiner.QueryBuilderMethodName(ruleName, this.AllRules);
        }

        /// <summary>
        /// Gets or sets the current name of the variable to process
        /// </summary>
        public string CurrentVariableName { get; set; }

        /// <summary>
        /// Gets or sets the sibling elements of the current processing context,
        /// used to determine whether a trailing space should be suppressed.
        /// </summary>
        public IReadOnlyList<RuleElement> CurrentSiblingElements { get; set; }

        /// <summary>
        /// Gets or sets the index of the element currently being processed
        /// within <see cref="CurrentSiblingElements" />.
        /// </summary>
        public int CurrentElementIndex { get; set; }

        /// <summary>
        /// Gets the set of HandCoded method names that have already been emitted during the
        /// current rule's code generation. Used to suppress duplicate HandCoded fallback calls
        /// when multiple unresolvable grammar segments of the same rule each fall back to
        /// <c>Build{Rule}HandCoded</c> (e.g., a group and a trailing collection non-terminal).
        /// </summary>
        public HashSet<string> EmittedHandCodedCalls { get; } = [];

        /// <summary>
        /// Gets or sets a pending cursor move statement to be emitted inside the innermost
        /// consumption block of <c>ProcessNonTerminalElement</c>. This is set by
        /// <c>ProcessAssignmentElement</c> for <c>+=</c> assignments inside optional groups
        /// (<c>?</c> quantifier), ensuring the cursor only advances when the element was
        /// actually consumed by the builder call.
        /// </summary>
        public string PendingCursorMove { get; set; }

        /// <summary>
        /// Monotonically-incrementing counter used to produce unique narrowed-type-check pattern
        /// variable names (e.g. <c>owningMembership0</c>, <c>owningMembership1</c>) across the
        /// emission of a single rule body. Required because C# pattern-matching variables share
        /// the enclosing method scope, so emitting more than one
        /// <c>is IOwningMembership owningMembership</c> in distinct guards of the same generated
        /// method would collide (CS0136). Incremented by the narrowed-type-check emitter.
        /// </summary>
        public int NarrowedTypeCheckCounter { get; set; }

        /// <summary>
        /// Monotonically-incrementing counter used to produce unique loop-progress variable names
        /// (e.g. <c>positionBeforeBodyItem0</c>) across the emission of a single rule body. Required
        /// because a rule may emit more than one cursor loop into the same generated method, and the
        /// captured-position locals would otherwise collide (CS0128). Incremented by
        /// <c>RuleProcessor.EmitLoopProgressCapture</c>.
        /// </summary>
        public int LoopProgressCheckCounter { get; set; }

        /// <summary>
        /// Monotonically-incrementing counter used to produce unique role-based-consumption variable
        /// names (e.g. <c>elementAsOwningMembership0</c>) across the emission of a single rule body.
        /// Required because a <c>TryTake</c> out-variable shares the enclosing scope, so two role-based
        /// consumptions of the same target type in one generated method would collide (CS0136).
        /// Incremented by <c>RuleProcessor.TryEmitPinnedRuleConsumption</c>.
        /// </summary>
        public int TakenElementCounter { get; set; }

        /// <summary>
        /// Determines whether the next sibling element is a terminal that uses <c>AppendLine</c>
        /// (e.g., <c>{</c>, <c>}</c>, <c>;</c>), in which case a trailing space would be unnecessary.
        /// </summary>
        /// <returns><c>true</c> if the next sibling is a newline terminal; <c>false</c> otherwise</returns>
        public bool IsNextElementNewLineTerminal()
        {
            if (this.CurrentSiblingElements == null)
            {
                return false;
            }

            var nextIndex = this.CurrentElementIndex + 1;

            if (nextIndex >= this.CurrentSiblingElements.Count)
            {
                return false;
            }

            return this.CurrentSiblingElements[nextIndex] is TerminalElement { Value: "{" or "}" or ";" };
        }

        /// <summary>
        /// Determines whether the current element is the last in the sibling list,
        /// meaning no more content follows and a trailing space would be unnecessary.
        /// </summary>
        /// <returns><c>true</c> if this is the last element; <c>false</c> otherwise</returns>
        public bool IsLastElement()
        {
            if (this.CurrentSiblingElements == null)
            {
                return false;
            }

            return this.CurrentElementIndex + 1 >= this.CurrentSiblingElements.Count;
        }
    }
}
