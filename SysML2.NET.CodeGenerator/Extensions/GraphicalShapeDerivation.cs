// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeDerivation.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using SysML2.NET.CodeGenerator.Grammar.Model;

    /// <summary>
    /// Derives the facts about an image of the graphical notation that the graphical and textual grammars supply.
    /// </summary>
    internal sealed class GraphicalShapeDerivation
    {
        /// <summary>
        /// The graphical production whose alternatives, followed transitively, name every compartment (SysML 2.0 §8.2.3.1).
        /// </summary>
        private const string CompartmentProductionName = "compartment";

        /// <summary>
        /// The suffix of a compartment image's name, which the rest of the name follows as the compartment's title.
        /// </summary>
        private const string CompartmentImageSuffix = "-compartment";

        /// <summary>
        /// The characters that separate the keywords a graphical terminal holds, such as <c>'«assert constraint»'</c>.
        /// </summary>
        private static readonly char[] KeywordSeparators = ['«', '»', ' ', '-'];

        /// <summary>
        /// The graphical productions, by name.
        /// </summary>
        private readonly Dictionary<string, GraphicalNotationRule> productions;

        /// <summary>
        /// The graphical production that embeds each image, by image name.
        /// </summary>
        private readonly Dictionary<string, GraphicalNotationRule> imageProductions;

        /// <summary>
        /// The names of the productions the compartment production reaches through whole alternatives.
        /// </summary>
        private readonly HashSet<string> compartmentProductionNames;

        /// <summary>
        /// The textual alternatives that open with keywords, each with its mandatory keywords and the metaclass its rule builds.
        /// </summary>
        private readonly (string[] Keywords, string MetaclassName)[] keywordLedAlternatives;

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalShapeDerivation" /> class.
        /// </summary>
        /// <param name="specification">The loaded graphical notation.</param>
        /// <param name="textualRules">The rules of the textual notation.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="InvalidDataException">Thrown when the graphical notation declares no compartment production.</exception>
        public GraphicalShapeDerivation(GraphicalNotationSpecification specification, IEnumerable<TextualNotationRule> textualRules)
        {
            ArgumentNullException.ThrowIfNull(specification);
            ArgumentNullException.ThrowIfNull(textualRules);

            this.productions = specification.Rules.DistinctBy(rule => rule.RuleName).ToDictionary(rule => rule.RuleName);

            if (!this.productions.ContainsKey(CompartmentProductionName))
            {
                throw new InvalidDataException($"The graphical notation declares no '{CompartmentProductionName}' production.");
            }

            this.imageProductions = specification.Rules
                .SelectMany(rule => rule.QueryAllElements().OfType<GraphicalImageElement>().Select(image => (image.ImageName, Production: rule)))
                .DistinctBy(embedding => embedding.ImageName)
                .ToDictionary(embedding => embedding.ImageName, embedding => embedding.Production);

            this.compartmentProductionNames = this.QueryReachedProductionNames(CompartmentProductionName);

            this.keywordLedAlternatives =
            [
                ..textualRules.SelectMany(rule => rule.Alternatives.Select(alternative => (Keywords: QueryMandatoryKeywords(alternative), rule.EffectiveTarget,
                        alternative.Elements.Count)))
                    .Where(alternative => alternative.Keywords.Length > 0 && alternative.Count > alternative.Keywords.Length)
                    .Select(alternative => (alternative.Keywords, alternative.EffectiveTarget))
            ];
        }

        /// <summary>
        /// Derives the composition of an image: a compartment's title, which its image name spells, and nothing for any other shape.
        /// </summary>
        /// <param name="imageName">The image file name without its extension.</param>
        /// <param name="kind">The role the shape plays in a diagram.</param>
        /// <returns>The title as a quoted terminal, or an empty composition when the shape is not a compartment.</returns>
        public static string DeriveComposition(string imageName, GraphicalShapeKind kind)
        {
            if (kind != GraphicalShapeKind.Compartment)
            {
                return string.Empty;
            }

            var title = imageName.EndsWith(CompartmentImageSuffix, StringComparison.Ordinal) ? imageName[..^CompartmentImageSuffix.Length] : imageName;
            return $"'{title.Replace('-', ' ')}'";
        }

        /// <summary>
        /// Returns the clause of the production that embeds an image.
        /// </summary>
        /// <param name="imageName">The image file name without its extension.</param>
        /// <returns>The clause number, or <see langword="null" /> when no production embeds the image.</returns>
        public string QueryClause(string imageName) => this.imageProductions.GetValueOrDefault(imageName)?.Clause;

        /// <summary>
        /// Derives the role of a shape: an edge joins two edge ends, a compartment is reached from the compartment production, and any other shape is a node.
        /// </summary>
        /// <param name="imageName">The image file name without its extension.</param>
        /// <param name="composition">The image's content.</param>
        /// <returns>The derived <see cref="GraphicalShapeKind" />.</returns>
        public GraphicalShapeKind DeriveKind(string imageName, GraphicalNotationRule composition)
        {
            if (composition.QueryAllElements().OfType<GraphicalEdgeEndElement>().Count() >= 2)
            {
                return GraphicalShapeKind.Edge;
            }

            return this.imageProductions.TryGetValue(imageName, out var production) && this.compartmentProductionNames.Contains(production.RuleName)
                ? GraphicalShapeKind.Compartment
                : GraphicalShapeKind.Node;
        }

        /// <summary>
        /// Derives the metaclass a node presents from its name compartment, whose keywords open exactly one textual rule's metaclass.
        /// </summary>
        /// <param name="composition">The node's content, whose first graphical production is its name compartment.</param>
        /// <returns>The metaclass name, or <see langword="null" /> when the keywords are missing or match no single metaclass.</returns>
        public string DeriveMetaclassName(GraphicalNotationRule composition)
        {
            var nameCompartment = composition.QueryAllElements().OfType<GraphicalNonTerminalElement>()
                .Where(reference => !reference.IsTextualReference)
                .Select(reference => this.productions.GetValueOrDefault(reference.Name))
                .FirstOrDefault(production => production != null);

            var keywords = nameCompartment == null ? [] : QueryNameKeywords(nameCompartment);

            var candidates = this.keywordLedAlternatives
                .Where(alternative => alternative.Keywords.Length <= keywords.Count && alternative.Keywords.SequenceEqual(keywords.Take(alternative.Keywords.Length)))
                .ToList();

            if (candidates.Count == 0)
            {
                return null;
            }

            var longestMatch = candidates.Max(candidate => candidate.Keywords.Length);
            var metaclassNames = candidates.Where(candidate => candidate.Keywords.Length == longestMatch).Select(candidate => candidate.MetaclassName).Distinct().ToList();

            return metaclassNames.Count == 1 ? metaclassNames[0] : null;
        }

        /// <summary>
        /// Returns the keywords a textual alternative always writes, in order.
        /// </summary>
        /// <param name="alternative">The textual alternative.</param>
        /// <returns>The keywords of its top-level terminals that carry no suffix.</returns>
        private static string[] QueryMandatoryKeywords(Alternatives alternative)
            => [..alternative.Elements.OfType<TerminalElement>().Where(terminal => string.IsNullOrWhiteSpace(terminal.Suffix)).Select(terminal => terminal.Value)];

        /// <summary>
        /// Returns the keywords a name compartment always shows, in order.
        /// </summary>
        /// <param name="nameCompartment">The name compartment production.</param>
        /// <returns>The keywords, or none when the production offers a choice of keywords.</returns>
        private static List<string> QueryNameKeywords(GraphicalNotationRule nameCompartment)
        {
            if (nameCompartment.Alternatives.Count != 1 || nameCompartment.Alternatives[0].Elements.Exists(element => element is GraphicalGroupElement { Suffix: null }))
            {
                return [];
            }

            return
            [
                ..nameCompartment.Alternatives[0].Elements.OfType<GraphicalTerminalElement>()
                    .Where(terminal => terminal.Suffix == null)
                    .SelectMany(terminal => terminal.Value.Split(KeywordSeparators, StringSplitOptions.RemoveEmptyEntries))
            ];
        }

        /// <summary>
        /// Returns the names of the productions a production reaches through alternatives that each name one production.
        /// </summary>
        /// <param name="productionName">The production to start from.</param>
        /// <returns>The names reached, excluding the start unless a cycle returns to it.</returns>
        private HashSet<string> QueryReachedProductionNames(string productionName)
        {
            var reached = new HashSet<string>();
            var pending = new Stack<string>([productionName]);

            while (pending.Count > 0)
            {
                foreach (var referenceName in this.QueryWholeAlternativeReferences(pending.Pop()).Where(referenceName => !reached.Contains(referenceName)))
                {
                    reached.Add(referenceName);
                    pending.Push(referenceName);
                }
            }

            return reached;
        }

        /// <summary>
        /// Returns the productions named by the alternatives of a production that consist of that name alone.
        /// </summary>
        /// <param name="productionName">The production whose alternatives are read.</param>
        /// <returns>The referenced names, or none when the production is unknown or embeds an image.</returns>
        private IEnumerable<string> QueryWholeAlternativeReferences(string productionName)
        {
            if (!this.productions.TryGetValue(productionName, out var production) || production.QueryAllElements().OfType<GraphicalImageElement>().Any())
            {
                return [];
            }

            return production.Alternatives
                .Where(alternative => alternative.Elements.Count == 1)
                .Select(alternative => alternative.Elements[0])
                .OfType<GraphicalNonTerminalElement>()
                .Where(reference => !reference.IsTextualReference)
                .Select(reference => reference.Name);
        }
    }
}
