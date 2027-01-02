// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationWorkspace.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Workspace
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.NameResolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// A set of texts whose root namespaces are available to each other, each kept together with the model read from
    /// it, so that an edited text can be submitted and the models follow.
    /// </summary>
    /// <remarks>
    /// A submitted text is read as a whole. The documents that looked for a name in the document, or for a name it
    /// declares at its root, are read again with it, and so on from those; every other document keeps its model. In
    /// a document that is read again an element keeps its identifier where <see cref="ElementIdentityCarrier" /> finds
    /// its counterpart, and is a new object. The
    /// workspace is not safe for use from several threads.
    /// </remarks>
    public class TextualNotationWorkspace
    {
        /// <summary>
        /// The memberships of the root namespaces available besides the documents, or <c>null</c>.
        /// </summary>
        private readonly IGlobalNamespace globalNamespace;

        /// <summary>
        /// Creates the provider of the implied specializations for one reading of the documents, or <c>null</c>.
        /// </summary>
        private readonly Func<IImpliedRelationshipProvider> createImpliedRelationshipProvider;

        /// <summary>
        /// The documents, in the order they were added.
        /// </summary>
        private readonly List<TextualNotationDocument> documents = [];

        /// <summary>
        /// The implied specializations computed for the elements of the documents and of the global namespace.
        /// </summary>
        private readonly ImpliedSpecializationCache impliedSpecializations = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationWorkspace" /> class.
        /// </summary>
        /// <param name="globalNamespace">The memberships of the root namespaces available besides the documents, such as the model libraries, or <c>null</c>.</param>
        /// <param name="createImpliedRelationshipProvider">Creates a provider of implied specializations for each reading, since a provider keeps what it computed for the elements of one reading; <c>null</c> to inherit through stated specializations only.</param>
        public TextualNotationWorkspace(IGlobalNamespace globalNamespace = null, Func<IImpliedRelationshipProvider> createImpliedRelationshipProvider = null)
        {
            this.globalNamespace = globalNamespace;
            this.createImpliedRelationshipProvider = createImpliedRelationshipProvider;
        }

        /// <summary>
        /// Gets the documents, in the order they were added.
        /// </summary>
        public IReadOnlyList<TextualNotationDocument> Documents => this.documents;

        /// <summary>
        /// Adds a document and reads its text; a statement that does not conform to the grammar is left out of the model.
        /// </summary>
        /// <param name="name">The name of the document, which no other document of the workspace has.</param>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <returns>The document, whose model holds the diagnostics of the text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name" /> or <paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The workspace has a document of that name.</exception>
        public TextualNotationDocument Add(string name, string text, TextualNotationLanguage language)
        {
            return this.AddRange([(name, text, language)])[0];
        }

        /// <summary>
        /// Adds documents and reads their texts in one reading of the workspace; a statement that does not conform to
        /// the grammar is left out of the model.
        /// </summary>
        /// <param name="texts">The name, the text and the language of each document; no two documents of the workspace share a name.</param>
        /// <returns>The documents, in the order given, whose models hold the diagnostics of their texts.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="texts" />, a name or a text is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">A name is given twice or the workspace has a document of that name.</exception>
        public IReadOnlyList<TextualNotationDocument> AddRange(IEnumerable<(string Name, string Text, TextualNotationLanguage Language)> texts)
        {
            if (texts == null)
            {
                throw new ArgumentNullException(nameof(texts));
            }

            var added = new List<(TextualNotationDocument Document, SyntaxTree Tree)>();

            foreach (var (name, text, language) in texts)
            {
                if (name == null)
                {
                    throw new ArgumentNullException(nameof(texts), "The name of a document is null.");
                }

                if (this.documents.Exists(existing => existing.Name == name) || added.Exists(existing => existing.Document.Name == name))
                {
                    throw new ArgumentException($"The workspace has a document named '{name}'.", nameof(texts));
                }

                added.Add((new TextualNotationDocument(name, language), TextualNotationReader.Parse(text, language)));
            }

            if (added.Count == 0)
            {
                return [];
            }

            var models = this.Read([..this.documents, ..added.Select(entry => entry.Document)], added.ToDictionary(entry => entry.Document, entry => entry.Tree), []);

            this.documents.AddRange(added.Select(entry => entry.Document));
            this.Apply(models);

            return [..added.Select(entry => entry.Document)];
        }

        /// <summary>
        /// Removes a document and reads again the documents that looked for a name in it.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <returns><c>true</c> when the document was in the workspace.</returns>
        public bool Remove(TextualNotationDocument document)
        {
            if (!this.documents.Contains(document))
            {
                return false;
            }

            var models = this.Read([..this.documents.Where(other => other != document)], [], [document]);

            this.documents.Remove(document);
            this.Apply(models);

            if (document.Model != null)
            {
                this.impliedSpecializations.Forget(document.Model.Elements);
            }

            return true;
        }

        /// <summary>
        /// Submits the edited text of a document: when it conforms to the grammar the document takes it and the
        /// documents the change can affect are read again.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="text">The edited text of the whole document.</param>
        /// <returns>The outcome; a text with a syntax error anywhere is not accepted and leaves the workspace as it is.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="document" /> or <paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The document is not in the workspace.</exception>
        public SubmissionResult Submit(TextualNotationDocument document, string text)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            if (!this.documents.Contains(document))
            {
                throw new ArgumentException("The document is not in the workspace.", nameof(document));
            }

            var tree = TextualNotationReader.Parse(text, document.Language);

            if (!tree.IsValid)
            {
                var otherRoots = this.documents.Where(other => other != document).Select(other => other.Model.Root);
                var available = new LayeredGlobalNamespace(new DocumentRootIndex(otherRoots), this.globalNamespace);

                return new SubmissionResult(false, new TextualNotationReader(available, this.createImpliedRelationshipProvider?.Invoke()).Read([tree])[0]);
            }

            this.Apply(this.Read(this.documents, new Dictionary<TextualNotationDocument, SyntaxTree> { [document] = tree }, []));

            return new SubmissionResult(true, document.Model);
        }

        /// <summary>
        /// Submits the edited text of one element of a document: the text of the element is replaced and the text of
        /// the document submitted.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="element">The element, which is read from the text of the document.</param>
        /// <param name="text">The edited text of the element, which is not blank; a visibility or <c>then</c> before the element is not part of it.</param>
        /// <returns>The outcome; a text with a syntax error anywhere in the document is not accepted and leaves the workspace as it is.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The document is not in the workspace, the element is not read from its text, or the text is blank or does not close a comment, note, name or string it opens.</exception>
        public SubmissionResult Submit(TextualNotationDocument document, IElement element, string text)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new ArgumentException("The text of an element is not blank.", nameof(text));
            }

            if (!document.TryQuerySpan(element, out var start, out var length))
            {
                throw new ArgumentException("The element is not read from the text of the document.", nameof(element));
            }

            var before = document.Text.Substring(0, start);
            var after = document.Text.Substring(start + length);
            var lastLine = text.Substring(text.LastIndexOf('\n') + 1);
            var edited = lastLine.Contains("//") ? text + "\n" : text;

            if (CountTokens(before + edited + after, document.Language) != CountTokens(before, document.Language) + CountTokens(edited, document.Language) + CountTokens(after, document.Language))
            {
                throw new ArgumentException("The text of an element holds a comment, note, name or string that is not closed.", nameof(text));
            }

            return this.Submit(document, before + edited + after);
        }

        /// <summary>
        /// Counts the tokens of a text, the end of the input left out.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <returns>The number of tokens.</returns>
        private static int CountTokens(string text, TextualNotationLanguage language) => Lexer.Tokenize(text, language).Tokens.Count - 1;

        /// <summary>
        /// Queries the names under which a model makes the members of its root namespace available.
        /// </summary>
        /// <param name="model">The model, or <c>null</c>.</param>
        /// <returns>The names and short names, whatever the visibility of the membership.</returns>
        private static IEnumerable<string> QueryRootNames(SyntaxModel model)
        {
            return (model?.Root?.OwnedRelationship.OfType<IMembership>() ?? [])
                .Select(QualifiedNameResolution.QueryDeclaredNames)
                .SelectMany(names => new[] { names.Name, names.ShortName })
                .Where(name => name != null);
        }

        /// <summary>
        /// Reads the models of the documents that a change can affect, without changing the workspace.
        /// </summary>
        /// <param name="remaining">The documents of the workspace after the change, in order.</param>
        /// <param name="newTrees">The new syntax tree of each document that is added or takes an edited text.</param>
        /// <param name="removed">The documents that leave the workspace.</param>
        /// <returns>Each document that is read, in the order of <paramref name="remaining" />, with its model.</returns>
        private List<(TextualNotationDocument Document, SyntaxModel Model)> Read(IReadOnlyList<TextualNotationDocument> remaining, Dictionary<TextualNotationDocument, SyntaxTree> newTrees, IReadOnlyList<TextualNotationDocument> removed)
        {
            var synthesizer = new ModelSynthesizer();
            var models = newTrees.ToDictionary(entry => entry.Key, entry => synthesizer.Synthesize(entry.Value));
            var changed = newTrees.Keys.Concat(removed).ToList();

            var changedNames = changed.Select(document => document.Model).Concat(models.Values)
                .SelectMany(QueryRootNames)
                .ToHashSet(StringComparer.Ordinal);

            var affected = changed
                .Concat(remaining.Where(document => document.Model != null && (document.Model.UsedGlobalNames.Overlaps(changedNames) || QueryRootNames(document.Model).Any(changedNames.Contains))))
                .ToHashSet();

            for (var isGrowing = true; isGrowing;)
            {
                var affectedRoots = affected.Select(document => document.Model?.Root).Where(root => root != null).ToHashSet();

                var affectedNames = affected.Select(document => document.Model).Concat(models.Values)
                    .SelectMany(QueryRootNames)
                    .ToHashSet(StringComparer.Ordinal);

                var dependents = remaining
                    .Where(document => !affected.Contains(document))
                    .Where(document => document.Model.UsedRootNamespaces.Overlaps(affectedRoots) || QueryRootNames(document.Model).Any(affectedNames.Contains))
                    .ToList();

                isGrowing = dependents.Count != 0;
                affected.UnionWith(dependents);
            }

            var read = remaining.Where(affected.Contains).ToList();

            foreach (var document in read.Where(document => !models.ContainsKey(document)))
            {
                models[document] = synthesizer.Synthesize(document.Model.Tree);
            }

            var kept = new DocumentRootIndex(remaining.Where(document => !affected.Contains(document)).Select(document => document.Model.Root));
            var provider = this.createImpliedRelationshipProvider?.Invoke();

            new NameResolver(new LayeredGlobalNamespace(kept, this.globalNamespace), provider == null ? null : this.impliedSpecializations.Over(provider))
                .Resolve([..read.Select(document => models[document])]);

            return [..read.Select(document => (document, models[document]))];
        }

        /// <summary>
        /// Gives each document the model read for it, with the identifiers of the model it had.
        /// </summary>
        /// <param name="models">Each document with the model read for it.</param>
        private void Apply(List<(TextualNotationDocument Document, SyntaxModel Model)> models)
        {
            foreach (var (document, model) in models)
            {
                if (document.Model != null)
                {
                    ElementIdentityCarrier.Carry(document.Model, model);
                    this.impliedSpecializations.Forget(document.Model.Elements);
                }

                document.Model = model;
            }
        }

        /// <summary>
        /// The public memberships of the root namespaces of documents, under the names that name resolution gives
        /// the root memberships of the models it resolves.
        /// </summary>
        private sealed class DocumentRootIndex : IGlobalNamespace
        {
            /// <summary>
            /// The memberships by name.
            /// </summary>
            private readonly Dictionary<string, IMembership> memberships = new(StringComparer.Ordinal);

            /// <summary>
            /// Initializes a new instance of the <see cref="DocumentRootIndex" /> class.
            /// </summary>
            /// <param name="rootNamespaces">The root namespaces, in the order of their documents; <c>null</c> entries are skipped.</param>
            public DocumentRootIndex(IEnumerable<INamespace> rootNamespaces)
            {
                foreach (var rootNamespace in rootNamespaces.Where(rootNamespace => rootNamespace != null))
                {
                    var ownNames = new Dictionary<string, IMembership>(StringComparer.Ordinal);

                    foreach (var membership in rootNamespace.OwnedRelationship.OfType<IMembership>())
                    {
                        var (name, shortName) = QualifiedNameResolution.QueryDeclaredNames(membership);

                        foreach (var declared in new[] { name, shortName }.Where(declared => declared != null))
                        {
                            ownNames.TryAdd(declared, membership);
                        }
                    }

                    foreach (var named in ownNames.Where(named => named.Value.Visibility == VisibilityKind.Public))
                    {
                        this.memberships.TryAdd(named.Key, named.Value);
                    }
                }
            }

            /// <inheritdoc />
            public IMembership Resolve(string name)
            {
                return name != null && this.memberships.TryGetValue(name, out var membership) ? membership : null;
            }
        }

        /// <summary>
        /// A global namespace that asks one global namespace and then another.
        /// </summary>
        private sealed class LayeredGlobalNamespace : IGlobalNamespace
        {
            /// <summary>
            /// The global namespace asked first.
            /// </summary>
            private readonly IGlobalNamespace first;

            /// <summary>
            /// The global namespace asked when the first has no membership of the name, or <c>null</c>.
            /// </summary>
            private readonly IGlobalNamespace second;

            /// <summary>
            /// Initializes a new instance of the <see cref="LayeredGlobalNamespace" /> class.
            /// </summary>
            /// <param name="first">The global namespace asked first.</param>
            /// <param name="second">The global namespace asked next, or <c>null</c>.</param>
            public LayeredGlobalNamespace(IGlobalNamespace first, IGlobalNamespace second)
            {
                this.first = first;
                this.second = second;
            }

            /// <summary>
            /// Resolves a simple name in the first global namespace that has a membership of that name.
            /// </summary>
            /// <param name="name">The name or short name.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            public IMembership Resolve(string name)
            {
                return this.first.Resolve(name) ?? this.second?.Resolve(name);
            }
        }
    }
}
