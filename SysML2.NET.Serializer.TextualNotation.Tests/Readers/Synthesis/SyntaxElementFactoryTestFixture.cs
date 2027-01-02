// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxElementFactoryTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Synthesis
{
    using NUnit.Framework;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    [TestFixture]
    public class SyntaxElementFactoryTestFixture
    {
        [Test]
        public void VerifyCreate()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(SyntaxElementFactory.Create("PartUsage"), Is.TypeOf<PartUsage>());
                Assert.That(SyntaxElementFactory.Create("Namespace"), Is.TypeOf<Namespace>());
                Assert.That(SyntaxElementFactory.Create("Element"), Is.Null);
                Assert.That(SyntaxElementFactory.Create("partusage"), Is.Null);
                Assert.That(SyntaxElementFactory.Create(null), Is.Null);
            }
        }

        [Test]
        public void VerifyClassify()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(SyntaxElementFactory.Classify(new PartUsage(), "declaredName"), Is.EqualTo(SyntaxPropertyKind.Stored));
                Assert.That(SyntaxElementFactory.Classify(new PartUsage(), "isReference"), Is.EqualTo(SyntaxPropertyKind.Derived));
                Assert.That(SyntaxElementFactory.Classify(new LiteralInteger(), "value"), Is.EqualTo(SyntaxPropertyKind.Stored));
                Assert.That(SyntaxElementFactory.Classify(new FeatureValue(), "value"), Is.EqualTo(SyntaxPropertyKind.OwnedRelatedElement));
                Assert.That(SyntaxElementFactory.Classify(new FeatureMembership(), "ownedMemberFeature"), Is.EqualTo(SyntaxPropertyKind.OwnedRelatedElement));
                Assert.That(SyntaxElementFactory.Classify(new FeatureMembership(), "memberFeature"), Is.EqualTo(SyntaxPropertyKind.Undefined));
                Assert.That(SyntaxElementFactory.Classify(new Namespace(), "value"), Is.EqualTo(SyntaxPropertyKind.Undefined));
                Assert.That(SyntaxElementFactory.Classify(null, "value"), Is.EqualTo(SyntaxPropertyKind.Undefined));
                Assert.That(SyntaxElementFactory.Classify(new PartUsage(), null), Is.EqualTo(SyntaxPropertyKind.Undefined));
            }
        }

        [Test]
        public void VerifyTryAssign()
        {
            var part = new PartUsage();
            var literal = new LiteralInteger();
            var subclassification = new Subclassification();
            var typing = new FeatureTyping();
            var dependency = new Dependency();
            var general = new Classifier();
            var feature = new Feature();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(SyntaxElementFactory.TryAssign(part, "declaredName", "engine"), Is.True);
                Assert.That(SyntaxElementFactory.TryAssign(part, "isAbstract", true), Is.True);
                Assert.That(SyntaxElementFactory.TryAssign(part, "direction", "inout"), Is.True);
                Assert.That(SyntaxElementFactory.TryAssign(literal, "value", 42), Is.True);
                Assert.That(SyntaxElementFactory.TryAssign(subclassification, "superclassifier", general), Is.True);
                Assert.That(SyntaxElementFactory.TryAssign(typing, "general", general), Is.True);
                Assert.That(SyntaxElementFactory.TryAssign(dependency, "client", part), Is.True);
                Assert.That(SyntaxElementFactory.TryAssign(dependency, "client", feature), Is.True);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(part.DeclaredName, Is.EqualTo("engine"));
                Assert.That(part.IsAbstract, Is.True);
                Assert.That(part.Direction, Is.EqualTo(FeatureDirectionKind.Inout));
                Assert.That(literal.Value, Is.EqualTo(42));
                Assert.That(subclassification.Superclassifier, Is.SameAs(general));
                Assert.That(typing.Type, Is.SameAs(general));
                Assert.That(dependency.Client, Is.EqualTo(new IElement[] { part, feature }));
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(SyntaxElementFactory.TryAssign(part, "direction", "sideways"), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(part, "direction", "1"), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(part, "isAbstract", "true"), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(part, "isReference", true), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(part, "value", 42), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(literal, "value", "42"), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(subclassification, "superclassifier", feature), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(subclassification, "general", feature), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(new FeatureMembership(), "memberElement", feature), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(part, "noSuchProperty", 1), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(null, "declaredName", "engine"), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(part, null, "engine"), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(part, "declaredName", null), Is.False);
                Assert.That(SyntaxElementFactory.TryAssign(dependency, "client", null), Is.False);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(SyntaxElementFactory.TryAssign(subclassification, "superclassifier", null), Is.True);
                Assert.That(subclassification.Superclassifier, Is.Null);
            }
        }
    }
}
