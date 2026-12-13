// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiDocument.cs" company="Starion Group S.A.">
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
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// The operations of an OpenAPI 3.1 document, with their parameters, request bodies and responses as JSON
    /// Schema 2020-12, and the matching of request paths to operations
    /// </summary>
    public sealed class OpenApiDocument
    {
        /// <summary>
        /// The HTTP methods that OpenAPI path items can declare as operations
        /// </summary>
        private static readonly HashSet<string> OperationMethods = ["get", "put", "post", "delete", "options", "head", "patch", "trace"];

        /// <summary>
        /// Initializes a new instance of the <see cref="OpenApiDocument"/> class
        /// </summary>
        /// <param name="operations">
        /// The operations of the document
        /// </param>
        private OpenApiDocument(IReadOnlyList<OpenApiOperation> operations)
        {
            this.Operations = operations;
        }

        /// <summary>
        /// Gets the operations of the document
        /// </summary>
        public IReadOnlyList<OpenApiOperation> Operations { get; }

        /// <summary>
        /// Reads an OpenAPI 3.1 document
        /// </summary>
        /// <param name="path">
        /// The path of the OpenAPI JSON document
        /// </param>
        /// <returns>
        /// The <see cref="OpenApiDocument"/>
        /// </returns>
        public static OpenApiDocument Load(string path)
        {
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            var components = root["components"]?.AsObject() ?? [];
            var schemas = components["schemas"]?.AsObject() ?? [];

            var registry = new OpenApiSchemaRegistry(schemas);

            var operations = root["paths"]!.AsObject()
                .SelectMany(pathItem => pathItem.Value!.AsObject()
                    .Where(operation => OperationMethods.Contains(operation.Key))
                    .Select(operation => ReadOperation(pathItem.Key, pathItem.Value.AsObject(), operation.Key, operation.Value!.AsObject(), components, registry)))
                .ToList();

            return new OpenApiDocument(operations);
        }

        /// <summary>
        /// Finds the operation that a request addresses; where several templates match, the one with the most
        /// literal segments wins
        /// </summary>
        /// <param name="method">
        /// The method of the request
        /// </param>
        /// <param name="relativePath">
        /// The path of the request relative to the base address of the API, without query
        /// </param>
        /// <returns>
        /// The matching <see cref="OpenApiOperation"/>, or <c>null</c> when none matches
        /// </returns>
        public OpenApiOperation Match(HttpMethod method, string relativePath)
        {
            var segments = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

            return this.Operations
                .Where(operation => operation.Method == method && operation.Matches(segments))
                .OrderByDescending(operation => operation.LiteralSegmentCount)
                .FirstOrDefault();
        }

        /// <summary>
        /// Reads the body declared by a request body or response object: a schema per media type
        /// </summary>
        /// <param name="declaration">
        /// The request body or response object, or <c>null</c>
        /// </param>
        /// <param name="registry">
        /// The component schemas of the document
        /// </param>
        /// <returns>
        /// The <see cref="OpenApiContent"/>, empty when no content is declared
        /// </returns>
        private static OpenApiContent ReadContent(JsonObject declaration, OpenApiSchemaRegistry registry)
        {
            var content = declaration?["content"]?.AsObject() ?? [];

            return new OpenApiContent(content.ToDictionary(mediaType => mediaType.Key, mediaType => new OpenApiSchema(mediaType.Value?["schema"] ?? new JsonObject(), registry), StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Reads one operation
        /// </summary>
        /// <param name="pathTemplate">
        /// The path template of the operation
        /// </param>
        /// <param name="pathItem">
        /// The path item that declares the operation
        /// </param>
        /// <param name="method">
        /// The lower-case method of the operation
        /// </param>
        /// <param name="operation">
        /// The operation object
        /// </param>
        /// <param name="components">
        /// The components that <c>$ref</c>s to parameters and responses resolve against
        /// </param>
        /// <param name="registry">
        /// The component schemas of the document
        /// </param>
        /// <returns>
        /// The <see cref="OpenApiOperation"/>
        /// </returns>
        private static OpenApiOperation ReadOperation(string pathTemplate, JsonObject pathItem, string method, JsonObject operation, JsonObject components, OpenApiSchemaRegistry registry)
        {
            var parameters = (pathItem["parameters"]?.AsArray() ?? []).Concat(operation["parameters"]?.AsArray() ?? [])
                .Select(parameter => Resolve(parameter!.AsObject(), components))
                .Select(parameter => new OpenApiParameter(
                    (string)parameter["name"],
                    (string)parameter["in"],
                    parameter["required"]?.GetValue<bool>() ?? false,
                    parameter["schema"]?["type"]?.GetValueKind() == JsonValueKind.String ? (string)parameter["schema"]["type"] : null,
                    new OpenApiSchema(parameter["schema"] ?? new JsonObject(), registry)))
                .ToList();

            var requestBody = operation["requestBody"] is JsonObject body ? Resolve(body, components) : null;

            var responses = (operation["responses"]?.AsObject() ?? [])
                .ToDictionary(response => response.Key, response => ReadContent(Resolve(response.Value!.AsObject(), components), registry), StringComparer.OrdinalIgnoreCase);

            return new OpenApiOperation(
                new HttpMethod(method.ToUpperInvariant()),
                pathTemplate,
                parameters,
                requestBody == null ? null : ReadContent(requestBody, registry),
                requestBody?["required"]?.GetValue<bool>() ?? false,
                responses);
        }

        /// <summary>
        /// Resolves an object that is a <c>$ref</c> to a component, e.g. <c>#/components/responses/404</c>
        /// </summary>
        /// <param name="declaration">
        /// The object, a reference or not
        /// </param>
        /// <param name="components">
        /// The components of the document
        /// </param>
        /// <returns>
        /// The referenced component, or <paramref name="declaration"/> when it is no reference
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the reference does not name a component of the document
        /// </exception>
        private static JsonObject Resolve(JsonObject declaration, JsonObject components)
        {
            if (declaration["$ref"]?.GetValue<string>() is not { } reference)
            {
                return declaration;
            }

            var parts = reference.Split('/');

            return parts is ["#", "components", var kind, var name] && components[kind]?[name] is JsonObject component
                ? component
                : throw new InvalidOperationException($"The reference {reference} names no component of the document");
        }
    }
}
