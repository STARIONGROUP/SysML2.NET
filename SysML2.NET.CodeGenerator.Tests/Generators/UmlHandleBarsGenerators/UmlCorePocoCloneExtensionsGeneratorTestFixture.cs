// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCorePocoCloneExtensionsGeneratorTestFixture.cs" company="Starion Group S.A.">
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
    public class UmlCorePocoCloneExtensionsGeneratorTestFixture
    {
        private DirectoryInfo umlPocoCloneExtensionsDirectoryInfo;
        private UmlCorePocoCloneExtensionsGenerator umlCorePocoCloneExtensionsGenerator;

        [OneTimeSetUp]
        public void SetUp()
        {
            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            var path = Path.Combine("UML", "_SysML2.NET.Extensions.AutoGenPocoCloneExtensions");

            this.umlPocoCloneExtensionsDirectoryInfo = directoryInfo.CreateSubdirectory(path);
            this.umlCorePocoCloneExtensionsGenerator = new UmlCorePocoCloneExtensionsGenerator();
        }

        [Test]
        public async Task VerifyGenerateAsync()
        {
            await Assert.ThatAsync(() => this.umlCorePocoCloneExtensionsGenerator.GenerateAsync(GeneratorSetupFixture.XmiReaderResult,
                    this.umlPocoCloneExtensionsDirectoryInfo),
                Throws.Nothing);

            await Assert.ThatAsync(() => this.umlCorePocoCloneExtensionsGenerator.GenerateAsync(null, this.umlPocoCloneExtensionsDirectoryInfo),
                Throws.ArgumentNullException);
        }
    }
}
