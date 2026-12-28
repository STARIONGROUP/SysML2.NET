// ------------------------------------------------------------------------------------------------
// <copyright file="ServerUnderTest.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Contract;
    using SySML2.NET.REST.Conformance.Tests.Reporting;
    using SySML2.NET.REST.Conformance.Tests.Servers;

    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Dal;
    using SysML2.NET.PSM;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.REST;
    using SysML2.NET.REST.Exceptions;
    using SysML2.NET.Serializer.Json;

    /// <summary>
    /// A started server with a client connected to it and a project that holds the seed model, shared by every
    /// scenario of a run
    /// </summary>
    public sealed class ServerUnderTest : IAsyncDisposable
    {
        /// <summary>
        /// The prefix of the names of the projects that the scenarios create
        /// </summary>
        public const string ProjectNamePrefix = "SysML2.NET-conformance-";

        /// <summary>
        /// The description of the projects that the scenarios create
        /// </summary>
        public const string ProjectDescription = "Throw-away project of the SysML2.NET conformance suite";

        /// <summary>
        /// The page size of reads that follow every page
        /// </summary>
        private const int ListPageSize = 100;

        /// <summary>
        /// The servers started in this run, by name
        /// </summary>
        private static readonly ConcurrentDictionary<string, Lazy<Task<ServerUnderTest>>> Started = new();

        /// <summary>
        /// The identifiers of the created projects that still exist
        /// </summary>
        private readonly List<Guid> createdProjectIds = [];

        /// <summary>
        /// The identifiers of the created projects that could not be deleted
        /// </summary>
        private readonly List<Guid> remainingProjectIds = [];

        /// <summary>
        /// The server
        /// </summary>
        private readonly ITestServer server;

        /// <summary>
        /// The factory of the clients of the server
        /// </summary>
        private readonly ServerHttpClientFactory httpClientFactory;

        /// <summary>
        /// The project that holds the Apollo 11 model, created on first use
        /// </summary>
        private readonly Lazy<Task<ApolloProject>> apolloProject;

        /// <summary>
        /// Initializes a new instance of the <see cref="ServerUnderTest"/> class
        /// </summary>
        /// <param name="server">
        /// The started server
        /// </param>
        private ServerUnderTest(ITestServer server)
        {
            var openApi = OpenApiDocument.Load(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "ptc-25-02-30.json"));

            this.server = server;
            this.apolloProject = new Lazy<Task<ApolloProject>>(this.CreateApolloProjectAsync);
            this.httpClientFactory = new ServerHttpClientFactory(server, openApi, new SocketsHttpHandler());
            this.Checks = new ServerChecks(server.Deviations, this.httpClientFactory.Recorder);
            this.Client = new PsmApiClient(this.httpClientFactory.CreateClient(nameof(PsmApiClient)), new DeSerializer(), new Serializer());
        }

        /// <summary>
        /// Gets the <see cref="PsmRequestOptions"/> of a commit, which sends the derived properties of its elements
        /// </summary>
        public static PsmRequestOptions SerializingRequest { get; } = new() { SerializeDerivedProperties = true };

        /// <summary>
        /// Gets the checks of what the server answers
        /// </summary>
        public ServerChecks Checks { get; }

        /// <summary>
        /// Gets the client connected to the server
        /// </summary>
        public IPsmApiClient Client { get; }

        /// <summary>
        /// Gets the identifier of the default branch of the seed project
        /// </summary>
        public Guid DefaultBranchId { get; private set; }

        /// <summary>
        /// Gets the identifier of the seed project
        /// </summary>
        public Guid ProjectId { get; private set; }

        /// <summary>
        /// Gets the seed model
        /// </summary>
        public SeedModel Seed { get; private set; }

        /// <summary>
        /// Gets the identifier of the commit that holds the seed model
        /// </summary>
        public Guid SeedCommitId { get; private set; }

        /// <summary>
        /// Gets the commits that preceded the seed commit on its branch, the head that the server created with the project if any
        /// </summary>
        public IReadOnlyList<Guid> SeedPreviousCommitIds { get; private set; } = [];

        /// <summary>
        /// Stops every server started in this run, and writes its report
        /// </summary>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        public static async Task StopAllAsync()
        {
            foreach (var started in Started.Values.Select(server => server.Value))
            {
                if (started.IsCompletedSuccessfully)
                {
                    var serverUnderTest = started.Result;
                    await serverUnderTest.DisposeAsync();

                    var report = new ServerReport(serverUnderTest.server, serverUnderTest.ProjectId, serverUnderTest.Checks.ObservedDeviations, serverUnderTest.Checks.UntriagedObservations, serverUnderTest.Checks.UnobservedDeviations, serverUnderTest.remainingProjectIds, serverUnderTest.httpClientFactory.Recorder.QueryUncoveredOperations());
                    await report.WriteAsync(TestContext.CurrentContext.TestDirectory);
                }
            }

            Started.Clear();
        }

        /// <summary>
        /// Starts a server on first use, and gets the same instance for the rest of the run
        /// </summary>
        /// <param name="serverName">
        /// The name of the server
        /// </param>
        /// <returns>
        /// The <see cref="ServerUnderTest"/>
        /// </returns>
        public static Task<ServerUnderTest> GetAsync(string serverName)
        {
            return Started.GetOrAdd(serverName, name => new Lazy<Task<ServerUnderTest>>(() => StartAsync(TestServers.All.Single(server => server.Name == name)))).Value;
        }

        /// <summary>
        /// Creates a project, which is deleted at the end of the run
        /// </summary>
        /// <returns>
        /// The created <see cref="Project"/>
        /// </returns>
        public async Task<Project> CreateProjectAsync()
        {
            var project = await this.Client.PostProjectAsync(new ProjectRequest { Name = $"{ProjectNamePrefix}{Guid.NewGuid()}", Description = ProjectDescription });

            this.createdProjectIds.Add(project.Id);

            return project;
        }

        /// <summary>
        /// Gets the project that holds the Apollo 11 model, which is loaded on first use
        /// </summary>
        /// <returns>
        /// The <see cref="ApolloProject"/>, or <c>null</c> when the server did not take the model
        /// </returns>
        public Task<ApolloProject> GetApolloProjectAsync()
        {
            this.Require(ConformancePoint.ProjectServiceRead, ConformancePoint.ProjectDataVersioningServiceRead, ConformancePoint.ElementNavigationService);

            return this.apolloProject.Value;
        }

        /// <summary>
        /// Creates the services of a <see cref="Session"/> that calls the server through the recorder
        /// </summary>
        /// <returns>
        /// The <see cref="ServiceProvider"/>
        /// </returns>
        public ServiceProvider CreateSessionServices()
        {
            return new ServiceCollection()
                .AddSingleton<IHttpClientFactory>(this.httpClientFactory)
                .AddScoped<IAssembler, Assembler>()
                .AddScoped<IDeSerializer, DeSerializer>()
                .AddScoped<ISerializer, Serializer>()
                .AddScoped<ISession, Session>()
                .BuildServiceProvider();
        }

        /// <summary>
        /// Deletes the created projects and stops the server
        /// </summary>
        /// <returns>
        /// An awaitable <see cref="ValueTask"/>
        /// </returns>
        public async ValueTask DisposeAsync()
        {
            try
            {
                foreach (var createdProjectId in this.createdProjectIds)
                {
                    try
                    {
                        await this.Client.DeleteProjectByIdAsync(createdProjectId);
                    }
                    catch (PsmApiException exception)
                    {
                        if (exception.StatusCode != HttpStatusCode.NotFound)
                        {
                            this.remainingProjectIds.Add(createdProjectId);
                        }
                    }
                }
            }
            finally
            {
                this.httpClientFactory.Dispose();
                await this.server.DisposeAsync();
            }
        }

        /// <summary>
        /// Opens a <see cref="ISession"/> on the server
        /// </summary>
        /// <param name="services">
        /// The services created by <see cref="CreateSessionServices"/>
        /// </param>
        /// <returns>
        /// The open <see cref="ISession"/>
        /// </returns>
        public async Task<ISession> OpenSessionAsync(IServiceProvider services)
        {
            var session = services.GetRequiredService<ISession>();
            await session.Open(this.server.BaseAddress, CancellationToken.None);

            return session;
        }

        /// <summary>
        /// Ignores the running test when the server does not claim the conformance points it needs
        /// </summary>
        /// <param name="requiredPoints">
        /// The conformance points
        /// </param>
        public void Require(params ConformancePoint[] requiredPoints)
        {
            var unclaimed = this.server.Conformance.QueryUnclaimed(requiredPoints);

            if (unclaimed.Count > 0)
            {
                Assert.Ignore($"{this.server.Name} does not claim {string.Join(", ", unclaimed)}");
            }
        }

        /// <summary>
        /// Starts a server, and creates or opens its seed project
        /// </summary>
        /// <param name="server">
        /// The server
        /// </param>
        /// <returns>
        /// The <see cref="ServerUnderTest"/>
        /// </returns>
        private static async Task<ServerUnderTest> StartAsync(ITestServer server)
        {
            IAsyncDisposable started = server;

            try
            {
                await server.StartAsync(CancellationToken.None);

                var serverUnderTest = new ServerUnderTest(server);
                started = serverUnderTest;

                if (server.SeedProjectId is { } seedProjectId)
                {
                    await serverUnderTest.OpenSeedProjectAsync(seedProjectId);
                }
                else
                {
                    await serverUnderTest.CreateSeedProjectAsync();
                }

                return serverUnderTest;
            }
            catch
            {
                await started.DisposeAsync();

                throw;
            }
        }

        /// <summary>
        /// Lets the server import the Apollo 11 model, or commits its elements when the server imports nothing
        /// </summary>
        /// <returns>
        /// The <see cref="ApolloProject"/>, or <c>null</c> when the server did not take the model
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the default branch of the project has no head commit
        /// </exception>
        private async Task<ApolloProject> CreateApolloProjectAsync()
        {
            if (await this.server.ImportAsync("Apollo 11", ApolloModel.Paths, CancellationToken.None) is { } importedProjectId)
            {
                var imported = await this.Client.GetProjectByIdAsync(importedProjectId);
                var branch = await this.Client.GetBranchesByProjectAndIdAsync(importedProjectId, imported.DefaultBranch);

                return new ApolloProject(importedProjectId, branch.Head ?? throw new InvalidOperationException($"The default branch of project {importedProjectId} has no head commit"), true);
            }

            this.Require(ConformancePoint.ProjectService, ConformancePoint.ProjectDataVersioningService);

            var project = await this.CreateProjectAsync();
            var request = SeedModel.CreateCommitRequest("Add the Apollo 11 model", ApolloModel.Elements);

            return await this.Checks.SucceedsAsync(() => this.Client.PostCommitByProjectAsync(project.Id, request, project.DefaultBranch, requestOptions: SerializingRequest)) is { } commit
                ? new ApolloProject(project.Id, commit.Id, false)
                : null;
        }

        /// <summary>
        /// Creates a project and commits the seed model to it
        /// </summary>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task CreateSeedProjectAsync()
        {
            this.Require(ConformancePoint.ProjectService, ConformancePoint.ProjectDataVersioningService);

            var project = await this.CreateProjectAsync();

            this.Seed = SeedModel.Default;
            this.ProjectId = project.Id;
            this.DefaultBranchId = project.DefaultBranch;
            var initialHead = (await this.Client.GetBranchesByProjectAndIdAsync(this.ProjectId, this.DefaultBranchId)).Head;
            var commitIds = initialHead == null ? [] : (await this.Client.GetCommitsByProjectAsync(this.ProjectId)).Records.Select(commit => commit.Id).ToList();
            this.SeedPreviousCommitIds = initialHead is { } head && commitIds.Contains(head) ? [head] : [];
            this.SeedCommitId = (await this.Client.PostCommitByProjectAsync(this.ProjectId, this.Seed.CreateCommitRequest(), this.DefaultBranchId, requestOptions: SerializingRequest)).Id;
        }

        /// <summary>
        /// Opens a project that already holds the seed model
        /// </summary>
        /// <param name="seedProjectId">
        /// The identifier of the project
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the head of the default branch does not hold the seed model
        /// </exception>
        private async Task OpenSeedProjectAsync(Guid seedProjectId)
        {
            this.Require(ConformancePoint.ProjectServiceRead, ConformancePoint.ProjectDataVersioningServiceRead, ConformancePoint.ElementNavigationService);

            var project = await this.Client.GetProjectByIdAsync(seedProjectId);
            var defaultBranch = await this.Client.GetBranchesByProjectAndIdAsync(seedProjectId, project.DefaultBranch);

            this.ProjectId = seedProjectId;
            this.DefaultBranchId = defaultBranch.Id;
            this.SeedCommitId = defaultBranch.Head ?? throw new InvalidOperationException($"The default branch of the seed project {seedProjectId} has no head commit");

            var elements = new List<IElement>();
            Page? pageAfter = null;

            do
            {
                var page = await this.Client.GetElementsByProjectCommitAsync(this.ProjectId, this.SeedCommitId, queryParameters: new QueryParameters { PageSize = ListPageSize, PageAfter = pageAfter });
                elements.AddRange(page.Records);
                pageAfter = page.Next;
            }
            while (pageAfter.HasValue);

            this.Seed = SeedModel.Resolve(elements) ?? throw new InvalidOperationException($"The head of the default branch of the seed project {seedProjectId} does not hold the model of Scenarios/Data/seed.sysml");
        }
    }
}
