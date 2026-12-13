// ------------------------------------------------------------------------------------------------
// <copyright file="EndpointRecorder.cs" company="Starion Group S.A.">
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
    using System.Diagnostics;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A <see cref="DelegatingHandler"/> that records which OpenAPI operation every request addressed, with which
    /// status it was answered, how the request and the response break the document, and which request bodies
    /// reference the empty GUID
    /// </summary>
    public sealed class EndpointRecorder : DelegatingHandler
    {
        /// <summary>
        /// The text of the empty GUID; a payload referencing it refers to no element
        /// </summary>
        private const string EmptyGuid = "00000000-0000-0000-0000-000000000000";

        /// <summary>
        /// The operations that requests are matched against
        /// </summary>
        private readonly OpenApiDocument openApi;

        /// <summary>
        /// The path of the base address of the API, with a trailing <c>/</c>
        /// </summary>
        private readonly string basePath;

        /// <summary>
        /// The recorded calls
        /// </summary>
        private readonly ConcurrentQueue<EndpointCall> calls = new();

        /// <summary>
        /// The requests whose body referenced the empty GUID
        /// </summary>
        private readonly ConcurrentQueue<string> emptyGuidRequests = new();

        /// <summary>
        /// The time spent waiting for the server, in ticks
        /// </summary>
        private long serverTicks;

        /// <summary>
        /// The time spent checking requests and responses against the OpenAPI document, in ticks
        /// </summary>
        private long checkTicks;

        /// <summary>
        /// Initializes a new instance of the <see cref="EndpointRecorder"/> class
        /// </summary>
        /// <param name="openApi">
        /// The operations that requests are matched against
        /// </param>
        /// <param name="baseAddress">
        /// The absolute base address of the API, which the path templates are relative to
        /// </param>
        /// <param name="innerHandler">
        /// The handler that sends the request on
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="openApi"/> or <paramref name="baseAddress"/> is <c>null</c>
        /// </exception>
        public EndpointRecorder(OpenApiDocument openApi, Uri baseAddress, HttpMessageHandler innerHandler) : base(innerHandler)
        {
            this.openApi = openApi ?? throw new ArgumentNullException(nameof(openApi));
            this.basePath = $"{(baseAddress ?? throw new ArgumentNullException(nameof(baseAddress))).AbsolutePath.TrimEnd('/')}/";
        }

        /// <summary>
        /// Gets the recorded calls, in order
        /// </summary>
        public IReadOnlyCollection<EndpointCall> Calls => this.calls;

        /// <summary>
        /// Gets the requests, as <c>METHOD path</c>, whose body referenced the empty GUID
        /// </summary>
        public IReadOnlyCollection<string> EmptyGuidRequests => this.emptyGuidRequests;

        /// <summary>
        /// Gets the call recorded last, or <c>null</c> before the first
        /// </summary>
        public EndpointCall LastCall { get; private set; }

        /// <summary>
        /// Gets the time spent waiting for the server
        /// </summary>
        public TimeSpan ServerTime => TimeSpan.FromTicks(Interlocked.Read(ref this.serverTicks));

        /// <summary>
        /// Gets the time spent checking requests and responses against the OpenAPI document
        /// </summary>
        public TimeSpan CheckTime => TimeSpan.FromTicks(Interlocked.Read(ref this.checkTicks));

        /// <summary>
        /// Queries the operations of the document that no call reached with a success, or with a client error where the
        /// operation declares one
        /// </summary>
        /// <returns>
        /// Each uncovered operation, with the outcome it lacks
        /// </returns>
        public IReadOnlyList<string> QueryUncoveredOperations()
        {
            var calls = this.calls.ToLookup(call => call.Operation);

            return [.. this.openApi.Operations.SelectMany(operation => QueryMissingOutcomes(operation, calls[operation]))];
        }

        /// <summary>
        /// Queries the outcomes that the calls of an operation lack
        /// </summary>
        /// <param name="operation">
        /// The operation
        /// </param>
        /// <param name="calls">
        /// The calls of the operation
        /// </param>
        /// <returns>
        /// The operation with each outcome it lacks
        /// </returns>
        private static IEnumerable<string> QueryMissingOutcomes(OpenApiOperation operation, IEnumerable<EndpointCall> calls)
        {
            var outcomes = calls.ToList();

            if (!outcomes.Exists(call => call.IsSuccess))
            {
                yield return $"{operation} (no 2xx)";
            }

            if (operation.DeclaresClientError && !outcomes.Exists(call => call.IsClientError))
            {
                yield return $"{operation} (no 4xx)";
            }
        }

        /// <summary>
        /// Sends the request on, and records the operation it addressed, the status it was answered with, and how the
        /// request and the response break the OpenAPI document
        /// </summary>
        /// <param name="request">
        /// The request to send
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the operation
        /// </param>
        /// <returns>
        /// The response of the server, with its body buffered so that it can be read again
        /// </returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var requestLine = $"{request.Method} {request.RequestUri?.PathAndQuery}";
            var requestBody = string.Empty;

            if (request.Content != null)
            {
                await request.Content.LoadIntoBufferAsync(cancellationToken);
                requestBody = await request.Content.ReadAsStringAsync(cancellationToken);

                if (requestBody.Contains(EmptyGuid, StringComparison.OrdinalIgnoreCase))
                {
                    this.emptyGuidRequests.Enqueue(requestLine);
                }
            }

            var server = Stopwatch.StartNew();
            var response = await base.SendAsync(request, cancellationToken);

            await response.Content.LoadIntoBufferAsync(cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            Interlocked.Add(ref this.serverTicks, server.Elapsed.Ticks);

            var check = Stopwatch.StartNew();
            var operation = this.FindOperation(request);

            var responseMediaType = response.Content.Headers.ContentType?.MediaType;

            var call = new EndpointCall(operation, requestLine, response.StatusCode)
            {
                RequestBody = requestBody,
                ResponseMediaType = responseMediaType,
                ResponseBody = responseBody,
                RequestViolations = operation?.CheckRequest(request.RequestUri?.Query, request.Content?.Headers.ContentType?.MediaType, requestBody)
                                    ?? [new ContractViolation(ContractViolationKind.UndeclaredOperation, "the document declares no operation for the request")],
                ResponseViolations = operation?.CheckResponse(response.StatusCode, responseMediaType, responseBody) ?? []
            };

            Interlocked.Add(ref this.checkTicks, check.Elapsed.Ticks);
            this.calls.Enqueue(call);
            this.LastCall = call;

            return response;
        }

        /// <summary>
        /// Finds the operation that a request addresses
        /// </summary>
        /// <param name="request">
        /// The request
        /// </param>
        /// <returns>
        /// The <see cref="OpenApiOperation"/>, or <c>null</c> when the request lies outside the base address or matches
        /// no path template
        /// </returns>
        private OpenApiOperation FindOperation(HttpRequestMessage request)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;

            return path.StartsWith(this.basePath, StringComparison.Ordinal)
                ? this.openApi.Match(request.Method, path[this.basePath.Length..])
                : null;
        }
    }
}
