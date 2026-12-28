// ------------------------------------------------------------------------------------------------
// <copyright file="ModelProject.cs" company="Starion Group S.A.">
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
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Scenarios.Models;

    using SysML2.NET.Common;
    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;
    using SysML2.NET.REST;

    /// <summary>
    /// A project that a model is committed to, change by change, where each commit is read back and compared with what was sent
    /// </summary>
    public sealed class ModelProject
    {
        /// <summary>
        /// The client connected to the server
        /// </summary>
        private readonly IPsmApiClient client;

        /// <summary>
        /// The checks of what the server answers
        /// </summary>
        private readonly ServerChecks checks;

        /// <summary>
        /// The identifier of the default branch
        /// </summary>
        private readonly Guid defaultBranchId;

        /// <summary>
        /// The head of each branch that holds a commit
        /// </summary>
        private readonly Dictionary<Guid, Guid> heads = [];

        /// <summary>
        /// The model that each commit must hold
        /// </summary>
        private readonly Dictionary<Guid, IReadOnlyList<IElement>> models = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="ModelProject"/> class
        /// </summary>
        /// <param name="server">
        /// The server
        /// </param>
        /// <param name="project">
        /// The project
        /// </param>
        private ModelProject(ServerUnderTest server, Project project)
        {
            this.client = server.Client;
            this.checks = server.Checks;
            this.defaultBranchId = project.DefaultBranch;
            this.Id = project.Id;
        }

        /// <summary>
        /// Gets the identifier of the project
        /// </summary>
        public Guid Id { get; }

        /// <summary>
        /// Creates an empty project
        /// </summary>
        /// <param name="server">
        /// The server
        /// </param>
        /// <returns>
        /// The <see cref="ModelProject"/>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="server"/> is <c>null</c>
        /// </exception>
        public static async Task<ModelProject> CreateAsync(ServerUnderTest server)
        {
            ArgumentNullException.ThrowIfNull(server);

            return new ModelProject(server, await server.CreateProjectAsync());
        }

        /// <summary>
        /// Commits a model, and verifies the commit
        /// </summary>
        /// <param name="description">
        /// The description of the commit
        /// </param>
        /// <param name="model">
        /// The model that the commit must result in
        /// </param>
        /// <param name="branchId">
        /// The identifier of the branch, or <c>null</c> for the default branch
        /// </param>
        /// <param name="sentIds">
        /// The identifiers of the elements to send, or <c>null</c> to send every difference
        /// </param>
        /// <returns>
        /// The identifier of the commit, or <c>null</c> when a known deviation of the server prevents it
        /// </returns>
        public async Task<Guid?> CommitAsync(string description, IReadOnlyList<IElement> model, Guid? branchId = null, IReadOnlyCollection<Guid> sentIds = null)
        {
            var branch = branchId ?? this.defaultBranchId;

            if (!this.heads.ContainsKey(branch) && await this.QueryInitialHeadAsync(branch) is { } initialHead)
            {
                this.heads[branch] = initialHead;
                this.models.TryAdd(initialHead, []);
            }

            Guid? previousCommitId = this.heads.TryGetValue(branch, out var head) ? head : null;
            var change = new ModelChange(description, previousCommitId == null ? [] : this.models[head], model, sentIds);

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.Id, change.ToCommitRequest(), branch, requestOptions: ServerUnderTest.SerializingRequest)) is not { } commit)
            {
                return null;
            }

            this.heads[branch] = commit.Id;
            this.models[commit.Id] = model;

            await this.VerifyCommitAsync(change, commit.Id, branch, previousCommitId);
            await this.VerifyChangesAsync(change, commit.Id);
            await this.VerifyElementsAsync(change, commit.Id);

            if (change.ConsequenceIds.Count == 0)
            {
                await this.VerifyRootsAsync(change, commit.Id);
                await this.VerifyRelationshipsAsync(change, commit.Id);
            }

            if (previousCommitId is { } previous)
            {
                await this.VerifyHistoryAsync(change, commit.Id, previous);
            }

            return commit.Id;
        }

        /// <summary>
        /// Commits data that is no element to the default branch, and verifies the changes that the commit lists
        /// </summary>
        /// <param name="description">
        /// The description of the commit
        /// </param>
        /// <param name="changes">
        /// The identifier of each data item, with what to send and what must be read, both <c>null</c> for a deletion
        /// </param>
        /// <returns>
        /// The identifier of the commit, or <c>null</c> when a known deviation of the server prevents it
        /// </returns>
        public async Task<Guid?> CommitDataAsync(string description, params (Guid Id, IDataRequest Request, IIdentified Expected)[] changes)
        {
            var request = new CommitRequest { Description = description, Change = [.. changes.Select(change => new DataVersionRequest { Identity = new DataIdentityRequest { Id = change.Id }, Payload = change.Request })] };

            if (await this.checks.SucceedsAsync(() => this.client.PostCommitByProjectAsync(this.Id, request, this.defaultBranchId, requestOptions: ServerUnderTest.SerializingRequest)) is not { } commit)
            {
                return null;
            }

            this.models[commit.Id] = this.models[this.heads[this.defaultBranchId]];
            this.heads[this.defaultBranchId] = commit.Id;

            if (await this.checks.ReadAllAsync(parameters => this.client.GetChangesByProjectCommitAsync(this.Id, commit.Id, parameters)) is { } versions)
            {
                this.VerifyVersions(description, versions, [.. changes.Select(change => change.Id)], [.. changes.Select(change => change.Expected).Where(data => data != null)]);
            }

            return commit.Id;
        }

        /// <summary>
        /// Creates a branch at the head of the default branch
        /// </summary>
        /// <param name="name">
        /// The name of the branch
        /// </param>
        /// <returns>
        /// The identifier of the branch, or <c>null</c> when a known deviation of the server prevents it
        /// </returns>
        public async Task<Guid?> CreateBranchAsync(string name)
        {
            var head = this.heads[this.defaultBranchId];

            if (await this.checks.SucceedsAsync(() => this.client.PostBranchByProjectAsync(this.Id, new BranchRequest { Name = name, Head = head })) is not { } branch)
            {
                return null;
            }

            this.heads[branch.Id] = head;

            return branch.Id;
        }

        /// <summary>
        /// Verifies the changes that a commit lists, and one of them read by its identifier
        /// </summary>
        /// <param name="change">
        /// The change that was committed
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task VerifyChangesAsync(ModelChange change, Guid commitId)
        {
            if (await this.checks.ReadAllAsync(parameters => this.client.GetChangesByProjectCommitAsync(this.Id, commitId, parameters)) is not { } versions)
            {
                return;
            }

            this.VerifyVersions(change.Description, [.. versions.Where(version => !change.ConsequenceIds.Contains(version.Identity?.Id ?? Guid.Empty))], change.SentIds, change.SentElements);

            if (versions.Count > 0 && await this.checks.SucceedsAsync(() => this.client.GetChangeByProjectCommitIdAsync(this.Id, commitId, versions[0].Id)) is { } version)
            {
                this.checks.Content((version.Id, version.Identity?.Id), Is.EqualTo((versions[0].Id, versions[0].Identity?.Id)), $"the identifiers of a change after \"{change.Description}\"");
            }
        }

        /// <summary>
        /// Verifies the record of a commit, and that the commit is the head of its branch
        /// </summary>
        /// <param name="change">
        /// The change that was committed
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <param name="branchId">
        /// The identifier of the branch
        /// </param>
        /// <param name="previousCommitId">
        /// The identifier of the previous head of the branch, or <c>null</c> for the first commit
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task VerifyCommitAsync(ModelChange change, Guid commitId, Guid branchId, Guid? previousCommitId)
        {
            if (await this.checks.SucceedsAsync(() => this.client.GetCommitByProjectAndIdAsync(this.Id, commitId)) is { } commit)
            {
                Guid[] previousCommitIds = previousCommitId is { } previous ? [previous] : [];

                this.checks.Content(commit.Description, Is.EqualTo(change.Description), "the description of the commit");
                this.checks.Content(commit.PreviousCommit, Is.EqualTo(previousCommitIds), $"the previous commits after \"{change.Description}\"");
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetBranchesByProjectAndIdAsync(this.Id, branchId)) is { } branch)
            {
                this.checks.Content(branch.Head, Is.EqualTo(commitId), $"the head of the branch after \"{change.Description}\"");
            }
        }

        /// <summary>
        /// Verifies the elements of the model, as listed and, for one sent element of each metaclass, read by identifier
        /// </summary>
        /// <param name="change">
        /// The change that was committed
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task VerifyElementsAsync(ModelChange change, Guid commitId)
        {
            foreach (var sent in change.SentElements.DistinctBy(element => element.GetType()))
            {
                if (await this.checks.SucceedsAsync(() => this.client.GetElementByProjectCommitIdAsync(this.Id, commitId, sent.Id)) is { } element)
                {
                    this.checks.Content(DataComparison.QueryDifferences([sent], [element]), Is.Empty, $"the differences of an element after \"{change.Description}\"");
                }
            }

            foreach (var deletedId in change.SentDeletedIds)
            {
                await this.checks.NotFoundAsync(() => this.client.GetElementByProjectCommitIdAsync(this.Id, commitId, deletedId));
            }

            if (await this.checks.ReadAllAsync(parameters => this.client.GetElementsByProjectCommitAsync(this.Id, commitId, queryParameters: parameters)) is { } elements)
            {
                var expected = change.Model.ToLookup(element => change.ConsequenceIds.Contains(element.Id));
                var actual = elements.ToLookup(element => change.ConsequenceIds.Contains(element.Id));

                this.checks.Content(DataComparison.QueryDifferences([.. expected[false]], actual[false]), Is.Empty, $"the differences of the elements with the model after \"{change.Description}\"");
                this.checks.Content(DataComparison.QueryDifferences([.. expected[true]], actual[true]), Is.Empty, $"the differences of the elements that a deletion affects after \"{change.Description}\"");
            }
        }

        /// <summary>
        /// Verifies that the previous commit still holds the earlier version of an element, and the diff of both commits
        /// </summary>
        /// <param name="change">
        /// The change that was committed
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <param name="previousCommitId">
        /// The identifier of the previous commit
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task VerifyHistoryAsync(ModelChange change, Guid commitId, Guid previousCommitId)
        {
            var earlier = change.Previous.FirstOrDefault(element => change.SentIds.Contains(element.Id));

            if (earlier != null && await this.checks.SucceedsAsync(() => this.client.GetElementByProjectCommitIdAsync(this.Id, previousCommitId, earlier.Id)) is { } element)
            {
                this.checks.Content(DataComparison.QueryDifferences([earlier], [element]), Is.Empty, $"the differences of an element at the commit before \"{change.Description}\"");
            }

            if (await this.checks.ReadAllAsync(parameters => this.client.DiffAsync(this.Id, previousCommitId, commitId, parameters)) is { } differences)
            {
                var descriptions = differences.Select(difference => ModelChange.Describe((difference.CompareData ?? difference.BaseData)?.Identity?.Id, difference.BaseData != null, difference.CompareData != null));

                this.checks.Content(descriptions, Is.EquivalentTo(change.Describe()), $"the diff of the commits before and after \"{change.Description}\"");
            }
        }

        /// <summary>
        /// Verifies the relationships of one element, preferably one that has both outgoing and incoming relationships
        /// </summary>
        /// <param name="change">
        /// The change that was committed
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task VerifyRelationshipsAsync(ModelChange change, Guid commitId)
        {
            var relationships = change.Model.OfType<IRelationship>().ToList();
            var outgoing = relationships.SelectMany(relationship => relationship.Source.Select(elementId => (ElementId: elementId, relationship.Id))).ToLookup(end => end.ElementId, end => end.Id);
            var incoming = relationships.SelectMany(relationship => relationship.Target.Select(elementId => (ElementId: elementId, relationship.Id))).ToLookup(end => end.ElementId, end => end.Id);
            var subject = change.Changed.Concat(change.Model).OrderByDescending(element => outgoing.Contains(element.Id) && incoming.Contains(element.Id)).First();

            (Direction Direction, IEnumerable<Guid> Expected)[] directions =
            [
                (Direction.@out, outgoing[subject.Id]),
                (Direction.@in, incoming[subject.Id]),
                (Direction.both, outgoing[subject.Id].Union(incoming[subject.Id]))
            ];

            foreach (var (direction, expected) in directions)
            {
                if (await this.checks.ReadAllAsync(parameters => this.client.GetRelationshipsByProjectCommitRelatedElementAsync(this.Id, commitId, subject.Id, direction, queryParameters: parameters)) is { } related)
                {
                    this.checks.Content(related.Select(relationship => relationship.Id), Is.EquivalentTo(expected), $"the relationships in direction {direction} of {subject.GetType().Name} {subject.Id} after \"{change.Description}\"");
                }
            }
        }

        /// <summary>
        /// Verifies the root elements, which are the elements that no other element owns
        /// </summary>
        /// <param name="change">
        /// The change that was committed
        /// </param>
        /// <param name="commitId">
        /// The identifier of the commit
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        private async Task VerifyRootsAsync(ModelChange change, Guid commitId)
        {
            if (await this.checks.ReadAllAsync(parameters => this.client.GetRootsByProjectCommitAsync(this.Id, commitId, queryParameters: parameters)) is { } roots)
            {
                var expected = change.Model.Where(element => element.OwningRelationship == null && element is not IRelationship { OwningRelatedElement: not null }).Select(element => element.Id);

                this.checks.Content(roots.Select(root => root.Id), Is.EquivalentTo(expected), $"the root elements after \"{change.Description}\"");
            }
        }

        /// <summary>
        /// Verifies the versions that a commit lists as its changes
        /// </summary>
        /// <param name="description">
        /// The description of the commit
        /// </param>
        /// <param name="versions">
        /// The versions that were read
        /// </param>
        /// <param name="expectedIds">
        /// The identifiers of the data that was sent, deletions included
        /// </param>
        /// <param name="expectedPayloads">
        /// The data that was sent
        /// </param>
        private void VerifyVersions(string description, IReadOnlyList<DataVersion> versions, IReadOnlyCollection<Guid> expectedIds, IReadOnlyCollection<IIdentified> expectedPayloads)
        {
            this.checks.Content(versions.Select(version => version.Identity?.Id), Is.EquivalentTo(expectedIds), $"the identities of the changes after \"{description}\"");
            this.checks.Content(DataComparison.QueryDifferences(expectedPayloads, versions.Select(version => version.Payload).Where(payload => payload != null)), Is.Empty, $"the differences of the changes with what was sent after \"{description}\"");
        }

        /// <summary>
        /// Queries the head of a branch that no commit of this project has moved yet, when that head is a commit of the project
        /// </summary>
        /// <param name="branchId">
        /// The identifier of the branch
        /// </param>
        /// <returns>
        /// The identifier of the head commit, or <c>null</c> when the branch has none
        /// </returns>
        private async Task<Guid?> QueryInitialHeadAsync(Guid branchId)
        {
            if (await this.checks.SucceedsAsync(() => this.client.GetBranchesByProjectAndIdAsync(this.Id, branchId)) is not { Head: { } head })
            {
                return null;
            }

            if (this.models.ContainsKey(head))
            {
                return head;
            }

            if (await this.checks.SucceedsAsync(() => this.client.GetCommitsByProjectAsync(this.Id)) is not { } commits)
            {
                return null;
            }

            var commitIds = commits.Records.Select(commit => commit.Id).ToList();

            this.checks.Content(commitIds, Does.Contain(head), "the head of the new branch among the commits of the project");

            return commitIds.Contains(head) ? head : null;
        }
    }
}
