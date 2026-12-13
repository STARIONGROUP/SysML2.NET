// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiSchema.cs" company="Starion Group S.A.">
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
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    using Corvus.Text.Json;

    using JsonElement = System.Text.Json.JsonElement;
    using JsonValueKind = System.Text.Json.JsonValueKind;

    /// <summary>
    /// One schema of an OpenAPI document, JSON Schema 2020-12
    /// </summary>
    /// <remarks>
    /// The validator does not say why a value matches no alternative of an <c>anyOf</c> or <c>oneOf</c>. The value is
    /// then checked against the one alternative it is meant for, found by its <c>@type</c>, to report the errors of that
    /// alternative.
    /// </remarks>
    public sealed class OpenApiSchema
    {
        /// <summary>
        /// The keywords that combine alternatives
        /// </summary>
        private static readonly HashSet<string> UnionKeywords = ["anyOf", "oneOf"];

        /// <summary>
        /// The keywords that only apply other schemas, whose own errors say what is wrong
        /// </summary>
        private static readonly HashSet<string> ApplicatorKeywords = ["$ref", "allOf", "items", "properties"];

        /// <summary>
        /// The keywords that a pure union or reference may carry besides its alternatives, none of which validates
        /// </summary>
        private static readonly HashSet<string> AnnotationKeywords = ["$ref", "anyOf", "oneOf", "title", "description", "$comment", "default", "examples", "$schema"];

        /// <summary>
        /// The normalized schema
        /// </summary>
        private readonly JsonNode schema;

        /// <summary>
        /// The component schemas that <see cref="schema"/> refers to
        /// </summary>
        private readonly OpenApiSchemaRegistry registry;

        /// <summary>
        /// Initializes a new instance of the <see cref="OpenApiSchema"/> class
        /// </summary>
        /// <param name="schema">
        /// The schema as the OpenAPI document states it
        /// </param>
        /// <param name="registry">
        /// The component schemas that <paramref name="schema"/> refers to
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="schema"/> or <paramref name="registry"/> is <c>null</c>
        /// </exception>
        public OpenApiSchema(JsonNode schema, OpenApiSchemaRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(schema);

            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this.schema = registry.Normalize(schema);
        }

        /// <summary>
        /// Checks a JSON value against the schema
        /// </summary>
        /// <param name="value">
        /// The value
        /// </param>
        /// <returns>
        /// The errors found, empty when the value conforms
        /// </returns>
        public IReadOnlyList<SchemaError> Check(JsonElement value)
        {
            return this.registry.Compile(this.schema).Validate(value.GetRawText())
                ? []
                : this.Explain(this.schema, value, string.Empty);
        }

        /// <summary>
        /// Creates the error for the required properties that an object lacks
        /// </summary>
        /// <param name="location">
        /// The JSON pointer to the object
        /// </param>
        /// <param name="names">
        /// The names of the properties
        /// </param>
        /// <returns>
        /// The <see cref="SchemaError"/>
        /// </returns>
        private static SchemaError RequiredError(string location, IEnumerable<string> names)
        {
            string[] missing = [.. names.Order(StringComparer.Ordinal)];

            return new SchemaError(location, "required", $"Required properties [{string.Join(",", missing.Select(name => $"\"{name}\""))}] are not present") { MissingProperties = missing };
        }

        /// <summary>
        /// Splits a JSON pointer into its unescaped segments
        /// </summary>
        /// <param name="pointer">
        /// The JSON pointer
        /// </param>
        /// <returns>
        /// The segments
        /// </returns>
        private static string[] SegmentsOf(string pointer)
        {
            return [.. pointer.Split('/').Skip(1).Select(segment => segment.Replace("~1", "/").Replace("~0", "~"))];
        }

        /// <summary>
        /// Gets the <c>@type</c> that a schema fixes
        /// </summary>
        /// <param name="alternative">
        /// The schema
        /// </param>
        /// <returns>
        /// The <c>@type</c>, or <c>null</c> when the schema fixes none
        /// </returns>
        private static string TypeOf(JsonNode alternative)
        {
            return alternative is JsonObject jsonObject && jsonObject["properties"]?["@type"]?["const"] is JsonValue constant && constant.GetValueKind() == JsonValueKind.String
                ? (string)constant
                : null;
        }

        /// <summary>
        /// Gets a value within a JSON value
        /// </summary>
        /// <param name="value">
        /// The JSON value
        /// </param>
        /// <param name="location">
        /// The JSON pointer to the value within
        /// </param>
        /// <returns>
        /// The value within
        /// </returns>
        private static JsonElement ValueAt(JsonElement value, string location)
        {
            return SegmentsOf(location).Aggregate(value, (current, segment) => current.ValueKind == JsonValueKind.Array
                ? current[int.Parse(segment, CultureInfo.InvariantCulture)]
                : current.GetProperty(segment));
        }

        /// <summary>
        /// Lists the alternatives of a union, including those of the unions among them
        /// </summary>
        /// <param name="union">
        /// The <c>anyOf</c> or <c>oneOf</c>
        /// </param>
        /// <returns>
        /// The alternatives, none of which is itself a reference or a union without constraints of its own
        /// </returns>
        private List<JsonNode> AlternativesOf(JsonArray union)
        {
            var alternatives = new List<JsonNode>();
            var visited = new HashSet<JsonNode>(ReferenceEqualityComparer.Instance);
            var pending = new Queue<JsonNode>(union);

            while (pending.TryDequeue(out var node))
            {
                if (node is not JsonObject jsonObject || jsonObject.Any(keyword => !AnnotationKeywords.Contains(keyword.Key)))
                {
                    alternatives.Add(node);
                    continue;
                }

                var nested = UnionKeywords.Select(keyword => jsonObject[keyword]).OfType<JsonArray>().SelectMany(members => members).ToList();

                if (this.registry.Resolve(node) is { } target)
                {
                    nested.Add(target);
                }

                if (nested.Count == 0)
                {
                    alternatives.Add(node);
                }

                foreach (var member in nested.Where(visited.Add))
                {
                    pending.Enqueue(member);
                }
            }

            return alternatives;
        }

        /// <summary>
        /// Finds why a value breaks a schema
        /// </summary>
        /// <param name="node">
        /// The schema
        /// </param>
        /// <param name="value">
        /// The value
        /// </param>
        /// <param name="location">
        /// The JSON pointer to <paramref name="value"/> in the checked value
        /// </param>
        /// <returns>
        /// The errors, empty when the value conforms
        /// </returns>
        private List<SchemaError> Explain(JsonNode node, JsonElement value, string location)
        {
            var failures = new List<(string[] Path, string Location, string Message)>();

            using (var collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Detailed))
            {
                if (this.registry.Compile(node).Validate(value.GetRawText(), collector))
                {
                    return [];
                }

                foreach (var result in collector.EnumerateResults())
                {
                    if (!result.IsMatch)
                    {
                        failures.Add((SegmentsOf(result.GetEvaluationLocationText()), result.GetDocumentEvaluationLocationText(), result.GetMessageText()));
                    }
                }
            }

            var keywordFailures = failures
                .Where(failure => failure.Path.Length > 0 && !ApplicatorKeywords.Contains(failure.Path[^1]) && (failure.Path.Length == 1 || failure.Path[^2] != "properties"))
                .ToList();

            var missing = keywordFailures
                .Where(failure => failure.Path[^1] == "required")
                .Select(failure => (Owner: failure.Location[..failure.Location.LastIndexOf('/')], Name: SegmentsOf(failure.Location)[^1]))
                .GroupBy(entry => entry.Owner, entry => entry.Name)
                .Select(names => RequiredError($"{location}{names.Key}", names));

            var unions = keywordFailures
                .Where(failure => UnionKeywords.Contains(failure.Path[^1]))
                .SelectMany(failure => this.ExplainUnion((JsonArray)this.NodeAt(node, failure.Path), failure.Path[^1], ValueAt(value, failure.Location), $"{location}{failure.Location}"));

            var others = keywordFailures
                .Where(failure => failure.Path[^1] != "required" && !UnionKeywords.Contains(failure.Path[^1]))
                .Where(failure => failure.Path[^1] != "additionalProperties" || this.NodeAt(node, failure.Path)?.GetValueKind() == JsonValueKind.False)
                .Select(failure => new SchemaError($"{location}{failure.Location}", failure.Path[^1], failure.Path[^1] == "additionalProperties" ? "The property is not declared" : failure.Message));

            var errors = missing.Concat(unions).Concat(others).Distinct().ToList();

            return errors.Count > 0 ? errors : [new SchemaError(location, "schema", "The value does not validate")];
        }

        /// <summary>
        /// Finds why a value matches no alternative of a union, or too many
        /// </summary>
        /// <param name="union">
        /// The <c>anyOf</c> or <c>oneOf</c>
        /// </param>
        /// <param name="keyword">
        /// The keyword of the union
        /// </param>
        /// <param name="value">
        /// The value
        /// </param>
        /// <param name="location">
        /// The JSON pointer to <paramref name="value"/> in the checked value
        /// </param>
        /// <returns>
        /// The errors of the alternative that the value is meant for, or one error on the union when there is no single
        /// such alternative
        /// </returns>
        private List<SchemaError> ExplainUnion(JsonArray union, string keyword, JsonElement value, string location)
        {
            var alternatives = this.AlternativesOf(union)
                .Where(alternative => value.ValueKind == JsonValueKind.Null || alternative is not JsonObject { } jsonObject || jsonObject["type"] is not JsonValue type || type.ToString() != "null")
                .ToList();

            if (value.ValueKind == JsonValueKind.Object && alternatives.Count > 1 && alternatives.TrueForAll(alternative => TypeOf(alternative) != null))
            {
                if (!value.TryGetProperty("@type", out var type))
                {
                    return [RequiredError(location, ["@type"])];
                }

                alternatives = [.. alternatives.Where(alternative => type.ValueKind == JsonValueKind.String && TypeOf(alternative) == type.GetString())];

                if (alternatives.Count == 0)
                {
                    return [new SchemaError($"{location}/@type", "const", $"{type.GetRawText()} is none of the types the schema admits")];
                }
            }

            var errors = alternatives.Count == 1 ? this.Explain(alternatives[0], value, location) : [];

            return errors.Count > 0 ? errors : [new SchemaError(location, keyword, "The value does not match the alternatives of the schema")];
        }

        /// <summary>
        /// Gets the part of a schema that an evaluation path leads to, following references
        /// </summary>
        /// <param name="node">
        /// The schema
        /// </param>
        /// <param name="path">
        /// The segments of the evaluation path
        /// </param>
        /// <returns>
        /// The part of the schema
        /// </returns>
        private JsonNode NodeAt(JsonNode node, string[] path)
        {
            return path.Aggregate(node, (current, segment) =>
            {
                if (segment == "$ref")
                {
                    return this.registry.Resolve(current);
                }

                if (current is JsonArray jsonArray)
                {
                    return jsonArray[int.Parse(segment, CultureInfo.InvariantCulture)];
                }

                while (current is JsonObject jsonObject && !jsonObject.ContainsKey(segment) && this.registry.Resolve(current) is { } target)
                {
                    current = target;
                }

                return current[segment];
            });
        }
    }
}
