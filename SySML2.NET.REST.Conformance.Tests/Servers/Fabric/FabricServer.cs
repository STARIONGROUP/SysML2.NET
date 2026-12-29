// ------------------------------------------------------------------------------------------------
// <copyright file="FabricServer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Fabric
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    using DotNet.Testcontainers.Builders;

    /// <summary>
    /// Runs the Concurrent Server of mycelium-fabric and its database in Docker, and lets the scenarios commit the seed model
    /// </summary>
    public sealed class FabricServer : ITestServer
    {
        /// <summary>
        /// The database image: <c>postgres:18.6</c>, pinned by digest
        /// </summary>
        private const string DatabaseImage = "postgres@sha256:e3d24f6906d0760bf4da0dae872415391ededefad23fd471c47dc53b0ddf3c42";

        /// <summary>
        /// The Concurrent Server image: <c>ghcr.io/mycelium-cmbse/mycelium-fabric-concurrent-server:0.1.0</c>, pinned by digest
        /// </summary>
        private const string ApplicationImage = "ghcr.io/mycelium-cmbse/mycelium-fabric-concurrent-server@sha256:e607eb4370017c16011ba59bf06c38ded6e0989accb834214b33420ad9c25e6d";

        /// <summary>
        /// The network alias of the database
        /// </summary>
        private const string DatabaseAlias = "database";

        /// <summary>
        /// The name of the database, its user and its password, reachable on the network of the containers only
        /// </summary>
        private const string DatabaseName = "fabric";

        /// <summary>
        /// The port that the Concurrent Server listens on
        /// </summary>
        private const ushort ApplicationPort = 8080;

        /// <summary>
        /// The time that each container may take to become ready, including the image pull of a first run
        /// </summary>
        private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromMinutes(5);

        /// <summary>
        /// The host of the containers
        /// </summary>
        private readonly ContainerHost host = new();

        /// <summary>
        /// Gets the name of the server
        /// </summary>
        public string Name => "Fabric";

        /// <summary>
        /// Gets the release of the Concurrent Server that the <see cref="Deviations"/> were found in
        /// </summary>
        public string Version => "concurrent-server-0.1.0";

        /// <summary>
        /// Gets the base address of the API, available once <see cref="StartAsync"/> completed
        /// </summary>
        public Uri BaseAddress { get; private set; }

        /// <summary>
        /// Gets <c>null</c>, because the server requires no token
        /// </summary>
        public string Token => null;

        /// <summary>
        /// Gets <c>null</c>, because the scenarios commit the seed model
        /// </summary>
        public Guid? SeedProjectId => null;

        /// <summary>
        /// Gets the conformance points of the services whose operations the server implements, which leaves out Meta and ProjectUsageService
        /// </summary>
        public ServerConformance Conformance { get; } = ServerConformance.Parse("ProjectService,ProjectServiceRead,ElementNavigationService,ProjectDataVersioningService,ProjectDataVersioningServiceRead,QueryService,QueryServiceRead,ExternalRelationshipService");

        /// <summary>
        /// Gets the known ways in which the server deviates from the specification
        /// </summary>
        public IReadOnlyList<ServerDeviation> Deviations => FabricDeviations.All;

        /// <summary>
        /// Disposes the containers and the network
        /// </summary>
        /// <returns>
        /// An awaitable <see cref="ValueTask"/>
        /// </returns>
        public ValueTask DisposeAsync() => this.host.DisposeAsync();

        /// <summary>
        /// Gives no project, because the server has no import of textual notation
        /// </summary>
        /// <param name="projectName">
        /// The name of the project
        /// </param>
        /// <param name="paths">
        /// The paths of the <c>.sysml</c> files
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the import
        /// </param>
        /// <returns>
        /// <c>null</c>, so that the scenarios commit the model
        /// </returns>
        public Task<Guid?> ImportAsync(string projectName, IReadOnlyList<string> paths, CancellationToken cancellationToken) => Task.FromResult<Guid?>(null);

        /// <summary>
        /// Starts the database and the Concurrent Server
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a container does not become ready
        /// </exception>
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            await this.host.CreateNetworkAsync(cancellationToken);

            try
            {
                var database = this.host.CreateBuilder(DatabaseImage, DatabaseAlias)
                    .WithEnvironment("POSTGRES_DB", DatabaseName)
                    .WithEnvironment("POSTGRES_USER", DatabaseName)
                    .WithEnvironment("POSTGRES_PASSWORD", DatabaseName)
                    .WithCommand("-c", "max_locks_per_transaction=4096")
                    .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted(["pg_isready", "-h", "localhost", "-U", DatabaseName], strategy => strategy.WithTimeout(ReadinessTimeout)));

                await this.host.StartAsync("database", database, cancellationToken);

                var application = this.host.CreateBuilder(ApplicationImage, null)
                    .WithEnvironment("ConnectionStrings__concurrentserverdata", $"Host={DatabaseAlias};Database={DatabaseName};Username={DatabaseName};Password={DatabaseName}")
                    .WithPortBinding(ApplicationPort, true)
                    .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                        request => request.ForPort(ApplicationPort).ForPath("/healthz"),
                        strategy => strategy.WithTimeout(ReadinessTimeout)));

                var container = await this.host.StartAsync("fabric", application, cancellationToken);

                this.BaseAddress = ContainerHost.QueryAddress(container, ApplicationPort);
            }
            catch (Exception exception)
            {
                var logs = await this.host.CollectLogsAsync();

                throw new InvalidOperationException($"Fabric did not start: {exception.Message}{logs}", exception);
            }
        }
    }
}
