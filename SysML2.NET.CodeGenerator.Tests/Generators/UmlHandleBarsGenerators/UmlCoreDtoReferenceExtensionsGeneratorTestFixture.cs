// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreDtoReferenceExtensionsGeneratorTestFixture.cs" company="Starion Group S.A.">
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
    public class UmlCoreDtoReferenceExtensionsGeneratorTestFixture
    {
        private DirectoryInfo outputDirectoryInfo;
        private UmlCoreDtoReferenceExtensionsGenerator generator;

        [OneTimeSetUp]
        public void SetUp()
        {
            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            this.outputDirectoryInfo = directoryInfo.CreateSubdirectory(Path.Combine("UML", "_SysML2.NET.Extensions.Core.AutoGenDtoReferences"));
            this.generator = new UmlCoreDtoReferenceExtensionsGenerator();
        }

        [Test]
        public async Task VerifyGenerateAsync()
        {
            await Assert.ThatAsync(() => this.generator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult, this.outputDirectoryInfo), Throws.Nothing);

            await Assert.ThatAsync(() => this.generator.GenerateAsync(null, this.outputDirectoryInfo), Throws.ArgumentNullException);
        }
    }
}
