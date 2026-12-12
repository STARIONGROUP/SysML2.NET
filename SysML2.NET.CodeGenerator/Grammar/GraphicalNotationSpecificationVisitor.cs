// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalNotationSpecificationVisitor.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;

    using SysML2.NET.CodeGenerator.Grammar.Model;

    /// <summary>
    /// Custom <see cref="kgbnfBaseVisitor{Result}" /> to read a <see cref="GraphicalNotationSpecification" />
    /// </summary>
    public class GraphicalNotationSpecificationVisitor : kgbnfBaseVisitor<object>
    {
        /// <summary>
        /// Matches the <c>src</c> attribute of an embedded image.
        /// </summary>
        private static readonly Regex ImageSourcePattern = new("src=\"(?<source>[^\"]+)\"", RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

        /// <summary>
        /// Matches a comment that opens the section of a clause, capturing the clause number.
        /// </summary>
        private static readonly Regex ClauseCommentPattern = new(@"^\s*//\s*Clause\s+(?<clause>\d+(?:\.\d+)+)", RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

        /// <summary>
        /// The clause comments of the visited source, with the line of each.
        /// </summary>
        private readonly (int Line, string Clause)[] clauseComments;

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalNotationSpecificationVisitor" /> class, which leaves each production's clause unset.
        /// </summary>
        public GraphicalNotationSpecificationVisitor() : this(string.Empty)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalNotationSpecificationVisitor" /> class.
        /// </summary>
        /// <param name="source">The parsed grammar text, whose clause comments give each production its clause.</param>
        public GraphicalNotationSpecificationVisitor(string source)
        {
            this.clauseComments =
            [
                ..(source ?? string.Empty).Split('\n')
                    .Select((line, lineIndex) => (Line: lineIndex + 1, Match: ClauseCommentPattern.Match(line)))
                    .Where(comment => comment.Match.Success)
                    .Select(comment => (comment.Line, comment.Match.Groups["clause"].Value))
            ];
        }

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.alternative" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalAlternatives" />.</returns>
        public override object VisitAlternative(kgbnfParser.AlternativeContext context)
        {
            var alternatives = new GraphicalAlternatives();
            alternatives.Elements.AddRange(context.element().Select(element => (GraphicalRuleElement)this.Visit(element)));
            return alternatives;
        }

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.alternatives" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as a list of <see cref="GraphicalAlternatives" />.</returns>
        public override object VisitAlternatives(kgbnfParser.AlternativesContext context)
            => context.alternative().Select(alternative => (GraphicalAlternatives)this.Visit(alternative)).ToList();

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.edge_end" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalEdgeEndElement" />.</returns>
        public override object VisitEdge_end(kgbnfParser.Edge_endContext context)
            => new GraphicalEdgeEndElement
            {
                Name = context.name.Text,
                Suffix = context.suffix?.GetText()
            };

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.group" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalGroupElement" />.</returns>
        public override object VisitGroup(kgbnfParser.GroupContext context)
        {
            var group = new GraphicalGroupElement
            {
                Suffix = context.suffix?.GetText()
            };

            group.Alternatives.AddRange((IEnumerable<GraphicalAlternatives>)this.Visit(context.alternatives()));
            return group;
        }

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.image" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalImageElement" />.</returns>
        public override object VisitImage(kgbnfParser.ImageContext context)
            => new GraphicalImageElement
            {
                ImageName = Path.GetFileNameWithoutExtension(ImageSourcePattern.Match(context.GetText()).Groups["source"].Value)
            };

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.non_terminal" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalNonTerminalElement" />.</returns>
        public override object VisitNon_terminal(kgbnfParser.Non_terminalContext context)
            => new GraphicalNonTerminalElement
            {
                Name = context.name.Text,
                IsTextualReference = context.name.Type == kgbnfLexer.TEXTUAL_NAME,
                Suffix = context.suffix?.GetText()
            };

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.rule_definition" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalNotationRule" />.</returns>
        public override object VisitRule_definition(kgbnfParser.Rule_definitionContext context)
        {
            var rule = new GraphicalNotationRule
            {
                RuleName = context.name.Text,
                IsPartial = context.op.Type == kgbnfLexer.PARTIAL_ASSIGN,
                Clause = Array.FindLast(this.clauseComments, comment => comment.Line < context.Start.Line).Clause
            };

            rule.Alternatives.AddRange((IEnumerable<GraphicalAlternatives>)this.Visit(context.rule_body));
            return rule;
        }

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.specification" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalNotationSpecification" />.</returns>
        public override object VisitSpecification(kgbnfParser.SpecificationContext context)
        {
            var specification = new GraphicalNotationSpecification();
            specification.Rules.AddRange(context.rule_definition().Select(rule => (GraphicalNotationRule)this.Visit(rule)));
            return specification;
        }

        /// <summary>
        /// Visits a parse tree produced by <see cref="kgbnfParser.terminal" />.
        /// </summary>
        /// <param name="context">The parse tree.</param>
        /// <returns>The visitor result, as <see cref="GraphicalTerminalElement" />.</returns>
        public override object VisitTerminal(kgbnfParser.TerminalContext context)
            => new GraphicalTerminalElement
            {
                Value = context.val.Text.Trim('\''),
                Suffix = context.suffix?.GetText()
            };
    }
}
