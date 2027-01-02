// ------------------------------------------------------------------------------------------------
// <copyright file="KerMLParserTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    [TestFixture]
    public class KerMLParserTestFixture
    {
        [Test]
        public void VerifyParse()
        {
            var parser = new KerMLParser();

            var tree = parser.Parse("classifier C specializes D { feature f : E = 1 + 2 * 3; inv { f > 0 } } library package L;");
            var classifier = SyntaxTreeRenderer.Descend(tree.Root, 0, 0);
            var feature = SyntaxTreeRenderer.Descend(classifier, 2, 0);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(parser.Language, Is.EqualTo(TextualNotationLanguage.KerML));
                Assert.That(tree.IsValid, Is.True);
                Assert.That(tree.Root.Metaclass, Is.EqualTo("Namespace"));
                Assert.That(tree.Root.Assignments, Has.Count.EqualTo(2));
                Assert.That(classifier.Metaclass, Is.EqualTo("Classifier"));
                Assert.That(classifier.QueryValues("declaredName"), Is.EqualTo(new object[] { "C" }));
                Assert.That(SyntaxTreeRenderer.Descend(classifier, 1).Metaclass, Is.EqualTo("Subclassification"));
                Assert.That(SyntaxTreeRenderer.Descend(classifier, 1).Assignments[0].Property, Is.EqualTo("superclassifier"));
                Assert.That(SyntaxTreeRenderer.Descend(classifier, 2).Metaclass, Is.EqualTo("FeatureMembership"));
                Assert.That(feature.Metaclass, Is.EqualTo("Feature"));
                Assert.That(SyntaxTreeRenderer.Descend(feature, 1).Metaclass, Is.EqualTo("FeatureTyping"));
                Assert.That(SyntaxTreeRenderer.RenderExpression(SyntaxTreeRenderer.Descend(feature, 2, 0)), Is.EqualTo("(+ 1 (* 2 3))"));
                Assert.That(SyntaxTreeRenderer.Descend(classifier, 3, 0).Metaclass, Is.EqualTo("Invariant"));
                Assert.That(SyntaxTreeRenderer.Descend(tree.Root, 1, 0).Metaclass, Is.EqualTo("LibraryPackage"));
                Assert.That(SyntaxTreeRenderer.Descend(tree.Root, 1, 0).QueryValues("isStandard"), Is.Empty);
            }

            var cast = parser.Parse("feature x = a as B;");

            Assert.That(SyntaxTreeRenderer.Descend(cast.Root, 0, 0, 1, 0, 2).Metaclass, Is.EqualTo("ReturnParameterMembership"));

            var rejected = parser.Parse("part def A;");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rejected.IsValid, Is.False);
                Assert.That(rejected.Root, Is.Null);
                Assert.That(rejected.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(rejected.Diagnostics[0].Message, Does.StartWith("Unexpected 'def'; expected "));
                Assert.That(parser.Parse("classifier C specializes { }").IsValid, Is.False);
                Assert.That(parser.Parse("feature f : ;").IsValid, Is.False);
            }
        }
    }
}
