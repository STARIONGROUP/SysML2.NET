// -------------------------------------------------------------------------------------------------
// <copyright file="FixedLibrariesRoundTripTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Semantics.Extensions;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;
    using SysML2.NET.Serializer.TextualNotation.Readers.Workspace;
    using SysML2.NET.Serializer.TextualNotation.Tests.Wrapper;
    using SysML2.NET.Serializer.TextualNotation.Writers;
    using SysML2.NET.Serializer.Xmi;

    [TestFixture]
    public class FixedLibrariesRoundTripTestFixture
    {
        private List<string> apolloTexts;

        private List<INamespace> libraries;

        private List<string> expectedOutlines;

        private List<string> expectedOutlinesByName;

        private List<string> expectedTexts;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            this.apolloTexts = [..LibraryCorpus.QueryApollo11Model().Select(file => (string)file.Arguments[0])];
            this.libraries = ReadLibraries();

            using var session = new Session(this.libraries, false);
            session.Workspace.AddRange(QueryDocuments(this.apolloTexts));

            this.expectedOutlines = session.QueryOutlines(ModelOutline.Locate);
            this.expectedOutlinesByName = session.QueryOutlines(LocateByName);
            this.expectedTexts = session.WriteDocuments();
        }

        [Test]
        public void ReadAndWrite_WithFixedLibraries_GivesTheSameModelAndTextAsWithout()
        {
            using var session = new Session(this.libraries, true);
            session.Workspace.AddRange(QueryDocuments(this.apolloTexts));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(session.Workspace.Documents, Has.Count.EqualTo(33));
                Assert.That(session.QueryDiagnostics(), Is.Empty);
                Assert.That(session.QueryOutlines(ModelOutline.Locate), Is.EqualTo(this.expectedOutlines));
                Assert.That(session.WriteDocuments(), Is.EqualTo(this.expectedTexts));
            }
        }

        [Test]
        public async Task ReadAndWrite_WithFixedLibrariesReadFromXmi_GivesTheSameModelAndTextAsWithLibrariesReadFromText()
        {
            var libraryRoot = Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources");
            var referenceService = new LibraryRedirectingExternalReferenceService(libraryRoot, NullLogger<LibraryRedirectingExternalReferenceService>.Instance);
            var librariesFromXmi = await new ModelLibraryLoader(NullLoggerFactory.Instance, referenceService).LoadAsync(libraryRoot);

            using var session = new Session([..librariesFromXmi], true);
            session.Workspace.AddRange(QueryDocuments(this.apolloTexts));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(session.QueryDiagnostics(), Is.Empty);
                Assert.That(session.QueryOutlines(LocateByName), Is.EqualTo(this.expectedOutlinesByName));
                Assert.That(session.WriteDocuments(), Is.EqualTo(this.expectedTexts));
            }
        }

        [Test]
        public void Submit_OnALibraryThatIsNotFixed_GivesTheModelsOfAFullRead()
        {
            const string library = "package Engines { part def Machine { attribute mass : ScalarValues::Real; } part def Engine :> Machine { part pump; } }";
            const string editedLibrary = "package Engines { part def Machine { attribute mass : ScalarValues::Real; part pump; } part def Engine :> Machine { attribute :>> mass; } part def Spare; }";
            const string model = "package P { private import Engines::*; part e : Engine { part :>> pump; attribute :>> mass = 2.0; } connection connect e.pump to e; }";

            using var session = new Session(this.libraries, true);
            session.Workspace.AddRange(QueryDocuments([library, model]));

            var before = session.QueryOutlines(LocateByName);
            session.Workspace.Submit(session.Workspace.Documents[0], editedLibrary);

            using var fullRead = new Session(this.libraries, false);
            fullRead.Workspace.AddRange(QueryDocuments([editedLibrary, model]));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(session.QueryDiagnostics(), Is.Empty);
                Assert.That(session.QueryOutlines(LocateByName), Is.Not.EqualTo(before));
                Assert.That(session.QueryOutlines(LocateByName), Is.EqualTo(fullRead.QueryOutlines(LocateByName)));
                Assert.That(session.WriteDocuments(), Is.EqualTo(fullRead.WriteDocuments()));
            }

            session.Workspace.Submit(session.Workspace.Documents[0], "package Engines;");

            Assert.That(session.QueryDiagnostics(), Is.Not.Empty);
        }

        [Test]
        public async Task ReadAndWrite_InSeveralSessionsAtOnce_KeepsTheSessionsApart()
        {
            var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(number => Task.Run(() =>
            {
                var ownLibraries = ReadLibraries();
                using var session = new Session(ownLibraries, true);

                session.Workspace.AddRange(QueryDocuments([..this.apolloTexts, $"package OnlyInSession{number} {{ part def D; }}"]));

                var referenced = session.Workspace.Documents
                    .SelectMany(document => document.Model.Elements)
                    .OfType<IRelationship>()
                    .Where(relationship => relationship is not IMembership)
                    .SelectMany(relationship => relationship.Target)
                    .Select(QueryRoot)
                    .ToHashSet();

                return (
                    Outlines: session.QueryOutlines(ModelOutline.Locate),
                    Texts: session.WriteDocuments(),
                    IsApart: !referenced.Overlaps(this.libraries) && referenced.Overlaps(ownLibraries));
            })));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(results.Select(result => result.IsApart), Has.All.True);
                Assert.That(results.Select(result => result.Outlines[..this.expectedOutlines.Count]), Has.All.EqualTo(this.expectedOutlines));
                Assert.That(results.Select(result => result.Texts[..^1]), Has.All.EqualTo(this.expectedTexts));
                Assert.That(results.Select(result => result.Texts[^1]), Is.Unique);
            }
        }

        [Test]
        public async Task ReadAsyncAndWriteAsync_SeveralAtOnceInOneSession_GivesTheSameModelsAndTexts()
        {
            using var session = new Session(this.libraries, true);
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            Assert.That(() => session.Writer.WriteAsync(this.libraries[0], cancellationToken: cancellation.Token), Throws.InstanceOf<OperationCanceledException>());

            var workspaces = Enumerable.Range(0, 3).Select(_ => session.CreateWorkspace()).ToList();
            await Task.WhenAll(workspaces.Select(workspace => workspace.AddRangeAsync(QueryDocuments(this.apolloTexts))));

            var outlines = workspaces.Select(workspace => QueryOutlines(workspace, ModelOutline.Locate)).ToList();
            var texts = await Task.WhenAll(workspaces[0].Documents.Select(document => session.Writer.WriteAsync(document.Model.Root)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outlines, Has.All.EqualTo(this.expectedOutlines));
                Assert.That(texts, Is.EqualTo(this.expectedTexts));
            }
        }

        private static List<INamespace> ReadLibraries()
        {
            var models = LibraryCorpus.QueryFiles()
                .Select(file => new ModelSynthesizer().Synthesize(TextualNotationReader.Parse((string)file.Arguments[0], (TextualNotationLanguage)file.Arguments[1])))
                .ToList();

            List<INamespace> roots = [..models.Select(model => model.Root)];

            using var serviceProvider = new ServiceCollection()
                .AddSysML2Semantics(options => options.EnableLibrarySpecializations = true)
                .AddLibraryTypeIndex(roots)
                .BuildServiceProvider();

            new NameResolver(null, serviceProvider.GetRequiredService<IImpliedRelationshipProviderFactory>().Create()).Resolve(models);

            return roots;
        }

        private static IEnumerable<(string Name, string Text, TextualNotationLanguage Language)> QueryDocuments(IEnumerable<string> texts)
        {
            return texts.Select((text, index) => ($"document{index}", text, TextualNotationLanguage.SysML));
        }

        private static List<string> QueryOutlines(TextualNotationWorkspace workspace, Func<IElement, string> locate) => [..workspace.Documents.SelectMany(document => ModelOutline.Write(document.Model.Root, locate))];

        private static string LocateByName(IElement element) => element.qualifiedName ?? ModelOutline.Locate(element);

        private static IElement QueryRoot(IElement element)
        {
            while ((element.OwningRelationship ?? (element as IRelationship)?.OwningRelatedElement) is { } owner)
            {
                element = owner;
            }

            return element;
        }

        private sealed class Session : IDisposable
        {
            private readonly IReadOnlyList<INamespace> libraries;

            private readonly ServiceProvider serviceProvider;

            public Session(IReadOnlyList<INamespace> libraries, bool areFixed)
            {
                var services = new ServiceCollection().AddSysML2Semantics(options => options.EnableLibrarySpecializations = true);
                var fixedLibraries = areFixed ? new FixedLibraries(libraries) : null;

                this.serviceProvider = (areFixed ? services.AddFixedLibraries(fixedLibraries) : services.AddLibraryTypeIndex(libraries)).BuildServiceProvider();

                this.libraries = libraries;
                this.Workspace = this.CreateWorkspace();
                this.Writer = new TextualNotationWriter([..libraries], this.serviceProvider.GetRequiredService<IImpliedRelationshipProviderFactory>().Create, fixedLibraries);
            }

            public TextualNotationWorkspace Workspace { get; }

            public TextualNotationWriter Writer { get; }

            public TextualNotationWorkspace CreateWorkspace()
            {
                return new TextualNotationWorkspace(new RootNamespaceIndex(this.libraries), this.serviceProvider.GetRequiredService<IImpliedRelationshipProviderFactory>().Create);
            }

            public void Dispose() => this.serviceProvider.Dispose();

            public List<string> QueryDiagnostics() => [..this.Workspace.Documents.SelectMany(document => document.Model.Diagnostics).Select(diagnostic => diagnostic.ToString())];

            public List<string> QueryOutlines(Func<IElement, string> locate) => FixedLibrariesRoundTripTestFixture.QueryOutlines(this.Workspace, locate);

            public List<string> WriteDocuments() => [..this.Workspace.Documents.Select(document => this.Writer.Write(document.Model.Root))];
        }
    }
}
