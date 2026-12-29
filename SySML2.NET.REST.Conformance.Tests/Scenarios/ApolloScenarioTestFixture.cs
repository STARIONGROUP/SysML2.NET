// ------------------------------------------------------------------------------------------------
// <copyright file="ApolloScenarioTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;
    using NUnit.Framework.Interfaces;

    using SySML2.NET.REST.Conformance.Tests.Servers;

    using PackagePoco = SysML2.NET.Core.POCO.Kernel.Packages.IPackage;

    /// <summary>
    /// Reads a model of realistic size and variety through the client, on every server
    /// </summary>
    [TestFixtureSource(typeof(TestServers), nameof(TestServers.Names))]
    [Category("Integration")]
    public class ApolloScenarioTestFixture
    {
        private const int PageSize = 1000;

        private readonly string serverName;

        private ServerUnderTest server;

        private ApolloProject project;

        public ApolloScenarioTestFixture(string serverName)
        {
            this.serverName = serverName;
        }

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.server = await ServerUnderTest.GetAsync(this.serverName);
        }

        [SetUp]
        public async Task SetUp()
        {
            this.project = await this.server.GetApolloProjectAsync();

            if (this.project == null)
            {
                Assert.Ignore("The server did not take the Apollo 11 model");
            }
        }

        [TearDown]
        public void TearDown()
        {
            if (TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Skipped)
            {
                this.server.Checks.VerifyContract(this.project.IsImported ? null : ApolloModel.IsInherent);
            }
        }

        [Test]
        public async Task VerifyGetElementsByProjectCommitAsync()
        {
            if (await this.server.Checks.ReadAllAsync(parameters => this.server.Client.GetElementsByProjectCommitAsync(this.project.ProjectId, this.project.CommitId, queryParameters: parameters), PageSize) is not { } elements)
            {
                return;
            }

            this.server.Checks.Content(this.project.IsImported ? ApolloModel.QueryDescriptionDifferences(elements) : DataComparison.QueryDifferences(ApolloModel.Elements, elements), Is.Empty, "the differences with the Apollo 11 model");
        }

        [Test]
        public async Task VerifyLoadCommit()
        {
            await using var services = this.server.CreateSessionServices();
            await using var scope = services.CreateAsyncScope();
            var session = await this.server.OpenSessionAsync(scope.ServiceProvider);

            if (!await this.server.Checks.CompletesAsync(() => session.LoadCommit(this.project.ProjectId, this.project.CommitId, CancellationToken.None)))
            {
                return;
            }

            var elements = session.Assembler.Cache.Values.Select(element => element.Value).ToList();
            var packages = elements.OfType<PackagePoco>().Where(package => package.OwnedRelationship.Count > 0).Select(package => package.DeclaredName);

            this.server.Checks.Content(elements, Has.Count.EqualTo(ApolloModel.Elements.Count), "the number of elements loaded from the commit");
            this.server.Checks.Content(packages, Is.SupersetOf(ApolloModel.PackageNames), "the packages loaded from the commit");
        }
    }
}
