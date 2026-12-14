// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiErrata.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Microsoft.OpenApi;

    /// <summary>
    /// Corrects known defects in the schemas of the OpenAPI document, at generation time
    /// </summary>
    public static class OpenApiErrata
    {
        /// <summary>
        /// The properties that admit <c>null</c> although the OpenAPI document declares them non-nullable
        /// </summary>
        /// <remarks>
        /// <c>Branch.head</c> redefines <c>referencedCommit</c> (Systems Modeling API and Services, Clause 7.1.2) and is
        /// <c>null</c> for a branch without commit, which leaves the required non-nullable <c>referencedCommit</c> no valid value.
        /// </remarks>
        private static readonly HashSet<(string SchemaName, string PropertyName)> NullableProperties =
        [
            ("Branch", "referencedCommit")
        ];

        /// <summary>
        /// Applies every known correction to a schema of the OpenAPI document
        /// </summary>
        /// <param name="schemaName">The name of the schema in the document.</param>
        /// <param name="schema">The schema read from the document, which is left unchanged.</param>
        /// <returns>A corrected copy of <paramref name="schema"/>, or <paramref name="schema"/> itself when no correction applies.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="schema"/> is <c>null</c>.</exception>
        public static IOpenApiSchema Apply(string schemaName, IOpenApiSchema schema)
        {
            ArgumentNullException.ThrowIfNull(schema);

            var nullablePropertyNames = (schema.Properties ?? new Dictionary<string, IOpenApiSchema>())
                .Where(property => NullableProperties.Contains((schemaName, property.Key)) && !property.Value.QueryAdmitsNull())
                .Select(property => property.Key)
                .ToList();

            if (nullablePropertyNames.Count == 0 || schema.CreateShallowCopy() is not OpenApiSchema corrected)
            {
                return schema;
            }

            corrected.Properties = new Dictionary<string, IOpenApiSchema>(schema.Properties);

            foreach (var propertyName in nullablePropertyNames)
            {
                corrected.Properties[propertyName] = new OpenApiSchema { OneOf = [schema.Properties[propertyName], new OpenApiSchema { Type = JsonSchemaType.Null }] };
            }

            return corrected;
        }
    }
}
