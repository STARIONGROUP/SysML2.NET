// ------------------------------------------------------------------------------------------------
// <copyright file="SysONServer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.SysON
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net.Http;
    using System.Net.Http.Json;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using DotNet.Testcontainers.Builders;

    using NUnit.Framework;

    /// <summary>
    /// Runs an Eclipse SysON server in Docker, and loads the seed model through the import of SysON itself
    /// </summary>
    public sealed class SysONServer : ITestServer
    {
        /// <summary>
        /// The database image: <c>postgres:15</c>, pinned by digest
        /// </summary>
        private const string DatabaseImage = "postgres@sha256:868b5ee219026c0f34c99d696d4494ccb3705cf1a18bed1e0b9de64d9c011ccd";

        /// <summary>
        /// The SysON image: <c>eclipsesyson/syson:v2026.11.0</c>, pinned by digest
        /// </summary>
        private const string ApplicationImage = "eclipsesyson/syson@sha256:845ab3493a86f50497c2a853e1c94ca3efe3979edd793e3891171c43c1229dda";

        /// <summary>
        /// The network alias of the database
        /// </summary>
        private const string DatabaseAlias = "database";

        /// <summary>
        /// The name of the database, its user and its password, reachable on the network of the containers only
        /// </summary>
        private const string DatabaseName = "syson";

        /// <summary>
        /// The port that SysON listens on
        /// </summary>
        private const ushort ApplicationPort = 8080;

        /// <summary>
        /// The GraphQL query for the editing context of a project, which documents are uploaded to
        /// </summary>
        private const string EditingContextQuery = "query($projectId: ID!) { viewer { project(projectId: $projectId) { currentEditingContext { id } } } }";

        /// <summary>
        /// The GraphQL mutation that imports a document
        /// </summary>
        private const string UploadMutation = "mutation($input: UploadDocumentInput!) { uploadDocument(input: $input) { __typename ... on UploadDocumentSuccessPayload { report } ... on ErrorPayload { messages { body } } } }";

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
        public string Name => "SysON";

        /// <summary>
        /// Gets the release of SysON that the <see cref="Deviations"/> were found in
        /// </summary>
        public string Version => "v2026.11.0";

        /// <summary>
        /// Gets the base address of the API, available once <see cref="StartAsync"/> completed
        /// </summary>
        public Uri BaseAddress { get; private set; }

        /// <summary>
        /// Gets <c>null</c>, because the server requires no token
        /// </summary>
        public string Token => null;

        /// <summary>
        /// Gets the identifier of the project that the seed model is imported into
        /// </summary>
        public Guid? SeedProjectId { get; private set; }

        /// <summary>
        /// Gets the conformance points of the operations that SysON documents as supported and that do not write
        /// </summary>
        public ServerConformance Conformance { get; } = ServerConformance.Parse("ProjectServiceRead,ElementNavigationService,ProjectDataVersioningServiceRead");

        /// <summary>
        /// Gets the known ways in which the server deviates from the specification
        /// </summary>
        public IReadOnlyList<ServerDeviation> Deviations => SysONDeviations.All;

        /// <summary>
        /// Disposes the containers and the network
        /// </summary>
        /// <returns>
        /// An awaitable <see cref="ValueTask"/>
        /// </returns>
        public ValueTask DisposeAsync() => this.host.DisposeAsync();

        /// <summary>
        /// Imports textual notation into a new project by the means of the server itself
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
        /// The identifier of the project
        /// </returns>
        public async Task<Guid?> ImportAsync(string projectName, IReadOnlyList<string> paths, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(paths);

            using var httpClient = new HttpClient();
            httpClient.BaseAddress = new Uri(this.BaseAddress, "/");
            httpClient.Timeout = ReadinessTimeout;

            using var projectResponse = await httpClient.PostAsync(new Uri($"api/rest/projects?name={Uri.EscapeDataString(projectName)}", UriKind.Relative), null, cancellationToken);
            var projectId = (await ReadAsync(projectResponse, cancellationToken)).GetProperty("@id").GetGuid();

            using var contextResponse = await httpClient.PostAsJsonAsync("api/graphql", new { query = EditingContextQuery, variables = new { projectId } }, cancellationToken);
            var context = await ReadAsync(contextResponse, cancellationToken);
            var editingContextId = context.GetProperty("data").GetProperty("viewer").GetProperty("project").GetProperty("currentEditingContext").GetProperty("id").GetString();

            foreach (var path in paths)
            {
                await UploadAsync(httpClient, editingContextId, path, cancellationToken);
            }

            return projectId;
        }

        /// <summary>
        /// Starts the database and SysON, and imports the seed model into a new project
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a container does not become ready, or the seed model cannot be imported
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
                    .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted(["pg_isready", "-h", "localhost", "-U", DatabaseName], strategy => strategy.WithTimeout(ReadinessTimeout)));

                await this.host.StartAsync("database", database, cancellationToken);

                var application = this.host.CreateBuilder(ApplicationImage, null)
                    .WithEnvironment("SPRING_DATASOURCE_URL", $"jdbc:postgresql://{DatabaseAlias}/{DatabaseName}")
                    .WithEnvironment("SPRING_DATASOURCE_USERNAME", DatabaseName)
                    .WithEnvironment("SPRING_DATASOURCE_PASSWORD", DatabaseName)
                    .WithPortBinding(ApplicationPort, true)
                    .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                        request => request.ForPort(ApplicationPort).ForPath("/api/rest/projects"),
                        strategy => strategy.WithTimeout(ReadinessTimeout)));

                var container = await this.host.StartAsync("syson", application, cancellationToken);

                this.BaseAddress = new Uri(ContainerHost.QueryAddress(container, ApplicationPort), "api/rest/");
                this.SeedProjectId = await this.ImportAsync("seed", [Path.Combine(TestContext.CurrentContext.TestDirectory, "Scenarios", "Data", "seed.sysml")], cancellationToken);
            }
            catch (Exception exception)
            {
                var logs = await this.host.CollectLogsAsync();

                throw new InvalidOperationException($"SysON did not start: {exception.Message}{logs}", exception);
            }
        }

        /// <summary>
        /// Uploads a file of textual notation to a project
        /// </summary>
        /// <param name="httpClient">
        /// The client of SysON
        /// </param>
        /// <param name="editingContextId">
        /// The identifier of the editing context of the project
        /// </param>
        /// <param name="path">
        /// The path of the file
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the upload
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when SysON does not import the whole file
        /// </exception>
        private static async Task UploadAsync(HttpClient httpClient, string editingContextId, string path, CancellationToken cancellationToken)
        {
            var operations = new { query = UploadMutation, variables = new { input = new { id = Guid.NewGuid(), editingContextId, file = (string)null, readOnly = false } } };

            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(JsonSerializer.Serialize(operations)), "operations");
            form.Add(new StringContent("""{ "0": "variables.file" }"""), "map");
            form.Add(new ByteArrayContent(await File.ReadAllBytesAsync(path, cancellationToken)), "0", Path.GetFileName(path));

            using var response = await httpClient.PostAsync(new Uri("api/graphql/upload", UriKind.Relative), form, cancellationToken);
            var answer = (await ReadAsync(response, cancellationToken)).ToString();

            if (!answer.Contains("UploadDocumentSuccessPayload", StringComparison.Ordinal) || answer.Contains("syntax error", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The import of {Path.GetFileName(path)} answered {answer}");
            }
        }

        /// <summary>
        /// Reads the JSON body of a successful response
        /// </summary>
        /// <param name="response">
        /// The response
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the read
        /// </param>
        /// <returns>
        /// The root of the body
        /// </returns>
        private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        }
    }
}
