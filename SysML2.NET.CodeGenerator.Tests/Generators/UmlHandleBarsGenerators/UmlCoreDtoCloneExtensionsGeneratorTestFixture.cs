// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreDtoCloneExtensionsGeneratorTestFixture.cs" company="Starion Group S.A.">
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
    public class UmlCoreDtoCloneExtensionsGeneratorTestFixture
    {
        private DirectoryInfo umlDtoCloneExtensionsDirectoryInfo;
        private UmlCoreDtoCloneExtensionsGenerator umlCoreDtoCloneExtensionsGenerator;

        [OneTimeSetUp]
        public void SetUp()
        {
            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            var path = Path.Combine("UML", "_SysML2.NET.Extensions.AutoGenDtoCloneExtensions");

            this.umlDtoCloneExtensionsDirectoryInfo = directoryInfo.CreateSubdirectory(path);
            this.umlCoreDtoCloneExtensionsGenerator = new UmlCoreDtoCloneExtensionsGenerator();
        }

        [Test]
        public async Task VerifyGenerateAsync()
        {
            await Assert.ThatAsync(() => this.umlCoreDtoCloneExtensionsGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult,
                    this.umlDtoCloneExtensionsDirectoryInfo),
                Throws.Nothing);

            await Assert.ThatAsync(() => this.umlCoreDtoCloneExtensionsGenerator.GenerateAsync(null, this.umlDtoCloneExtensionsDirectoryInfo),
                Throws.ArgumentNullException);
        }
    }
}
