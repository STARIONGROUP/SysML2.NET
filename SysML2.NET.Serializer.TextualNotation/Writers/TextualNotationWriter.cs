// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationWriter.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Writers
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.NameResolution;

    /// <summary>
    /// Writes models as KerML and SysML textual notation.
    /// </summary>
    /// <remarks>
    /// The asynchronous methods write on a thread of the thread pool. Several models can be written at the same time when the
    /// factory of providers and the providers it gives can be used from several threads.
    /// </remarks>
    public class TextualNotationWriter
    {
        /// <summary>
        /// The encoding of a text written to a stream: UTF-8 without a byte order mark.
        /// </summary>
        private static readonly UTF8Encoding StreamEncoding = new(false);

        /// <summary>
        /// The other root namespaces available to the models.
        /// </summary>
        private readonly IReadOnlyList<INamespace> globalNamespaces;

        /// <summary>
        /// Creates the provider of the implied relationships for one writing, or <c>null</c>.
        /// </summary>
        private readonly Func<IImpliedRelationshipProvider> createImpliedRelationshipProvider;

        /// <summary>
        /// The references in the libraries that do not change, which every writing uses, or <c>null</c>.
        /// </summary>
        private readonly Lazy<RootNamespaceReferences> fixedReferences;

        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationWriter" /> class.
        /// </summary>
        /// <param name="globalNamespaces">The other root namespaces available to the models, such as the model libraries (KerML §8.2.3.5.2); without them an element they contain is written by its qualified name.</param>
        /// <param name="createImpliedRelationshipProvider">Creates a provider of the implied relationships that the models omit (KerML §8.4.2) for each writing, on the thread that writes, since a provider keeps what it computed while the model can change between two writings; without it a member inherited through one is written by a longer name.</param>
        /// <param name="fixedLibraries">The model libraries that do not change, which are available to the models as well, after <paramref name="globalNamespaces" /> unless they are among these; the references they contain are collected once for all writings, provided that <paramref name="globalNamespaces" /> has none of them or all of them together in the same order.</param>
        public TextualNotationWriter(IEnumerable<INamespace> globalNamespaces = null, Func<IImpliedRelationshipProvider> createImpliedRelationshipProvider = null, FixedLibraries fixedLibraries = null)
        {
            this.globalNamespaces = [..(globalNamespaces ?? []).Concat(fixedLibraries?.RootNamespaces ?? []).Distinct()];
            this.createImpliedRelationshipProvider = createImpliedRelationshipProvider;
            this.fixedReferences = fixedLibraries == null ? null : new Lazy<RootNamespaceReferences>(() => new RootNamespaceReferences(fixedLibraries.RootNamespaces));
        }

        /// <summary>
        /// Writes a model as a text.
        /// </summary>
        /// <param name="rootNamespace">The root namespace of the model, which does not change while it is written.</param>
        /// <param name="options">The choices between the forms of the notation, or <c>null</c> for the defaults.</param>
        /// <param name="cancellationToken">The token that cancels the writing.</param>
        /// <returns>The text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="rootNamespace" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The writing is cancelled.</exception>
        public string Write(INamespace rootNamespace, TextualNotationWriterOptions options = null, CancellationToken cancellationToken = default)
        {
            if (rootNamespace == null)
            {
                throw new ArgumentNullException(nameof(rootNamespace));
            }

            var choices = options ?? new TextualNotationWriterOptions();

            using var writerContext = new TextualNotationWriterContext(rootNamespace, this.globalNamespaces, this.createImpliedRelationshipProvider?.Invoke(), choices.Language, this.fixedReferences?.Value, cancellationToken)
            {
                EmitOperatorParentheses = choices.EmitOperatorParentheses,
                TransitionSourceNotation = choices.TransitionSourceNotation
            };

            var stringBuilder = new IndentedStringBuilder(choices.Language);
            NamespaceTextualNotationBuilder.BuildRootNamespace(rootNamespace, writerContext, stringBuilder);

            return stringBuilder.ToString();
        }

        /// <summary>
        /// Writes a model to a stream, as UTF-8 without a byte order mark.
        /// </summary>
        /// <param name="stream">The stream, which stays open; nothing is written to it until the whole text is there.</param>
        /// <param name="rootNamespace">The root namespace of the model, which does not change while it is written.</param>
        /// <param name="options">The choices between the forms of the notation, or <c>null</c> for the defaults.</param>
        /// <param name="cancellationToken">The token that cancels the writing of the text.</param>
        /// <exception cref="ArgumentNullException"><paramref name="stream" /> or <paramref name="rootNamespace" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The writing is cancelled.</exception>
        public void Write(Stream stream, INamespace rootNamespace, TextualNotationWriterOptions options = null, CancellationToken cancellationToken = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            var bytes = StreamEncoding.GetBytes(this.Write(rootNamespace, options, cancellationToken));
            stream.Write(bytes, 0, bytes.Length);
        }

        /// <summary>
        /// Writes a model as a text, without holding up the caller.
        /// </summary>
        /// <param name="rootNamespace">The root namespace of the model, which does not change while it is written.</param>
        /// <param name="options">The choices between the forms of the notation, or <c>null</c> for the defaults.</param>
        /// <param name="cancellationToken">The token that cancels the writing.</param>
        /// <returns>A task that gives the text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="rootNamespace" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The writing is cancelled.</exception>
        public Task<string> WriteAsync(INamespace rootNamespace, TextualNotationWriterOptions options = null, CancellationToken cancellationToken = default)
        {
            return rootNamespace == null
                ? throw new ArgumentNullException(nameof(rootNamespace))
                : Task.Run(() => this.Write(rootNamespace, options, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Writes a model to a stream, as UTF-8 without a byte order mark, without holding up the caller.
        /// </summary>
        /// <param name="stream">The stream, which stays open; nothing is written to it until the whole text is there.</param>
        /// <param name="rootNamespace">The root namespace of the model, which does not change while it is written.</param>
        /// <param name="options">The choices between the forms of the notation, or <c>null</c> for the defaults.</param>
        /// <param name="cancellationToken">The token that cancels the writing.</param>
        /// <returns>A task that ends when the text is written.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="stream" /> or <paramref name="rootNamespace" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The writing is cancelled.</exception>
        public async Task WriteAsync(Stream stream, INamespace rootNamespace, TextualNotationWriterOptions options = null, CancellationToken cancellationToken = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            var text = await this.WriteAsync(rootNamespace, options, cancellationToken).ConfigureAwait(false);

            await stream.WriteAsync(StreamEncoding.GetBytes(text).AsMemory(), cancellationToken).ConfigureAwait(false);
        }
    }
}
