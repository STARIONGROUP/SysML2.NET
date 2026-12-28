// ------------------------------------------------------------------------------------------------
// <copyright file="ModelScenarioTestFixture.cs" company="Starion Group S.A.">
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
    using System.Threading.Tasks;

    using NUnit.Framework;
    using NUnit.Framework.Interfaces;

    using SySML2.NET.REST.Conformance.Tests.Contract;
    using SySML2.NET.REST.Conformance.Tests.Scenarios.Models;
    using SySML2.NET.REST.Conformance.Tests.Servers;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.PSM.DTO;

    /// <summary>
    /// Creates, updates, moves and deletes the content of a model through the client, on every server, and reads each commit
    /// back
    /// </summary>
    /// <remarks>
    /// Each test uses projects of its own, so that no test depends on another.
    /// </remarks>
    [TestFixtureSource(typeof(TestServers), nameof(TestServers.Names))]
    [Category("Integration")]
    public class ModelScenarioTestFixture
    {
        private readonly string serverName;

        private ServerUnderTest server;

        public ModelScenarioTestFixture(string serverName)
        {
            this.serverName = serverName;
        }

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.server = await ServerUnderTest.GetAsync(this.serverName);
            this.server.Require(ConformancePoint.ProjectService, ConformancePoint.ProjectDataVersioningService, ConformancePoint.ElementNavigationService);
        }

        [TearDown]
        public void TearDown()
        {
            if (TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Skipped)
            {
                this.server.Checks.VerifyContract(IsInherent);
            }
        }

        [Test]
        public async Task VerifyCreateAndUpdate()
        {
            var project = await ModelProject.CreateAsync(this.server);

            using (Assert.EnterMultipleScope())
            {
                var root = new RootModel(project.Id);
                await project.CommitAsync("create the root model", root.Builder.ToDtos());

                var core = new CoreModel(root);
                await project.CommitAsync("create the KerML Core model", root.Builder.ToDtos());

                var kernel = new KernelModel(root, core);
                await project.CommitAsync("create the KerML Kernel model", root.Builder.ToDtos());

                _ = new KerMLUpdateModel(root, core, kernel);
                await project.CommitAsync("update the KerML model", root.Builder.ToDtos());

                var structure = new SystemsStructureModel(root);
                await project.CommitAsync("create the SysML structure", root.Builder.ToDtos());

                var behavior = new SystemsBehaviorModel(root, structure);
                await project.CommitAsync("create the SysML behaviour", root.Builder.ToDtos());

                _ = new SystemsUpdateModel(structure, behavior);
                await project.CommitAsync("update the SysML model", root.Builder.ToDtos());
            }
        }

        [Test]
        public async Task VerifyDelete()
        {
            var project = await ModelProject.CreateAsync(this.server);

            using (Assert.EnterMultipleScope())
            {
                if (await project.CommitAsync("create the content to delete", new DeletionModel(new RootModel(project.Id)).Builder.ToDtos()) == null)
                {
                    return;
                }

                await DeleteAsync("delete a package", model => [model.Single], false);
                await DeleteAsync("delete the whole content of a package", model => [model.First, model.Second], false);
                await DeleteAsync("delete only a package that owns content", model => [model.Cascade], true);
                await DeleteAsync("delete only a classifier that is specialized", model => [model.General], true);
            }

            async Task DeleteAsync(string description, Func<DeletionModel, IElement[]> select, bool sendsOnlyThese)
            {
                var model = new DeletionModel(new RootModel(project.Id));
                var elements = select(model);
                Array.ForEach(elements, model.Builder.Delete);

                if (await project.CreateBranchAsync(description) is { } branchId)
                {
                    await project.CommitAsync(description, model.Builder.ToDtos(), branchId, sendsOnlyThese ? [.. elements.Select(element => element.Id)] : null);
                }
            }
        }

        [Test]
        public async Task VerifyExternalData()
        {
            this.server.Require(ConformancePoint.ExternalRelationshipService);

            var project = await ModelProject.CreateAsync(this.server);
            var root = new RootModel(project.Id);
            var dataId = DeterministicGuid.Create("external data");
            var relationshipId = DeterministicGuid.Create("external relationship");

            using (Assert.EnterMultipleScope())
            {
                if (await project.CommitAsync("create the root model", root.Builder.ToDtos()) == null)
                {
                    return;
                }

                var created = await project.CommitDataAsync("create external data", Data("https://example.org/requirements/R-1"), Relationship("text", "traces to R-1"));

                if (created.HasValue)
                {
                    await this.VerifyElementsAsync(project.Id, created.Value, root);
                }

                await project.CommitDataAsync("update external data", Data("https://example.org/requirements/R-2"), Relationship("natural", "traces to the second requirement"));

                if (await project.CommitDataAsync("delete external data", (dataId, null, null), (relationshipId, null, null)) is { } deleted)
                {
                    await this.VerifyQueryAsync(project.Id, deleted, ScenarioQueries.ExternalRelationships(), []);
                    await this.VerifyElementsAsync(project.Id, deleted, root);
                }

                if (created.HasValue)
                {
                    await this.VerifyQueryAsync(project.Id, created.Value, ScenarioQueries.ExternalRelationships(), [relationshipId]);
                }
            }

            (Guid, ExternalDataRequest, ExternalData) Data(string resource) =>
            (
                dataId,
                new ExternalDataRequest { Id = dataId, ResourceIdentifier = new Uri(resource) },
                new ExternalData { Id = dataId, ResourceIdentifier = new Uri(resource) }
            );

            (Guid, ExternalRelationshipRequest, ExternalRelationship) Relationship(string language, string specification) =>
            (
                relationshipId,
                new ExternalRelationshipRequest { Id = relationshipId, ElementEnd = root.Root.Id, ExternalDataEnd = dataId, Language = language, Specification = specification },
                new ExternalRelationship { Id = relationshipId, ElementEnd = root.Root.Id, ExternalDataEnd = dataId, Language = language, Specification = specification }
            );
        }

        [Test]
        public async Task VerifyMove()
        {
            var project = await ModelProject.CreateAsync(this.server);
            var model = new MoveModel(new RootModel(project.Id));

            using (Assert.EnterMultipleScope())
            {
                await project.CommitAsync("create the content to move", model.Builder.ToDtos());

                model.Move();
                await project.CommitAsync("move relationships to new owners", model.Builder.ToDtos());
            }
        }

        [Test]
        public async Task VerifyProjectUsage()
        {
            this.server.Require(ConformancePoint.ProjectUsageService);

            var usedProject = await ModelProject.CreateAsync(this.server);
            var project = await ModelProject.CreateAsync(this.server);
            var library = new LibraryModel(usedProject.Id);
            var root = new RootModel(project.Id);
            var usageId = DeterministicGuid.Create("project usage");

            using (Assert.EnterMultipleScope())
            {
                if (await usedProject.CommitAsync("create the library model", library.Builder.ToDtos()) is not { } usedCommitId
                    || await project.CommitAsync("create the root model", root.Builder.ToDtos()) == null)
                {
                    return;
                }

                var request = new ProjectUsageRequest { Id = usageId, UsedProject = usedProject.Id, UsedCommit = usedCommitId };
                var expected = new ProjectUsage { Id = usageId, UsedProject = usedProject.Id, UsedCommit = usedCommitId };

                var created = await project.CommitDataAsync("create a project usage", (usageId, request, expected));

                if (created.HasValue)
                {
                    await this.VerifyElementsAsync(project.Id, created.Value, root, library);

                    if (await this.server.Checks.SucceedsAsync(() => this.server.Client.GetProjectUsageByProjectCommitElementAsync(project.Id, created.Value, library.Used.Id)) is { } usage)
                    {
                        this.server.Checks.Content(DataComparison.QueryDifferences([expected], [usage]), Is.Empty, "the differences of the project usage of a used element");
                    }
                }

                if (await project.CommitDataAsync("delete a project usage", (usageId, null, null)) is { } deleted)
                {
                    await this.VerifyQueryAsync(project.Id, deleted, ScenarioQueries.ProjectUsages(), []);
                    await this.VerifyElementsAsync(project.Id, deleted, root);
                }

                if (created.HasValue)
                {
                    await this.VerifyQueryAsync(project.Id, created.Value, ScenarioQueries.ProjectUsages(), [usageId]);
                }
            }
        }

        [Test]
        public async Task VerifyQuery()
        {
            this.server.Require(ConformancePoint.QueryServiceRead);

            var project = await ModelProject.CreateAsync(this.server);
            var root = new RootModel(project.Id);
            _ = new KernelModel(root, new CoreModel(root));
            var model = root.Builder.ToDtos();

            using (Assert.EnterMultipleScope())
            {
                if (await project.CommitAsync("create the KerML model", model) is not { } commitId)
                {
                    return;
                }

                foreach (var query in ScenarioQueries.ModelQueries())
                {
                    await this.VerifyQueryAsync(project.Id, commitId, query, [.. QueryEvaluation.Select(query.Where, model)]);
                }
            }
        }

        /// <summary>
        /// Queries whether a response lacks only the <c>instantiatedType</c> of an operator expression, which is derived from a
        /// model library that the scenario does not commit
        /// </summary>
        /// <param name="violation">
        /// The violation of a response
        /// </param>
        /// <returns>
        /// <c>true</c> when the scenario did not send the missing property either
        /// </returns>
        private static bool IsInherent(ContractViolation violation) => violation?.Error is { Keyword: "required", MissingProperties: ["instantiatedType"] };

        private async Task VerifyElementsAsync(Guid projectId, Guid commitId, params StepModel[] models)
        {
            var idsOfModels = models.Select(model => model.Builder.Elements.Select(entry => entry.Element.Id).ToList()).ToList();

            if (await this.server.Checks.ReadAllAsync(parameters => this.server.Client.GetElementsByProjectCommitAsync(projectId, commitId, true, parameters)) is { } ownElements)
            {
                this.server.Checks.Content(ownElements.Select(element => element.Id), Is.EquivalentTo(idsOfModels[0]), "the elements without those of used projects");
            }

            if (await this.server.Checks.ReadAllAsync(parameters => this.server.Client.GetElementsByProjectCommitAsync(projectId, commitId, false, parameters)) is { } allElements)
            {
                this.server.Checks.Content(allElements.Select(element => element.Id), Is.EquivalentTo(idsOfModels.SelectMany(ids => ids)), "the elements with those of used projects");
            }
        }

        private async Task VerifyQueryAsync(Guid projectId, Guid commitId, QueryRequest query, Guid[] expectedIds)
        {
            if (await this.server.Checks.ReadAllAsync(parameters => this.server.Client.GetQueryResultsByProjectIdQueryPostAsync(projectId, query, commitId, parameters)) is { } results)
            {
                this.server.Checks.Content(results.Select(result => result.Id), Is.EquivalentTo(expectedIds), $"the {query.Name} at the commit");
            }
        }
    }
}
