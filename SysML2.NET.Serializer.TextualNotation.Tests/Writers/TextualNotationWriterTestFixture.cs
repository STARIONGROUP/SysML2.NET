// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationWriterTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Writers
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using Moq;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Extensions;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Tests.Readers;
    using SysML2.NET.Serializer.TextualNotation.Writers;

    [TestFixture]
    public class TextualNotationWriterTestFixture
    {
        private INamespace library;

        private INamespace model;

        [SetUp]
        public void SetUp()
        {
            var definition = new PartDefinition { Id = Guid.NewGuid(), DeclaredName = "D" };
            var libraryPackage = new Package { Id = Guid.NewGuid(), DeclaredName = "Q" };
            libraryPackage.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, definition);

            this.library = new Namespace { Id = Guid.NewGuid() };
            this.library.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, libraryPackage);

            var usage = new PartUsage { Id = Guid.NewGuid(), DeclaredName = "caf\u00e9" };
            usage.AssignOwnership(new FeatureTyping { Id = Guid.NewGuid(), TypedFeature = usage, Type = definition });

            var package = new Package { Id = Guid.NewGuid(), DeclaredName = "part" };
            package.AssignOwnership(new NamespaceImport { Id = Guid.NewGuid(), ImportedNamespace = libraryPackage, Visibility = VisibilityKind.Private });
            package.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, usage);

            this.model = new Namespace { Id = Guid.NewGuid() };
            this.model.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, package);
        }

        [Test]
        public void VerifyWrite()
        {
            var providers = new List<IImpliedRelationshipProvider>();

            var writer = new TextualNotationWriter([this.library], () =>
            {
                providers.Add(new Mock<IImpliedRelationshipProvider> { DefaultValue = DefaultValue.Empty }.Object);

                return providers[^1];
            });

            var written = writer.Write(this.model);

            using var stream = new MemoryStream();
            writer.Write(stream, this.model);

            var kerML = new TextualNotationWriterOptions { Language = TextualNotationLanguage.KerML };
            using var kerMLStream = new MemoryStream();
            writer.Write(kerMLStream, this.model, kerML);

            using var cancelledStream = new MemoryStream();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(written, Does.Contain("package 'part'").And.Contain("part 'caf\u00e9': D;"));
                Assert.That(providers, Has.Count.EqualTo(3));
                Assert.That(writer.Write(this.model, null), Is.EqualTo(written));
                Assert.That(writer.Write(new Namespace()), Is.Empty);
                Assert.That(writer.Write(this.model, kerML), Does.Contain("package part"));
                Assert.That(kerMLStream.ToArray(), Is.EqualTo(new UTF8Encoding(false).GetBytes(writer.Write(this.model, kerML))));
                Assert.That(stream.CanWrite, Is.True);
                Assert.That(stream.ToArray(), Is.EqualTo(new UTF8Encoding(false).GetBytes(written)));
                Assert.That(() => writer.Write(null), Throws.ArgumentNullException);
                Assert.That(() => writer.Write(stream, null), Throws.ArgumentNullException);
                Assert.That(() => writer.Write(null, this.model), Throws.ArgumentNullException);
                Assert.That(() => writer.Write(this.model, cancellationToken: new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => writer.Write(cancelledStream, this.model, cancellationToken: new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(cancelledStream.Length, Is.Zero);
            }
        }

        [Test]
        public void Write_WithOptions_WritesTheFormThatIsAskedFor()
        {
            var model = new TextualNotationReader().Read("attribute a; attribute b; attribute c; attribute d = a or b and c; state def S { state s; transition first s then t; state t; }", TextualNotationLanguage.SysML).Root;
            var writer = new TextualNotationWriter();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(writer.Write(model), Does.Contain("a or (b and c)").And.Not.Contain("transition s"));
                Assert.That(writer.Write(model, new TextualNotationWriterOptions { EmitOperatorParentheses = false }), Does.Contain("a or b and c"));
                Assert.That(writer.Write(model, new TextualNotationWriterOptions { TransitionSourceNotation = TransitionSourceNotation.AsRecorded }), Does.Contain("transition s then t;"));
            }
        }

        [Test]
        public async Task VerifyWriteAsync()
        {
            var writer = new TextualNotationWriter([this.library]);
            var expected = writer.Write(this.model);

            using var stream = new MemoryStream();
            await writer.WriteAsync(stream, this.model);

            using var cancelledStream = new MemoryStream();
            using var cancellation = new CancellationTokenSource();
            var cancellingProvider = new Mock<IImpliedRelationshipProvider>();
            cancellingProvider.Setup(provider => provider.GetImpliedSpecializations(It.IsAny<IType>())).Callback(cancellation.Cancel).Returns([]);
            cancellingProvider.Setup(provider => provider.GetImpliedRedefinitions(It.IsAny<IFeature>())).Returns([]);
            cancellingProvider.Setup(provider => provider.GetImpliedRelationships(It.IsAny<IElement>())).Returns([]);
            var cancelledWriter = new TextualNotationWriter([this.library], () => cancellingProvider.Object);
            var modelWithExpression = new TextualNotationReader().Read("attribute a; attribute b; attribute c; attribute d = a or b and c;", TextualNotationLanguage.SysML).Root;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(await writer.WriteAsync(this.model), Is.EqualTo(expected));
                Assert.That(await writer.WriteAsync(this.model, null), Is.EqualTo(expected));
                Assert.That(stream.CanWrite, Is.True);
                Assert.That(stream.ToArray(), Is.EqualTo(new UTF8Encoding(false).GetBytes(expected)));
                Assert.That(() => writer.WriteAsync(null), Throws.ArgumentNullException);
                Assert.That(() => writer.WriteAsync(stream, null), Throws.ArgumentNullException);
                Assert.That(() => writer.WriteAsync(null, this.model), Throws.ArgumentNullException);
                Assert.That(() => writer.WriteAsync(this.model, cancellationToken: new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => cancelledWriter.WriteAsync(cancelledStream, modelWithExpression, cancellationToken: cancellation.Token), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(cancellation.IsCancellationRequested, Is.True);
                Assert.That(cancelledStream.Length, Is.Zero);
            }
        }

        [Test]
        public async Task WriteAsync_WhileWriting_DoesNotHoldUpTheCaller()
        {
            using var released = new ManualResetEventSlim();
            using var stream = new MemoryStream();

            var writer = new TextualNotationWriter([this.library], () =>
            {
                released.Wait(TimeSpan.FromSeconds(10));

                return null;
            });

            var toText = writer.WriteAsync(this.model);
            var toStream = writer.WriteAsync(stream, this.model);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(toText.IsCompleted, Is.False);
                Assert.That(toStream.IsCompleted, Is.False);
                Assert.That(stream.Length, Is.Zero);
            }

            released.Set();
            await toStream;

            Assert.That(stream.ToArray(), Is.EqualTo(new UTF8Encoding(false).GetBytes(await toText)));
        }

        [Test]
        public async Task WriteAsync_SeveralModelsAtOnce_WritesEachAsOnItsOwn()
        {
            var files = LibraryCorpus.QueryFiles().Select(file => (Text: (string)file.Arguments[0], Language: (TextualNotationLanguage)file.Arguments[1])).ToList();
            var models = new TextualNotationReader().Read(files);
            var writer = new TextualNotationWriter(models.Select(read => read.Root));
            var written = models.Where(read => read.Tree.Source.Text.Length < 20000).ToList();

            var expected = written.Select(read => writer.Write(read.Root, new TextualNotationWriterOptions { Language = read.Tree.Language })).ToList();
            var texts = await Task.WhenAll(written.Select(read => writer.WriteAsync(read.Root, new TextualNotationWriterOptions { Language = read.Tree.Language })));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(written, Has.Count.GreaterThan(50));
                Assert.That(texts, Is.EqualTo(expected));
            }
        }

        [Test]
        public void Write_WithFixedLibraries_GivesTheSameTextAsWithout()
        {
            var libraryPackage = (Package)this.library.ownedMember[0];
            var aliased = new PartDefinition { Id = Guid.NewGuid(), DeclaredName = "LongName" };
            libraryPackage.AssignOwnership(new OwningMembership { Id = Guid.NewGuid(), Visibility = VisibilityKind.Private }, aliased);
            libraryPackage.AssignOwnership(new Membership { Id = Guid.NewGuid(), MemberElement = aliased, MemberName = "L" });

            var hidden = new PartDefinition { Id = Guid.NewGuid(), DeclaredName = "H" };
            var hiddenPackage = new Package { Id = Guid.NewGuid(), DeclaredName = "HiddenLibraryPackage" };
            hiddenPackage.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, hidden);
            var facade = new Package { Id = Guid.NewGuid(), DeclaredName = "F" };
            facade.AssignOwnership(new NamespaceImport { Id = Guid.NewGuid(), ImportedNamespace = hiddenPackage, Visibility = VisibilityKind.Public });
            this.library.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, hiddenPackage);
            this.library.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, facade);

            var otherPackage = new Package { Id = Guid.NewGuid(), DeclaredName = "X" };
            var other = new Namespace { Id = Guid.NewGuid() };
            other.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, otherPackage);

            var package = (Package)this.model.ownedMember[0];

            foreach (var definition in new[] { aliased, hidden })
            {
                var usage = new PartUsage { Id = Guid.NewGuid(), DeclaredName = $"use{definition.DeclaredName}" };
                usage.AssignOwnership(new FeatureTyping { Id = Guid.NewGuid(), TypedFeature = usage, Type = definition });
                package.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, usage);
            }

            var fixedLibraries = new FixedLibraries([this.library]);
            var writer = new TextualNotationWriter([this.library, other], fixedLibraries: fixedLibraries);
            var written = writer.Write(this.model);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(written, Does.Contain("part 'caf\u00e9': D;").And.Contain("part useLongName: L;").And.Contain("part useH: F::H;"));
                Assert.That(written, Is.EqualTo(new TextualNotationWriter([this.library, other]).Write(this.model)));
                Assert.That(new TextualNotationWriter(fixedLibraries: fixedLibraries).Write(this.model), Is.EqualTo(written));
                Assert.That(new TextualNotationWriter().Write(this.model), Is.Not.EqualTo(written));
                Assert.That(writer.Write(this.library), Is.EqualTo(new TextualNotationWriter([this.library, other]).Write(this.library)).And.Contain("package HiddenLibraryPackage"));
            }

            otherPackage.AssignOwnership(new Membership { Id = Guid.NewGuid(), MemberElement = aliased, MemberName = "M" });
            otherPackage.AssignOwnership(new NamespaceImport { Id = Guid.NewGuid(), ImportedNamespace = hiddenPackage, Visibility = VisibilityKind.Public });

            Assert.That(writer.Write(this.model), Is.EqualTo(new TextualNotationWriter([this.library, other]).Write(this.model)));
        }

        [Test]
        public void Write_WithFixedLibrariesAmongOtherNamespaces_ChoosesTheNameByTheOrderOfTheNamespaces()
        {
            var hidden = new PartDefinition { Id = Guid.NewGuid(), DeclaredName = "H" };
            ((Package)this.library.ownedMember[0]).AssignOwnership(new OwningMembership { Id = Guid.NewGuid(), Visibility = VisibilityKind.Private }, hidden);
            this.library.AssignOwnership(new Membership { Id = Guid.NewGuid(), MemberElement = hidden, MemberName = "LibraryAlias" });

            var other = new Namespace { Id = Guid.NewGuid() };
            other.AssignOwnership(new Membership { Id = Guid.NewGuid(), MemberElement = hidden, MemberName = "OtherAlias" });

            var secondLibrary = new Namespace { Id = Guid.NewGuid() };
            secondLibrary.AssignOwnership(new Membership { Id = Guid.NewGuid(), MemberElement = hidden, MemberName = "SecondAlias" });

            var usage = new PartUsage { Id = Guid.NewGuid(), DeclaredName = "u" };
            usage.AssignOwnership(new FeatureTyping { Id = Guid.NewGuid(), TypedFeature = usage, Type = hidden });
            ((Package)this.model.ownedMember[0]).AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, usage);

            var fixedLibraries = new FixedLibraries([this.library, secondLibrary]);

            using (Assert.EnterMultipleScope())
            {
                foreach (var (namespaces, expected) in new (List<INamespace> Namespaces, string Expected)[]
                         {
                             ([this.library, secondLibrary, other], "part u: LibraryAlias;"),
                             ([other, this.library, secondLibrary], "part u: OtherAlias;"),
                             ([secondLibrary, other, this.library], "part u: SecondAlias;")
                         })
                {
                    Assert.That(new TextualNotationWriter(namespaces).Write(this.model), Does.Contain(expected));
                    Assert.That(new TextualNotationWriter(namespaces, fixedLibraries: fixedLibraries).Write(this.model), Does.Contain(expected));
                }

                Assert.That(new TextualNotationWriter([other], fixedLibraries: fixedLibraries).Write(this.model), Does.Contain("part u: OtherAlias;"));
                Assert.That(new TextualNotationWriter(fixedLibraries: fixedLibraries).Write(this.model), Does.Contain("part u: LibraryAlias;"));
            }

            var thirdLibrary = new Namespace { Id = Guid.NewGuid() };
            thirdLibrary.AssignOwnership(new Membership { Id = Guid.NewGuid(), MemberElement = hidden, MemberName = "ThirdAlias" });

            var libraryUsage = new PartUsage { Id = Guid.NewGuid(), DeclaredName = "v" };
            libraryUsage.AssignOwnership(new FeatureTyping { Id = Guid.NewGuid(), TypedFeature = libraryUsage, Type = hidden });
            secondLibrary.AssignOwnership(new OwningMembership { Id = Guid.NewGuid() }, libraryUsage);

            List<INamespace> libraries = [this.library, secondLibrary, thirdLibrary];
            var writer = new TextualNotationWriter([other], fixedLibraries: new FixedLibraries(libraries));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(writer.Write(secondLibrary), Does.Contain("part v: SecondAlias;"));
                Assert.That(libraries.Select(written => writer.Write(written)), Is.EqualTo(libraries.Select(written => new TextualNotationWriter([other, ..libraries]).Write(written))));
            }
        }
    }
}
