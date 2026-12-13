// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiSchemaRegistry.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Contract
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;

    using Corvus.Text.Json.Validator;

    /// <summary>
    /// The component schemas of an OpenAPI document, which its other schemas refer to
    /// </summary>
    /// <remarks>
    /// The component schemas carry <c>$id</c>s, some relative, and are referenced both as
    /// <c>#/components/schemas/…</c> and by those <c>$id</c>s; the <c>$id</c>s are removed and every reference made
    /// absolute before any schema is compiled.
    /// </remarks>
    public sealed class OpenApiSchemaRegistry
    {
        /// <summary>
        /// The prefix of a reference to a component schema in the OpenAPI document
        /// </summary>
        private const string ComponentReferencePrefix = "#/components/schemas/";

        /// <summary>
        /// The base URI of the component schemas; the validator caches schemas by URI for the whole process, so every
        /// registry has its own
        /// </summary>
        private readonly string baseUri = $"urn:uuid:{Guid.NewGuid()}";

        /// <summary>
        /// The component schemas, by name
        /// </summary>
        private readonly JsonObject components;

        /// <summary>
        /// The name of every component schema, by its <c>$id</c>
        /// </summary>
        private readonly Dictionary<string, string> namesById;

        /// <summary>
        /// The compiled schemas, by the node they were compiled from
        /// </summary>
        private readonly ConcurrentDictionary<JsonNode, Lazy<JsonSchema>> compiled = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// The options that every schema is compiled with
        /// </summary>
        private readonly JsonSchema.Options options;

        /// <summary>
        /// Initializes a new instance of the <see cref="OpenApiSchemaRegistry"/> class
        /// </summary>
        /// <param name="components">
        /// The component schemas, by name
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="components"/> is <c>null</c>
        /// </exception>
        public OpenApiSchemaRegistry(JsonObject components)
        {
            ArgumentNullException.ThrowIfNull(components);

            this.namesById = components
                .Where(schema => schema.Value?["$id"] is JsonValue)
                .GroupBy(schema => (string)schema.Value["$id"], schema => schema.Key, StringComparer.Ordinal)
                .Where(names => names.Count() == 1)
                .ToDictionary(names => names.Key, names => names.Single(), StringComparer.Ordinal);

            this.components = this.Normalize(components).AsObject();

            var document = Encoding.UTF8.GetBytes(new JsonObject
            {
                ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
                ["$id"] = this.baseUri,
                ["$defs"] = this.components.DeepClone()
            }.ToJsonString());

            this.options = new JsonSchema.Options(
                allowFileSystemAndHttpResolution: false,
                alwaysAssertFormat: true,
                additionalDocumentResolver: (uri, out content) =>
                {
                    content = document;

                    return uri == this.baseUri;
                });
        }

        /// <summary>
        /// Gets the prefix of a normalized reference to a component schema
        /// </summary>
        private string ReferencePrefix => $"{this.baseUri}#/$defs/";

        /// <summary>
        /// Compiles a schema once
        /// </summary>
        /// <param name="schema">
        /// The normalized schema
        /// </param>
        /// <returns>
        /// The compiled <see cref="JsonSchema"/>
        /// </returns>
        public JsonSchema Compile(JsonNode schema)
        {
            return this.compiled.GetOrAdd(schema, node => new Lazy<JsonSchema>(() => JsonSchema.FromText(node.ToJsonString(), $"urn:uuid:{Guid.NewGuid()}", this.options))).Value;
        }

        /// <summary>
        /// Copies a schema of the OpenAPI document, without its <c>$id</c>s and with its references made absolute
        /// </summary>
        /// <param name="schema">
        /// The schema as the document states it
        /// </param>
        /// <returns>
        /// The normalized schema
        /// </returns>
        public JsonNode Normalize(JsonNode schema)
        {
            var copy = schema.DeepClone();
            this.NormalizeInPlace(copy);

            return copy;
        }

        /// <summary>
        /// Finds the component schema that a schema refers to
        /// </summary>
        /// <param name="schema">
        /// The normalized schema
        /// </param>
        /// <returns>
        /// The component schema, or <c>null</c> when <paramref name="schema"/> is no reference to one
        /// </returns>
        public JsonNode Resolve(JsonNode schema)
        {
            return schema is JsonObject jsonObject && jsonObject["$ref"] is JsonValue reference && (string)reference is { } target && target.StartsWith(this.ReferencePrefix, StringComparison.Ordinal)
                ? this.components[target[this.ReferencePrefix.Length..]]
                : null;
        }

        /// <summary>
        /// Removes every <c>$id</c> from a tree of schemas and makes its references to component schemas absolute
        /// </summary>
        /// <param name="node">
        /// The root of the tree
        /// </param>
        private void NormalizeInPlace(JsonNode node)
        {
            switch (node)
            {
                case JsonObject jsonObject:
                    jsonObject.Remove("$id");

                    if (jsonObject["$ref"] is JsonValue reference && (string)reference is { } target)
                    {
                        var name = target.StartsWith(ComponentReferencePrefix, StringComparison.Ordinal) ? target[ComponentReferencePrefix.Length..] : this.namesById.GetValueOrDefault(target);

                        if (name != null)
                        {
                            jsonObject["$ref"] = $"{this.ReferencePrefix}{name}";
                        }
                    }

                    foreach (var child in jsonObject.Select(property => property.Value).ToList())
                    {
                        this.NormalizeInPlace(child);
                    }

                    break;
                case JsonArray jsonArray:
                    foreach (var child in jsonArray)
                    {
                        this.NormalizeInPlace(child);
                    }

                    break;
            }
        }
    }
}
