// ------------------------------------------------------------------------------------------------
// <copyright file="ContainerHost.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using DotNet.Testcontainers.Builders;
    using DotNet.Testcontainers.Containers;
    using DotNet.Testcontainers.Networks;

    using NUnit.Framework;

    /// <summary>
    /// Runs the containers of a server on a network of their own
    /// </summary>
    public sealed class ContainerHost : IAsyncDisposable
    {
        /// <summary>
        /// The number of characters that are kept of the log of a container
        /// </summary>
        private const int LogTail = 4000;

        /// <summary>
        /// The Docker endpoint to use, or <c>null</c> to let Testcontainers probe for one
        /// </summary>
        private readonly string dockerEndpoint = ResolveDockerEndpoint();

        /// <summary>
        /// The containers with their names, in the order they were started
        /// </summary>
        private readonly List<(string Name, IContainer Container)> containers = [];

        /// <summary>
        /// The network that the containers share
        /// </summary>
        private INetwork network;

        /// <summary>
        /// Gets the address at which a port of a container is reached
        /// </summary>
        /// <param name="container">
        /// The started container
        /// </param>
        /// <param name="port">
        /// The port inside the container
        /// </param>
        /// <returns>
        /// The absolute address
        /// </returns>
        public static Uri QueryAddress(IContainer container, ushort port) => new($"http://{container.Hostname}:{container.GetMappedPublicPort(port)}/");

        /// <summary>
        /// Collects the tail of the log of every container, to explain a failed start
        /// </summary>
        /// <returns>
        /// The logs, one section per container
        /// </returns>
        public async Task<string> CollectLogsAsync()
        {
            var logs = new StringBuilder();

            foreach (var (name, container) in this.containers)
            {
                try
                {
                    var (stdout, stderr) = await container.GetLogsAsync(default, default, false, CancellationToken.None);
                    var output = $"{stdout}{stderr}";
                    logs.Append($"{Environment.NewLine}--- {name} ---{Environment.NewLine}{output[Math.Max(0, output.Length - LogTail)..]}");
                }
                catch (Exception exception)
                {
                    logs.Append($"{Environment.NewLine}--- {name}: logs unavailable ({exception.Message}) ---");
                }
            }

            return logs.ToString();
        }

        /// <summary>
        /// Creates a <see cref="ContainerBuilder"/> on the shared network
        /// </summary>
        /// <param name="image">
        /// The image of the container
        /// </param>
        /// <param name="networkAlias">
        /// The alias by which the other containers reach it, or <c>null</c> when none is needed
        /// </param>
        /// <returns>
        /// The <see cref="ContainerBuilder"/>
        /// </returns>
        public ContainerBuilder CreateBuilder(string image, string networkAlias)
        {
            var builder = new ContainerBuilder(image).WithNetwork(this.network);

            if (networkAlias != null)
            {
                builder = builder.WithNetworkAliases(networkAlias);
            }

            return this.dockerEndpoint == null ? builder : builder.WithDockerEndpoint(this.dockerEndpoint);
        }

        /// <summary>
        /// Creates the shared network; when Docker is not available, ignores the fixture, or fails it on a continuous
        /// integration server, where the environment variable <c>CI</c> is set
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the creation
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        public async Task CreateNetworkAsync(CancellationToken cancellationToken)
        {
            try
            {
                var builder = new NetworkBuilder();

                this.network = (this.dockerEndpoint == null ? builder : builder.WithDockerEndpoint(this.dockerEndpoint)).Build();
                await this.network.CreateAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                var message = $"Docker is not available: {exception.Message}";

                if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CI")))
                {
                    Assert.Fail(message);
                }

                Assert.Ignore(message);
            }
        }

        /// <summary>
        /// Disposes the containers, last started first, and the network
        /// </summary>
        /// <returns>
        /// An awaitable <see cref="ValueTask"/>
        /// </returns>
        public async ValueTask DisposeAsync()
        {
            foreach (var (_, container) in this.containers.AsEnumerable().Reverse())
            {
                await container.DisposeAsync();
            }

            if (this.network != null)
            {
                await this.network.DisposeAsync();
            }
        }

        /// <summary>
        /// Builds and starts a container
        /// </summary>
        /// <param name="name">
        /// The name of the container in the collected logs
        /// </param>
        /// <param name="builder">
        /// The configured builder of the container
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// The started container
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="builder"/> is <c>null</c>
        /// </exception>
        public async Task<IContainer> StartAsync(string name, ContainerBuilder builder, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var container = builder.Build();
            this.containers.Add((name, container));
            await container.StartAsync(cancellationToken);

            return container;
        }

        /// <summary>
        /// Resolves the Docker endpoint: <c>DOCKER_HOST</c> when set, otherwise Docker Desktop's Linux engine pipe on
        /// Windows, otherwise <c>null</c>
        /// </summary>
        /// <returns>
        /// The Docker endpoint, or <c>null</c>
        /// </returns>
        private static string ResolveDockerEndpoint()
        {
            var dockerHost = Environment.GetEnvironmentVariable("DOCKER_HOST");

            if (!string.IsNullOrWhiteSpace(dockerHost))
            {
                return dockerHost;
            }

            return OperatingSystem.IsWindows() && File.Exists(@"\\.\pipe\dockerDesktopLinuxEngine")
                ? "npipe://./pipe/dockerDesktopLinuxEngine"
                : null;
        }
    }
}
