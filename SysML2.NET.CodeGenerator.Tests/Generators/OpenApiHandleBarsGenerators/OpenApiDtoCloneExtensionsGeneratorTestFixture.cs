// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiDtoCloneExtensionsGeneratorTestFixture.cs" company="Starion Group S.A.">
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
    public class OpenApiDtoCloneExtensionsGeneratorTestFixture
    {
        private OpenApiDocument openApiDocument;
        private DirectoryInfo outputDirectory;
        private OpenApiDtoCloneExtensionsGenerator openApiDtoCloneExtensionsGenerator;

        [OneTimeSetUp]
        public async Task SetUp()
        {
            this.openApiDocument = await OpenApiDocumentLoader.LoadAsync();

            var directoryInfo = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            this.outputDirectory = directoryInfo.CreateSubdirectory(Path.Combine("OpenAPI", "_SysML2.NET.PSM.AutoGenDtoCloneExtensions"));
            this.openApiDtoCloneExtensionsGenerator = new OpenApiDtoCloneExtensionsGenerator();
        }

        private static IEnumerable<string> InterestingSchemas()
        {
            var openApiDocument = OpenApiDocumentLoader.LoadAsync().GetAwaiter().GetResult();

            var cloneableSchemas = OpenApiDtoCloneExtensionsGenerator.QueryCloneableSchemas(openApiDocument)
                .Select(schema => schema.Key)
                .ToHashSet(StringComparer.Ordinal);

            return OpenApiSchemaInspector.QueryInterestingSchemas(OpenApiHandleBarsGenerator.QuerySchemas(openApiDocument))
                .Where(cloneableSchemas.Contains);
        }

        [Test]
        public async Task VerifyGenerateAsync()
        {
            await Assert.ThatAsync(() => this.openApiDtoCloneExtensionsGenerator.GenerateAsync(null, this.outputDirectory), Throws.TypeOf<ArgumentNullException>());
            await Assert.ThatAsync(() => this.openApiDtoCloneExtensionsGenerator.GenerateAsync(this.openApiDocument, null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => OpenApiDtoCloneExtensionsGenerator.QueryCloneableSchemas(null), Throws.TypeOf<ArgumentNullException>());

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.openApiDtoCloneExtensionsGenerator.GenerateCloneExtensionsAsync(null, this.outputDirectory, "Commit"), Throws.TypeOf<ArgumentNullException>());
                await Assert.ThatAsync(() => this.openApiDtoCloneExtensionsGenerator.GenerateCloneExtensionsAsync(this.openApiDocument, null, "Commit"), Throws.TypeOf<ArgumentNullException>());
                await Assert.ThatAsync(() => this.openApiDtoCloneExtensionsGenerator.GenerateCloneExtensionsAsync(this.openApiDocument, this.outputDirectory, " "), Throws.TypeOf<ArgumentException>());
            }

            await Assert.ThatAsync(() => this.openApiDtoCloneExtensionsGenerator.GenerateAsync(this.openApiDocument, this.outputDirectory), Throws.Nothing);

            var cloneableSchemas = OpenApiDtoCloneExtensionsGenerator.QueryCloneableSchemas(this.openApiDocument);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cloneableSchemas.Select(schema => schema.Key), Does.Not.Contain("Constraint"));
                Assert.That(cloneableSchemas.Select(schema => schema.Key), Does.Contain("PrimitiveConstraint"));
                Assert.That(this.outputDirectory.GetFiles("*CloneExtensions.cs"), Has.Length.EqualTo(cloneableSchemas.Count + 2));
            }

            var responseCloneExtensions = await File.ReadAllTextAsync(Path.Combine(this.outputDirectory.FullName, "ResponseCloneExtensions.cs"));
            var requestCloneExtensions = await File.ReadAllTextAsync(Path.Combine(this.outputDirectory.FullName, "RequestCloneExtensions.cs"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(responseCloneExtensions, Does.Contain("extension(IResponse dto)"));
                Assert.That(responseCloneExtensions, Does.Contain("Branch typedDto => typedDto.Clone()"));
                Assert.That(responseCloneExtensions, Does.Not.Contain("BranchRequest typedDto"));
                Assert.That(requestCloneExtensions, Does.Contain("extension(IRequest dto)"));
                Assert.That(requestCloneExtensions, Does.Contain("BranchRequest typedDto => typedDto.Clone()"));
                Assert.That(requestCloneExtensions, Does.Not.Contain(" Branch typedDto"));
            }

            var editableDocument = await OpenApiDocumentLoader.LoadDocumentAsync();
            var dataAlternatives = ((OpenApiSchema)editableDocument.Components.Schemas["Data"]).OneOf;

            dataAlternatives.Add(new OpenApiSchemaReference("BranchRequest", editableDocument));

            await Assert.ThatAsync(() => new OpenApiDtoCloneExtensionsGenerator().GenerateCloneExtensionsAsync(editableDocument, this.outputDirectory, "DataVersion"),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("The alternative BranchRequest of the union Data "));

            dataAlternatives[^1] = new OpenApiSchemaReference("Constraint", editableDocument);

            await Assert.ThatAsync(() => new OpenApiDtoCloneExtensionsGenerator().GenerateCloneExtensionsAsync(editableDocument, this.outputDirectory, "DataVersion"),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("The alternative Constraint of the union Data "));
        }

        [Test]
        [TestCaseSource(nameof(InterestingSchemas))]
        [Category("Expected")]
        public async Task VerifyGenerateCloneExtensionsAsync(string schemaName)
        {
            var generatedCode = await this.openApiDtoCloneExtensionsGenerator.GenerateCloneExtensionsAsync(this.openApiDocument, this.outputDirectory, schemaName);

            var expected = await File.ReadAllTextAsync(Path.Combine(TestContext.CurrentContext.TestDirectory,
                $"Expected/OpenAPI/PSM/AutoGenDtoCloneExtensions/{schemaName}CloneExtensions.cs"));

            Assert.That(generatedCode, Is.EqualTo(expected));
        }
    }
}
