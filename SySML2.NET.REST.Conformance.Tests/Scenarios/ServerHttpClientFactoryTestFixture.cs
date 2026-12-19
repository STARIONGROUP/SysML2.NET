// ------------------------------------------------------------------------------------------------
// <copyright file="ServerHttpClientFactoryTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using RichardSzalay.MockHttp;

    using SySML2.NET.REST.Conformance.Tests.Contract;
    using SySML2.NET.REST.Conformance.Tests.Servers;

    [TestFixture]
    public class ServerHttpClientFactoryTestFixture
    {
        private OpenApiDocument openApi;

        [SetUp]
        public void SetUp()
        {
            this.openApi = OpenApiDocument.Load(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "ptc-25-02-30.json"));
        }

        [Test]
        public async Task VerifyCreateClient()
        {
            using var innerHandler = new MockHttpMessageHandler();

            Assert.That(() => new ServerHttpClientFactory(null, this.openApi, innerHandler), Throws.TypeOf<ArgumentNullException>());

            innerHandler.When("http://localhost/api/projects").WithHeaders("Authorization", "Bearer abc").Respond("application/json", "[]");
            innerHandler.Fallback.Respond(HttpStatusCode.Unauthorized);

            using var factory = new ServerHttpClientFactory(new StartedServer("abc"), this.openApi, innerHandler);

            factory.CreateClient("first").Dispose();

            using (var client = factory.CreateClient("second"))
            {
                using var response = await client.GetAsync("projects");

                Assert.That(response.IsSuccessStatusCode, Is.True);
            }

            Assert.That(factory.Recorder.LastCall.Operation?.PathTemplate, Is.EqualTo("/projects"));

            using var factoryWithoutToken = new ServerHttpClientFactory(new StartedServer(null), this.openApi, innerHandler);
            using var clientWithoutToken = factoryWithoutToken.CreateClient(string.Empty);
            using var refused = await clientWithoutToken.GetAsync("projects");

            Assert.That(refused.IsSuccessStatusCode, Is.False);
        }

        private sealed class StartedServer(string token) : ITestServer
        {
            public string Name => "Started";

            public string Version => "1";

            public Uri BaseAddress => new("http://localhost/api/");

            public string Token => token;

            public Guid? SeedProjectId => null;

            public ServerConformance Conformance => ServerConformance.Parse(null);

            public IReadOnlyList<ServerDeviation> Deviations => [];

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;

            public Task<Guid?> ImportAsync(string projectName, IReadOnlyList<string> paths, CancellationToken cancellationToken) => Task.FromResult<Guid?>(null);

            public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        }
    }
}
