// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiDtoClonerGenerator.cs" company="Starion Group S.A.">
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
    /// OpenAPI based handlebars generator for the cloners of the data transfer objects
    /// </summary>
    public class OpenApiDtoClonerGenerator : OpenApiHandleBarsGenerator
    {
        /// <summary>
        /// The name of the template that generates the cloner of a class
        /// </summary>
        private const string ClonerTemplateName = "psm-dto-cloner-openapi-template";

        /// <summary>
        /// The name of the template that generates the dispatcher that clones a value by its runtime type
        /// </summary>
        private const string DispatcherTemplateName = "psm-dto-clone-dispatcher-openapi-template";

        /// <summary>
        /// The names of the schemas that a cloner is generated for, scoped to the current generation run
        /// </summary>
        private HashSet<string> cloneableSchemaNames = new(StringComparer.Ordinal);

        /// <summary>
        /// Generates the cloners of the schemas of the OpenAPI document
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
        /// Generates the cloner of the specified schema
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <param name="name">
        /// The name of the schema to generate the cloner for
        /// </param>
        /// <returns>
        /// The generated code
        /// </returns>
        public Task<string> GenerateClonerAsync(OpenApiDocument openApiDocument, DirectoryInfo outputDirectory, string name)
        {
            ArgumentNullException.ThrowIfNull(openApiDocument);
            ArgumentNullException.ThrowIfNull(outputDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            return this.GenerateClonerInternalAsync(openApiDocument, outputDirectory, name);
        }

        /// <summary>
        /// Queries the schemas that a cloner is generated for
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
            this.RegisterTemplate(ClonerTemplateName);
            this.RegisterTemplate(DispatcherTemplateName);
        }

        /// <summary>
        /// Generates the cloners of the schemas of the OpenAPI document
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
                await this.WriteClonerAsync(schema, outputDirectory);
            }

            var generatedDispatcher = this.CodeCleanup(this.Templates[DispatcherTemplateName](schemas.Select(schema => schema.Key).ToList()));

            await WriteAsync(generatedDispatcher, outputDirectory, "CloneDispatcher.cs");
        }

        /// <summary>
        /// Generates the cloner of the specified schema
        /// </summary>
        /// <param name="openApiDocument">
        /// the <see cref="OpenApiDocument"/> that contains the OpenAPI model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <param name="name">
        /// The name of the schema to generate the cloner for
        /// </param>
        /// <returns>
        /// The generated code
        /// </returns>
        private async Task<string> GenerateClonerInternalAsync(OpenApiDocument openApiDocument, DirectoryInfo outputDirectory, string name)
        {
            var schemas = this.AssignGenerationScope(openApiDocument);

            return await this.WriteClonerAsync(schemas.Single(schema => schema.Key == name), outputDirectory);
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
        /// Applies the cloner template to the schema and writes the result to disk
        /// </summary>
        /// <param name="schema">
        /// The schema to generate the cloner for
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo"/>
        /// </param>
        /// <returns>
        /// The generated code
        /// </returns>
        private async Task<string> WriteClonerAsync(KeyValuePair<string, IOpenApiSchema> schema, DirectoryInfo outputDirectory)
        {
            var generatedCode = this.CodeCleanup(this.Templates[ClonerTemplateName](schema));

            await WriteAsync(generatedCode, outputDirectory, $"{schema.Key}Cloner.cs");

            return generatedCode;
        }
    }
}
