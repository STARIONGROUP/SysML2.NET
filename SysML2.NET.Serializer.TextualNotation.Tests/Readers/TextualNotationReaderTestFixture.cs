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
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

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

        [Test]
        public async Task VerifyReadAsync()
        {
            const string text = "package P { part def A; part a : A; part b : Missing; part 5; part 'caf\u00e9'; }";

            var reader = new TextualNotationReader();
            var expected = reader.Read(text, TextualNotationLanguage.SysML);

            using var stream = new MemoryStream(new UTF8Encoding(false).GetBytes(text));
            using var streamWithMark = new MemoryStream([..Encoding.Unicode.GetPreamble(), ..Encoding.Unicode.GetBytes(text)]);
            using var longStream = new MemoryStream(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 3000).Select(number => $"part def D{number};\n"))));
            using var cancellation = new CancellationTokenSource();
            using var cancelledWhileRead = new CancellingStream(cancellation);

            var fromText = await reader.ReadAsync(text, TextualNotationLanguage.SysML);
            var fromStream = await reader.ReadAsync(stream, TextualNotationLanguage.SysML);
            var fromStreamWithMark = await reader.ReadAsync(streamWithMark, TextualNotationLanguage.SysML);
            var fromLongStream = await reader.ReadAsync(longStream, TextualNotationLanguage.SysML);

            var together = await reader.ReadAsync(
            [
                ("package Library { part def Wheel; }", TextualNotationLanguage.SysML),
                ("package Use { part w : Library::Wheel; }", TextualNotationLanguage.SysML)
            ]);

            using (Assert.EnterMultipleScope())
            {
                foreach (var model in new[] { fromText, fromStream, fromStreamWithMark })
                {
                    Assert.That(model.Tree.Source.Text, Is.EqualTo(text));
                    Assert.That(ModelOutline.Write(model.Root, ModelOutline.Locate), Is.EqualTo(ModelOutline.Write(expected.Root, ModelOutline.Locate)));
                    Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.ToString()), Is.EqualTo(expected.Diagnostics.Select(diagnostic => diagnostic.ToString())));
                }

                Assert.That(expected.Diagnostics, Has.Count.EqualTo(2));
                Assert.That(stream.CanRead, Is.True);
                Assert.That(fromLongStream.Elements.OfType<IPartDefinition>().ToList(), Has.Count.EqualTo(3000));
                Assert.That(together.SelectMany(model => model.Diagnostics), Is.Empty);
                Assert.That(together[1].Elements.OfType<IFeatureTyping>().Single().Type, Is.SameAs(together[0].Elements.OfType<IPartDefinition>().Single()));

                Assert.That(() => reader.ReadAsync((string)null, TextualNotationLanguage.SysML), Throws.ArgumentNullException);
                Assert.That(() => reader.ReadAsync((Stream)null, TextualNotationLanguage.SysML), Throws.ArgumentNullException);
                Assert.That(() => reader.ReadAsync(null), Throws.ArgumentNullException);
                Assert.That(() => reader.ReadAsync([(null, TextualNotationLanguage.SysML)]), Throws.ArgumentNullException);
                Assert.That(() => reader.ReadAsync(text, TextualNotationLanguage.SysML, new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => reader.ReadAsync([(text, TextualNotationLanguage.SysML)], new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => reader.ReadAsync(cancelledWhileRead, TextualNotationLanguage.SysML, cancellation.Token), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => reader.Read(text, TextualNotationLanguage.SysML, new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
            }
        }

        [Test]
        public async Task ReadAsync_WhileReading_DoesNotHoldUpTheCaller()
        {
            using var released = new ManualResetEventSlim();
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("part def B;"));

            var reader = new TextualNotationReader(null, () =>
            {
                released.Wait(TimeSpan.FromSeconds(10));

                return null;
            });

            var ofText = reader.ReadAsync("part def A;", TextualNotationLanguage.SysML);
            var ofStream = reader.ReadAsync(stream, TextualNotationLanguage.SysML);
            var ofTexts = reader.ReadAsync([("part def C;", TextualNotationLanguage.SysML)]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ofText.IsCompleted, Is.False);
                Assert.That(ofStream.IsCompleted, Is.False);
                Assert.That(ofTexts.IsCompleted, Is.False);
            }

            released.Set();
            IReadOnlyList<SyntaxModel> models = [await ofText, await ofStream, ..await ofTexts];

            Assert.That(models.SelectMany(model => model.Elements).OfType<IPartDefinition>().Select(definition => definition.DeclaredName), Is.EqualTo(["A", "B", "C"]));
        }

        [Test]
        public async Task ReadAsync_SeveralTimesAtOnce_GivesTheModelsOfSeparateReadings()
        {
            var files = LibraryCorpus.QueryFiles().Select(file => (Text: (string)file.Arguments[0], Language: (TextualNotationLanguage)file.Arguments[1])).ToList();
            var library = new TextualNotationReader().Read(files);
            var reader = new TextualNotationReader(new RootNamespaceIndex(library.Select(model => model.Root)));
            var read = files.Take(24).ToList();

            var expected = read.Select(file => reader.Read(file.Text, file.Language)).ToList();
            var models = await Task.WhenAll(read.Select(file => reader.ReadAsync(file.Text, file.Language)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(models, Has.Length.EqualTo(24));
                Assert.That(models.Select(QueryOutline), Is.EqualTo(expected.Select(QueryOutline)));
            }
        }

        private static List<string> QueryOutline(SyntaxModel model)
        {
            return [..ModelOutline.Write(model.Root, ModelOutline.Locate), ..model.Diagnostics.Select(diagnostic => diagnostic.ToString())];
        }

        private sealed class CancellingStream : MemoryStream
        {
            private readonly CancellationTokenSource cancellation;

            public CancellingStream(CancellationTokenSource cancellation)
                : base(Encoding.UTF8.GetBytes("part def A;"))
            {
                this.cancellation = cancellation;
            }

            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                this.cancellation.Cancel();

                return base.ReadAsync(buffer, cancellationToken);
            }
        }
    }
}
