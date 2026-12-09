// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiDtoCloneExtensionsGenerator.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Generators.OpenApiHandleBarsGenerators
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using Microsoft.OpenApi;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.OpenApiHandleBarHelpers;

    /// <summary>
    /// OpenAPI based handlebars generator for the clone extensions of the data transfer objects
    /// </summary>
    public class OpenApiDtoCloneExtensionsGenerator : OpenApiHandleBarsGenerator
    {
        /// <summary>
        /// The name of the template that generates the clone extensions of a class
        /// </summary>
        private const string CloneExtensionsTemplateName = "psm-dto-clone-extensions-openapi-template";

        /// <summary>
        /// The name of the template that generates the clone extensions of a family interface
        /// </summary>
        private const string FamilyCloneExtensionsTemplateName = "psm-dto-family-clone-extensions-openapi-template";

        /// <summary>
        /// The names of the schemas that clone extensions are generated for, scoped to the current generation run
        /// </summary>
        private HashSet<string> cloneableSchemaNames = new(StringComparer.Ordinal);

        /// <summary>
        /// Generates the clone extensions of the schemas of the OpenAPI document and of the request and response families
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        public override Task GenerateAsync(OpenApiDocument openApiDocument, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(openApiDocument);
            ArgumentNullException.ThrowIfNull(outputDirectory);

            return this.GenerateInternalAsync(openApiDocument, outputDirectory);
        }

        /// <summary>
        /// Generates the clone extensions of the specified schema
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <param name="name">
        /// The name of the schema to generate the clone extensions for
        /// </param>
        /// <returns>
        /// The generated code
        /// </returns>
        public Task<string> GenerateCloneExtensionsAsync(OpenApiDocument openApiDocument, DirectoryInfo outputDirectory, string name)
        {
            ArgumentNullException.ThrowIfNull(openApiDocument);
            ArgumentNullException.ThrowIfNull(outputDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            return this.GenerateCloneExtensionsInternalAsync(openApiDocument, outputDirectory, name);
        }

        /// <summary>
        /// Queries the schemas that clone extensions are generated for
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <returns>
        /// The in-scope schemas that are not unions, ordered by name
        /// </returns>
        public static IReadOnlyList<KeyValuePair<string, IOpenApiSchema>> QueryCloneableSchemas(OpenApiDocument openApiDocument)
        {
            ArgumentNullException.ThrowIfNull(openApiDocument);

            return QuerySchemas(openApiDocument).Where(schema => !schema.Value.QueryIsUnion()).ToList();
        }

        /// <summary>
        /// Register the custom helpers
        /// </summary>
        protected override void RegisterHelpers()
        {
            this.Handlebars.RegisterClonerHelper(schemaName => this.cloneableSchemaNames.Contains(schemaName));
        }

        /// <summary>
        /// Register the code templates
        /// </summary>
        protected override void RegisterTemplates()
        {
            this.RegisterTemplate(CloneExtensionsTemplateName);
            this.RegisterTemplate(FamilyCloneExtensionsTemplateName);
        }

        /// <summary>
        /// Generates the clone extensions of the schemas of the OpenAPI document and of the request and response families
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        private async Task GenerateInternalAsync(OpenApiDocument openApiDocument, DirectoryInfo outputDirectory)
        {
            var schemas = this.AssignGenerationScope(openApiDocument);

            foreach (var schema in schemas)
            {
                await this.WriteCloneExtensionsAsync(schema, outputDirectory);
            }

            await this.WriteFamilyCloneExtensionsAsync(schemas, false, outputDirectory);
            await this.WriteFamilyCloneExtensionsAsync(schemas, true, outputDirectory);
        }

        /// <summary>
        /// Generates the clone extensions of the specified schema
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <param name="name">
        /// The name of the schema to generate the clone extensions for
        /// </param>
        /// <returns>
        /// The generated code
        /// </returns>
        private async Task<string> GenerateCloneExtensionsInternalAsync(OpenApiDocument openApiDocument, DirectoryInfo outputDirectory, string name)
        {
            var schemas = this.AssignGenerationScope(openApiDocument);

            return await this.WriteCloneExtensionsAsync(schemas.Single(schema => schema.Key == name), outputDirectory);
        }

        /// <summary>
        /// Queries the cloneable schemas and assigns the state that the registered helpers read from
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <returns>
        /// The cloneable schemas, ordered by name
        /// </returns>
        private IReadOnlyList<KeyValuePair<string, IOpenApiSchema>> AssignGenerationScope(OpenApiDocument openApiDocument)
        {
            var schemas = QueryCloneableSchemas(openApiDocument);

            this.cloneableSchemaNames = schemas.Select(schema => schema.Key).ToHashSet(StringComparer.Ordinal);

            return schemas;
        }

        /// <summary>
        /// Applies the clone extensions template to the schema and writes the result to disk
        /// </summary>
        /// <param name="schema">
        /// The schema to generate the clone extensions for
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <returns>
        /// The generated code
        /// </returns>
        private async Task<string> WriteCloneExtensionsAsync(KeyValuePair<string, IOpenApiSchema> schema, DirectoryInfo outputDirectory)
        {
            var generatedCode = this.CodeCleanup(this.Templates[CloneExtensionsTemplateName](schema));

            await WriteAsync(generatedCode, outputDirectory, $"{schema.Key}CloneExtensions.cs");

            return generatedCode;
        }

        /// <summary>
        /// Applies the family clone extensions template to the schemas of the request or response family and writes the result to disk
        /// </summary>
        /// <param name="schemas">
        /// The cloneable schemas
        /// </param>
        /// <param name="isRequestFamily">
        /// A value indicating whether the request family is generated, otherwise the response family
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        private async Task WriteFamilyCloneExtensionsAsync(IReadOnlyList<KeyValuePair<string, IOpenApiSchema>> schemas, bool isRequestFamily, DirectoryInfo outputDirectory)
        {
            var family = isRequestFamily ? "Request" : "Response";

            var model = new Dictionary<string, object>
            {
                ["Family"] = family,
                ["Interface"] = $"I{family}",
                ["Schemas"] = schemas
                    .Select(schema => schema.Key)
                    .Where(schemaName => schemaName.EndsWith(OpenApiDtoGenerator.RequestSchemaNameSuffix, StringComparison.Ordinal) == isRequestFamily)
                    .ToList()
            };

            var generatedCode = this.CodeCleanup(this.Templates[FamilyCloneExtensionsTemplateName](model));

            await WriteAsync(generatedCode, outputDirectory, $"{family}CloneExtensions.cs");
        }
    }
}
