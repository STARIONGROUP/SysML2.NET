// -------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreTextualNotationElementFactoryGeneratorTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Generators.UmlHandleBarsGenerators
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators;

    [TestFixture]
    public class UmlCoreTextualNotationElementFactoryGeneratorTestFixture
    {
        private DirectoryInfo outputDirectory;

        private UmlCoreTextualNotationElementFactoryGenerator generator;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var testDirectory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            this.outputDirectory = testDirectory.CreateSubdirectory(Path.Combine("UML", "_SysML2.NET.Core.UmlCoreTextualNotationElementFactoryGenerator"));
            this.generator = new UmlCoreTextualNotationElementFactoryGenerator();
        }

        [Test]
        public async Task VerifyGenerateAsync()
        {
            await Assert.ThatAsync(() => this.generator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.outputDirectory), Throws.Nothing);

            var factory = await File.ReadAllTextAsync(Path.Combine(this.outputDirectory.FullName, "SyntaxElementFactory.cs"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(factory, Does.Contain("\"PartUsage\" => new SysML2.NET.Core.POCO.Systems.Parts.PartUsage(),"));
                Assert.That(factory, Does.Not.Contain("\"Element\" => new"));
                Assert.That(factory, Does.Contain("\"isAbstract\" => AssignIsAbstract(element, value),"));
                Assert.That(factory, Does.Contain("if (element is SysML2.NET.Core.POCO.Core.Types.IType typeOwner && value is bool typeValue) { typeOwner.IsAbstract = typeValue; return true; }"));
                Assert.That(factory, Does.Contain("Enum.TryParse<SysML2.NET.Core.Core.Types.FeatureDirectionKind>(featureValueText, true, out var featureValue)"));
                Assert.That(factory, Does.Contain("dependencyOwner.Client.Add(dependencyValue); return true;"));
                Assert.That(factory, Does.Contain("subclassificationOwner && value is null or SysML2.NET.Core.POCO.Core.Classifiers.IClassifier) { subclassificationOwner.Superclassifier = value as SysML2.NET.Core.POCO.Core.Classifiers.IClassifier; return ReferenceEquals(subclassificationOwner.Superclassifier, value); }"));
                Assert.That(factory, Does.Not.Contain("\"ownedRelationship\""));
                Assert.That(factory, Does.Not.Contain("AssignOwnedMemberElement"));
            }

            Assert.That(() => this.generator.GenerateAsync(null, this.outputDirectory), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => this.generator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, null), Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public async Task VerifyGenerateElementFactoryAsync()
        {
            var factory = await this.generator.GenerateElementFactoryAsync(GeneratorSetupFixture.XmiReaderResult, this.outputDirectory);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(factory, Does.Contain("public static bool TryAssign(IElement element, string property, object value)"));
                Assert.That(factory, Does.Contain("SysML2.NET.Core.POCO.Kernel.FeatureValues.IFeatureValue => SyntaxPropertyKind.OwnedRelatedElement,"));
                Assert.That(factory, Does.Contain("SysML2.NET.Core.POCO.Kernel.Expressions.ILiteralInteger => SyntaxPropertyKind.Stored,"));
                Assert.That(factory, Does.Contain("SysML2.NET.Core.POCO.Root.Namespaces.IOwningMembership => SyntaxPropertyKind.OwnedRelatedElement,"));
                Assert.That(factory, Does.Contain("SysML2.NET.Core.POCO.Root.Annotations.IAnnotation => SyntaxPropertyKind.Derived,"));
                Assert.That(factory, Does.Not.Contain("\"memberFeature\""));
            }

            Assert.That(() => this.generator.GenerateElementFactoryAsync(null, this.outputDirectory), Throws.TypeOf<ArgumentNullException>());
        }
    }
}
