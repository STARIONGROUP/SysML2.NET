// ------------------------------------------------------------------------------------------------
// <copyright file="SessionTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.Logging;

    using Moq;

    using NUnit.Framework;

    using RichardSzalay.MockHttp;

    using SysML2.NET.Dal;
    using SysML2.NET.PSM;
    using SysML2.NET.REST.Exceptions;
    using SysML2.NET.Serializer.Json;

    [TestFixture]
    public class SessionTestFixture
    {
        private const string JsonMediaType = "application/json";

        private static readonly Guid ProjectId = Guid.Parse("000e9890-6935-43e6-a5d7-5d7cac601f4c");

        private static readonly Guid BranchId = Guid.Parse("c294a463-6c9c-47a8-b592-01252c5ab2a7");

        private static readonly Guid EmptyBranchId = Guid.Parse("5b1c3e7a-2f4d-4c8e-9a6b-1d2e3f4a5b6c");

        private static readonly Guid CommitId = Guid.Parse("6d7ad9fd-6520-4ff2-885b-8c5c129e6c27");

        private static readonly Guid OtherCommitId = Guid.Parse("2f1a0e1c-6b2a-4d5e-9c3f-8a7b6d5e4c3b");

        private static readonly Guid LoopingCommitId = Guid.Parse("9c8b7a6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d");

        private static readonly Guid RootNamespaceId = Guid.Parse("864d5403-c87b-4679-9d3a-b09c7fde1dd9");

        private static readonly Guid FunctionId = Guid.Parse("761f87bf-e06e-55f7-8830-ebcc3f619e2d");

        private static readonly Guid[] RootIds = [RootNamespaceId, FunctionId];

        private static readonly string ElementsUri = $"http://localhost/api/projects/{ProjectId}/commits/";

        private MockHttpMessageHandler mockHttp;

        private Mock<IHttpClientFactory> httpClientFactory;

        private Assembler assembler;

        private Session session;

        [SetUp]
        public void SetUp()
        {
            this.mockHttp = new MockHttpMessageHandler();
            this.httpClientFactory = new Mock<IHttpClientFactory>();
            this.httpClientFactory.Setup(factory => factory.CreateClient(nameof(Session))).Returns(() => this.mockHttp.ToHttpClient());

            this.assembler = new Assembler();
            this.session = new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), this.assembler);
        }

        [TearDown]
        public void TearDown()
        {
            this.mockHttp.Dispose();
        }

        [Test]
        public void VerifyConstructor()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new Session(null, new DeSerializer(), new Serializer(), this.assembler), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new Session(this.httpClientFactory.Object, null, new Serializer(), this.assembler), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new Session(this.httpClientFactory.Object, new DeSerializer(), null, this.assembler), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(this.session.Assembler, Is.SameAs(this.assembler));
                Assert.That(this.session.Client, Is.Null);
            }
        }

        [Test]
        public async Task VerifyOpen()
        {
            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.Open(null, CancellationToken.None), Throws.TypeOf<ArgumentNullException>());
                await Assert.ThatAsync(() => this.session.Open(new Uri("api", UriKind.Relative), CancellationToken.None), Throws.TypeOf<ArgumentException>());
            }

            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");

            var projects = await this.session.Open(new Uri("http://localhost/api"), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(projects.Records, Has.Count.EqualTo(0));
                Assert.That(this.session.Client, Is.Not.Null);
            }

            var firstClient = this.session.Client;

            this.mockHttp.Expect(HttpMethod.Get, "http://otherhost/projects").Respond(JsonMediaType, "[]");

            await this.session.Open(new Uri("http://otherhost/"), CancellationToken.None);

            Assert.That(this.session.Client, Is.Not.SameAs(firstClient));

            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(HttpStatusCode.InternalServerError);

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None), Throws.TypeOf<PsmApiException>());
                Assert.That(this.session.Client, Is.Null);
                Assert.That(this.assembler.Cache, Is.Empty);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
            this.httpClientFactory.Verify(factory => factory.CreateClient(nameof(Session)), Times.Exactly(3));
        }

        [Test]
        public async Task VerifyClose()
        {
            this.session.Close();

            Assert.That(this.session.Client, Is.Null);

            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");

            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);

            Assert.That(this.session.Client, Is.Not.Null);

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, ReadPayload("roots.json"));
            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            this.session.Close();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.Client, Is.Null);
                Assert.That(this.session.CurrentCommit, Is.Null);
                Assert.That(this.assembler.Cache, Is.Empty);
            }

            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, ReadPayload("roots.json"));

            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyLoadCommit()
        {
            await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("closed"));

            using var roots = JsonDocument.Parse(ReadPayload("roots.json"));
            var namespaceElement = roots.RootElement[0].GetRawText();
            var functionElement = roots.RootElement[1].GetRawText();

            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").WithExactQueryString(string.Empty)
                .Respond(HttpStatusCode.OK, [new KeyValuePair<string, string>("Link", $"<{ElementsUri}{CommitId}/elements?page[after]=second>; rel=\"next\"")], JsonMediaType, $"[{namespaceElement}]");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").WithExactQueryString("page[after]=second").Respond(JsonMediaType, $"[{functionElement}]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
            }

            var function = this.assembler.Cache[FunctionId].Value;

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            Assert.That(this.assembler.Cache[FunctionId].Value, Is.SameAs(function));

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").WithQueryString("baseCommitId", CommitId.ToString()).Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, $"[{functionElement}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo([FunctionId]));
                Assert.That(this.assembler.Cache[FunctionId].Value, Is.SameAs(function));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
            }

            var repeatingLink = new KeyValuePair<string, string>("Link", $"<{ElementsUri}{LoopingCommitId}/elements?page[after]=again>; rel=\"next\"");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{LoopingCommitId}/diff").Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.When(HttpMethod.Get, $"{ElementsUri}{LoopingCommitId}/elements").Respond(HttpStatusCode.OK, [repeatingLink], JsonMediaType, "[]");

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, LoopingCommitId, CancellationToken.None), Throws.TypeOf<RepeatedPageCursorException>());
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
            }

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/diff").Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(_ =>
            {
                this.session.Close();
                return JsonResponse(ReadPayload("roots.json"));
            });

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache, Is.Empty);
                Assert.That(this.session.CurrentCommit, Is.Null);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyLoadBranchHead()
        {
            await Assert.ThatAsync(() => this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("closed"));

            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);

            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}").Respond(JsonMediaType, ReadPayload("branch.json"));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, ReadPayload("roots.json"));
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}").Respond(JsonMediaType, ReadPayload("branch.json"));

            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);
            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
            }

            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{EmptyBranchId}")
                .Respond(JsonMediaType, $"{{\"@id\":\"{EmptyBranchId}\",\"@type\":\"Branch\",\"created\":\"2023-03-13T17:53:50.188295-04:00\",\"head\":null,\"name\":\"empty\",\"owningProject\":{{\"@id\":\"{ProjectId}\"}},\"referencedCommit\":null}}");

            await this.session.LoadBranchHead(ProjectId, EmptyBranchId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, EmptyBranchId)));
                Assert.That(this.assembler.Cache, Is.Empty);
                Assert.That(this.session.CurrentCommit, Is.Null);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithCachedBranchHead_DetachesWithoutReloading()
        {
            Assert.That(this.session.CurrentBranch, Is.Null);
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}")
                .Respond(JsonMediaType, ReadPayload("branch.json"));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, ReadPayload("roots.json"));
            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
            }

            var canonical = this.assembler.Cache[RootNamespaceId].Value;
            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentBranch, Is.Null);
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value, Is.SameAs(canonical));
            }
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithCancellation_PreservesBranch()
        {
            await this.OpenLoadedBranchAsync();
            using var cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync();
            await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, CommitId, cancelled.Token), Throws.InstanceOf<OperationCanceledException>());
            Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadBranchHead_WithFailedRequest_PreservesBranch()
        {
            await this.OpenLoadedBranchAsync();
            var missingBranch = Guid.NewGuid();
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{missingBranch}")
                .Respond(HttpStatusCode.ServiceUnavailable);
            await Assert.ThatAsync(() => this.session.LoadBranchHead(ProjectId, missingBranch, CancellationToken.None), Throws.TypeOf<PsmApiException>());
            Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task Open_WhenReopeningFails_ClearsBranch()
        {
            await this.OpenLoadedBranchAsync();
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(HttpStatusCode.ServiceUnavailable);
            await Assert.ThatAsync(() => this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None), Throws.TypeOf<PsmApiException>());
            Assert.That(this.session.CurrentBranch, Is.Null);
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadBranchHead_WithRetiredResponse_DoesNotLoadModel()
        {
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}")
                .Respond(async _ =>
                {
                    this.session.Close();
                    await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
                    return JsonResponse(ReadPayload("branch.json"));
                });
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.Client, Is.Not.Null);
                Assert.That(this.session.CurrentBranch, Is.Null);
                Assert.That(this.session.CurrentCommit, Is.Null);
                Assert.That(this.assembler.Cache, Is.Empty);
            }
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadBranchHead_WithPagedDifferences_MatchesFullLoadAndPreservesIdentity()
        {
            await this.OpenLoadedBranchAsync();
            var original = this.assembler.Cache[RootNamespaceId].Value;
            var addedId = Guid.NewGuid();
            var updated = Element(RootNamespaceId, "updated");
            var added = Element(addedId, "added");
            var diffUri = $"{ElementsUri}{OtherCommitId}/diff";
            var update = Difference(Version(RootNamespaceId, Element(RootNamespaceId, "initial")), Version(RootNamespaceId, updated));
            var next = new KeyValuePair<string, string>("Link", $"<{diffUri}?page%5Bafter%5D=second>; rel=\"next\"");
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}")
                .Respond(JsonMediaType, ReadPayload("branch.json").Replace(CommitId.ToString(), OtherCommitId.ToString(), StringComparison.OrdinalIgnoreCase));
            this.mockHttp.Expect(HttpMethod.Get, diffUri).WithExactQueryString($"baseCommitId={CommitId}")
                .Respond(HttpStatusCode.OK, [next], JsonMediaType, $"[{update}]");
            this.mockHttp.Expect(HttpMethod.Get, diffUri).WithQueryString("baseCommitId", CommitId.ToString()).WithQueryString("page[after]", "second")
                .Respond(JsonMediaType, $"[{Difference("null", Version(addedId, added))},{Difference(Version(FunctionId, "null"), "null")}]");

            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);

            var full = new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), new Assembler());
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await full.Open(new Uri("http://localhost/api/"), CancellationToken.None);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, $"[{updated},{added}]");
            await full.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.session.CurrentCommit, Is.EqualTo(full.CurrentCommit));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(full.Assembler.Cache.Keys));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value, Is.SameAs(original));
                Assert.That(original.DeclaredName, Is.EqualTo(full.Assembler.Cache[RootNamespaceId].Value.DeclaredName));
                Assert.That(this.assembler.Cache[addedId].Value.DeclaredName, Is.EqualTo("added"));
                Assert.That(this.assembler.Cache.ContainsKey(FunctionId), Is.False);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithDeletedSubtree_RemovesEveryDeletedIdentity()
        {
            var membership = Guid.NewGuid();
            var child = Guid.NewGuid();
            var root = $$$"""{"@type":"Namespace","@id":"{{{RootNamespaceId}}}","ownedRelationship":[{"@id":"{{{membership}}}"}]}""";
            var link = $$$"""
                {"@type":"OwningMembership","@id":"{{{membership}}}","owningRelatedElement":{"@id":"{{{RootNamespaceId}}}"},
                 "ownedRelatedElement":[{"@id":"{{{child}}}"}]}
                """;
            var member = $$$"""{"@type":"Package","@id":"{{{child}}}","owningRelationship":{"@id":"{{{membership}}}"}}""";
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{root},{link},{member}]");
            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);
            var owner = this.assembler.Cache[RootNamespaceId].Value;
            Assert.That(owner.OwnedRelationship, Has.Count.EqualTo(1));
            var detached = Difference(Version(RootNamespaceId, root), Version(RootNamespaceId, Element(RootNamespaceId, "retained")));
            var removedLink = Difference(Version(membership, link), "null");
            var removedChild = Difference(Version(child, member), "null");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(JsonMediaType, $"[{detached},{removedLink},{removedChild}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo([RootNamespaceId]));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value, Is.SameAs(owner));
                Assert.That(owner.OwnedRelationship, Is.Empty);
                Assert.That(this.session.CurrentBranch, Is.Null);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithAnotherProject_ReplacesTheModelWithoutDiff()
        {
            await this.OpenLoadedBranchAsync();
            var project = Guid.NewGuid();
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{project}/commits/{CommitId}/elements").Respond(JsonMediaType, "[]");

            await this.session.LoadCommit(project, CommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((project, CommitId)));
                Assert.That(this.session.CurrentBranch, Is.Null);
                Assert.That(this.assembler.Cache, Is.Empty);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithUnusableDiff_ReloadsWithoutApplyingPartialChanges()
        {
            await this.OpenLoadedBranchAsync();
            var original = this.assembler.Cache[RootNamespaceId].Value;
            var bad = Difference("null", Version(Guid.NewGuid(), "null"));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(JsonMediaType, $"[{bad}]");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(HttpStatusCode.ServiceUnavailable);
            await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None), Throws.TypeOf<PsmApiException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value, Is.SameAs(original));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithDifferentBranchAtTheSameHead_RequiresCatchUpWithoutReadingChanges()
        {
            await this.OpenLoadedBranchAsync();
            var otherBranch = Guid.NewGuid();
            var result = await this.session.ApplyCommit(ProjectId, otherBranch, OtherCommitId, [CommitId], CancellationToken.None);
            var duplicate = await this.session.ApplyCommit(ProjectId, otherBranch, CommitId, [], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.EqualTo(CommitApplication.CatchUpRequired));
                Assert.That(duplicate, Is.EqualTo(CommitApplication.CatchUpRequired));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);
            var detached = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);
            Assert.That(detached, Is.EqualTo(CommitApplication.CatchUpRequired));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithDuplicateOrMissingParents_LeavesTheModelUntouched()
        {
            await this.OpenLoadedBranchAsync();
            var original = this.assembler.Cache[RootNamespaceId].Value;
            var duplicate = await this.session.ApplyCommit(ProjectId, BranchId, CommitId, [], CancellationToken.None);
            var gap = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [Guid.NewGuid()], CancellationToken.None);
            var merge = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId, Guid.NewGuid()], CancellationToken.None);
            var initial = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(duplicate, Is.EqualTo(CommitApplication.AlreadyApplied));
                Assert.That(gap, Is.EqualTo(CommitApplication.CatchUpRequired));
                Assert.That(merge, Is.EqualTo(CommitApplication.CatchUpRequired));
                Assert.That(initial, Is.EqualTo(CommitApplication.CatchUpRequired));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value, Is.SameAs(original));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithPagedSuccessors_AdvancesTheNativeCacheOnce()
        {
            await this.OpenLoadedBranchAsync();
            var original = this.assembler.Cache[RootNamespaceId].Value;
            var changesUri = $"{ElementsUri}{OtherCommitId}/changes";
            var next = new KeyValuePair<string, string>("Link", $"<{changesUri}?page%5Bafter%5D=last>; rel=\"next\"");
            this.mockHttp.Expect(HttpMethod.Get, changesUri).WithExactQueryString(string.Empty)
                .Respond(HttpStatusCode.OK, [next], JsonMediaType, $"[{Version(RootNamespaceId, Element(RootNamespaceId, "changed"))}]");
            this.mockHttp.Expect(HttpMethod.Get, changesUri).WithQueryString("page[after]", "last").Respond(JsonMediaType, $"[{Version(FunctionId, "null")}]");

            var result = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);
            var duplicate = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);
            var previous = await this.session.ApplyCommit(ProjectId, BranchId, CommitId, [], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.EqualTo(CommitApplication.Applied));
                Assert.That(duplicate, Is.EqualTo(CommitApplication.AlreadyApplied));
                Assert.That(previous, Is.EqualTo(CommitApplication.AlreadyApplied));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo([RootNamespaceId]));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value, Is.SameAs(original));
                Assert.That(original.DeclaredName, Is.EqualTo("changed"));
            }

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);
            Assert.That(this.session.CurrentBranch, Is.Null);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/diff").WithQueryString("baseCommitId", OtherCommitId.ToString())
                .Respond(JsonMediaType, $"[{Difference("null", Version(RootNamespaceId, Element(RootNamespaceId, "restored")))}]");
            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);
            Assert.That(original.DeclaredName, Is.EqualTo("restored"));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithEmptyBranch_AcceptsOnlyAnInitialCommit()
        {
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{EmptyBranchId}")
                .Respond(JsonMediaType, $$$"""{"@type":"Branch","@id":"{{{EmptyBranchId}}}","head":null}""");
            await this.session.LoadBranchHead(ProjectId, EmptyBranchId, CancellationToken.None);
            var gap = await this.session.ApplyCommit(ProjectId, EmptyBranchId, OtherCommitId, [CommitId], CancellationToken.None);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/changes").Respond(JsonMediaType, $"[{Version(RootNamespaceId, Element(RootNamespaceId, "initial"))}]");
            var applied = await this.session.ApplyCommit(ProjectId, EmptyBranchId, CommitId, [], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(gap, Is.EqualTo(CommitApplication.CatchUpRequired));
                Assert.That(applied, Is.EqualTo(CommitApplication.Applied));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, EmptyBranchId)));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value.DeclaredName, Is.EqualTo("initial"));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithInvalidTarget_RejectsBeforeRetrieval()
        {
            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, CommitId, [], CancellationToken.None), Throws.TypeOf<InvalidOperationException>());
            await this.OpenLoadedBranchAsync();
            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, null, CancellationToken.None), Throws.TypeOf<ArgumentNullException>());
            await Assert.ThatAsync(() => this.session.ApplyCommit(Guid.Empty, BranchId, OtherCommitId, [], CancellationToken.None), Throws.TypeOf<ArgumentException>());
            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, Guid.Empty, OtherCommitId, [], CancellationToken.None), Throws.TypeOf<ArgumentException>());
            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, Guid.Empty, [], CancellationToken.None), Throws.TypeOf<ArgumentException>());
            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [Guid.Empty], CancellationToken.None), Throws.TypeOf<ArgumentException>());
            await Assert.ThatAsync(() => this.session.ApplyCommit(Guid.NewGuid(), BranchId, OtherCommitId, [CommitId], CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithFailedLastPage_RetainsTheHeadAndAllowsRetry()
        {
            await this.OpenLoadedBranchAsync();
            var uri = $"{ElementsUri}{OtherCommitId}/changes";
            var first = $"[{Version(FunctionId, "null")}]";
            var link = new KeyValuePair<string, string>("Link", $"<{uri}?page%5Bafter%5D=last>; rel=\"next\"");
            this.mockHttp.Expect(HttpMethod.Get, uri).Respond(HttpStatusCode.OK, [link], JsonMediaType, first);
            this.mockHttp.Expect(HttpMethod.Get, uri).WithQueryString("page[after]", "last").Respond(HttpStatusCode.ServiceUnavailable);
            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None), Throws.TypeOf<PsmApiException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            this.mockHttp.Expect(HttpMethod.Get, uri).Respond(JsonMediaType, first);
            var retry = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(retry, Is.EqualTo(CommitApplication.Applied));
                Assert.That(this.assembler.Cache.ContainsKey(FunctionId), Is.False);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithInvalidBatch_DoesNotAdvanceOrConsumeTheCommit()
        {
            await this.OpenLoadedBranchAsync();
            var uri = $"{ElementsUri}{OtherCommitId}/changes";
            var deletion = Version(FunctionId, "null");
            this.mockHttp.Expect(HttpMethod.Get, uri).Respond(JsonMediaType, $"[{deletion},{deletion}]");
            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None), Throws.TypeOf<ArgumentException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            this.mockHttp.Expect(HttpMethod.Get, uri).Respond(JsonMediaType, $"[{deletion}]");
            var retry = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);
            Assert.That(retry, Is.EqualTo(CommitApplication.Applied));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithRetiredResponse_DoesNotAdvanceTheReopenedSession()
        {
            await this.OpenLoadedBranchAsync();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/changes").Respond(async _ =>
            {
                this.session.Close();
                await this.OpenLoadedBranchAsync();
                return JsonResponse($"[{Version(FunctionId, "null")}]");
            });

            var result = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.EqualTo(CommitApplication.Stale));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithCancelledDiff_DoesNotAttemptAFullLoad()
        {
            await this.OpenLoadedBranchAsync();
            using var cancellation = new CancellationTokenSource();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(async _ =>
            {
                await cancellation.CancelAsync();
                return JsonResponse("[]");
            });

            await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, OtherCommitId, cancellation.Token), Throws.InstanceOf<OperationCanceledException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithRetiredDiff_DoesNotFallbackOnTheNewConnection()
        {
            await this.OpenLoadedBranchAsync();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(async _ =>
            {
                this.session.Close();
                await this.OpenLoadedBranchAsync();
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            });

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithDuplicateDiffIdentities_ReloadsTheCompleteTarget()
        {
            var logger = this.UseSessionLogger();
            await this.OpenLoadedBranchAsync();
            var removal = Difference(Version(FunctionId, "null"), "null");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(JsonMediaType, $"[{removal},{removal}]");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, $"[{Element(RootNamespaceId, "target")}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo([RootNamespaceId]));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value.DeclaredName, Is.EqualTo("target"));
            }

            VerifyFallbackWarning<ArgumentException>(logger);
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithMismatchedDiffIdentities_ReloadsTheCompleteTarget()
        {
            var logger = this.UseSessionLogger();
            await this.OpenLoadedBranchAsync();
            var otherId = Guid.NewGuid();
            var mismatch = Difference(Version(RootNamespaceId, Element(RootNamespaceId, "base")), Version(otherId, Element(otherId, "wrong")));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(JsonMediaType, $"[{mismatch}]");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, $"[{Element(RootNamespaceId, "reloaded")}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo([RootNamespaceId]));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value.DeclaredName, Is.EqualTo("reloaded"));
            }

            logger.Verify(log => log.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), null,
                It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithFailedDiff_LogsTheRequestFailureBeforeReloading()
        {
            var logger = this.UseSessionLogger();
            await this.OpenLoadedBranchAsync();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(HttpStatusCode.ServiceUnavailable);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, "[]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            VerifyFallbackWarning<PsmApiException>(logger);
            Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithRepeatedDiffCursor_ReloadsAllElements()
        {
            var logger = this.UseSessionLogger();
            await this.OpenLoadedBranchAsync();
            using var roots = JsonDocument.Parse(ReadPayload("roots.json"));
            var functionElement = roots.RootElement[1].GetRawText();
            var diffUri = $"{ElementsUri}{OtherCommitId}/diff";
            var next = new KeyValuePair<string, string>("Link", $"<{diffUri}?page[after]=again>; rel=\"next\"");
            this.mockHttp.Expect(HttpMethod.Get, diffUri).WithExactQueryString($"baseCommitId={CommitId}")
                .Respond(HttpStatusCode.OK, [next], JsonMediaType, "[]");
            this.mockHttp.Expect(HttpMethod.Get, diffUri).WithQueryString("baseCommitId", CommitId.ToString()).WithQueryString("page[after]", "again")
                .Respond(HttpStatusCode.OK, [next], JsonMediaType, "[]");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements")
                .Respond(JsonMediaType, $"[{Element(RootNamespaceId, "reloaded")},{functionElement}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
                Assert.That(this.assembler.Cache[RootNamespaceId].Value.DeclaredName, Is.EqualTo("reloaded"));
            }

            VerifyFallbackWarning<RepeatedPageCursorException>(logger);
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithCancelledRetrieval_PreservesTheLoadedBranch()
        {
            await this.OpenLoadedBranchAsync();
            using var cancellation = new CancellationTokenSource();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/changes").Respond(async _ =>
            {
                await cancellation.CancelAsync();
                return JsonResponse($"[{Version(FunctionId, "null")}]");
            });

            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], cancellation.Token),
                Throws.InstanceOf<OperationCanceledException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_AndDiffNavigation_ResumeOnTheCallersScheduler()
        {
            var assembler = this.UseMockAssembler();
            var observed = new List<TaskScheduler>();
            assembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>()))
                .Callback<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>(versions =>
                {
                    observed.Add(TaskScheduler.Current);
                    this.assembler.Synchronize(versions);
                });
            await this.OpenLoadedBranchAsync();
            var schedulers = new ConcurrentExclusiveSchedulerPair();
            var caller = new TaskFactory(schedulers.ExclusiveScheduler);
            var changes = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/changes").Respond(_ => changes.Task);
            var applying = await caller.StartNew(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None));
            changes.SetResult(JsonResponse($"[{Version(FunctionId, "null")}]"));
            Assert.That(await applying, Is.EqualTo(CommitApplication.Applied));

            var diff = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/diff").Respond(_ => diff.Task);
            var navigating = await caller.StartNew(() => this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None));
            diff.SetResult(JsonResponse("[]"));
            await navigating;
            schedulers.Complete();
            await schedulers.Completion;

            Assert.That(observed, Is.EqualTo<TaskScheduler[]>([schedulers.ExclusiveScheduler, schedulers.ExclusiveScheduler]));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithAssemblerRejection_PreservesTheRevisionRegardlessOfParameterName()
        {
            var assembler = this.UseMockAssembler();
            assembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>()))
                .Throws(new ArgumentException("Invalid change", "batch"));
            await this.OpenLoadedBranchAsync();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/changes").Respond(JsonMediaType, $"[{Version(FunctionId, "null")}]");

            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None), Throws.TypeOf<ArgumentException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, BranchId)));
                Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithInterruptedAssembly_InvalidatesTheCachedRevision()
        {
            var assembler = this.UseMockAssembler();
            assembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>()))
                .Callback<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>(versions =>
                {
                    this.assembler.Synchronize(versions);
                    throw new InvalidOperationException("Interrupted assembly");
                });
            await this.OpenLoadedBranchAsync();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/changes").Respond(JsonMediaType, $"[{Version(FunctionId, "null")}]");

            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo("Interrupted assembly"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.Null);
                Assert.That(this.session.CurrentBranch, Is.Null);
                Assert.That(this.assembler.Cache.ContainsKey(FunctionId), Is.False);
            }

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, ReadPayload("roots.json"));
            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);
            Assert.That(this.assembler.Cache.Keys, Is.EquivalentTo(RootIds));
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        private static string Difference(string before, string after) => $$$"""{"@type":"DataDifference","baseData":{{{before}}},"compareData":{{{after}}}}""";

        private static string Element(Guid id, string name) => $$$"""{"@type":"Namespace","@id":"{{{id}}}","elementId":"{{{id}}}","declaredName":"{{{name}}}"}""";

        private static string Version(Guid id, string payload) =>
            $$$"""{"@type":"DataVersion","@id":"{{{Guid.NewGuid()}}}","identity":{"@type":"DataIdentity","@id":"{{{id}}}"},"payload":{{{payload}}}}""";

        private static void VerifyFallbackWarning<TException>(Mock<ILogger> logger) where TException : Exception
        {
            logger.Verify(log => log.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.Is<Exception>(exception => exception is TException),
                It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
        }

        private Mock<IAssembler> UseMockAssembler()
        {
            var assembler = new Mock<IAssembler>(MockBehavior.Strict);
            assembler.SetupGet(target => target.Cache).Returns(this.assembler.Cache);
            assembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.Core.DTO.Root.Elements.IElement>>(), It.IsAny<IEnumerable<Guid>>()))
                .Callback<IEnumerable<SysML2.NET.Core.DTO.Root.Elements.IElement>, IEnumerable<Guid>>(this.assembler.Synchronize);
            this.session = new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), assembler.Object);
            return assembler;
        }

        private Mock<ILogger> UseSessionLogger()
        {
            var logger = new Mock<ILogger>();
            logger.Setup(log => log.IsEnabled(LogLevel.Warning)).Returns(true);
            var factory = new Mock<ILoggerFactory>();
            factory.Setup(source => source.CreateLogger(It.IsAny<string>())).Returns(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
            factory.Setup(source => source.CreateLogger(typeof(Session).FullName)).Returns(logger.Object);
            this.session = new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), this.assembler, factory.Object);
            return logger;
        }

        private async Task OpenLoadedBranchAsync()
        {
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}")
                .Respond(JsonMediaType, ReadPayload("branch.json"));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, ReadPayload("roots.json"));
            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);
        }

        private static HttpResponseMessage JsonResponse(string content)
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, JsonMediaType) };
        }

        private static string ReadPayload(string fileName)
        {
            return File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Data", fileName));
        }
    }
}
