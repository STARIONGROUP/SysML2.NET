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
    using System.Threading;
    using System.Threading.Tasks;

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
    /// its counterpart, and is a new object.
    /// <para>The workspace takes one change at a time. An asynchronous method reads on a thread of the thread pool, in the
    /// order of the calls; until it is done the workspace and its models are as they were, and the change is then made in
    /// one step, on the synchronization context of the caller, which therefore awaits the task and does not block on it. A caller
    /// without one leaves the models alone until the call is done. A synchronous change is refused while an asynchronous one is
    /// under way.</para>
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
        /// Admits one change at a time.
        /// </summary>
        private readonly SemaphoreSlim gate = new(1, 1);

        /// <summary>
        /// The asynchronous submissions of whole texts under way, in the order of the calls, each with what cancels it.
        /// </summary>
        private readonly List<(TextualNotationDocument Document, CancellationTokenSource Cancellation)> submissions = [];

        /// <summary>
        /// The implied specializations computed for the elements of the documents and of the global namespace.
        /// </summary>
        private readonly ImpliedSpecializationCache impliedSpecializations = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="TextualNotationWorkspace" /> class.
        /// </summary>
        /// <param name="globalNamespace">The memberships of the root namespaces available besides the documents, such as the model libraries, or <c>null</c>.</param>
        /// <param name="createImpliedRelationshipProvider">Creates a provider of implied specializations for each reading, on the thread that reads, since a provider keeps what it computed for the elements of one reading; <c>null</c> to inherit through stated specializations only.</param>
        public TextualNotationWorkspace(IGlobalNamespace globalNamespace = null, Func<IImpliedRelationshipProvider> createImpliedRelationshipProvider = null)
        {
            this.globalNamespace = globalNamespace;
            this.createImpliedRelationshipProvider = createImpliedRelationshipProvider;
        }

        /// <summary>
        /// Gets the documents, in the order they were added; adding or removing a document gives a new list.
        /// </summary>
        public IReadOnlyList<TextualNotationDocument> Documents { get; private set; } = [];

        /// <summary>
        /// Adds a document and reads its text; a statement that does not conform to the grammar is left out of the model.
        /// </summary>
        /// <param name="name">The name of the document, which no other document of the workspace has.</param>
        /// <param name="text">The text.</param>
        /// <param name="language">The language of the text.</param>
        /// <returns>The document, whose model holds the diagnostics of the text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name" /> or <paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The workspace has a document of that name.</exception>
        /// <exception cref="InvalidOperationException">An asynchronous change is under way.</exception>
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
        /// <exception cref="InvalidOperationException">An asynchronous change is under way.</exception>
        public IReadOnlyList<TextualNotationDocument> AddRange(IEnumerable<(string Name, string Text, TextualNotationLanguage Language)> texts)
        {
            if (texts == null)
            {
                throw new ArgumentNullException(nameof(texts));
            }

            return this.Change(() => this.PrepareAddition(texts.ToList(), CancellationToken.None));
        }

        /// <summary>
        /// Adds documents as <see cref="AddRange" /> does, without holding up the caller.
        /// </summary>
        /// <param name="texts">The name, the text and the language of each document; no two documents of the workspace share a name.</param>
        /// <param name="cancellationToken">The token that cancels the call, which leaves the workspace as it was.</param>
        /// <returns>A task that gives the documents, in the order given, whose models hold the diagnostics of their texts.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="texts" />, a name or a text is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">A name is given twice or the workspace has a document of that name.</exception>
        /// <exception cref="OperationCanceledException">The call is cancelled.</exception>
        public Task<IReadOnlyList<TextualNotationDocument>> AddRangeAsync(IEnumerable<(string Name, string Text, TextualNotationLanguage Language)> texts, CancellationToken cancellationToken = default)
        {
            if (texts == null)
            {
                throw new ArgumentNullException(nameof(texts));
            }

            var taken = texts.ToList();

            return this.ChangeAsync(() => Task.FromResult(this.PrepareAddition(taken, cancellationToken)), cancellationToken);
        }

        /// <summary>
        /// Removes a document and reads again the documents that looked for a name in it.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <returns><c>true</c> when the document was in the workspace.</returns>
        /// <exception cref="InvalidOperationException">An asynchronous change is under way.</exception>
        public bool Remove(TextualNotationDocument document)
        {
            return this.Change(() => this.PrepareRemoval(document, CancellationToken.None));
        }

        /// <summary>
        /// Removes a document as <see cref="Remove" /> does, without holding up the caller.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="cancellationToken">The token that cancels the call, which leaves the workspace as it was.</param>
        /// <returns>A task that gives <c>true</c> when the document was in the workspace.</returns>
        /// <exception cref="OperationCanceledException">The call is cancelled.</exception>
        public Task<bool> RemoveAsync(TextualNotationDocument document, CancellationToken cancellationToken = default)
        {
            return this.ChangeAsync(() => Task.FromResult(this.PrepareRemoval(document, cancellationToken)), cancellationToken);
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
        /// <exception cref="InvalidOperationException">An asynchronous change is under way.</exception>
        public SubmissionResult Submit(TextualNotationDocument document, string text)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            return this.Change(() => this.PrepareSubmission(document, TextualNotationReader.Parse(text, document.Language), CancellationToken.None));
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
        /// <exception cref="InvalidOperationException">An asynchronous change is under way.</exception>
        public SubmissionResult Submit(TextualNotationDocument document, IElement element, string text)
        {
            RequireElementText(document, element, text);

            return this.Change(() => this.PrepareSubmission(document, TextualNotationReader.Parse(ReplaceText(document, element, text), document.Language), CancellationToken.None));
        }

        /// <summary>
        /// Submits the edited text of a document as <see cref="Submit(TextualNotationDocument, string)" /> does, without holding
        /// up the caller. A text that conforms to the grammar takes the place of the texts submitted for the document by earlier
        /// calls of this method that are still under way, and cancels those calls, also when this call is cancelled or fails later.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="text">The edited text of the whole document.</param>
        /// <param name="cancellationToken">The token that cancels the call, which leaves the workspace as it was.</param>
        /// <returns>A task that gives the outcome; a text with a syntax error anywhere is not accepted and leaves the workspace as it is.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="document" /> or <paramref name="text" /> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The document is not in the workspace.</exception>
        /// <exception cref="OperationCanceledException">The call is cancelled, by its token or by a later submission.</exception>
        public async Task<SubmissionResult> SubmitAsync(TextualNotationDocument document, string text, CancellationToken cancellationToken = default)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            // Not disposed, since a later submission can still cancel it.
            var cancellation = new CancellationTokenSource();
            using var registration = cancellationToken.Register(cancellation.Cancel);

            lock (this.submissions)
            {
                this.submissions.Add((document, cancellation));
            }

            try
            {
                var parsing = Task.Run(() => this.ParseSubmission(document, text, cancellation), cancellation.Token);

                return await this.ChangeAsync(async () => this.PrepareSubmission(document, await parsing, cancellation.Token), cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                throw;
            }
            finally
            {
                lock (this.submissions)
                {
                    this.submissions.Remove((document, cancellation));
                }
            }
        }

        /// <summary>
        /// Submits the edited text of one element of a document as <see cref="Submit(TextualNotationDocument, IElement, string)" />
        /// does, without holding up the caller. When an earlier change reads the document again, the text replaces that of the
        /// element that took over the identifier.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="element">The element, which is read from the text of the document.</param>
        /// <param name="text">The edited text of the element, which is not blank; a visibility or <c>then</c> before the element is not part of it.</param>
        /// <param name="cancellationToken">The token that cancels the call, which leaves the workspace as it was.</param>
        /// <returns>A task that gives the outcome; a text with a syntax error anywhere in the document is not accepted and leaves the workspace as it is.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The document is not in the workspace, the element is not read from its text, or the text is blank or does not close a comment, note, name or string it opens.</exception>
        /// <exception cref="OperationCanceledException">The call is cancelled.</exception>
        public Task<SubmissionResult> SubmitAsync(TextualNotationDocument document, IElement element, string text, CancellationToken cancellationToken = default)
        {
            RequireElementText(document, element, text);

            return this.ChangeAsync(
                () =>
                {
                    var current = document.Model.Origins.ContainsKey(element) ? element : document.Model.Elements.Find(candidate => candidate.Id == element.Id) ?? element;
                    var tree = TextualNotationReader.Parse(ReplaceText(document, current, text), document.Language, cancellationToken);

                    return Task.FromResult(this.PrepareSubmission(document, tree, cancellationToken));
                },
                cancellationToken);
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
        /// Replaces the text of an element in the text of its document.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="element">The element, which is read from the text of the document.</param>
        /// <param name="text">The edited text of the element.</param>
        /// <returns>The edited text of the document.</returns>
        /// <exception cref="ArgumentException">The element is not read from the text of the document, or its text does not close a comment, note, name or string it opens.</exception>
        private static string ReplaceText(TextualNotationDocument document, IElement element, string text)
        {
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

            return before + edited + after;
        }

        /// <summary>
        /// Requires what is submitted for an element to be there when the submission is made.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="element">The element.</param>
        /// <param name="text">The edited text of the element.</param>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The text is blank or the element is not read from the text of the document.</exception>
        private static void RequireElementText(TextualNotationDocument document, IElement element, string text)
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

            if (!document.TryQuerySpan(element, out _, out _))
            {
                throw new ArgumentException("The element is not read from the text of the document.", nameof(element));
            }
        }

        /// <summary>
        /// Gives the workspace the documents and models that a change leads to.
        /// </summary>
        /// <param name="change">The change, or <c>null</c> for none.</param>
        private void Apply(WorkspaceChange change)
        {
            if (change == null)
            {
                return;
            }

            foreach (var (document, model) in change.Models)
            {
                this.Forget(document.Model);
                document.Model = model;
            }

            foreach (var document in this.Documents.Except(change.Documents))
            {
                this.Forget(document.Model);
            }

            this.Documents = change.Documents;
        }

        /// <summary>
        /// Cancels the submissions of whole texts that were made for a document before another one that is under way.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="cancellation">What cancels the other submission.</param>
        private void CancelEarlierSubmissions(TextualNotationDocument document, CancellationTokenSource cancellation)
        {
            List<CancellationTokenSource> earlier;

            lock (this.submissions)
            {
                var position = this.submissions.FindIndex(submission => submission.Cancellation == cancellation);

                earlier =
                [
                    ..this.submissions
                        .Take(Math.Max(position, 0))
                        .Where(submission => submission.Document == document)
                        .Select(submission => submission.Cancellation)
                ];
            }

            earlier.ForEach(submission => submission.Cancel());
        }

        /// <summary>
        /// Prepares a change of the workspace and makes it.
        /// </summary>
        /// <typeparam name="T">The type of the outcome.</typeparam>
        /// <param name="prepare">Prepares the change, <c>null</c> for none, and its outcome without changing the workspace.</param>
        /// <returns>The outcome.</returns>
        /// <exception cref="InvalidOperationException">An asynchronous change is under way.</exception>
        private T Change<T>(Func<(WorkspaceChange Change, T Outcome)> prepare)
        {
            if (!this.gate.Wait(0))
            {
                throw new InvalidOperationException("An asynchronous change of the workspace is under way.");
            }

            try
            {
                var (change, outcome) = prepare();
                this.Apply(change);

                return outcome;
            }
            finally
            {
                this.gate.Release();
            }
        }

        /// <summary>
        /// Prepares a change of the workspace on a thread of the thread pool, once the changes asked for before it are made, and
        /// makes it where the caller waits for it.
        /// </summary>
        /// <typeparam name="T">The type of the outcome.</typeparam>
        /// <param name="prepare">Prepares the change, <c>null</c> for none, and its outcome without changing the workspace.</param>
        /// <param name="cancellationToken">The token that cancels the change.</param>
        /// <returns>A task that gives the outcome.</returns>
        /// <exception cref="OperationCanceledException">The change is cancelled.</exception>
        private async Task<T> ChangeAsync<T>(Func<Task<(WorkspaceChange Change, T Outcome)>> prepare, CancellationToken cancellationToken)
        {
            await this.gate.WaitAsync(cancellationToken);

            try
            {
                var (change, outcome) = await Task.Run(prepare, cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    change?.Models.ForEach(read => this.Forget(read.Model));
                    cancellationToken.ThrowIfCancellationRequested();
                }

                this.Apply(change);

                return outcome;
            }
            finally
            {
                this.gate.Release();
            }
        }

        /// <summary>
        /// Drops the implied specializations kept for a model that is not in the workspace any more, or never was.
        /// </summary>
        /// <param name="model">The model, or <c>null</c>.</param>
        private void Forget(SyntaxModel model)
        {
            this.impliedSpecializations.Forget(model?.Elements ?? []);
        }

        /// <summary>
        /// Parses a submitted text, which cancels the earlier submissions for the document when it conforms to the grammar.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="text">The edited text of the whole document.</param>
        /// <param name="cancellation">What cancels the submission.</param>
        /// <returns>The syntax tree.</returns>
        private SyntaxTree ParseSubmission(TextualNotationDocument document, string text, CancellationTokenSource cancellation)
        {
            var tree = TextualNotationReader.Parse(text, document.Language, cancellation.Token);

            if (tree.IsValid)
            {
                this.CancelEarlierSubmissions(document, cancellation);
            }

            return tree;
        }

        /// <summary>
        /// Prepares the addition of documents.
        /// </summary>
        /// <param name="texts">The name, the text and the language of each document.</param>
        /// <param name="cancellationToken">The token that cancels the preparation.</param>
        /// <returns>The change and the documents.</returns>
        /// <exception cref="ArgumentNullException">A name or a text is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">A name is given twice or the workspace has a document of that name.</exception>
        private (WorkspaceChange Change, IReadOnlyList<TextualNotationDocument> Added) PrepareAddition(List<(string Name, string Text, TextualNotationLanguage Language)> texts, CancellationToken cancellationToken)
        {
            var names = this.Documents.Select(document => document.Name).ToHashSet(StringComparer.Ordinal);
            var trees = new Dictionary<TextualNotationDocument, SyntaxTree>();
            var added = new List<TextualNotationDocument>();

            foreach (var (name, text, language) in texts)
            {
                if (name == null)
                {
                    throw new ArgumentNullException(nameof(texts), "The name of a document is null.");
                }

                if (!names.Add(name))
                {
                    throw new ArgumentException($"The workspace has a document named '{name}'.", nameof(texts));
                }

                var document = new TextualNotationDocument(name, language);
                added.Add(document);
                trees[document] = TextualNotationReader.Parse(text, language, cancellationToken);
            }

            return added.Count == 0 ? (null, added) : (this.Read([..this.Documents, ..added], trees, [], cancellationToken), added);
        }

        /// <summary>
        /// Prepares the removal of a document.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="cancellationToken">The token that cancels the preparation.</param>
        /// <returns>The change and whether the document is in the workspace.</returns>
        private (WorkspaceChange Change, bool IsRemoved) PrepareRemoval(TextualNotationDocument document, CancellationToken cancellationToken)
        {
            return this.Documents.Contains(document)
                ? (this.Read([..this.Documents.Where(other => other != document)], [], [document], cancellationToken), true)
                : (null, false);
        }

        /// <summary>
        /// Prepares the submission of an edited text.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="tree">The syntax tree of the edited text of the whole document.</param>
        /// <param name="cancellationToken">The token that cancels the preparation.</param>
        /// <returns>The change, <c>null</c> when the text has a syntax error, and the outcome.</returns>
        /// <exception cref="ArgumentException">The document is not in the workspace.</exception>
        private (WorkspaceChange Change, SubmissionResult Outcome) PrepareSubmission(TextualNotationDocument document, SyntaxTree tree, CancellationToken cancellationToken)
        {
            if (!this.Documents.Contains(document))
            {
                throw new ArgumentException("The document is not in the workspace.", nameof(document));
            }

            if (!tree.IsValid)
            {
                var otherRoots = this.Documents.Where(other => other != document).Select(other => other.Model.Root);
                var available = new LayeredGlobalNamespace(new DocumentRootIndex(otherRoots), this.globalNamespace);

                return (null, new SubmissionResult(false, new TextualNotationReader(available, this.createImpliedRelationshipProvider).Read([tree], cancellationToken)[0]));
            }

            var change = this.Read(this.Documents, new Dictionary<TextualNotationDocument, SyntaxTree> { [document] = tree }, [], cancellationToken);

            return (change, new SubmissionResult(true, change.Models.Find(read => read.Document == document).Model));
        }

        /// <summary>
        /// Reads the models of the documents that a change can affect, without changing the workspace.
        /// </summary>
        /// <param name="remaining">The documents of the workspace after the change, in order.</param>
        /// <param name="newTrees">The new syntax tree of each document that is added or takes an edited text.</param>
        /// <param name="removed">The documents that leave the workspace.</param>
        /// <param name="cancellationToken">The token that cancels the reading.</param>
        /// <returns>The change, in which the elements read again have the identifiers they had.</returns>
        private WorkspaceChange Read(IReadOnlyList<TextualNotationDocument> remaining, Dictionary<TextualNotationDocument, SyntaxTree> newTrees, IReadOnlyList<TextualNotationDocument> removed, CancellationToken cancellationToken)
        {
            var synthesizer = new ModelSynthesizer();
            var models = newTrees.ToDictionary(entry => entry.Key, entry => synthesizer.Synthesize(entry.Value, cancellationToken));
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
                models[document] = synthesizer.Synthesize(document.Model.Tree, cancellationToken);
            }

            var kept = new DocumentRootIndex(remaining.Where(document => !affected.Contains(document)).Select(document => document.Model.Root));
            var provider = this.createImpliedRelationshipProvider?.Invoke();

            try
            {
                new NameResolver(new LayeredGlobalNamespace(kept, this.globalNamespace), provider == null ? null : this.impliedSpecializations.Over(provider))
                    .Resolve([..read.Select(document => models[document])], cancellationToken);
            }
            catch
            {
                read.ForEach(document => this.Forget(models[document]));

                throw;
            }

            foreach (var document in read.Where(document => document.Model != null))
            {
                ElementIdentityCarrier.Carry(document.Model, models[document]);
            }

            return new WorkspaceChange(remaining, [..read.Select(document => (document, models[document]))]);
        }

        /// <summary>
        /// What a change of the workspace leads to.
        /// </summary>
        private sealed class WorkspaceChange
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="WorkspaceChange" /> class.
            /// </summary>
            /// <param name="documents">The documents of the workspace after the change, in order.</param>
            /// <param name="models">Each document that is read, in order, with its model.</param>
            public WorkspaceChange(IReadOnlyList<TextualNotationDocument> documents, List<(TextualNotationDocument Document, SyntaxModel Model)> models)
            {
                this.Documents = documents;
                this.Models = models;
            }

            /// <summary>
            /// Gets the documents of the workspace after the change, in order.
            /// </summary>
            public IReadOnlyList<TextualNotationDocument> Documents { get; }

            /// <summary>
            /// Gets each document that is read, in order, with its model.
            /// </summary>
            public List<(TextualNotationDocument Document, SyntaxModel Model)> Models { get; }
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
