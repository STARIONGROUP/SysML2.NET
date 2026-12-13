// ------------------------------------------------------------------------------------------------
// <copyright file="ConfiguredServer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Configured
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    /// <summary>
    /// A running server of any kind, described by environment variables
    /// </summary>
    public sealed class ConfiguredServer : ITestServer
    {
        /// <summary>
        /// The environment variable that holds the absolute base address of the API
        /// </summary>
        public const string BaseAddressVariable = "SYSML2_API_BASE_ADDRESS";

        /// <summary>
        /// The environment variable that lists the <see cref="ConformancePoint"/>s the server claims, all of them when unset
        /// </summary>
        public const string ConformanceVariable = "SYSML2_API_CONFORMANCE";

        /// <summary>
        /// The environment variable that holds the identifier of a project that already holds the seed model
        /// </summary>
        public const string SeedProjectVariable = "SYSML2_API_SEED_PROJECT";

        /// <summary>
        /// The environment variable that holds the bearer token, for a server that requires one
        /// </summary>
        public const string TokenVariable = "SYSML2_API_TOKEN";

        /// <summary>
        /// The function that reads an environment variable
        /// </summary>
        private readonly Func<string, string> readVariable;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConfiguredServer"/> class
        /// </summary>
        public ConfiguredServer() : this(Environment.GetEnvironmentVariable)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ConfiguredServer"/> class
        /// </summary>
        /// <param name="readVariable">
        /// The function that reads an environment variable
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="readVariable"/> is <c>null</c>
        /// </exception>
        public ConfiguredServer(Func<string, string> readVariable)
        {
            this.readVariable = readVariable ?? throw new ArgumentNullException(nameof(readVariable));
        }

        /// <summary>
        /// Gets the name of the server
        /// </summary>
        public string Name => "Configured";

        /// <summary>
        /// Gets the version of the server, which is unknown
        /// </summary>
        public string Version => "unknown";

        /// <summary>
        /// Gets the base address of the API, available once <see cref="StartAsync"/> completed
        /// </summary>
        public Uri BaseAddress { get; private set; }

        /// <summary>
        /// Gets the bearer token, or <c>null</c> when none is configured
        /// </summary>
        public string Token { get; private set; }

        /// <summary>
        /// Gets the identifier of the project that already holds the seed model, or <c>null</c> when none is configured
        /// </summary>
        public Guid? SeedProjectId { get; private set; }

        /// <summary>
        /// Gets the conformance points that the server claims
        /// </summary>
        public ServerConformance Conformance { get; private set; }

        /// <summary>
        /// Gets the known deviations, none for an unknown server
        /// </summary>
        public IReadOnlyList<ServerDeviation> Deviations => [];

        /// <summary>
        /// Leaves the server running
        /// </summary>
        /// <returns>
        /// A completed <see cref="ValueTask"/>
        /// </returns>
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        /// <summary>
        /// Imports nothing, because the scenarios commit every model
        /// </summary>
        /// <param name="projectName">
        /// The name of the project
        /// </param>
        /// <param name="paths">
        /// The paths of the <c>.sysml</c> files, each one after the files it depends on
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the import
        /// </param>
        /// <returns>
        /// <c>null</c>
        /// </returns>
        public Task<Guid?> ImportAsync(string projectName, IReadOnlyList<string> paths, CancellationToken cancellationToken) => Task.FromResult<Guid?>(null);

        /// <summary>
        /// Reads the environment variables, and ignores the fixture when they name no reachable server
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="FormatException">
        /// Thrown when an environment variable holds an invalid value
        /// </exception>
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            var baseAddress = this.readVariable(BaseAddressVariable);

            if (string.IsNullOrWhiteSpace(baseAddress))
            {
                Assert.Ignore($"Set {BaseAddressVariable} to run the scenarios against a server of your own");
            }

            this.BaseAddress = Uri.TryCreate($"{baseAddress.TrimEnd('/')}/", UriKind.Absolute, out var address)
                ? address
                : throw new FormatException($"{BaseAddressVariable} must hold an absolute address, not {baseAddress}");

            this.Conformance = ServerConformance.Parse(this.readVariable(ConformanceVariable));

            var token = this.readVariable(TokenVariable);
            this.Token = string.IsNullOrWhiteSpace(token) ? null : token;

            var seedProject = this.readVariable(SeedProjectVariable);

            if (!string.IsNullOrWhiteSpace(seedProject))
            {
                this.SeedProjectId = Guid.TryParse(seedProject, out var seedProjectId)
                    ? seedProjectId
                    : throw new FormatException($"{SeedProjectVariable} must hold a project identifier, not {seedProject}");
            }

            using var httpClient = new HttpClient();

            try
            {
                using var response = await httpClient.GetAsync(this.BaseAddress, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                Assert.Ignore($"No server is reachable at {this.BaseAddress}: {exception.Message}");
            }
        }
    }
}
