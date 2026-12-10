// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreMetaclassCatalogGeneratorTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Generators.UmlHandleBarsGenerators
{
    using System.IO;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators;

    [TestFixture]
    public class UmlCoreMetaclassCatalogGeneratorTestFixture
    {
        private DirectoryInfo outputDirectoryInfo;
        private UmlCoreMetaclassCatalogGenerator generator;

        [OneTimeSetUp]
        public void SetUp()
        {
            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            this.outputDirectoryInfo = directoryInfo.CreateSubdirectory(Path.Combine("UML", "_SysML2.NET.Extensions.Core.AutoGenDtoReferences"));
            this.generator = new UmlCoreMetaclassCatalogGenerator();
        }

        [Test]
        [Category("Expected")]
        public async Task VerifyGenerateMetaclassCatalogAsync()
        {
            var generatedCode = await this.generator.GenerateMetaclassCatalogAsync(GeneratorSetupFixture.XmiReaderResult, this.outputDirectoryInfo);

            var expected = await File.ReadAllTextAsync(Path.Combine(TestContext.CurrentContext.TestDirectory,
                "Expected/UML/Core/AutoGenDtoReferences/MetaclassCatalog.cs"));

            Assert.That(generatedCode, Is.EqualTo(expected));
        }
    }
}
