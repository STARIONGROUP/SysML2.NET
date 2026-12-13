// ------------------------------------------------------------------------------------------------
// <copyright file="FlexoServer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Flexo
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using DotNet.Testcontainers.Builders;
    using DotNet.Testcontainers.Containers;

    using NUnit.Framework;

    /// <summary>
    /// Runs a Flexo MMS SysML v2 server in Docker: a Fuseki quad store, the Flexo layer1 service and the
    /// Flexo SysML v2 service on one network, with the <c>sysmlv2</c> organization created on layer1
    /// </summary>
    public sealed class FlexoServer : ITestServer
    {
        /// <summary>
        /// The quad store image: <c>atomgraph/fuseki:4.6</c>, pinned by digest
        /// </summary>
        private const string QuadStoreImage = "atomgraph/fuseki@sha256:9eb7a16dbddd35d9e293eed32a4e5b27ab04b6bd8ba4ef827ed00119d6e45bea";

        /// <summary>
        /// The layer1 image: <c>openmbee/flexo-mms-layer1-service:v0.3.1</c>, pinned by digest
        /// </summary>
        private const string Layer1Image = "openmbee/flexo-mms-layer1-service@sha256:7867a18bbc7a5fad78f73d95b389580b51f513d6b49a8a7de6de60d2cc13aa64";

        /// <summary>
        /// The SysML v2 service image: the <c>develop</c> build of commit 6fbd8c42, pinned by digest
        /// </summary>
        private const string SysmlImage = "openmbee/flexo-sysmlv2@sha256:71f1ee9ef0c723707f63b7628b6e2e6b67c0d68b1a4d6d5843c243798f1ceee5";

        /// <summary>
        /// The network alias of the quad store, which the layer1 configuration refers to
        /// </summary>
        private const string QuadStoreAlias = "quad-server";

        /// <summary>
        /// The network alias of layer1, which <c>cluster.trig</c> and the SysML v2 configuration refer to
        /// </summary>
        private const string Layer1Alias = "layer1-service";

        /// <summary>
        /// The layer1 organization that the SysML v2 service stores its projects in
        /// </summary>
        private const string Organization = "sysmlv2";

        /// <summary>
        /// The port that Fuseki listens on
        /// </summary>
        private const ushort QuadStorePort = 3030;

        /// <summary>
        /// The port that layer1 and the SysML v2 service listen on
        /// </summary>
        private const ushort ServicePort = 8080;

        /// <summary>
        /// The time that each container may take to become ready, including the image pull of a first run
        /// </summary>
        private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromMinutes(5);

        /// <summary>
        /// The host of the containers
        /// </summary>
        private readonly ContainerHost host = new();

        /// <summary>
        /// The layer1 container
        /// </summary>
        private IContainer layer1;

        /// <summary>
        /// Gets the <see cref="FlexoJwt"/> whose secret layer1 is configured with
        /// </summary>
        public FlexoJwt Jwt { get; } = new();

        /// <summary>
        /// Gets the name of the server
        /// </summary>
        public string Name => "Flexo";

        /// <summary>
        /// Gets the source revision of the SysML v2 service that the <see cref="Deviations"/> were found in
        /// </summary>
        public string Version => "Open-MBEE/flexo-mms-sysmlv2@6fbd8c42";

        /// <summary>
        /// Gets <c>null</c>, because the scenarios commit the seed model
        /// </summary>
        public Guid? SeedProjectId => null;

        /// <summary>
        /// Gets the conformance points that the server claims, every one of them
        /// </summary>
        public ServerConformance Conformance { get; } = ServerConformance.Parse(null);

        /// <summary>
        /// Gets the known ways in which the server deviates from the specification
        /// </summary>
        public IReadOnlyList<ServerDeviation> Deviations => FlexoDeviations.All;

        /// <summary>
        /// Gets the bearer token accepted by layer1, valid for the duration of a test run
        /// </summary>
        public string Token { get; private set; }

        /// <summary>
        /// Gets the base address of the SysML v2 API, available once <see cref="StartAsync"/> completed
        /// </summary>
        public Uri BaseAddress { get; private set; }

        /// <summary>
        /// Disposes the containers and the network
        /// </summary>
        /// <returns>
        /// An awaitable <see cref="ValueTask"/>
        /// </returns>
        public ValueTask DisposeAsync() => this.host.DisposeAsync();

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
        /// Starts the quad store, then layer1, creates the organization, and then starts the SysML v2 service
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

            this.Token = this.Jwt.CreateToken(TimeSpan.FromHours(4));

            try
            {
                await this.StartQuadStoreAsync(cancellationToken);
                await this.StartLayer1Async(cancellationToken);
                await this.CreateOrganizationAsync(cancellationToken);
                await this.StartSysmlAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                var logs = await this.host.CollectLogsAsync();

                throw new InvalidOperationException($"Flexo did not start: {exception.Message}{logs}", exception);
            }
        }

        /// <summary>
        /// Creates the organization that the SysML v2 service stores its projects in
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the request
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when layer1 does not accept the organization
        /// </exception>
        private async Task CreateOrganizationAsync(CancellationToken cancellationToken)
        {
            using var httpClient = new HttpClient();
            var organizationUri = new Uri(ContainerHost.QueryAddress(this.layer1, ServicePort), $"orgs/{Organization}");

            using var request = new HttpRequestMessage(HttpMethod.Put, organizationUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", this.Token);
            request.Content = new StringContent($"<> <http://purl.org/dc/terms/title> \"{Organization}\"@en .", Encoding.UTF8, "text/turtle");

            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new InvalidOperationException($"layer1 refused the {Organization} organization with {(int)response.StatusCode}: {body}");
            }
        }

        /// <summary>
        /// Starts the layer1 service, configured with the per-run JWT secret
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task StartLayer1Async(CancellationToken cancellationToken)
        {
            var quadStoreUrl = $"http://{QuadStoreAlias}:{QuadStorePort}/ds";

            var builder = this.host.CreateBuilder(Layer1Image, Layer1Alias)
                .WithEnvironment("JWT_DOMAIN", FlexoJwt.Issuer)
                .WithEnvironment("JWT_AUDIENCE", FlexoJwt.Audience)
                .WithEnvironment("JWT_REALM", FlexoJwt.Realm)
                .WithEnvironment("JWT_SECRET", this.Jwt.Secret)
                .WithEnvironment("FLEXO_MMS_ROOT_CONTEXT", $"http://{Layer1Alias}")
                .WithEnvironment("FLEXO_MMS_QUERY_URL", $"{quadStoreUrl}/sparql")
                .WithEnvironment("FLEXO_MMS_UPDATE_URL", $"{quadStoreUrl}/update")
                .WithEnvironment("FLEXO_MMS_GRAPH_STORE_PROTOCOL_URL", $"{quadStoreUrl}/data")
                .WithPortBinding(ServicePort, true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                    request => request.ForPort(ServicePort).ForPath("/").ForStatusCodeMatching(_ => true),
                    strategy => strategy.WithTimeout(ReadinessTimeout)));

            this.layer1 = await this.host.StartAsync("layer1", builder, cancellationToken);
        }

        /// <summary>
        /// Starts the Fuseki quad store, seeded with <c>cluster.trig</c>
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task StartQuadStoreAsync(CancellationToken cancellationToken)
        {
            var clusterPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "Servers", "Flexo", "cluster.trig");
            var cluster = await File.ReadAllBytesAsync(clusterPath, cancellationToken);

            var builder = this.host.CreateBuilder(QuadStoreImage, QuadStoreAlias)
                .WithResourceMapping(cluster, FilePath.Of("/tmp/mount/cluster.trig"))
                .WithEnvironment("JAVA_OPTIONS", "-Xmx1g")
                .WithEnvironment("JAVA_TOOL_OPTIONS", "-XX:-UseContainerSupport")
                .WithCommand("--file=/tmp/mount/cluster.trig", "--update", "/ds")
                .WithPortBinding(QuadStorePort, true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Start Fuseki", strategy => strategy.WithTimeout(ReadinessTimeout)));

            await this.host.StartAsync("quad store", builder, cancellationToken);
        }

        /// <summary>
        /// Starts the SysML v2 service; it forwards the client's bearer token to layer1 and has no fallback token
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task StartSysmlAsync(CancellationToken cancellationToken)
        {
            var builder = this.host.CreateBuilder(SysmlImage, null)
                .WithEnvironment("FLEXO_HOST", Layer1Alias)
                .WithEnvironment("FLEXO_PORT", ServicePort.ToString())
                .WithEnvironment("FLEXO_PROTOCOL", "http")
                .WithEnvironment("FLEXO_SYSMLV2_ORG", Organization)
                .WithPortBinding(ServicePort, true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                    request => request.ForPort(ServicePort).ForPath("/meta/datatypes").WithHeader("Authorization", $"Bearer {this.Token}"),
                    strategy => strategy.WithTimeout(ReadinessTimeout)));

            var sysml = await this.host.StartAsync("sysmlv2", builder, cancellationToken);

            this.BaseAddress = ContainerHost.QueryAddress(sysml, ServicePort);
        }
    }
}
