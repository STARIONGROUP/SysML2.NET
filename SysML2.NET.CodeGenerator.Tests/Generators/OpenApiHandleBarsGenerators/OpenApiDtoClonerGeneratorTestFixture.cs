// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiDtoClonerGeneratorTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Generators.OpenApiHandleBarsGenerators
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using Microsoft.OpenApi;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.Generators.OpenApiHandleBarsGenerators;

    [TestFixture]
    public class OpenApiDtoClonerGeneratorTestFixture
    {
        private OpenApiDocument openApiDocument;
        private DirectoryInfo outputDirectory;
        private OpenApiDtoClonerGenerator openApiDtoClonerGenerator;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            this.openApiDocument = await OpenApiDocumentLoader.LoadAsync();

            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            this.outputDirectory = directoryInfo.CreateSubdirectory(Path.Combine("OpenAPI", "_SysML2.NET.PSM.AutoGenCloner"));
            this.openApiDtoClonerGenerator = new OpenApiDtoClonerGenerator();
        }

        private static IEnumerable<string> InterestingSchemas()
        {
            var openApiDocument = OpenApiDocumentLoader.LoadAsync().GetAwaiter().GetResult();

            var cloneableSchemas = OpenApiDtoClonerGenerator.QueryCloneableSchemas(openApiDocument)
                .Select(schema => schema.Key)
                .ToHashSet(StringComparer.Ordinal);

            return OpenApiSchemaInspector.QueryInterestingSchemas(OpenApiHandleBarsGenerator.QuerySchemas(openApiDocument))
                .Where(cloneableSchemas.Contains);
        }

        [Test]
        public async Task VerifyGenerateAsync()
        {
            await Assert.ThatAsync(() => this.openApiDtoClonerGenerator.GenerateAsync(null, this.outputDirectory), Throws.TypeOf<ArgumentNullException>());
            await Assert.ThatAsync(() => this.openApiDtoClonerGenerator.GenerateAsync(this.openApiDocument, null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => OpenApiDtoClonerGenerator.QueryCloneableSchemas(null), Throws.TypeOf<ArgumentNullException>());

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.openApiDtoClonerGenerator.GenerateClonerAsync(null, this.outputDirectory, "Commit"), Throws.TypeOf<ArgumentNullException>());
                await Assert.ThatAsync(() => this.openApiDtoClonerGenerator.GenerateClonerAsync(this.openApiDocument, null, "Commit"), Throws.TypeOf<ArgumentNullException>());
                await Assert.ThatAsync(() => this.openApiDtoClonerGenerator.GenerateClonerAsync(this.openApiDocument, this.outputDirectory, " "), Throws.TypeOf<ArgumentException>());
            }

            await Assert.ThatAsync(() => this.openApiDtoClonerGenerator.GenerateAsync(this.openApiDocument, this.outputDirectory), Throws.Nothing);

            var cloneableSchemas = OpenApiDtoClonerGenerator.QueryCloneableSchemas(this.openApiDocument);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cloneableSchemas.Select(schema => schema.Key), Does.Not.Contain("Constraint"));
                Assert.That(cloneableSchemas.Select(schema => schema.Key), Does.Contain("PrimitiveConstraint"));
                Assert.That(this.outputDirectory.GetFiles("*Cloner.cs"), Has.Length.EqualTo(cloneableSchemas.Count));
                Assert.That(this.outputDirectory.GetFiles("CloneDispatcher.cs"), Has.Length.EqualTo(1));
            }

            var dataVersionCloner = await this.openApiDtoClonerGenerator.GenerateClonerAsync(this.openApiDocument, this.outputDirectory, "DataVersion");
            var compositeConstraintCloner = await this.openApiDtoClonerGenerator.GenerateClonerAsync(this.openApiDocument, this.outputDirectory, "CompositeConstraint");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dataVersionCloner, Does.Contain("Alias = source.Alias?.ToList()"));
                Assert.That(dataVersionCloner, Does.Contain("Identity = source.Identity?.Clone()"));
                Assert.That(dataVersionCloner, Does.Contain("Payload = CloneDispatcher.Clone(source.Payload)"));
                Assert.That(dataVersionCloner, Does.Contain("Id = source.Id"));
                Assert.That(dataVersionCloner, Does.Not.Contain("Type ="));
                Assert.That(compositeConstraintCloner, Does.Contain("Constraint = source.Constraint?.Select(item => CloneDispatcher.Clone(item)).ToList()"));
            }
        }

        [Test]
        [TestCaseSource(nameof(InterestingSchemas))]
        [Category("Expected")]
        public async Task VerifyGenerateClonerAsync(string schemaName)
        {
            var generatedCode = await this.openApiDtoClonerGenerator.GenerateClonerAsync(this.openApiDocument, this.outputDirectory, schemaName);

            var expected = await File.ReadAllTextAsync(Path.Combine(TestContext.CurrentContext.TestDirectory,
                $"Expected/OpenAPI/PSM/AutoGenCloner/{schemaName}Cloner.cs"));

            Assert.That(generatedCode, Is.EqualTo(expected));
        }
    }
}
