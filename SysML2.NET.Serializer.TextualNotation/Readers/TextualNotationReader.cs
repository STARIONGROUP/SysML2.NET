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
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// Reads KerML and SysML textual notation into models: parses, synthesizes the model elements and resolves the names.
    /// </summary>
    /// <remarks>
    /// The asynchronous methods read on a thread of the thread pool. Several readings can be under way at the same time when
    /// the global namespace, the factory of providers and the providers it gives can be used from several threads.
    /// </remarks>
    public class TextualNotationReader
    {
        /// <summary>
        /// The number of characters read from a stream at a time.
        /// </summary>
        private const int BufferSize = 16384;

        /// <summary>
        /// The memberships of the root namespaces available besides the texts being read, or <c>null</c>.
        /// </summary>
        private readonly IGlobalNamespace globalNamespace;

        /// <summary>
        /// Creates the provider of the implied specializations for one reading, or <c>null</c>.
        /// </summary>
        private readonly Func<IImpliedRelationshipProvider> createImpliedRelationshipProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationReader" /> class.
        /// </summary>
        /// <param name="globalNamespace">The memberships of the root namespaces available besides the texts being read, such as the model libraries, or <c>null</c>.</param>
        /// <param name="createImpliedRelationshipProvider">Creates a provider of the implied specializations through which a type inherits members for each reading, on the thread that reads, since a provider keeps what it computed for the elements of one reading; <c>null</c> to inherit through stated specializations only.</param>
        public TextualNotationReader(IGlobalNamespace globalNamespace = null, Func<IImpliedRelationshipProvider> createImpliedRelationshipProvider = null)
        {
            this.globalNamespace = globalNamespace;
            this.createImpliedRelationshipProvider = createImpliedRelationshipProvider;
        }

        /// <summary>
        /// Parses a text, leaving out each statement that does not conform to the grammar.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <param name="cancellationToken">The token that cancels the parse.</param>
        /// <returns>The syntax tree, with an error for each statement left out.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The parse is cancelled.</exception>
        public static SyntaxTree Parse(string text, TextualNotationLanguage language, CancellationToken cancellationToken = default)
        {
            TextualNotationParser parser = language == TextualNotationLanguage.KerML ? new KerMLParser() : new SysMLParser();

            return parser.ParseWithRecovery(text, cancellationToken);
        }

        /// <summary>
        /// Reads one text into a model.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>The model, with a diagnostic for each statement left out and each name without resolution.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The reading is cancelled.</exception>
        public SyntaxModel Read(string text, TextualNotationLanguage language, CancellationToken cancellationToken = default)
        {
            return this.Read([Parse(text, language, cancellationToken)], cancellationToken)[0];
        }

        /// <summary>
        /// Reads texts whose root namespaces are available to each other into models.
        /// </summary>
        /// <param name="texts">The texts, each with its language.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>The models, in the order of the texts.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="texts" /> or one of the texts is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The reading is cancelled.</exception>
        public IReadOnlyList<SyntaxModel> Read(IEnumerable<(string Text, TextualNotationLanguage Language)> texts, CancellationToken cancellationToken = default)
        {
            if (texts == null)
            {
                throw new ArgumentNullException(nameof(texts));
            }

            return this.Read([..texts.Select(text => Parse(text.Text, text.Language, cancellationToken))], cancellationToken);
        }

        /// <summary>
        /// Synthesizes models from syntax trees and resolves their names relative to each other.
        /// </summary>
        /// <param name="trees">The syntax trees.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>The models, in the order of the trees.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="trees" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The reading is cancelled.</exception>
        public IReadOnlyList<SyntaxModel> Read(IReadOnlyList<SyntaxTree> trees, CancellationToken cancellationToken = default)
        {
            if (trees == null)
            {
                throw new ArgumentNullException(nameof(trees));
            }

            var synthesizer = new ModelSynthesizer();
            var models = trees.Select(tree => synthesizer.Synthesize(tree, cancellationToken)).ToList();

            new NameResolver(this.globalNamespace, this.createImpliedRelationshipProvider?.Invoke()).Resolve(models, cancellationToken);

            return models;
        }

        /// <summary>
        /// Reads one text into a model, without holding up the caller.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>A task that gives the model, with a diagnostic for each statement left out and each name without resolution.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The reading is cancelled.</exception>
        public Task<SyntaxModel> ReadAsync(string text, TextualNotationLanguage language, CancellationToken cancellationToken = default)
        {
            return text == null
                ? throw new ArgumentNullException(nameof(text))
                : Task.Run(() => this.Read(text, language, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Reads the text of a stream into a model, without holding up the caller.
        /// </summary>
        /// <param name="stream">The stream, which stays open; its text is UTF-8 unless it starts with the byte order mark of another encoding.</param>
        /// <param name="language">The language of the text.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>A task that gives the model, with a diagnostic for each statement left out and each name without resolution.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="stream" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The reading is cancelled.</exception>
        public async Task<SyntaxModel> ReadAsync(Stream stream, TextualNotationLanguage language, CancellationToken cancellationToken = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            var text = await ReadToEndAsync(stream, cancellationToken).ConfigureAwait(false);

            return await this.ReadAsync(text, language, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Reads texts whose root namespaces are available to each other into models, without holding up the caller.
        /// </summary>
        /// <param name="texts">The texts, each with its language.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>A task that gives the models, in the order of the texts.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="texts" /> or one of the texts is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The reading is cancelled.</exception>
        public Task<IReadOnlyList<SyntaxModel>> ReadAsync(IEnumerable<(string Text, TextualNotationLanguage Language)> texts, CancellationToken cancellationToken = default)
        {
            if (texts == null)
            {
                throw new ArgumentNullException(nameof(texts));
            }

            var taken = texts.ToList();

            return Task.Run(() => this.Read(taken, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Reads the text of a stream.
        /// </summary>
        /// <param name="stream">The stream, which stays open.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>A task that gives the text.</returns>
        private static async Task<string> ReadToEndAsync(Stream stream, CancellationToken cancellationToken)
        {
            using var streamReader = new StreamReader(stream, Encoding.UTF8, true, BufferSize, true);

            var text = new StringBuilder();
            var buffer = new char[BufferSize];
            var count = await streamReader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);

            while (count != 0)
            {
                text.Append(buffer, 0, count);
                count = await streamReader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            }

            return text.ToString();
        }
    }
}
