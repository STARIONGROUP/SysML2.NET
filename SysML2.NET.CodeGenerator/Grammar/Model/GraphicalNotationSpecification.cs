// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalNotationSpecification.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Model
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Provides access to all <see cref="GraphicalNotationRule" /> defined in the graphical notation specification
    /// </summary>
    public class GraphicalNotationSpecification
    {
        /// <summary>
        /// Gets the <see cref="GraphicalNotationRule" />s in declaration order, one per production definition
        /// </summary>
        public List<GraphicalNotationRule> Rules { get; } = [];

        /// <summary>
        /// Queries the images a production offers as alternatives: each alternative that is an image, or that names a production made of images
        /// </summary>
        /// <param name="production">The <see cref="GraphicalNotationRule" /> whose alternatives are read</param>
        /// <returns>The image names, in alternative order</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="production" /> is null</exception>
        public IReadOnlyList<string> QueryAlternativeImageNames(GraphicalNotationRule production)
        {
            ArgumentNullException.ThrowIfNull(production);

            return
            [
                ..production.Alternatives.Where(alternative => alternative.Elements.Count == 1).SelectMany(alternative => alternative.Elements[0] switch
                {
                    GraphicalImageElement image => [image.ImageName],
                    GraphicalNonTerminalElement { IsTextualReference: false } reference
                        => this.Rules.Find(rule => rule.RuleName == reference.Name) is { } referencedProduction ? QueryLeadingImageNames(referencedProduction) : [],
                    _ => []
                })
            ];
        }

        /// <summary>
        /// Queries the names of the images that the productions embed
        /// </summary>
        /// <returns>The distinct image names, in declaration order</returns>
        public IReadOnlyList<string> QueryImageNames()
            => [..this.Rules.SelectMany(rule => rule.QueryAllElements()).OfType<GraphicalImageElement>().Select(image => image.ImageName).Distinct()];

        /// <summary>
        /// Queries the references that name no rule: textual names against the textual notation rules, graphical names against
        /// <see cref="Rules" />
        /// </summary>
        /// <param name="textualRuleNames">The names of the textual notation rules</param>
        /// <returns>The distinct unresolved references, with the production that holds each</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="textualRuleNames" /> is null</exception>
        public IReadOnlyList<(string RuleName, string ReferenceName)> QueryUnresolvedReferences(IReadOnlySet<string> textualRuleNames)
            => this.QueryUnresolvedReferences(this.Rules, textualRuleNames);

        /// <summary>
        /// Queries the references of the given rules that name no rule: textual names against the textual notation rules, graphical
        /// names against <see cref="Rules" />
        /// </summary>
        /// <param name="rules">The <see cref="GraphicalNotationRule" />s whose references are resolved</param>
        /// <param name="textualRuleNames">The names of the textual notation rules</param>
        /// <returns>The distinct unresolved references, with the rule that holds each</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="rules" /> or <paramref name="textualRuleNames" /> is null</exception>
        public IReadOnlyList<(string RuleName, string ReferenceName)> QueryUnresolvedReferences(IEnumerable<GraphicalNotationRule> rules, IReadOnlySet<string> textualRuleNames)
        {
            ArgumentNullException.ThrowIfNull(rules);
            ArgumentNullException.ThrowIfNull(textualRuleNames);

            var productionNames = this.Rules.Select(rule => rule.RuleName).ToHashSet();

            return
            [
                ..rules
                    .SelectMany(rule => rule.QueryAllElements().Select(element => (rule.RuleName, ReferenceName: element switch
                    {
                        GraphicalNonTerminalElement { IsTextualReference: true } textualReference
                            when !textualRuleNames.Contains(textualReference.Name) => textualReference.Name,
                        GraphicalNonTerminalElement { IsTextualReference: false } graphicalReference
                            when !productionNames.Contains(graphicalReference.Name) => graphicalReference.Name,
                        GraphicalEdgeEndElement edgeEnd when !productionNames.Contains(edgeEnd.Name) => edgeEnd.Name,
                        _ => null
                    })))
                    .Where(reference => reference.ReferenceName != null)
                    .Distinct()
            ];
        }

        /// <summary>
        /// Queries the images that open the alternatives of a production
        /// </summary>
        /// <param name="production">The <see cref="GraphicalNotationRule" /> whose alternatives are read</param>
        /// <returns>The image names, in alternative order</returns>
        private static IEnumerable<string> QueryLeadingImageNames(GraphicalNotationRule production)
            => production.Alternatives
                .Where(alternative => alternative.Elements.Count > 0)
                .Select(alternative => alternative.Elements[0])
                .OfType<GraphicalImageElement>()
                .Select(image => image.ImageName);
    }
}
