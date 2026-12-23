// ------------------------------------------------------------------------------------------------
// <copyright file="UsedCommitBrowserTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Tests
{
    using System;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using Moq;

    using NUnit.Framework;

    using RichardSzalay.MockHttp;

    using SysML2.NET.Dal;
    using SysML2.NET.Serializer.Json;

    [TestFixture]
    public class UsedCommitBrowserTestFixture
    {
        private const string JsonMediaType = "application/json";

        private static readonly Guid LibraryProjectId = Guid.Parse("3b6f2c1e-8a4d-4f7b-9e2c-5d1a0b9c8e7f");

        private static readonly Guid LibraryCommitId = Guid.Parse("4c7a3d2f-9b5e-4a8c-8f3d-6e2b1c0d9f8a");

        private static readonly Guid KernelProjectId = Guid.Parse("5d8b4e3a-ac6f-4b9d-9a4e-7f3c2d1e0a9b");

        private static readonly Guid KernelCommitId = Guid.Parse("6e9c5f4b-bd7a-4cae-8b5f-8a4d3e2f1bac");

        private static readonly Guid RootId = Guid.Parse("864d5403-c87b-4679-9d3a-b09c7fde1dd9");

        private static readonly Guid MembershipId = Guid.Parse("a2d09d8f-f1be-40e2-8f9d-ce8b7c6d5fe0");

        private static readonly Guid MemberId = Guid.Parse("7fad6a5c-ce8b-4dbf-9c6a-9b5e4f3a2cbd");

        private static readonly Guid KernelBaseId = Guid.Parse("91cf8c7e-e0ad-4fd1-9e8c-bd7a6b5c4edf");

        private static readonly string LibraryRootsUri = $"http://localhost/api/projects/{LibraryProjectId}/commits/{LibraryCommitId}/roots";

        private static readonly string LibraryQueryUri = $"http://localhost/api/projects/{LibraryProjectId}/query-results?commitId={LibraryCommitId}";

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
        public async Task VerifyDispose()
        {
            this.assembler = new Assembler(null, 0);
            this.session = new Session(this.httpClientFactory.Object, new DeSerializer(), new Serializer(), this.assembler);
            await this.OpenAsync();

            var first = await this.BrowseAsync($"[{Element(RootId, "Root")}]");
            var second = await this.BrowseAsync($"[{Element(RootId, "Root")}]");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.IsDisposed, Is.False);
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(1));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, RootId), Is.True);
            }

            first.Dispose();
            first.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.IsDisposed, Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, RootId), Is.True);
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(1));
                await Assert.ThatAsync(() => first.ExpandAsync(RootId, CancellationToken.None), Throws.TypeOf<ObjectDisposedException>());
                await Assert.ThatAsync(() => first.FindByNameAsync("Root", CancellationToken.None), Throws.TypeOf<ObjectDisposedException>());
                await Assert.ThatAsync(() => first.ResolveAsync([RootId], CancellationToken.None), Throws.TypeOf<ObjectDisposedException>());
            }

            second.Dispose();

            Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(0));

            var closed = await this.BrowseAsync($"[{Element(RootId, "Root")}]");

            this.session.Close();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(0));
                await Assert.ThatAsync(() => closed.ExpandAsync(RootId, CancellationToken.None), Throws.TypeOf<InvalidOperationException>());
                await Assert.ThatAsync(() => closed.FindByNameAsync("Root", CancellationToken.None), Throws.TypeOf<InvalidOperationException>());
            }

            await this.OpenAsync();

            var reopened = await this.BrowseAsync($"[{Element(RootId, "Root")}]");

            await Assert.ThatAsync(() => closed.ResolveAsync([RootId], CancellationToken.None), Throws.TypeOf<InvalidOperationException>());

            closed.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(closed.IsDisposed, Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, RootId), Is.True);
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            reopened.Dispose();
            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyExpandAsync()
        {
            await this.OpenAsync();

            using var browser = await this.BrowseAsync($"[{Owner(RootId, "Root", MembershipId)}]");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(browser.Roots, Has.Count.EqualTo(1));
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(1));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.Expect(HttpMethod.Post, LibraryQueryUri).WithPartialContent(MembershipId.ToString()).Respond(JsonMediaType, $"[{Membership(MembershipId, MemberId)}]");
            this.mockHttp.Expect(HttpMethod.Post, LibraryQueryUri).WithPartialContent(MemberId.ToString()).Respond(JsonMediaType, $"[{Element(MemberId, "Member")}]");

            var members = await browser.ExpandAsync(RootId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(members, Has.Count.EqualTo(1));
                Assert.That(members[0].DeclaredName, Is.EqualTo("Member"));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MembershipId), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MemberId), Is.True);
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            var expandedAgain = await browser.ExpandAsync(RootId, CancellationToken.None);
            var leaf = await browser.ExpandAsync(MemberId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(expandedAgain, Has.Count.EqualTo(1));
                Assert.That(expandedAgain[0], Is.SameAs(members[0]));
                Assert.That(leaf, Has.Count.EqualTo(0));
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            var unknownId = Guid.NewGuid();
            this.mockHttp.Expect(HttpMethod.Post, LibraryQueryUri).WithPartialContent(unknownId.ToString()).Respond(JsonMediaType, "[]");

            Assert.That(await browser.ExpandAsync(unknownId, CancellationToken.None), Has.Count.EqualTo(0));

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyFindByNameAsync()
        {
            await this.OpenAsync();

            using var browser = await this.BrowseAsync("[]");

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => browser.FindByNameAsync(null, CancellationToken.None), Throws.TypeOf<ArgumentException>());
                await Assert.ThatAsync(() => browser.FindByNameAsync(" ", CancellationToken.None), Throws.TypeOf<ArgumentException>());
            }

            this.mockHttp.Expect(HttpMethod.Post, LibraryQueryUri).WithPartialContent("declaredName").WithPartialContent("Unknown").Respond(JsonMediaType, "[]");
            this.mockHttp.Expect(HttpMethod.Post, LibraryQueryUri).WithPartialContent("declaredName").WithPartialContent("Member").Respond(JsonMediaType, $"[{Element(MemberId, "Member")}]");

            var unknown = await browser.FindByNameAsync("Unknown", CancellationToken.None);
            var found = await browser.FindByNameAsync("Member", CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(unknown, Has.Count.EqualTo(0));
                Assert.That(found, Has.Count.EqualTo(1));
                Assert.That(found[0].Id, Is.EqualTo(MemberId));
                Assert.That(this.assembler.UsedElements.IsPinned(LibraryCommitId, MemberId), Is.True);
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task VerifyResolveAsync()
        {
            await this.OpenAsync();

            var browser = await this.BrowseAsync($"[{Dependency(RootId, KernelBaseId)}]");
            var root = (SysML2.NET.Core.POCO.Root.Dependencies.Dependency)browser.Roots[0];

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(() => browser.ResolveAsync(null, CancellationToken.None), Throws.TypeOf<ArgumentNullException>());
                Assert.That(await browser.ResolveAsync([Guid.NewGuid()], CancellationToken.None), Has.Count.EqualTo(0));
                Assert.That(root.Supplier, Has.Count.EqualTo(0));
                Assert.That(this.session.CurrentCommit, Is.Null);
            }

            this.mockHttp.Expect(HttpMethod.Post, LibraryQueryUri).WithPartialContent(KernelBaseId.ToString()).Respond(JsonMediaType, "[]");
            this.mockHttp.Expect(HttpMethod.Post, LibraryQueryUri).WithPartialContent("ProjectUsage").Respond(JsonMediaType, $"[{Usage(KernelProjectId, KernelCommitId)}]");
            this.mockHttp.Expect(HttpMethod.Post, $"http://localhost/api/projects/{KernelProjectId}/query-results?commitId={KernelCommitId}").WithPartialContent(KernelBaseId.ToString())
                .Respond(JsonMediaType, $"[{Element(KernelBaseId, "Base")}]");

            var resolved = await browser.ResolveAsync([RootId, RootId], CancellationToken.None);

            this.assembler.UsedElements.TryGetElement(KernelCommitId, KernelBaseId, out var kernelBase);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resolved, Is.EqualTo([root]));
                Assert.That(root.Supplier, Is.EqualTo([kernelBase]));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.UsedElements.IsPinned(KernelCommitId, KernelBaseId), Is.True);
                Assert.That(this.mockHttp.GetMatchCount(this.unexpectedQuery), Is.EqualTo(0));
            }

            this.mockHttp.VerifyNoOutstandingExpectation();

            browser.Dispose();

            Assert.That(this.assembler.UsedElements.QueryUnpinned(), Is.EquivalentTo([(LibraryCommitId, RootId), (KernelCommitId, KernelBaseId)]));
        }

        private static string Dependency(Guid id, Guid supplier) =>
            $$$"""{"@type":"Dependency","@id":"{{{id}}}","elementId":"{{{id}}}","supplier":[{"@id":"{{{supplier}}}"}]}""";

        private static string Element(Guid id, string name) => $$$"""{"@type":"Namespace","@id":"{{{id}}}","elementId":"{{{id}}}","declaredName":"{{{name}}}"}""";

        private static string Membership(Guid id, Guid member) =>
            $$$"""{"@type":"OwningMembership","@id":"{{{id}}}","elementId":"{{{id}}}","ownedRelatedElement":[{"@id":"{{{member}}}"}]}""";

        private static string Owner(Guid id, string name, Guid relationship) =>
            $$$"""{"@type":"Namespace","@id":"{{{id}}}","elementId":"{{{id}}}","declaredName":"{{{name}}}","ownedRelationship":[{"@id":"{{{relationship}}}"}]}""";

        private static string Usage(Guid projectId, Guid commitId) =>
            $$$"""{"@type":"ProjectUsage","@id":"{{{Guid.NewGuid()}}}","usedCommit":{"@id":"{{{commitId}}}"},"usedProject":{"@id":"{{{projectId}}}"}}""";

        private async Task<UsedCommitBrowser> BrowseAsync(string roots)
        {
            this.mockHttp.Expect(HttpMethod.Get, LibraryRootsUri).WithQueryString("excludeUsed", "true").Respond(JsonMediaType, roots);
            return await this.session.BrowseAsync(LibraryProjectId, LibraryCommitId, CancellationToken.None);
        }

        private async Task OpenAsync()
        {
            this.mockHttp.Expect(HttpMethod.Get, "http://localhost/api/projects").Respond(JsonMediaType, "[]");
            await this.session.Open(new Uri("http://localhost/api/"), CancellationToken.None);
        }
    }
}
