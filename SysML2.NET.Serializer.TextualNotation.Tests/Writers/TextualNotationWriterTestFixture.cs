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

    using Moq;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Extensions;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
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
