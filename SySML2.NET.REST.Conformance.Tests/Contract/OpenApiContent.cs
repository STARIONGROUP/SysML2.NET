// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiContent.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Contract
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;

    /// <summary>
    /// The body that an OpenAPI request body or response declares: a schema per media type, or no body at all
    /// </summary>
    public sealed class OpenApiContent
    {
        /// <summary>
        /// The number of schema errors reported for one body
        /// </summary>
        private const int ReportedErrors = 5;

        /// <summary>
        /// Initializes a new instance of the <see cref="OpenApiContent"/> class
        /// </summary>
        /// <param name="schemasByMediaType">
        /// The schema of the body per declared media type; empty when no body is declared
        /// </param>
        public OpenApiContent(IReadOnlyDictionary<string, OpenApiSchema> schemasByMediaType)
        {
            this.SchemasByMediaType = schemasByMediaType ?? throw new ArgumentNullException(nameof(schemasByMediaType));
        }

        /// <summary>
        /// Gets the schema of the body per declared media type; empty when no body is declared
        /// </summary>
        public IReadOnlyDictionary<string, OpenApiSchema> SchemasByMediaType { get; }

        /// <summary>
        /// Checks a body against the declared media types and their schemas
        /// </summary>
        /// <param name="mediaType">
        /// The media type of the body without parameters, or <c>null</c> when none was sent
        /// </param>
        /// <param name="body">
        /// The body, empty when there was none
        /// </param>
        /// <returns>
        /// The violations found, empty when the body conforms
        /// </returns>
        public IReadOnlyList<ContractViolation> Check(string mediaType, string body)
        {
            if (this.SchemasByMediaType.Count == 0)
            {
                return string.IsNullOrEmpty(body) ? [] : [new ContractViolation(ContractViolationKind.UnexpectedBody, "a body where the document declares none")];
            }

            var declared = this.SchemasByMediaType.Keys.FirstOrDefault(candidate => Accepts(candidate, mediaType));

            if (declared == null && string.IsNullOrEmpty(body))
            {
                return [new ContractViolation(ContractViolationKind.UnexpectedBody, $"no body where the document declares {string.Join(", ", this.SchemasByMediaType.Keys)}")];
            }

            if (declared == null)
            {
                return [new ContractViolation(ContractViolationKind.UndeclaredMediaType, $"media type {mediaType ?? "(none)"} where the document declares {string.Join(", ", this.SchemasByMediaType.Keys)}")];
            }

            if (!string.IsNullOrEmpty(body) && !IsJson(mediaType))
            {
                return [];
            }

            JsonDocument instance;

            try
            {
                instance = JsonDocument.Parse(string.IsNullOrEmpty(body) ? "null" : body);
            }
            catch (JsonException exception)
            {
                return [new ContractViolation(ContractViolationKind.InvalidJson, $"a {mediaType} body that is not JSON: {exception.Message}")];
            }

            using (instance)
            {
                return [.. this.SchemasByMediaType[declared].Check(instance.RootElement)
                    .OrderByDescending(error => error.Keyword == "const")
                    .Take(ReportedErrors)
                    .Select(error => new ContractViolation(ContractViolationKind.SchemaMismatch, error.ToString()))];
            }
        }

        /// <summary>
        /// Asserts whether a declared media type, which may be a range such as <c>*/*</c>, accepts a media type
        /// </summary>
        /// <param name="declared">
        /// The declared media type or range
        /// </param>
        /// <param name="mediaType">
        /// The media type of the body, or <c>null</c>
        /// </param>
        /// <returns>
        /// <c>true</c> when <paramref name="declared"/> accepts <paramref name="mediaType"/>
        /// </returns>
        private static bool Accepts(string declared, string mediaType)
        {
            if (declared == "*/*")
            {
                return true;
            }

            if (mediaType == null)
            {
                return false;
            }

            return declared.EndsWith("/*", StringComparison.Ordinal)
                ? mediaType.StartsWith(declared[..^1], StringComparison.OrdinalIgnoreCase)
                : string.Equals(declared, mediaType, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Asserts whether a media type is JSON, <c>application/json</c> or a <c>+json</c> suffix
        /// </summary>
        /// <param name="mediaType">
        /// The media type, or <c>null</c>
        /// </param>
        /// <returns>
        /// <c>true</c> for a JSON media type
        /// </returns>
        private static bool IsJson(string mediaType)
        {
            return mediaType != null && (string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase) || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase));
        }
    }
}
