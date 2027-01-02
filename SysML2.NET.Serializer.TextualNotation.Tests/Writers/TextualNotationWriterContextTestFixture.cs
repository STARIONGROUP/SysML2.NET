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
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Root.Namespaces;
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
    }
}
