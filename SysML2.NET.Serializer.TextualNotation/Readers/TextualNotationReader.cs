// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationReader.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// Reads KerML and SysML textual notation into models: parses, synthesizes the model elements and resolves the names.
    /// </summary>
    public class TextualNotationReader
    {
        /// <summary>
        /// The memberships of the root namespaces available besides the texts being read, or <c>null</c>.
        /// </summary>
        private readonly IGlobalNamespace globalNamespace;

        /// <summary>
        /// The provider of the implied specializations through which a type inherits members, or <c>null</c>.
        /// </summary>
        private readonly IImpliedRelationshipProvider impliedRelationshipProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationReader" /> class.
        /// </summary>
        /// <param name="globalNamespace">The memberships of the root namespaces available besides the texts being read, such as the model libraries, or <c>null</c>.</param>
        /// <param name="impliedRelationshipProvider">The provider of the implied specializations through which a type inherits members, which keeps what it computes for every element read; <c>null</c> to inherit through stated specializations only.</param>
        public TextualNotationReader(IGlobalNamespace globalNamespace = null, IImpliedRelationshipProvider impliedRelationshipProvider = null)
        {
            this.globalNamespace = globalNamespace;
            this.impliedRelationshipProvider = impliedRelationshipProvider;
        }

        /// <summary>
        /// Parses a text, leaving out each statement that does not conform to the grammar.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <returns>The syntax tree, with an error for each statement left out.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        public static SyntaxTree Parse(string text, TextualNotationLanguage language)
        {
            TextualNotationParser parser = language == TextualNotationLanguage.KerML ? new KerMLParser() : new SysMLParser();

            return parser.ParseWithRecovery(text);
        }

        /// <summary>
        /// Reads one text into a model.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <returns>The model, with a diagnostic for each statement left out and each name without resolution.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        public SyntaxModel Read(string text, TextualNotationLanguage language)
        {
            return this.Read([Parse(text, language)])[0];
        }

        /// <summary>
        /// Reads texts whose root namespaces are available to each other into models.
        /// </summary>
        /// <param name="texts">The texts, each with its language.</param>
        /// <returns>The models, in the order of the texts.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="texts" /> or one of the texts is <c>null</c>.</exception>
        public IReadOnlyList<SyntaxModel> Read(IEnumerable<(string Text, TextualNotationLanguage Language)> texts)
        {
            if (texts == null)
            {
                throw new ArgumentNullException(nameof(texts));
            }

            return this.Read([..texts.Select(text => Parse(text.Text, text.Language))]);
        }

        /// <summary>
        /// Synthesizes models from syntax trees and resolves their names relative to each other.
        /// </summary>
        /// <param name="trees">The syntax trees.</param>
        /// <returns>The models, in the order of the trees.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="trees" /> is <c>null</c>.</exception>
        public IReadOnlyList<SyntaxModel> Read(IReadOnlyList<SyntaxTree> trees)
        {
            if (trees == null)
            {
                throw new ArgumentNullException(nameof(trees));
            }

            var synthesizer = new ModelSynthesizer();
            var models = trees.Select(synthesizer.Synthesize).ToList();

            new NameResolver(this.globalNamespace, this.impliedRelationshipProvider).Resolve(models);

            return models;
        }
    }
}
