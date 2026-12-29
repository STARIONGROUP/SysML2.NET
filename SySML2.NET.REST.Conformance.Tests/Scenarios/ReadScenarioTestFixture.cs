// ------------------------------------------------------------------------------------------------
// <copyright file="ReadScenarioTestFixture.cs" company="Starion Group S.A.">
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
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;
    using NUnit.Framework.Interfaces;

    using SySML2.NET.REST.Conformance.Tests.Servers;

    using SysML2.NET.Core.DTO.Kernel.Packages;
    using SysML2.NET.Core.DTO.Root.Namespaces;
    using SysML2.NET.Core.DTO.Systems.Parts;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.PSM;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;
    using SysML2.NET.REST;

    /// <summary>
    /// Reads the seed model through every read operation of the client, on every server
    /// </summary>
    [TestFixtureSource(typeof(TestServers), nameof(TestServers.Names))]
    [Category("Integration")]
    public class ReadScenarioTestFixture
    {
        private const int PageSize = 2;

        private const int ListPageSize = 100;

        private const string PartUsageDatatypeId = "https://www.omg.org/spec/SysML/20250201/PartUsage";

        private static readonly Guid UnknownId = Guid.Parse("5b0c3f1e-7d2a-4e9b-8f6c-1a2b3c4d5e6f");

        private readonly string serverName;

        private ServerUnderTest server;

        private IPsmApiClient client;

        private ServerChecks checks;

        public ReadScenarioTestFixture(string serverName)
        {
            this.serverName = serverName;
        }

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.server = await ServerUnderTest.GetAsync(this.serverName);
            this.client = this.server.Client;
            this.checks = this.server.Checks;
        }

        [TearDown]
        public void TearDown()
        {
            if (TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Skipped)
            {
                this.checks.VerifyContract();
            }
        }

        [Test]
        public async Task VerifyDiffAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.server.ProjectId, new BranchRequest { Name = "diff", Head = this.server.SeedCommitId })) is not { } branch)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.server.ProjectId, this.server.Seed.CreateRenameRequest("Truck"), branch.Id, requestOptions: ServerUnderTest.SerializingRequest)) is not { } renameCommit)
            {
                return;
            }

            await this.checks.NotFoundAsync(() => this.client.DiffAsync(this.server.ProjectId, this.server.SeedCommitId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.DiffAsync(this.server.ProjectId, this.server.SeedCommitId, renameCommit.Id)) is not { } differences)
            {
                return;
            }

            this.checks.Content(differences.Records.Select(difference => difference.CompareData?.Identity?.Id), Is.EquivalentTo([this.server.Seed.PartDefinitionId]), "the elements that differ after a rename");

            if (await this.checks.SucceedsAsync(() => this.client.DiffAsync(this.server.ProjectId, this.server.SeedCommitId, this.server.SeedCommitId)) is not { } noDifferences)
            {
                return;
            }

            this.checks.Content(noDifferences.Records, Is.Empty, "the differences of a commit with itself");
        }

        [Test]
        public async Task VerifyGetBranchesByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetBranchesByProjectAndIdAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetBranchesByProjectAndIdAsync(this.server.ProjectId, this.server.DefaultBranchId)) is not { } branch)
            {
                return;
            }

            this.checks.Content(branch.Id, Is.EqualTo(this.server.DefaultBranchId), "the identifier of the branch");
            this.checks.Content(branch.Head, Is.EqualTo(this.server.SeedCommitId), "the head of the default branch");
            this.checks.Content(branch.OwningProject, Is.EqualTo(this.server.ProjectId), "the owning project of the branch");
        }

        [Test]
        public async Task VerifyGetBranchesByProjectAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetBranchesByProjectAsync(UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetBranchesByProjectAsync(this.server.ProjectId)) is not { } branches)
            {
                return;
            }

            this.checks.Content(branches.Records.Select(branch => branch.Id), Does.Contain(this.server.DefaultBranchId), "the branches of the project");
            this.checks.Content(branches.Records.Select(branch => branch.OwningProject), Is.All.EqualTo(this.server.ProjectId), "the owning project of every branch");
        }

        [Test]
        public async Task VerifyGetChangeByProjectCommitIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetChangeByProjectCommitIdAsync(this.server.ProjectId, this.server.SeedCommitId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetChangesByProjectCommitAsync(this.server.ProjectId, this.server.SeedCommitId)) is not { } changes)
            {
                return;
            }

            var partDefinitionChange = changes.Records.FirstOrDefault(change => change.Payload?.Id == this.server.Seed.PartDefinitionId);

            this.checks.Content(partDefinitionChange, Is.Not.Null, "the change of the part definition");

            if (partDefinitionChange == null)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetChangeByProjectCommitIdAsync(this.server.ProjectId, this.server.SeedCommitId, partDefinitionChange.Id)) is not { } change)
            {
                return;
            }

            this.checks.Content(change.Id, Is.EqualTo(partDefinitionChange.Id), "the identifier of the change");
            this.checks.Content(change.Identity?.Id, Is.EqualTo(this.server.Seed.PartDefinitionId), "the identity of the change");
            this.checks.Content(change.Payload, Is.TypeOf<PartDefinition>().With.Property(nameof(PartDefinition.DeclaredName)).EqualTo(SeedModel.PartDefinitionName), "the payload of the change");
        }

        [Test]
        public async Task VerifyGetChangesByProjectCommitAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetChangesByProjectCommitAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetChangesByProjectCommitAsync(this.server.ProjectId, this.server.SeedCommitId)) is not { } changes)
            {
                return;
            }

            this.checks.Content(changes.Records.Select(change => change.Identity?.Id), Is.EquivalentTo(this.server.Seed.ElementIds), "the identities of the changes");
            this.checks.Content(changes.Records.Select(change => change.Payload?.GetType()), Is.EquivalentTo([typeof(Package), typeof(OwningMembership), typeof(PartDefinition)]), "the types of the payloads");
        }

        [Test]
        public async Task VerifyGetCommitByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetCommitByProjectAndIdAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetCommitByProjectAndIdAsync(this.server.ProjectId, this.server.SeedCommitId)) is not { } commit)
            {
                return;
            }

            this.checks.Content(commit.Id, Is.EqualTo(this.server.SeedCommitId), "the identifier of the commit");
            this.checks.Content(commit.OwningProject, Is.EqualTo(this.server.ProjectId), "the owning project of the commit");
            this.checks.Content(commit.PreviousCommit ?? [], Is.EqualTo(this.server.SeedPreviousCommitIds), "the previous commits of the seed commit");
        }

        [Test]
        public async Task VerifyGetCommitsByProjectAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetCommitsByProjectAsync(UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetCommitsByProjectAsync(this.server.ProjectId)) is not { } commits)
            {
                return;
            }

            this.checks.Content(commits.Records.Select(commit => commit.Id), Does.Contain(this.server.SeedCommitId), "the commits of the project");
            this.checks.Content(commits.Records.Select(commit => commit.OwningProject), Is.All.EqualTo(this.server.ProjectId), "the owning project of every commit");
        }

        [Test]
        public async Task VerifyGetDatatypeByIdAsync()
        {
            this.server.Require(ConformancePoint.Meta);

            await this.checks.NotFoundAsync(() => this.client.GetDatatypeByIdAsync($"{PartUsageDatatypeId}Unknown"));

            if (await this.checks.SucceedsAsync(() => this.client.GetDatatypeByIdAsync(PartUsageDatatypeId)) is not { } datatype)
            {
                return;
            }

            using (datatype)
            {
                this.checks.Content(datatype.RootElement.GetProperty("$id").GetString(), Is.EqualTo(PartUsageDatatypeId), "the $id of the datatype");
            }
        }

        [Test]
        public async Task VerifyGetDatatypesAsync()
        {
            this.server.Require(ConformancePoint.Meta);

            if (await this.checks.SucceedsAsync(() => this.client.GetDatatypesAsync(new QueryParameters { PageSize = PageSize })) is not { } firstPage)
            {
                return;
            }

            var names = firstPage.Records.SelectMany(QueryDatatypeNames).ToList();

            this.checks.Content(names, Has.Count.EqualTo(PageSize), "the datatypes of a page");
            this.checks.Content(firstPage.Next, Is.Not.Null, "the link to the next page");

            for (var pageAfter = firstPage.Next; pageAfter.HasValue;)
            {
                if (await this.checks.SucceedsAsync(() => this.client.GetDatatypesAsync(new QueryParameters { PageSize = ListPageSize, PageAfter = pageAfter })) is not { } page)
                {
                    return;
                }

                names.AddRange(page.Records.SelectMany(QueryDatatypeNames));
                pageAfter = page.Next;
            }

            this.checks.Content(names, Has.Member(PartUsageDatatypeId), "the names of the datatypes");
        }

        [Test]
        public async Task VerifyGetElementByProjectCommitIdAsync()
        {
            this.server.Require(ConformancePoint.ElementNavigationService);

            await this.checks.NotFoundAsync(() => this.client.GetElementByProjectCommitIdAsync(this.server.ProjectId, this.server.SeedCommitId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetElementByProjectCommitIdAsync(this.server.ProjectId, this.server.SeedCommitId, this.server.Seed.PartDefinitionId)) is not { } element)
            {
                return;
            }

            this.checks.Content(element, Is.TypeOf<PartDefinition>().With.Property(nameof(PartDefinition.DeclaredName)).EqualTo(SeedModel.PartDefinitionName), "the part definition");
        }

        [Test]
        public async Task VerifyGetElementsByProjectCommitAsync()
        {
            this.server.Require(ConformancePoint.ElementNavigationService);

            await this.checks.NotFoundAsync(() => this.client.GetElementsByProjectCommitAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetElementsByProjectCommitAsync(this.server.ProjectId, this.server.SeedCommitId, queryParameters: new QueryParameters { PageSize = PageSize })) is not { } firstPage)
            {
                return;
            }

            this.checks.Content(firstPage.Records, Has.Count.EqualTo(PageSize), "the elements of the first page");
            this.checks.Content(firstPage.Next, Is.Not.Null, "the link to the next page");

            var elements = firstPage.Records.ToList();

            if (firstPage.Next != null)
            {
                if (await this.checks.SucceedsAsync(() => this.client.GetElementsByProjectCommitAsync(this.server.ProjectId, this.server.SeedCommitId, queryParameters: new QueryParameters { PageSize = PageSize, PageAfter = firstPage.Next })) is not { } secondPage)
                {
                    return;
                }

                elements.AddRange(secondPage.Records);
            }

            this.checks.Content(elements.Select(element => element.Id), Is.EquivalentTo(this.server.Seed.ElementIds), "the elements of every page");
        }

        [Test]
        public async Task VerifyGetProjectByIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetProjectByIdAsync(UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetProjectByIdAsync(this.server.ProjectId)) is not { } project)
            {
                return;
            }

            this.checks.Content(project.Id, Is.EqualTo(this.server.ProjectId), "the identifier of the project");
            this.checks.Content(project.DefaultBranch, Is.EqualTo(this.server.DefaultBranchId), "the default branch of the project");
        }

        [Test]
        public async Task VerifyGetProjectsAsync()
        {
            this.server.Require(ConformancePoint.ProjectService);

            for (var projectIndex = 0; projectIndex < PageSize; projectIndex++)
            {
                await this.server.CreateProjectAsync();
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetProjectsAsync(new QueryParameters { PageSize = PageSize })) is not { } firstPage)
            {
                return;
            }

            this.checks.Content(firstPage.Records, Has.Count.EqualTo(PageSize), "the projects of the first page");
            this.checks.Content(firstPage.Next, Is.Not.Null, "the link to the next page");

            if (await this.checks.SucceedsAsync(() => this.client.GetProjectsAsync(new QueryParameters { PageSize = PageSize, PageAfter = firstPage.Next })) is not { } secondPage)
            {
                return;
            }

            this.checks.Content(secondPage.Records, Is.Not.Empty, "the projects of the second page");
            this.checks.Content(secondPage.Records.Select(project => project.Id).Intersect(firstPage.Records.Select(project => project.Id)), Is.Empty, "the projects on both pages");
            this.checks.Content(secondPage.Previous, Is.Not.Null, "the link to the previous page");

            if (await this.checks.SucceedsAsync(() => this.client.GetProjectsAsync(new QueryParameters { PageSize = PageSize, PageBefore = secondPage.Previous })) is not { } previousPage)
            {
                return;
            }

            this.checks.Content(previousPage.Records.Select(project => project.Id), Is.EqualTo(firstPage.Records.Select(project => project.Id)), "the projects of the previous page");
        }

        [Test]
        public async Task VerifyGetProjectUsageByProjectCommitElementAsync()
        {
            this.server.Require(ConformancePoint.ProjectUsageServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetProjectUsageByProjectCommitElementAsync(this.server.ProjectId, this.server.SeedCommitId, UnknownId));
        }

        [Test]
        public async Task VerifyGetQueriesByProjectAsync()
        {
            this.server.Require(ConformancePoint.QueryService);

            await this.checks.NotFoundAsync(() => this.client.GetQueriesByProjectAsync(UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.PostQueryByProjectAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions())) is not { } query)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetQueriesByProjectAsync(this.server.ProjectId)) is not { } queries)
            {
                return;
            }

            this.checks.Content(queries.Records.Select(record => record.Id), Does.Contain(query.Id), "the queries of the project");
            this.checks.Content(queries.Records.Select(record => record.OwningProject), Is.All.EqualTo(this.server.ProjectId), "the owning project of every query");
        }

        [Test]
        public async Task VerifyGetQueryByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.QueryService);

            await this.checks.NotFoundAsync(() => this.client.GetQueryByProjectAndIdAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.PostQueryByProjectAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions())) is not { } query)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetQueryByProjectAndIdAsync(this.server.ProjectId, query.Id)) is not { } readQuery)
            {
                return;
            }

            this.checks.Content(readQuery.Id, Is.EqualTo(query.Id), "the identifier of the query");
            this.checks.Content(readQuery.Select, Is.EquivalentTo(ScenarioQueries.SelectedProperties), "the selected properties of the query");
            this.checks.Content(readQuery.Where, Is.TypeOf<PrimitiveConstraint>(), "the constraint of the query");
        }

        [Test]
        public async Task VerifyGetQueryResultsByProjectIdQueryAsync()
        {
            this.server.Require(ConformancePoint.QueryServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetQueryResultsByProjectIdQueryAsync(UnknownId, ScenarioQueries.PartDefinitions()));

            if (await this.checks.SucceedsAsync(() => this.client.GetQueryResultsByProjectIdQueryAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions(), this.server.SeedCommitId)) is not { } partDefinitions)
            {
                return;
            }

            this.checks.Content(partDefinitions.Records.Select(result => result.Id), Is.EquivalentTo([this.server.Seed.PartDefinitionId]), "the part definitions");

            if (await this.checks.SucceedsAsync(() => this.client.GetQueryResultsByProjectIdQueryAsync(this.server.ProjectId, ScenarioQueries.ById(this.server.Seed.PackageId), this.server.SeedCommitId)) is not { } packages)
            {
                return;
            }

            this.checks.Content(packages.Records.Select(result => result.Id), Is.EquivalentTo([this.server.Seed.PackageId]), "the element with the identifier of the package");

            if (await this.checks.SucceedsAsync(() => this.client.GetQueryResultsByProjectIdQueryAsync(this.server.ProjectId, ScenarioQueries.ById(UnknownId), this.server.SeedCommitId)) is not { } unknownElements)
            {
                return;
            }

            this.checks.Content(unknownElements.Records, Is.Empty, "the elements with an unknown identifier");
        }

        [Test]
        public async Task VerifyGetQueryResultsByProjectIdQueryIdAsync()
        {
            this.server.Require(ConformancePoint.QueryService);

            await this.checks.NotFoundAsync(() => this.client.GetQueryResultsByProjectIdQueryIdAsync(this.server.ProjectId, UnknownId, this.server.SeedCommitId));

            if (await this.checks.SucceedsAsync(() => this.client.PostQueryByProjectAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions())) is not { } query)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetQueryResultsByProjectIdQueryIdAsync(this.server.ProjectId, query.Id, this.server.SeedCommitId)) is not { } results)
            {
                return;
            }

            this.checks.Content(results.Records.Select(result => result.Id), Is.EquivalentTo([this.server.Seed.PartDefinitionId]), "the part definitions");
        }

        [Test]
        public async Task VerifyGetQueryResultsByProjectIdQueryPostAsync()
        {
            this.server.Require(ConformancePoint.QueryServiceRead);

            await this.checks.NotFoundAsync(() => this.client.GetQueryResultsByProjectIdQueryPostAsync(UnknownId, ScenarioQueries.PartDefinitions()));

            if (await this.checks.SucceedsAsync(() => this.client.GetQueryResultsByProjectIdQueryPostAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions(), this.server.SeedCommitId)) is not { } results)
            {
                return;
            }

            this.checks.Content(results.Records.Select(result => result.Id), Is.EquivalentTo([this.server.Seed.PartDefinitionId]), "the part definitions");
        }

        [Test]
        public async Task VerifyGetRelationshipsByProjectCommitRelatedElementAsync()
        {
            this.server.Require(ConformancePoint.ElementNavigationService);

            await this.checks.NotFoundAsync(() => this.client.GetRelationshipsByProjectCommitRelatedElementAsync(this.server.ProjectId, this.server.SeedCommitId, UnknownId));

            (Guid ElementId, Direction? Direction, Guid[] Expected)[] cases =
            [
                (this.server.Seed.PackageId, null, [this.server.Seed.MembershipId]),
                (this.server.Seed.PackageId, Direction.@out, [this.server.Seed.MembershipId]),
                (this.server.Seed.PackageId, Direction.@in, []),
                (this.server.Seed.PackageId, Direction.both, [this.server.Seed.MembershipId]),
                (this.server.Seed.PartDefinitionId, Direction.@out, []),
                (this.server.Seed.PartDefinitionId, Direction.@in, [this.server.Seed.MembershipId])
            ];

            foreach (var (elementId, direction, expected) in cases)
            {
                if (await this.checks.SucceedsAsync(() => this.client.GetRelationshipsByProjectCommitRelatedElementAsync(this.server.ProjectId, this.server.SeedCommitId, elementId, direction)) is { } relationships)
                {
                    this.checks.Content(relationships.Records.Select(relationship => relationship.Id), Is.EquivalentTo(expected), $"the relationships of the {(elementId == this.server.Seed.PackageId ? "package" : "part definition")} {(direction == null ? "without a direction" : $"in direction {direction}")}");
                }
            }
        }

        [Test]
        public async Task VerifyGetRootsByProjectCommitAsync()
        {
            this.server.Require(ConformancePoint.ElementNavigationService);

            await this.checks.NotFoundAsync(() => this.client.GetRootsByProjectCommitAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.GetRootsByProjectCommitAsync(this.server.ProjectId, this.server.SeedCommitId)) is not { } roots)
            {
                return;
            }

            this.checks.Content(roots.Records.Select(root => root.Id), Is.EquivalentTo([this.server.Seed.PackageId]), "the root elements");
        }

        [Test]
        public async Task VerifyGetTagByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            await this.checks.NotFoundAsync(() => this.client.GetTagByProjectAndIdAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.PostTagByProjectAsync(this.server.ProjectId, new TagRequest { Name = "read", TaggedCommit = this.server.SeedCommitId })) is not { } tag)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetTagByProjectAndIdAsync(this.server.ProjectId, tag.Id)) is not { } readTag)
            {
                return;
            }

            this.checks.Content(readTag.Id, Is.EqualTo(tag.Id), "the identifier of the tag");
            this.checks.Content(readTag.Name, Is.EqualTo("read"), "the name of the tag");
            this.checks.Content(readTag.TaggedCommit, Is.EqualTo(this.server.SeedCommitId), "the tagged commit");
        }

        [Test]
        public async Task VerifyGetTagsByProjectAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            await this.checks.NotFoundAsync(() => this.client.GetTagsByProjectAsync(UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.PostTagByProjectAsync(this.server.ProjectId, new TagRequest { Name = "listed", TaggedCommit = this.server.SeedCommitId })) is not { } tag)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetTagsByProjectAsync(this.server.ProjectId)) is not { } tags)
            {
                return;
            }

            this.checks.Content(tags.Records.Select(record => record.Id), Does.Contain(tag.Id), "the tags of the project");
            this.checks.Content(tags.Records.Select(record => record.OwningProject), Is.All.EqualTo(this.server.ProjectId), "the owning project of every tag");
        }

        [Test]
        public async Task VerifyLoadBranchHead()
        {
            this.server.Require(ConformancePoint.ProjectServiceRead, ConformancePoint.ProjectDataVersioningServiceRead, ConformancePoint.ElementNavigationService);

            await using var services = this.server.CreateSessionServices();
            await using var scope = services.CreateAsyncScope();
            var session = await this.server.OpenSessionAsync(scope.ServiceProvider);

            if (!await this.checks.CompletesAsync(() => session.LoadBranchHead(this.server.ProjectId, this.server.DefaultBranchId, CancellationToken.None)))
            {
                return;
            }

            this.checks.Content(session.Assembler.Cache.Keys, Is.EquivalentTo(this.server.Seed.ElementIds), "the elements loaded from the branch");
            this.checks.Content(session.CurrentCommit, Is.EqualTo((this.server.ProjectId, this.server.SeedCommitId)), "the commit loaded from the branch");

            if (await this.checks.NotFoundAsync(() => session.LoadBranchHead(this.server.ProjectId, UnknownId, CancellationToken.None)))
            {
                Assert.That(session.CurrentCommit, Is.EqualTo((this.server.ProjectId, this.server.SeedCommitId)));
            }
        }

        [Test]
        public async Task VerifyLoadCommit()
        {
            this.server.Require(ConformancePoint.ProjectServiceRead, ConformancePoint.ProjectDataVersioningServiceRead, ConformancePoint.ElementNavigationService);

            await using var services = this.server.CreateSessionServices();
            await using var scope = services.CreateAsyncScope();
            var session = await this.server.OpenSessionAsync(scope.ServiceProvider);

            if (!await this.checks.CompletesAsync(() => session.LoadCommit(this.server.ProjectId, this.server.SeedCommitId, CancellationToken.None)))
            {
                return;
            }

            this.checks.Content(session.Assembler.Cache.Keys, Is.EquivalentTo(this.server.Seed.ElementIds), "the elements loaded from the commit");

            var package = session.Assembler.Cache[this.server.Seed.PackageId].Value;
            var membership = (IRelationship)session.Assembler.Cache[this.server.Seed.MembershipId].Value;
            var partDefinition = session.Assembler.Cache[this.server.Seed.PartDefinitionId].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(session.CurrentCommit, Is.EqualTo((this.server.ProjectId, this.server.SeedCommitId)));
                Assert.That(package.OwnedRelationship, Is.EquivalentTo([membership]));
                Assert.That(membership.OwnedRelatedElement, Is.EquivalentTo([partDefinition]));
                Assert.That(partDefinition.DeclaredName, Is.EqualTo(SeedModel.PartDefinitionName));
            }

            if (await this.checks.NotFoundAsync(() => session.LoadCommit(this.server.ProjectId, UnknownId, CancellationToken.None)))
            {
                Assert.That(session.CurrentCommit, Is.EqualTo((this.server.ProjectId, this.server.SeedCommitId)));
            }
        }

        private static List<string> QueryDatatypeNames(JsonDocument datatypes)
        {
            using (datatypes)
            {
                return [.. datatypes.RootElement.GetProperty("$defs").EnumerateObject().Select(datatype => datatype.Name)];
            }
        }
    }
}
