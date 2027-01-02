// -------------------------------------------------------------------------------------------------
// <copyright file="NameBasedIdentifierAssignerTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Identification
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Identifiers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Identification;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    [TestFixture]
    public class NameBasedIdentifierAssignerTestFixture
    {
        private NameBasedIdentifierAssigner assigner;

        [SetUp]
        public void SetUp()
        {
            this.assigner = new NameBasedIdentifierAssigner();
        }

        [Test]
        public void VerifyAssign()
        {
            const string text = "standard library package Base { abstract classifier Anything { feature self; } classifier Anything; } private import Base::*;";

            var model = Read(text);
            var reread = Read(text);
            var renamed = Read(text.Replace("self", "that"));
            var colliding = Read("package P { classifier A; private import A::*[true] { doc /* d */ } }");
            var collidingAgain = Read("package P { classifier A; private import A::*[true] { doc /* d */ } }");
            var unnamed = Read("private import Base::*;");
            var empty = new SyntaxModel(new KerMLParser().Parse("package {"));

            var kept = this.assigner.Assign(model, NameBasedIdentifierAssigner.KernelLibraryUrl);
            this.assigner.Assign(reread, NameBasedIdentifierAssigner.KernelLibraryUrl);
            this.assigner.Assign(renamed, NameBasedIdentifierAssigner.KernelLibraryUrl);

            var unnamedIdentifiers = unnamed.Elements.Select(element => element.Id).ToList();
            var package = model.Root.OwnedRelationship[0].OwnedRelatedElement[0];
            var anything = package.OwnedRelationship[0].OwnedRelatedElement[0];
            var duplicate = package.OwnedRelationship[1].OwnedRelatedElement[0];
            var self = anything.OwnedRelationship[0].OwnedRelatedElement[0];
            var renamedSelf = renamed.Root.OwnedRelationship[0].OwnedRelatedElement[0].OwnedRelationship[0].OwnedRelatedElement[0].OwnedRelationship[0].OwnedRelatedElement[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(kept, Is.Zero);
                Assert.That(package.Id, Is.EqualTo(new Guid("cdd5d1e3-fe4b-52bd-8a01-51a53f22ba47")));
                Assert.That(package.ElementId, Is.EqualTo("cdd5d1e3-fe4b-52bd-8a01-51a53f22ba47"));
                Assert.That(model.Root.OwnedRelationship[0].Id, Is.EqualTo(new Guid("a9f8a8e0-dadd-5c21-9ce2-414b155e5763")));
                Assert.That(anything.Id, Is.EqualTo(new Guid("d5b4e7df-e644-5f2f-b95e-cf6f1f6c076d")));
                Assert.That(package.OwnedRelationship[0].Id, Is.EqualTo(new Guid("5fa9ee75-dc34-54ea-917f-c0079e35dd32")));
                Assert.That(duplicate.Id, Is.Not.EqualTo(anything.Id));
                Assert.That(model.Elements.Select(element => element.Id).Distinct().ToList(), Has.Count.EqualTo(model.Elements.Count));
                Assert.That(reread.Elements.Select(element => element.Id), Is.EqualTo(model.Elements.Select(element => element.Id)));
                Assert.That(reread.Root.Id, Is.EqualTo(model.Root.Id));
                Assert.That(renamedSelf.Id, Is.Not.EqualTo(self.Id));
                Assert.That(renamed.Root.OwnedRelationship[0].OwnedRelatedElement[0].Id, Is.EqualTo(package.Id));
                Assert.That(this.assigner.Assign(unnamed, NameBasedIdentifierAssigner.KernelLibraryUrl), Is.EqualTo(unnamed.Elements.Count));
                Assert.That(unnamed.Elements.Select(element => element.Id), Is.EqualTo(unnamedIdentifiers));
                Assert.That(this.assigner.Assign(colliding, "https://example.org/"), Is.Positive);
                Assert.That(this.assigner.Assign(collidingAgain, "https://example.org/"), Is.Positive);
                Assert.That(colliding.Elements.Select(element => element.Id).Distinct().ToList(), Has.Count.EqualTo(colliding.Elements.Count));
                Assert.That(collidingAgain.Elements.Select(element => element.Id), Is.EqualTo(colliding.Elements.Select(element => element.Id)));
                Assert.That(this.assigner.Assign(empty, NameBasedIdentifierAssigner.KernelLibraryUrl), Is.Zero);
                Assert.That(() => this.assigner.Assign(null, NameBasedIdentifierAssigner.KernelLibraryUrl), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => this.assigner.Assign(model, " "), Throws.TypeOf<ArgumentException>());
            }
        }

        [Test]
        public void Assign_OnModelLibrary_ReproducesTheIdentifiersOfTheInterchangeFile()
        {
            var text = (string)LibraryCorpus.QueryFiles().ToList().Find(testCase => testCase.ArgDisplayNames[0] == "Base.kerml").Arguments[0];
            var interchangeFile = Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources"), "Base.kermlx", SearchOption.AllDirectories)[0];
            var expected = Regex.Matches(File.ReadAllText(interchangeFile), "xmi:id=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToList();

            var model = Read(text);

            this.assigner.Assign(model, NameBasedIdentifierAssigner.KernelLibraryUrl);

            var actual = model.Elements.Where(element => element != model.Root).Select(element => element.Id.ToString()).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(expected, Has.Count.EqualTo(106));
                Assert.That(actual, Is.EquivalentTo(expected[1..]));
            }
        }

        [Test]
        public void Assign_OnFeatureNamedByImpliedRedefinition_UsesTheDerivedNameInThePath()
        {
            var model = Read("package T { classifier X; function F { return result : X; } function G specializes F { return : X { feature inner; } } }");

            this.assigner.Assign(model, "https://example.org/");

            var package = Identifier.CreateVersion5(Identifier.UrlNamespace, "https://example.org/T");
            var unnamedResult = model.Elements.OfType<IFeature>().ToList().Find(feature => feature.DeclaredName == null && feature.OwningRelationship is IReturnParameterMembership);
            var inner = model.Elements.ToList().Find(element => element.DeclaredName == "inner");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.ImpliedNames[unnamedResult], Is.EqualTo("result"));
                Assert.That(unnamedResult.name, Is.Null);
                Assert.That(unnamedResult.Id, Is.EqualTo(Identifier.CreateVersion5(package, "T::G::result")));
                Assert.That(unnamedResult.OwningRelationship.Id, Is.EqualTo(Identifier.CreateVersion5(package, "T::G::result/owningMembership")));
                Assert.That(inner.Id, Is.EqualTo(Identifier.CreateVersion5(package, "T::G::result::inner")));
            }
        }

        [Test]
        public void Assign_OnNameThatIsAKeyword_HashesItWithoutQuotes()
        {
            var model = Read("package T { feature 'if' { feature inner; } feature 'a b'; }");

            this.assigner.Assign(model, "https://example.org/");

            var package = Identifier.CreateVersion5(Identifier.UrlNamespace, "https://example.org/T");
            var elements = model.Elements.Where(element => element.DeclaredName != null).ToDictionary(element => element.DeclaredName);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(elements["if"].qualifiedName, Is.EqualTo("T::if"));
                Assert.That(elements["if"].Id, Is.EqualTo(Identifier.CreateVersion5(package, "T::if")));
                Assert.That(elements["inner"].Id, Is.EqualTo(Identifier.CreateVersion5(package, "T::if::inner")));
                Assert.That(elements["a b"].Id, Is.EqualTo(Identifier.CreateVersion5(package, "T::'a b'")));
                Assert.That(elements["a b"].Id, Is.Not.EqualTo(Identifier.CreateVersion5(package, "T::a b")));
            }
        }

        [Test]
        public void Assign_OnLibraryFunctionNamedByAKeyword_ReproducesThePublishedIdentifier()
        {
            var text = (string)LibraryCorpus.QueryFiles().ToList().Find(testCase => testCase.ArgDisplayNames[0] == "ControlFunctions.kerml").Arguments[0];
            var model = Read(text);

            this.assigner.Assign(model, NameBasedIdentifierAssigner.KernelLibraryUrl);

            var functions = model.Elements.OfType<IFunction>().Where(function => function.DeclaredName != null).ToDictionary(function => function.DeclaredName);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(functions["if"].Id, Is.EqualTo(new Guid("396c01c4-4dc9-5cf6-8e62-742903a68137")));
                Assert.That(functions["and"].Id, Is.EqualTo(new Guid("4140e26e-e7f9-5c8e-b061-5850da24e695")));
                Assert.That(functions["or"].Id, Is.EqualTo(new Guid("aea32338-bcd5-5a21-a428-1d91f8619a95")));
                Assert.That(functions["if"].Id, Is.Not.EqualTo(functions["and"].Id));
            }
        }

        private static SyntaxModel Read(string text)
        {
            var model = new ModelSynthesizer().Synthesize(new KerMLParser().Parse(text));

            new NameResolver(null, null).Resolve([model]);

            return model;
        }
    }
}
