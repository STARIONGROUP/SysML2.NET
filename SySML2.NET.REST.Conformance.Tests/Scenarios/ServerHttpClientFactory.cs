// ------------------------------------------------------------------------------------------------
// <copyright file="ServerHttpClientFactory.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.Net.Http;

    using SySML2.NET.REST.Conformance.Tests.Contract;
    using SySML2.NET.REST.Conformance.Tests.Servers;

    /// <summary>
    /// An <see cref="IHttpClientFactory"/> whose clients share one handler chain to a server, which records every call
    /// </summary>
    public sealed class ServerHttpClientFactory : IHttpClientFactory, IDisposable
    {
        /// <summary>
        /// The first handler of the shared chain
        /// </summary>
        private readonly HttpMessageHandler handler;

        /// <summary>
        /// The base address of the created clients
        /// </summary>
        private readonly Uri baseAddress;

        /// <summary>
        /// Initializes a new instance of the <see cref="ServerHttpClientFactory"/> class
        /// </summary>
        /// <param name="server">
        /// The started server
        /// </param>
        /// <param name="openApi">
        /// The document that the calls are checked against
        /// </param>
        /// <param name="innerHandler">
        /// The handler that sends the requests
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="server"/> or <paramref name="openApi"/> is <c>null</c>
        /// </exception>
        public ServerHttpClientFactory(ITestServer server, OpenApiDocument openApi, HttpMessageHandler innerHandler)
        {
            ArgumentNullException.ThrowIfNull(server);

            this.baseAddress = server.BaseAddress;
            this.Recorder = new EndpointRecorder(openApi, server.BaseAddress, innerHandler);
            this.handler = server.Token == null ? this.Recorder : new BearerTokenHandler(server.Token, this.Recorder);
        }

        /// <summary>
        /// Gets the recorder of the shared chain
        /// </summary>
        public EndpointRecorder Recorder { get; }

        /// <summary>
        /// Creates an <see cref="HttpClient"/> over the shared chain, which outlives the client
        /// </summary>
        /// <param name="name">
        /// The logical name of the client, ignored
        /// </param>
        /// <returns>
        /// The <see cref="HttpClient"/>
        /// </returns>
        public HttpClient CreateClient(string name) => new(this.handler, false) { BaseAddress = this.baseAddress, Timeout = TimeSpan.FromMinutes(3) };

        /// <summary>
        /// Disposes the shared handler chain
        /// </summary>
        public void Dispose() => this.handler.Dispose();
    }
}
