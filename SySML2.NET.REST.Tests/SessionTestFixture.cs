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

        private static readonly Guid LibraryProjectId = Guid.Parse("3b6f2c1e-8a4d-4f7b-9e2c-5d1a0b9c8e7f");

        private static readonly Guid LibraryCommitId = Guid.Parse("4c7a3d2f-9b5e-4a8c-8f3d-6e2b1c0d9f8a");

        private static readonly Guid KernelProjectId = Guid.Parse("5d8b4e3a-ac6f-4b9d-9a4e-7f3c2d1e0a9b");

        private static readonly Guid KernelCommitId = Guid.Parse("6e9c5f4b-bd7a-4cae-8b5f-8a4d3e2f1bac");

        private static readonly Guid MassValueId = Guid.Parse("7fad6a5c-ce8b-4dbf-9c6a-9b5e4f3a2cbd");

        private static readonly Guid LengthValueId = Guid.Parse("80be7b6d-df9c-4ec0-8d7b-ac6f5a4b3dce");

        private static readonly Guid KernelBaseId = Guid.Parse("91cf8c7e-e0ad-4fd1-9e8c-bd7a6b5c4edf");

        private static readonly Guid FirstDependencyId = Guid.Parse("a2d09d8f-f1be-40e2-8f9d-ce8b7c6d5fe0");

        private static readonly Guid SecondDependencyId = Guid.Parse("b3e1ae90-02cf-41f3-90ae-df9c8d7e60f1");

        private static readonly Guid UsedDependencyId = Guid.Parse("c4f2bfa1-13d0-4204-a1bf-e0ad9e8f7102");

        private MockHttpMessageHandler mockHttp;

        private MockedRequest unexpectedQuery;

        private Mock<IHttpClientFactory> httpClientFactory;

        private Assembler assembler;

        private Session session;

        [SetUp]
        public void SetUp()
        {
            this.mockHttp = new MockHttpMessageHandler();
            this.unexpectedQuery = this.mockHttp.When(HttpMethod.Post, "http://localhost/api/projects/*/query-results").Respond(JsonMediaType, "[]");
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

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").WithExactQueryString("excludeUsed=true")
                .Respond(HttpStatusCode.OK, [new KeyValuePair<string, string>("Link", $"<{ElementsUri}{CommitId}/elements?page[after]=second>; rel=\"next\"")], JsonMediaType, $"[{namespaceElement}]");
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").WithExactQueryString("excludeUsed=true&page[after]=second").Respond(JsonMediaType, $"[{functionElement}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).Respond(JsonMediaType, "[]");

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
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).Respond(JsonMediaType, "[]");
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
            var useMockAssembler = this.UseMockAssembler();
            var observed = new List<TaskScheduler>();
            useMockAssembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>()))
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
            var mockAssembler = this.UseMockAssembler();
            mockAssembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>()))
                .Throws(CreateRejection([]));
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
            var mockAssembler = this.UseMockAssembler();
            mockAssembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.PIM.DTO.DataVersion>>()))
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

        [Test]
        public async Task LoadCommit_WithReferencesIntoAUsedProject_FetchesOncePerCommitAndPinsWhatIsReferenced()
        {
            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").WithQueryString("excludeUsed", "true")
                .Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId, LengthValueId, UsedDependencyId)},{Dependency(SecondDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).WithPartialContent(LengthValueId.ToString())
                .Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")},{Element(LengthValueId, "LengthValue")},{Dependency(UsedDependencyId, MassValueId)}]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            var firstDependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;
            var secondDependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[SecondDependencyId].Value;
            this.assembler.UsedElements.TryGetElement(LibraryCommitId, MassValueId, out var massValue);
            this.assembler.UsedElements.TryGetElement(LibraryCommitId, LengthValueId, out var lengthValue);
            this.assembler.UsedElements.TryGetElement(LibraryCommitId, UsedDependencyId, out var usedDependency);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstDependency.Supplier, Is.EqualTo([massValue, lengthValue, usedDependency]));
                Assert.That(secondDependency.Supplier, Is.EqualTo([massValue]));
                Assert.That(((SysML2.NET.Core.POCO.Root.Dependencies.Dependency)usedDependency).Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.Cache.ContainsKey(MassValueId), Is.False);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, LengthValueId), Is.True);
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            Assert.That(this.assembler.UsedElements.QueryUnpinned(), Has.Count.EqualTo(0));

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstDependency.Supplier, Is.EqualTo([massValue]));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);
                Assert.That(this.assembler.UsedElements.QueryUnpinned(), Is.EquivalentTo([(LibraryCommitId, LengthValueId), (LibraryCommitId, UsedDependencyId)]));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            this.session.Close();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(0));
                Assert.That(this.assembler.UsedCommitIds, Has.Count.EqualTo(0));
            }
        }

        [Test]
        public async Task LoadCommit_WithTransitiveCyclicAndDuplicateUsages_ReadsOnlyTheLevelsStillNeeded()
        {
            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId, KernelBaseId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage")
                .Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)},{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(KernelBaseId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent("ProjectUsage")
                .Respond(JsonMediaType, $"[{Usage(KernelProjectId, KernelCommitId)},{Usage(ProjectId, CommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(KernelProjectId, KernelCommitId)).WithPartialContent(KernelBaseId.ToString()).Respond(JsonMediaType, $"[{Element(KernelBaseId, "Base")}]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            var dependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedCommitIds, Is.EqualTo([LibraryCommitId, KernelCommitId]));
                Assert.That(dependency.Supplier, Has.Count.EqualTo(2));
                Assert.That(dependency.Supplier[0].DeclaredName, Is.EqualTo("MassValue"));
                Assert.That(dependency.Supplier[1].DeclaredName, Is.EqualTo("Base"));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ApplyCommit_WithChangedProjectUsage_RebindsTheUnchangedReferencingElement()
        {
            var newerLibraryCommitId = Guid.NewGuid();

            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}").Respond(JsonMediaType, ReadPayload("branch.json"));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "older")}]");

            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);

            var dependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;

            Assert.That(dependency.Supplier[0].DeclaredName, Is.EqualTo("older"));

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/changes").Respond(JsonMediaType, $"[{Version(Guid.NewGuid(), Usage(LibraryProjectId, newerLibraryCommitId))}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, newerLibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, newerLibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "newer")}]");

            var application = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(application, Is.EqualTo(CommitApplication.Applied));
                Assert.That(this.assembler.Cache[FirstDependencyId].Value, Is.SameAs(dependency));
                Assert.That(dependency.Supplier, Has.Count.EqualTo(1));
                Assert.That(dependency.Supplier[0].DeclaredName, Is.EqualTo("newer"));
                Assert.That(this.assembler.UsedCommitIds, Is.EqualTo([newerLibraryCommitId]));
                Assert.That(this.assembler.UsedElements.IsPinned(newerLibraryCommitId, MassValueId), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.False);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithUnsupportedQueries_FallsBackToSingleRequests()
        {
            this.mockHttp.Dispose();
            this.mockHttp = new MockHttpMessageHandler(BackendDefinitionBehavior.Always);

            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId, LengthValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).Respond(HttpStatusCode.MethodNotAllowed);
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).Respond(HttpStatusCode.NotImplemented);

            MockedRequest[] singleRequests =
            [
                this.mockHttp.When(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements/{MassValueId}/projectUsage").Respond(JsonMediaType, Usage(LibraryProjectId, LibraryCommitId)),
                this.mockHttp.When(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements/{LengthValueId}/projectUsage").Respond(HttpStatusCode.NotFound),
                this.mockHttp.When(HttpMethod.Get, $"http://localhost/api/projects/{LibraryProjectId}/commits/{LibraryCommitId}/elements/{MassValueId}").WithQueryString("excludeUsed", "true")
                    .Respond(JsonMediaType, Element(MassValueId, "MassValue")),
                this.mockHttp.When(HttpMethod.Get, $"http://localhost/api/projects/{LibraryProjectId}/commits/{LibraryCommitId}/elements/{LengthValueId}").WithQueryString("excludeUsed", "true")
                    .Respond(JsonMediaType, Element(LengthValueId, "LengthValue"))
            ];

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            var dependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Supplier[0].DeclaredName, Is.EqualTo("MassValue"));
                Assert.That(dependency.Supplier[1].DeclaredName, Is.EqualTo("LengthValue"));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
                Assert.That(Array.ConvertAll(singleRequests, this.mockHttp.GetMatchCount), Is.EqualTo([1, 1, 1, 1]));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithFailedResolution_PropagatesItWithoutFallbackAndKeepsTheLoadedModel()
        {
            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).Respond(HttpStatusCode.Unauthorized);

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None),
                    Throws.TypeOf<PsmApiException>().With.Property(nameof(PsmApiException.StatusCode)).EqualTo(HttpStatusCode.Unauthorized));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
                Assert.That(this.assembler.Cache.ContainsKey(FirstDependencyId), Is.True);
            }

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).Respond(HttpStatusCode.TooManyRequests);

            await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None),
                Throws.TypeOf<PsmApiException>().With.Property(nameof(PsmApiException.StatusCode)).EqualTo(HttpStatusCode.TooManyRequests));

            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).Respond(HttpStatusCode.BadRequest);

            await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None),
                Throws.TypeOf<PsmApiException>().With.Property(nameof(PsmApiException.StatusCode)).EqualTo(HttpStatusCode.BadRequest));

            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(HttpStatusCode.BadRequest);

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None),
                    Throws.TypeOf<PsmApiException>().With.Property(nameof(PsmApiException.StatusCode)).EqualTo(HttpStatusCode.BadRequest));
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(0));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithInterruptedResolution_ResumesOnSameCommitReloadWithoutRetryingMissingElements()
        {
            var danglingId = Guid.NewGuid();

            await this.OpenAsync();

            using var cancellation = new CancellationTokenSource();
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId, danglingId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(_ =>
            {
                cancellation.Cancel();
                return JsonResponse("[]");
            });

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, CommitId, cancellation.Token), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, CommitId)));
            }

            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(HttpStatusCode.ServiceUnavailable);

            await Assert.ThatAsync(() => this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None),
                Throws.TypeOf<PsmApiException>().With.Property(nameof(PsmApiException.StatusCode)).EqualTo(HttpStatusCode.ServiceUnavailable));

            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, "[]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            var dependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Supplier[0].DeclaredName, Is.EqualTo("MassValue"));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(dependency, "supplier", danglingId)]));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(1));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }
        }

        [Test]
        public async Task ApplyCommit_WithInterruptedResolution_ResumesItWhenAppliedAgain()
        {
            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}").Respond(JsonMediaType, ReadPayload("branch.json"));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, "[]");

            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/changes").Respond(JsonMediaType, $"[{Version(FirstDependencyId, Dependency(FirstDependencyId, MassValueId))}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(HttpStatusCode.BadGateway);

            await Assert.ThatAsync(() => this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None),
                Throws.TypeOf<PsmApiException>().With.Property(nameof(PsmApiException.StatusCode)).EqualTo(HttpStatusCode.BadGateway));

            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")}]");

            var application = await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None);
            var dependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(application, Is.EqualTo(CommitApplication.AlreadyApplied));
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
                Assert.That(dependency.Supplier[0].DeclaredName, Is.EqualTo("MassValue"));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            Assert.That(await this.session.ApplyCommit(ProjectId, BranchId, OtherCommitId, [CommitId], CancellationToken.None), Is.EqualTo(CommitApplication.AlreadyApplied));
            Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
        }

        [Test]
        public async Task LoadCommit_WithProjectUsageChangeInTheDiff_RebindsWithoutAFullLoad()
        {
            var newerLibraryCommitId = Guid.NewGuid();
            var usageId = Guid.NewGuid();

            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "older")}]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            var dependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").WithQueryString("baseCommitId", CommitId.ToString())
                .Respond(JsonMediaType, $"[{Difference(Version(usageId, Usage(LibraryProjectId, LibraryCommitId)), Version(usageId, Usage(LibraryProjectId, newerLibraryCommitId)))}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, newerLibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, newerLibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "newer")}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentCommit, Is.EqualTo((ProjectId, OtherCommitId)));
                Assert.That(this.assembler.Cache[FirstDependencyId].Value, Is.SameAs(dependency));
                Assert.That(dependency.Supplier[0].DeclaredName, Is.EqualTo("newer"));
                Assert.That(this.assembler.UsedCommitIds, Is.EqualTo([newerLibraryCommitId]));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.False);
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadBranchHead_WithEmptyBranchAfterUsedElements_ReleasesThemAndResetsTheUsedCommits()
        {
            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{BranchId}").Respond(JsonMediaType, ReadPayload("branch.json"));
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")}]");

            await this.session.LoadBranchHead(ProjectId, BranchId, CancellationToken.None);

            Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);

            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{ProjectId}/branches/{EmptyBranchId}")
                .Respond(JsonMediaType, $"{{\"@id\":\"{EmptyBranchId}\",\"@type\":\"Branch\",\"created\":\"2023-03-13T17:53:50.188295-04:00\",\"head\":null,\"name\":\"empty\",\"owningProject\":{{\"@id\":\"{ProjectId}\"}},\"referencedCommit\":null}}");

            await this.session.LoadBranchHead(ProjectId, EmptyBranchId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.session.CurrentBranch, Is.EqualTo((ProjectId, EmptyBranchId)));
                Assert.That(this.assembler.Cache, Is.Empty);
                Assert.That(this.assembler.UsedCommitIds, Has.Count.EqualTo(0));
                Assert.That(this.assembler.UsedElements.QueryUnpinned(), Is.EqualTo([(LibraryCommitId, MassValueId)]));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyResolveAsync()
        {
            await Assert.ThatAsync(() => this.session.ResolveAsync(null, CancellationToken.None), Throws.TypeOf<ArgumentNullException>());
            await Assert.ThatAsync(() => this.session.ResolveAsync([UsedDependencyId], CancellationToken.None), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("closed"));

            await this.OpenAsync();

            await Assert.ThatAsync(() => this.session.ResolveAsync([UsedDependencyId], CancellationToken.None), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("no commit"));

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, UsedDependencyId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(UsedDependencyId.ToString())
                .Respond(JsonMediaType, $"[{Dependency(UsedDependencyId, MassValueId, KernelBaseId)}]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            this.assembler.UsedElements.TryGetElement(LibraryCommitId, UsedDependencyId, out var usedElement);
            var usedDependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)usedElement;

            Assert.That(usedDependency.Supplier, Has.Count.EqualTo(0));

            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).WithPartialContent(KernelBaseId.ToString())
                .Respond(HttpStatusCode.BadRequest);

            await Assert.ThatAsync(() => this.session.ResolveAsync([UsedDependencyId], CancellationToken.None),
                Throws.TypeOf<PsmApiException>().With.Property(nameof(PsmApiException.StatusCode)).EqualTo(HttpStatusCode.BadRequest));

            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).WithPartialContent(KernelBaseId.ToString())
                .Respond(JsonMediaType, $"[{Dependency(MassValueId, LengthValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent("ProjectUsage")
                .Respond(JsonMediaType, $"[{Usage(KernelProjectId, KernelCommitId)},{Usage(ProjectId, CommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(KernelProjectId, KernelCommitId)).WithPartialContent(KernelBaseId.ToString()).Respond(JsonMediaType, $"[{Element(KernelBaseId, "Base")}]");

            var resolved = await this.session.ResolveAsync([UsedDependencyId, UsedDependencyId, Guid.NewGuid()], CancellationToken.None);

            this.assembler.UsedElements.TryGetElement(LibraryCommitId, MassValueId, out var massValue);
            this.assembler.UsedElements.TryGetElement(KernelCommitId, KernelBaseId, out var kernelBase);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resolved, Is.EqualTo([usedDependency]));
                Assert.That(usedDependency.Supplier, Is.EqualTo([massValue, kernelBase]));
                Assert.That(((SysML2.NET.Core.POCO.Root.Dependencies.Dependency)massValue).Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.UsedCommitIds, Is.EqualTo([LibraryCommitId]));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, UsedDependencyId), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(KernelCommitId, KernelBaseId), Is.True);
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            Assert.That(await this.session.ResolveAsync([UsedDependencyId], CancellationToken.None), Is.EqualTo([usedDependency]));

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, "[]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, "[]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(usedDependency.Supplier, Is.EqualTo([massValue, kernelBase]));
                Assert.That(this.assembler.UsedElements.QueryUnpinned(), Is.EquivalentTo([(LibraryCommitId, UsedDependencyId), (LibraryCommitId, MassValueId), (KernelCommitId, KernelBaseId)]));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task LoadCommit_WithMoreReferencedUsedElementsThanTheCapacity_PinsThemAllBeforeEvicting()
        {
            this.assembler = new Assembler(null, 1);
            this.session = new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), this.assembler);
            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId, LengthValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, CommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(MassValueId.ToString()).WithPartialContent(LengthValueId.ToString())
                .Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")},{Element(LengthValueId, "LengthValue")}]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            var dependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[FirstDependencyId].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Supplier, Has.Count.EqualTo(2));
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(2));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, LengthValueId), Is.True);
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/diff").Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{OtherCommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(ProjectId, OtherCommitId)).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(LibraryProjectId, LibraryCommitId)}]");

            await this.session.LoadCommit(ProjectId, OtherCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(1));
                Assert.That(this.assembler.UsedElements.TryGetElement(LibraryCommitId, LengthValueId, out _), Is.False);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/diff").Respond(HttpStatusCode.NotImplemented);
            this.mockHttp.Expect(HttpMethod.Get, $"{ElementsUri}{CommitId}/elements").Respond(JsonMediaType, $"[{Dependency(FirstDependencyId, MassValueId, LengthValueId)}]");
            this.mockHttp.Expect(HttpMethod.Post, UsagesUri(LibraryProjectId, LibraryCommitId)).WithPartialContent(LengthValueId.ToString()).Respond(JsonMediaType, $"[{Element(LengthValueId, "LengthValue")}]");

            await this.session.LoadCommit(ProjectId, CommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Supplier, Has.Count.EqualTo(2));
                Assert.That(dependency.Supplier[1].DeclaredName, Is.EqualTo("LengthValue"));
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(2));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyBrowseAsync()
        {
            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.BrowseAsync(Guid.Empty, LibraryCommitId, CancellationToken.None), Throws.TypeOf<ArgumentException>());
                await Assert.ThatAsync(() => this.session.BrowseAsync(LibraryProjectId, Guid.Empty, CancellationToken.None), Throws.TypeOf<ArgumentException>());
                await Assert.ThatAsync(() => this.session.BrowseAsync(LibraryProjectId, LibraryCommitId, CancellationToken.None), Throws.TypeOf<InvalidOperationException>());
            }

            await this.OpenAsync();

            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{LibraryProjectId}/commits/{LibraryCommitId}/roots").WithQueryString("excludeUsed", "true")
                .Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")}]");

            using var browser = await this.session.BrowseAsync(LibraryProjectId, LibraryCommitId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(browser.UsedProjectId, Is.EqualTo(LibraryProjectId));
                Assert.That(browser.UsedCommitId, Is.EqualTo(LibraryCommitId));
                Assert.That(browser.Roots, Has.Count.EqualTo(1));
                Assert.That(browser.Roots[0].DeclaredName, Is.EqualTo("MassValue"));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MassValueId), Is.True);
                Assert.That(this.session.CurrentCommit, Is.Null);
                Assert.That(this.assembler.Cache, Is.Empty);
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyLoadUsedProjectAsync()
        {
            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => this.session.LoadUsedProjectAsync(Guid.Empty, LibraryCommitId, CancellationToken.None), Throws.TypeOf<ArgumentException>());
                await Assert.ThatAsync(() => this.session.LoadUsedProjectAsync(LibraryProjectId, Guid.Empty, CancellationToken.None), Throws.TypeOf<ArgumentException>());
                await Assert.ThatAsync(() => this.session.LoadUsedProjectAsync(LibraryProjectId, LibraryCommitId, CancellationToken.None), Throws.TypeOf<InvalidOperationException>());
            }

            await this.OpenAsync();

            var membershipId = Guid.NewGuid();
            var membership = $$$"""{"@type":"OwningMembership","@id":"{{{membershipId}}}","elementId":"{{{membershipId}}}","ownedRelatedElement":[{"@id":"{{{UsedDependencyId}}}"}]}""";
            var ownedDependency = $$$"""{"@type":"Dependency","@id":"{{{UsedDependencyId}}}","elementId":"{{{UsedDependencyId}}}","owningRelationship":{"@id":"{{{membershipId}}}"},"supplier":[{"@id":"{{{MassValueId}}}"}]}""";
            this.mockHttp.Expect(HttpMethod.Get, $"http://localhost/api/projects/{LibraryProjectId}/commits/{LibraryCommitId}/elements").WithQueryString("excludeUsed", "true")
                .Respond(JsonMediaType, $"[{Element(MassValueId, "MassValue")},{membership},{ownedDependency}]");

            var browser = await this.session.LoadUsedProjectAsync(LibraryProjectId, LibraryCommitId, CancellationToken.None);

            this.assembler.UsedElements.TryGetElement(LibraryCommitId, UsedDependencyId, out var usedElement);
            this.assembler.UsedElements.TryGetElement(LibraryCommitId, MassValueId, out var massValue);
            this.assembler.UsedElements.TryGetElement(LibraryCommitId, membershipId, out var owningMembership);
            var usedDependency = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)usedElement;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(browser.Roots, Is.EqualTo([massValue, owningMembership]));
                Assert.That(usedDependency.Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.UsedElements.QueryUnpinned(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(3));
            }

            var resolved = await browser.ResolveAsync([UsedDependencyId], CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resolved, Is.EqualTo([usedDependency]));
                Assert.That(usedDependency.Supplier, Is.EqualTo([massValue]));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            browser.Dispose();

            Assert.That(this.assembler.UsedElements.QueryUnpinned(), Is.EquivalentTo([(LibraryCommitId, MassValueId), (LibraryCommitId, membershipId), (LibraryCommitId, UsedDependencyId)]));
        }

        private static string Dependency(Guid id, params Guid[] suppliers) =>
            $$$"""{"@type":"Dependency","@id":"{{{id}}}","elementId":"{{{id}}}","supplier":[{{{string.Join(",", Array.ConvertAll(suppliers, supplier => $$"""{"@id":"{{supplier}}"}"""))}}}]}""";

        private static string Usage(Guid projectId, Guid commitId) =>
            $$$"""{"@type":"ProjectUsage","@id":"{{{Guid.NewGuid()}}}","usedCommit":{"@id":"{{{commitId}}}"},"usedProject":{"@id":"{{{projectId}}}"}}""";

        private async Task OpenAsync()
        {
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
        }

        private static string UsagesUri(Guid projectId, Guid commitId) => $"http://localhost/api/projects/{projectId}/query-results?commitId={commitId}";

        private static string Difference(string before, string after) => $$$"""{"@type":"DataDifference","baseData":{{{before}}},"compareData":{{{after}}}}""";

        private static string Element(Guid id, string name) => $$$"""{"@type":"Namespace","@id":"{{{id}}}","elementId":"{{{id}}}","declaredName":"{{{name}}}"}""";

        private static ArgumentException CreateRejection(IReadOnlyList<Guid> batch) => new($"Invalid change of {batch.Count} elements", nameof(batch));

        private static string Version(Guid id, string payload) =>
            $$$"""{"@type":"DataVersion","@id":"{{{Guid.NewGuid()}}}","identity":{"@type":"DataIdentity","@id":"{{{id}}}"},"payload":{{{payload}}}}""";

        private static void VerifyFallbackWarning<TException>(Mock<ILogger> logger) where TException : Exception
        {
            logger.Verify(log => log.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.Is<Exception>(exception => exception is TException),
                It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
        }

        private Mock<IAssembler> UseMockAssembler()
        {
            var useMockAssembler = new Mock<IAssembler>(MockBehavior.Strict);
            useMockAssembler.SetupGet(target => target.Cache).Returns(this.assembler.Cache);
            useMockAssembler.Setup(target => target.Synchronize(It.IsAny<IEnumerable<SysML2.NET.Core.DTO.Root.Elements.IElement>>(), It.IsAny<IEnumerable<Guid>>()))
                .Callback<IEnumerable<SysML2.NET.Core.DTO.Root.Elements.IElement>, IEnumerable<Guid>>(this.assembler.Synchronize);
            useMockAssembler.Setup(target => target.QueryUnresolvedReferences()).Returns(this.assembler.QueryUnresolvedReferences);
            useMockAssembler.SetupGet(target => target.UsedCommitIds).Returns(() => this.assembler.UsedCommitIds);
            useMockAssembler.Setup(target => target.QueryReferencedUsedElements()).Returns(this.assembler.QueryReferencedUsedElements);
            useMockAssembler.SetupGet(target => target.UsedElements).Returns(this.assembler.UsedElements);
            useMockAssembler.Setup(target => target.ClearUsedElements()).Callback(this.assembler.ClearUsedElements);
            useMockAssembler.Setup(target => target.DeferUsedElementEviction()).Returns(this.assembler.DeferUsedElementEviction);
            useMockAssembler.Setup(target => target.PinReferencedUsedElements(It.IsAny<Guid>())).Callback<Guid>(this.assembler.PinReferencedUsedElements);
            useMockAssembler.Setup(target => target.ReleaseUsedElements(It.IsAny<Guid>())).Returns<Guid>(this.assembler.ReleaseUsedElements);
            useMockAssembler.Setup(target => target.SetUsedCommits(It.IsAny<IEnumerable<Guid>>())).Returns<IEnumerable<Guid>>(this.assembler.SetUsedCommits);
            useMockAssembler.Setup(target => target.SynchronizeUsed(It.IsAny<Guid>(), It.IsAny<IEnumerable<SysML2.NET.Core.DTO.Root.Elements.IElement>>()))
                .Returns<Guid, IEnumerable<SysML2.NET.Core.DTO.Root.Elements.IElement>>(this.assembler.SynchronizeUsed);
            this.session = new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), useMockAssembler.Object);
            return useMockAssembler;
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
