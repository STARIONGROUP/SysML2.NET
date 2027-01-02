// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationDocumentTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Workspace
{
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Systems.Attributes;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Workspace;

    [TestFixture]
    public class TextualNotationDocumentTestFixture
    {
        private const string Text = "package P { part def A { attribute x; } part def B; }";

        private TextualNotationDocument document;

        private const string ExpressionText = "attribute x = 1 + 2;";

        private TextualNotationDocument otherDocument;

        private TextualNotationDocument expressions;

        [SetUp]
        public void SetUp()
        {
            var workspace = new TextualNotationWorkspace();

            this.document = workspace.Add("first", Text, TextualNotationLanguage.SysML);
            this.otherDocument = workspace.Add("second", "part def Other;", TextualNotationLanguage.SysML);
            this.expressions = workspace.Add("third", ExpressionText, TextualNotationLanguage.SysML);
        }

        [Test]
        public void VerifyProperties()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.document.Name, Is.EqualTo("first"));
                Assert.That(this.document.Language, Is.EqualTo(TextualNotationLanguage.SysML));
                Assert.That(this.document.Text, Is.EqualTo(Text));
                Assert.That(this.document.Model.Root, Is.Not.Null);
                Assert.That(this.otherDocument.Text, Is.Not.EqualTo(Text));
            }
        }

        [Test]
        public void VerifyTryQuerySpan()
        {
            var partDefinition = this.document.Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "A");
            var attribute = this.document.Model.Elements.OfType<IAttributeUsage>().Single();
            var foreign = this.otherDocument.Model.Elements.OfType<IPartDefinition>().Single();

            var isFound = this.document.TryQuerySpan(partDefinition, out var start, out var length);
            var isAttributeFound = this.document.TryQuerySpan(attribute, out var attributeStart, out var attributeLength);
            var isForeignFound = this.document.TryQuerySpan(foreign, out var foreignStart, out var foreignLength);
            var ports = new TextualNotationWorkspace().Add("ports", "port def P; part x;", TextualNotationLanguage.SysML);
            var isConjugatedFound = ports.TryQuerySpan(ports.Model.Elements.OfType<IConjugatedPortDefinition>().Single(), out _, out _);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(isFound, Is.True);
                Assert.That(Text.Substring(start, length), Is.EqualTo("part def A { attribute x; }"));
                Assert.That(isAttributeFound, Is.True);
                Assert.That(Text.Substring(attributeStart, attributeLength), Is.EqualTo("attribute x;"));
                Assert.That(isForeignFound, Is.False);
                Assert.That(isConjugatedFound, Is.False);
                Assert.That(foreignStart, Is.Zero);
                Assert.That(foreignLength, Is.Zero);
                Assert.That(() => this.document.TryQuerySpan(null, out _, out _), Throws.ArgumentNullException);
            }
        }

        [Test]
        public void VerifyQueryElementAt()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.document.QueryElementAt(Text.IndexOf("attribute", System.StringComparison.Ordinal) + 2), Is.InstanceOf<IAttributeUsage>());
                Assert.That(this.document.QueryElementAt(Text.IndexOf("def A", System.StringComparison.Ordinal)), Is.InstanceOf<IPartDefinition>().With.Property("DeclaredName").EqualTo("A"));
                Assert.That(this.document.QueryElementAt(Text.IndexOf("def B", System.StringComparison.Ordinal)), Is.InstanceOf<IPartDefinition>().With.Property("DeclaredName").EqualTo("B"));
                Assert.That(this.expressions.QueryElementAt(ExpressionText.IndexOf('1')), Is.InstanceOf<ILiteralInteger>());
                Assert.That(this.document.QueryElementAt(Text.Length), Is.Null);
                Assert.That(this.document.QueryElementAt(-1), Is.Null);
            }
        }
    }
}
