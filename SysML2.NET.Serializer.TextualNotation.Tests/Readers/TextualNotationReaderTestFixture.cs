// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationReaderTestFixture.cs" company="Starion Group S.A.">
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
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;

    [TestFixture]
    public class TextualNotationReaderTestFixture
    {
        [Test]
        public void VerifyParse()
        {
            var sysml = TextualNotationReader.Parse("part def A;", TextualNotationLanguage.SysML);
            var kerml = TextualNotationReader.Parse("classifier A;", TextualNotationLanguage.KerML);
            var wrongLanguage = TextualNotationReader.Parse("part def A; package P;", TextualNotationLanguage.KerML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sysml.IsValid, Is.True);
                Assert.That(sysml.Language, Is.EqualTo(TextualNotationLanguage.SysML));
                Assert.That(kerml.IsValid, Is.True);
                Assert.That(kerml.Language, Is.EqualTo(TextualNotationLanguage.KerML));
                Assert.That(wrongLanguage.IsValid, Is.False);
                Assert.That(wrongLanguage.Root, Is.Not.Null);
                Assert.That(wrongLanguage.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(() => TextualNotationReader.Parse(null, TextualNotationLanguage.SysML), Throws.ArgumentNullException);
            }
        }

        [Test]
        public void VerifyRead()
        {
            var reader = new TextualNotationReader();

            var single = reader.Read("package P { part def A; part a : A; part b : Missing; }", TextualNotationLanguage.SysML);
            var typedPart = single.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "a");

            var withError = reader.Read("package P { part def A; part 5; part a : A; }", TextualNotationLanguage.SysML);

            var together = reader.Read(new List<(string, TextualNotationLanguage)>
            {
                ("package Library { part def Wheel; }", TextualNotationLanguage.SysML),
                ("package Use { part w : Library::Wheel; }", TextualNotationLanguage.SysML)
            });

            var library = reader.Read("package Library { part def Wheel; }", TextualNotationLanguage.SysML);
            var withLibrary = new TextualNotationReader(new RootNamespaceIndex([library.Root])).Read("part w : Library::Wheel;", TextualNotationLanguage.SysML);
            var withoutLibrary = reader.Read("part w : Library::Wheel;", TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(single.Root, Is.Not.Null);
                Assert.That(typedPart.OwnedRelationship.OfType<IFeatureTyping>().Single().Type, Is.SameAs(single.Elements.OfType<IPartDefinition>().Single()));
                Assert.That(single.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(single.Diagnostics[0].Message, Does.Contain("Missing"));

                Assert.That(withError.IsValid, Is.False);
                Assert.That(withError.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(withError.Elements.OfType<IPartUsage>().Select(part => part.DeclaredName), Is.EqualTo(new[] { "a" }));
                Assert.That(withError.Elements.OfType<IPartUsage>().Single().OwnedRelationship.OfType<IFeatureTyping>().Single().Type, Is.Not.Null);

                Assert.That(together, Has.Count.EqualTo(2));
                Assert.That(together.SelectMany(model => model.Diagnostics), Is.Empty);
                Assert.That(together[1].Elements.OfType<IFeatureTyping>().Single().Type, Is.SameAs(together[0].Elements.OfType<IPartDefinition>().Single()));

                Assert.That(withLibrary.Diagnostics, Is.Empty);
                Assert.That(withLibrary.Elements.OfType<IFeatureTyping>().Single().Type, Is.SameAs(library.Elements.OfType<IPartDefinition>().Single()));
                Assert.That(withoutLibrary.Diagnostics, Has.Count.EqualTo(1));

                Assert.That(() => reader.Read(null, TextualNotationLanguage.SysML), Throws.ArgumentNullException);
                Assert.That(() => reader.Read((IEnumerable<(string, TextualNotationLanguage)>)null), Throws.ArgumentNullException);
                Assert.That(() => reader.Read((IReadOnlyList<SyntaxTree>)null), Throws.ArgumentNullException);
            }
        }
    }
}
