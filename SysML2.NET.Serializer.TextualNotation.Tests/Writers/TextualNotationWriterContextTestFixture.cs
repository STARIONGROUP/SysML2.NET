// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationWriterContextTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Writers
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Extensions;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Writers;

    [TestFixture]
    public class TextualNotationWriterContextTestFixture
    {
        [Test]
        public void VerifyLanguage()
        {
            static INamespace Read() => new TextualNotationReader().Read("package 'part' { package 'member'; }", TextualNotationLanguage.SysML).Root;

            static string Write(TextualNotationWriterContext writerContext)
            {
                var stringBuilder = new IndentedStringBuilder(writerContext.Language);
                NamespaceTextualNotationBuilder.BuildRootNamespace(writerContext.ContextNamespace, writerContext, stringBuilder);

                return stringBuilder.ToString();
            }

            using var kerMLContext = new TextualNotationWriterContext(Read(), language: TextualNotationLanguage.KerML);
            using var sysMLContext = new TextualNotationWriterContext(Read());
            using var contextOfAnotherThread = new TextualNotationWriterContext(Read(), language: TextualNotationLanguage.KerML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sysMLContext.Language, Is.EqualTo(TextualNotationLanguage.SysML));
                Assert.That(kerMLContext.Language, Is.EqualTo(TextualNotationLanguage.KerML));
                Assert.That(Write(kerMLContext), Does.Contain("package part").And.Contain("package 'member'"));
                Assert.That(Write(sysMLContext), Does.Contain("package 'part'").And.Contain("package member").And.Not.Contain("'member'"));
                Assert.That(Task.Run(() => Write(contextOfAnotherThread)).GetAwaiter().GetResult(), Does.Contain("package part").And.Contain("package 'member'"));
                Assert.That(() => new TextualNotationWriterContext(null), Throws.TypeOf<ArgumentNullException>());
            }
        }

        [Test]
        public void Constructor_WithAToken_CancelsTheWritingThatUsesTheContext()
        {
            var model = new TextualNotationReader().Read("package P { part def A; }", TextualNotationLanguage.SysML).Root;

            using var cancellation = new CancellationTokenSource();
            using var writerContext = new TextualNotationWriterContext(model, cancellationToken: cancellation.Token);
            using var otherContext = new TextualNotationWriterContext(model);

            cancellation.Cancel();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => NamespaceTextualNotationBuilder.BuildRootNamespace(model, writerContext, new IndentedStringBuilder()), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => NamespaceTextualNotationBuilder.BuildRootNamespace(model, otherContext, new IndentedStringBuilder()), Throws.Nothing);
            }
        }

        [Test]
        public void Constructor_WhenCancelled_LeavesNoInheritanceScopeOpen()
        {
            var model = new TextualNotationReader().Read("part def General { part inherited; } part def Middle; part def Special :> Middle;", TextualNotationLanguage.SysML);
            var definitions = model.Elements.OfType<IPartDefinition>().ToList();

            Assert.That(() => new TextualNotationWriterContext(model.Root, cancellationToken: new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
            Assert.That(definitions[2].inheritedMembership, Is.Empty);

            definitions[1].AssignOwnership(new Subclassification { Subclassifier = definitions[1], Superclassifier = definitions[0] });

            Assert.That(definitions[2].inheritedMembership, Has.Count.EqualTo(1));
        }
    }
}
