// ------------------------------------------------------------------------------------------------
// <copyright file="WriteScenarioTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;
    using NUnit.Framework.Interfaces;

    using SySML2.NET.REST.Conformance.Tests.Servers;

    using SysML2.NET.Core.DTO.Systems.Parts;
    using SysML2.NET.PSM;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.REST;
    using SysML2.NET.REST.Exceptions;

    /// <summary>
    /// Changes projects, branches, commits, tags and queries through every write operation of the client, on every server
    /// </summary>
    [TestFixtureSource(typeof(TestServers), nameof(TestServers.Names))]
    [Category("Integration")]
    public class WriteScenarioTestFixture
    {
        private static readonly Guid UnknownId = Guid.Parse("5b0c3f1e-7d2a-4e9b-8f6c-1a2b3c4d5e6f");

        private readonly string serverName;

        private ServerUnderTest server;

        private IPsmApiClient client;

        private ServerChecks checks;

        public WriteScenarioTestFixture(string serverName)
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
        public async Task VerifyDeleteBranchByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            await this.checks.NotFoundAsync(() => this.client.DeleteBranchByProjectAndIdAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.server.ProjectId, new BranchRequest { Name = "to-delete", Head = this.server.SeedCommitId })) is not { } branch)
            {
                return;
            }

            if (!await this.checks.CompletesAsync(() => this.client.DeleteBranchByProjectAndIdAsync(this.server.ProjectId, branch.Id)))
            {
                return;
            }

            var deletedBranch = await GetOrNullWhenNotFoundAsync(() => this.client.GetBranchesByProjectAndIdAsync(this.server.ProjectId, branch.Id));

            this.checks.Content(deletedBranch, Is.Null.Or.Property(nameof(Branch.Deleted)).Not.Null, "the deleted branch");
        }

        [Test]
        public async Task VerifyDeleteProjectByIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectService);

            var project = await this.server.CreateProjectAsync();

            if (!await this.checks.CompletesAsync(() => this.client.DeleteProjectByIdAsync(project.Id)))
            {
                return;
            }

            await this.checks.NotFoundAsync(() => this.client.GetProjectByIdAsync(project.Id));

            try
            {
                await this.client.DeleteProjectByIdAsync(UnknownId);
            }
            catch (PsmApiException exception)
            {
                // DELETE /projects/{projectId} declares no 404: an idempotent success and a client error both conform.
                Assert.That((int)exception.StatusCode, Is.InRange(400, 499));
            }
        }

        [Test]
        public async Task VerifyDeleteQueryByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.QueryService);

            await this.checks.NotFoundAsync(() => this.client.DeleteQueryByProjectAndIdAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.PostQueryByProjectAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions())) is not { } query)
            {
                return;
            }

            if (!await this.checks.CompletesAsync(() => this.client.DeleteQueryByProjectAndIdAsync(this.server.ProjectId, query.Id)))
            {
                return;
            }

            await this.checks.NotFoundAsync(() => this.client.GetQueryByProjectAndIdAsync(this.server.ProjectId, query.Id));
        }

        [Test]
        public async Task VerifyDeleteTagByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            await this.checks.NotFoundAsync(() => this.client.DeleteTagByProjectAndIdAsync(this.server.ProjectId, UnknownId));

            if (await this.checks.SucceedsAsync(() => this.client.PostTagByProjectAsync(this.server.ProjectId, new TagRequest { Name = "to-delete", TaggedCommit = this.server.SeedCommitId })) is not { } tag)
            {
                return;
            }

            if (!await this.checks.CompletesAsync(() => this.client.DeleteTagByProjectAndIdAsync(this.server.ProjectId, tag.Id)))
            {
                return;
            }

            var deletedTag = await GetOrNullWhenNotFoundAsync(() => this.client.GetTagByProjectAndIdAsync(this.server.ProjectId, tag.Id));

            this.checks.Content(deletedTag, Is.Null.Or.Property(nameof(Tag.Deleted)).Not.Null, "the deleted tag");
        }

        [Test]
        public async Task VerifyLoadCommit()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService, ConformancePoint.ElementNavigationService);

            await using var services = this.server.CreateSessionServices();
            await using var scope = services.CreateAsyncScope();
            var session = await this.server.OpenSessionAsync(scope.ServiceProvider);

            if (!await this.checks.CompletesAsync(() => session.LoadCommit(this.server.ProjectId, this.server.SeedCommitId, CancellationToken.None)))
            {
                return;
            }

            var partDefinition = session.Assembler.Cache[this.server.Seed.PartDefinitionId].Value;

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.server.ProjectId, new BranchRequest { Name = "load-commit", Head = this.server.SeedCommitId })) is not { } branch)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.server.ProjectId, this.server.Seed.CreateRenameRequest("Truck"), branch.Id, requestOptions: ServerUnderTest.SerializingRequest)) is not { } renameCommit)
            {
                return;
            }

            if (!await this.checks.CompletesAsync(() => session.LoadCommit(this.server.ProjectId, renameCommit.Id, CancellationToken.None)))
            {
                return;
            }

            this.checks.Content(session.Assembler.Cache.Keys, Is.EquivalentTo(this.server.Seed.ElementIds), "the elements loaded from the rename commit");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(session.CurrentCommit, Is.EqualTo((this.server.ProjectId, renameCommit.Id)));
                Assert.That(session.Assembler.Cache[this.server.Seed.PartDefinitionId].Value, Is.SameAs(partDefinition));
                Assert.That(partDefinition.DeclaredName, Is.EqualTo("Truck"));
            }

            if (!await this.checks.NotFoundAsync(() => session.LoadCommit(this.server.ProjectId, UnknownId, CancellationToken.None)))
            {
                return;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(session.CurrentCommit, Is.EqualTo((this.server.ProjectId, renameCommit.Id)));
                Assert.That(session.Assembler.Cache.Keys, Is.EquivalentTo(this.server.Seed.ElementIds));
            }
        }

        [Test]
        public async Task VerifyMergeAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.server.ProjectId, new BranchRequest { Name = "merge-source", Head = this.server.SeedCommitId })) is not { } source)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.server.ProjectId, new BranchRequest { Name = "merge-target", Head = this.server.SeedCommitId })) is not { } target)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.server.ProjectId, this.server.Seed.CreateRenameRequest("Bicycle"), source.Id, requestOptions: ServerUnderTest.SerializingRequest)) is not { } sourceCommit)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.MergeAsync(this.server.ProjectId, [sourceCommit.Id], target.Id, description: "merge")) is not { } merge)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetBranchesByProjectAndIdAsync(this.server.ProjectId, target.Id)) is not { } mergedTarget)
            {
                return;
            }

            this.checks.Content(merge.OwningProject, Is.EqualTo(this.server.ProjectId), "the owning project of the merge commit");
            this.checks.Content(mergedTarget.Head, Is.EqualTo(merge.Id), "the head of the target branch after the merge");

            if (await this.checks.SucceedsAsync(() => this.client.GetElementByProjectCommitIdAsync(this.server.ProjectId, merge.Id, this.server.Seed.PartDefinitionId)) is not { } mergedPartDefinition)
            {
                return;
            }

            this.checks.Content(mergedPartDefinition, Is.TypeOf<PartDefinition>().With.Property(nameof(PartDefinition.DeclaredName)).EqualTo("Bicycle"), "the merged part definition");

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.server.ProjectId, this.server.Seed.CreateRenameRequest("Boat"), source.Id, requestOptions: ServerUnderTest.SerializingRequest)) is not { } sourceChange)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.server.ProjectId, this.server.Seed.CreateRenameRequest("Plane"), target.Id, requestOptions: ServerUnderTest.SerializingRequest)) is not { } conflictingCommit)
            {
                return;
            }

            MergeConflictException conflict = null;

            try
            {
                await this.client.MergeAsync(this.server.ProjectId, [conflictingCommit.Id], source.Id);
            }
            catch (MergeConflictException exception)
            {
                conflict = exception;
            }

            this.checks.Content(conflict?.Conflicts.Select(identity => identity.Id), Does.Contain(this.server.Seed.PartDefinitionId), $"the conflicts of {conflictingCommit.Id} with {sourceChange.Id}");
        }

        [Test]
        public async Task VerifyPostBranchByProjectAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            await this.checks.RejectedAsync(() => this.client.PostBranchByProjectAsync(UnknownId, new BranchRequest { Name = "feature", Head = this.server.SeedCommitId }));

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.server.ProjectId, new BranchRequest { Name = "feature", Head = this.server.SeedCommitId })) is not { } branch)
            {
                return;
            }

            this.checks.Content(branch.OwningProject, Is.EqualTo(this.server.ProjectId), "the owning project of the branch");
            this.checks.Content(branch.Head, Is.EqualTo(this.server.SeedCommitId), "the head of the branch");

            if (await this.checks.SucceedsAsync(() => this.client.GetBranchesByProjectAsync(this.server.ProjectId)) is not { } branches)
            {
                return;
            }

            this.checks.Content(branches.Records.Select(record => record.Id), Does.Contain(branch.Id), "the branches of the project");
        }

        [Test]
        public async Task VerifyPostCommitByProjectAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            await this.checks.RejectedAsync(() => this.client.PostCommitByProjectAsync(UnknownId, this.server.Seed.CreateRenameRequest("Car"), requestOptions: ServerUnderTest.SerializingRequest));

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.server.ProjectId, new BranchRequest { Name = "rename", Head = this.server.SeedCommitId })) is not { } branch)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.server.ProjectId, this.server.Seed.CreateRenameRequest("Car"), branch.Id, requestOptions: ServerUnderTest.SerializingRequest)) is not { } commit)
            {
                return;
            }

            this.checks.Content(commit.OwningProject, Is.EqualTo(this.server.ProjectId), "the owning project of the commit");
            this.checks.Content(commit.PreviousCommit, Is.EquivalentTo([this.server.SeedCommitId]), "the previous commits of the commit");

            if (await this.checks.SucceedsAsync(() => this.client.GetBranchesByProjectAndIdAsync(this.server.ProjectId, branch.Id)) is not { } committedBranch)
            {
                return;
            }

            this.checks.Content(committedBranch.Head, Is.EqualTo(commit.Id), "the head of the branch after the commit");

            if (await this.checks.SucceedsAsync(() => this.client.GetElementByProjectCommitIdAsync(this.server.ProjectId, commit.Id, this.server.Seed.PartDefinitionId)) is not { } renamed)
            {
                return;
            }

            this.checks.Content(renamed, Is.TypeOf<PartDefinition>().With.Property(nameof(PartDefinition.DeclaredName)).EqualTo("Car"), "the renamed part definition");

            if (await this.checks.SucceedsAsync(() => this.client.GetElementByProjectCommitIdAsync(this.server.ProjectId, this.server.SeedCommitId, this.server.Seed.PartDefinitionId)) is not { } original)
            {
                return;
            }

            this.checks.Content(original, Is.TypeOf<PartDefinition>().With.Property(nameof(PartDefinition.DeclaredName)).EqualTo(SeedModel.PartDefinitionName), "the part definition in the seed commit");
        }

        [Test]
        public async Task VerifyPostProjectAsync()
        {
            this.server.Require(ConformancePoint.ProjectService);

            var project = await this.server.CreateProjectAsync();

            this.checks.Content(project.Name, Does.StartWith(ServerUnderTest.ProjectNamePrefix), "the name of the project");
            this.checks.Content(project.Description, Is.EqualTo(ServerUnderTest.ProjectDescription), "the description of the project");
            this.checks.Content(project.DefaultBranch, Is.Not.EqualTo(Guid.Empty), "the default branch of the project");

            if (await this.checks.SucceedsAsync(() => this.client.GetProjectByIdAsync(project.Id)) is not { } readProject)
            {
                return;
            }

            this.checks.Content(readProject.Name, Is.EqualTo(project.Name), "the name of the project when read");
        }

        [Test]
        public async Task VerifyPostQueryByProjectAsync()
        {
            this.server.Require(ConformancePoint.QueryService);

            await this.checks.RejectedAsync(() => this.client.PostQueryByProjectAsync(UnknownId, ScenarioQueries.PartDefinitions()));

            if (await this.checks.SucceedsAsync(() => this.client.PostQueryByProjectAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions())) is not { } query)
            {
                return;
            }

            this.checks.Content(query.OwningProject, Is.EqualTo(this.server.ProjectId), "the owning project of the query");
            this.checks.Content(query.Select, Is.EquivalentTo(ScenarioQueries.SelectedProperties), "the selected properties of the query");
            this.checks.Content(query.Where, Is.TypeOf<PrimitiveConstraint>(), "the constraint of the query");
        }

        [Test]
        public async Task VerifyPostTagByProjectAsync()
        {
            this.server.Require(ConformancePoint.ProjectDataVersioningService);

            await this.checks.RejectedAsync(() => this.client.PostTagByProjectAsync(UnknownId, new TagRequest { Name = "seed", TaggedCommit = this.server.SeedCommitId }));

            if (await this.checks.SucceedsAsync(() => this.client.PostTagByProjectAsync(this.server.ProjectId, new TagRequest { Name = "seed", TaggedCommit = this.server.SeedCommitId })) is not { } tag)
            {
                return;
            }

            this.checks.Content(tag.OwningProject, Is.EqualTo(this.server.ProjectId), "the owning project of the tag");
            this.checks.Content(tag.TaggedCommit, Is.EqualTo(this.server.SeedCommitId), "the tagged commit");
        }

        [Test]
        public async Task VerifyPutProjectByIdAsync()
        {
            this.server.Require(ConformancePoint.ProjectService);

            var name = $"{ServerUnderTest.ProjectNamePrefix}{Guid.NewGuid()}";

            await this.checks.NotFoundAsync(() => this.client.PutProjectByIdAsync(UnknownId, new ProjectRequest { Name = name }));

            var createdProject = await this.server.CreateProjectAsync();

            if (await this.checks.SucceedsAsync(() => this.client.PutProjectByIdAsync(createdProject.Id, new ProjectRequest { Name = name, DefaultBranch = createdProject.DefaultBranch })) is not { } project)
            {
                return;
            }

            this.checks.Content(project.Id, Is.EqualTo(createdProject.Id), "the identifier of the project");
            this.checks.Content(project.Name, Is.EqualTo(name), "the new name of the project");

            if (await this.checks.SucceedsAsync(() => this.client.GetProjectByIdAsync(createdProject.Id)) is not { } readProject)
            {
                return;
            }

            this.checks.Content(readProject.Name, Is.EqualTo(name), "the new name of the project when read");
        }

        [Test]
        public async Task VerifyPutQueryByProjectAndIdAsync()
        {
            this.server.Require(ConformancePoint.QueryService);

            var request = ScenarioQueries.PartDefinitions();
            request.Name = "renamed";

            await this.checks.NotFoundAsync(() => this.client.PutQueryByProjectAndIdAsync(this.server.ProjectId, UnknownId, request));

            if (await this.checks.SucceedsAsync(() => this.client.PostQueryByProjectAsync(this.server.ProjectId, ScenarioQueries.PartDefinitions())) is not { } query)
            {
                return;
            }

            if (await this.checks.SucceedsAsync(() => this.client.PutQueryByProjectAndIdAsync(this.server.ProjectId, query.Id, request)) is not { } updatedQuery)
            {
                return;
            }

            this.checks.Content(updatedQuery.Id, Is.EqualTo(query.Id), "the identifier of the query");
            this.checks.Content(updatedQuery.Name, Is.EqualTo("renamed"), "the new name of the query");
        }

        private static async Task<T> GetOrNullWhenNotFoundAsync<T>(Func<Task<T>> read) where T : class
        {
            try
            {
                return await read();
            }
            catch (PsmApiException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }
    }
}
