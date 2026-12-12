// ------------------------------------------------------------------------------------------------
// <copyright file="PagedResultExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.PSM;
    using SysML2.NET.PSM.DTO;

    [TestFixture]
    public class PagedResultExtensionsTestFixture
    {
        [Test]
        public async Task VerifyReadAllAsync()
        {
            var empty = new PagedResult<int>();
            var calls = 0;
            Task<PagedResult<int>> UnexpectedPage(QueryParameters parameters, CancellationToken token)
            {
                calls++;
                throw new InvalidOperationException("No successor request is expected.");
            }

            await Assert.ThatAsync(() => ((PagedResult<int>)null).ReadAllAsync(UnexpectedPage), Throws.TypeOf<ArgumentNullException>());
            await Assert.ThatAsync(() => empty.ReadAllAsync(null), Throws.TypeOf<ArgumentNullException>());
            var records = await empty.ReadAllAsync(UnexpectedPage);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(records, Has.Count.EqualTo(0));
                Assert.That(calls, Is.Zero);
            }

            var parameters = new QueryParameters { PageSize = 2, PageAfter = new Page("start") };
            var first = new PagedResult<int> { Records = [1, 2], Next = new Page("second") };
            var requested = new List<QueryParameters>();
            using var cancellation = new CancellationTokenSource();
            records = await first.ReadAllAsync((query, token) =>
            {
                Assert.That(token, Is.EqualTo(cancellation.Token));
                requested.Add(query);
                return Task.FromResult(query.PageAfter.Value.Token == "second"
                    ? new PagedResult<int> { Next = new Page("third") }
                    : new PagedResult<int> { Records = [3, 4] });
            }, parameters, cancellation.Token);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(records, Is.EqualTo<int[]>([1, 2, 3, 4]));
                Assert.That(requested, Has.Count.EqualTo(2));
                Assert.That(parameters.PageSize, Is.EqualTo(2));
                Assert.That(parameters.PageAfter.Value.Token, Is.EqualTo("start"));
                Assert.That(requested[0], Is.Not.SameAs(parameters));
                Assert.That(requested[0].PageSize, Is.EqualTo(2));
                Assert.That(requested[1].PageSize, Is.EqualTo(2));
                Assert.That(requested[0].PageAfter.Value.Token, Is.EqualTo("second"));
                Assert.That(requested[1].PageAfter.Value.Token, Is.EqualTo("third"));
            }

            var project = new Project { Id = Guid.NewGuid() };
            var projectPage = new PagedResult<Project> { Records = [project] };
            var projects = await projectPage.ReadAllAsync((_, _) => throw new InvalidOperationException("No successor exists."));
            Assert.That(projects[0], Is.SameAs(project));

            var loop = new PagedResult<int> { Next = new Page("again") };
            calls = 0;
            await Assert.ThatAsync(() => loop.ReadAllAsync((_, _) =>
            {
                calls++;
                return Task.FromResult(loop);
            }), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("already returned"));
            Assert.That(calls, Is.EqualTo(1));
            await Assert.ThatAsync(() => first.ReadAllAsync(UnexpectedPage, new QueryParameters { PageAfter = new Page("second") }),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("already returned"));

            var failure = new HttpRequestException("Request failed");
            await Assert.ThatAsync(() => first.ReadAllAsync((_, _) => Task.FromException<PagedResult<int>>(failure)),
                Throws.Exception.SameAs(failure));
            await Assert.ThatAsync(() => first.ReadAllAsync((_, _) => Task.FromResult<PagedResult<int>>(null)), Throws.TypeOf<InvalidOperationException>());
            await Assert.ThatAsync(() => new PagedResult<int> { Records = null }.ReadAllAsync(UnexpectedPage), Throws.TypeOf<InvalidOperationException>());

            await cancellation.CancelAsync();
            calls = 0;
            await Assert.ThatAsync(() => empty.ReadAllAsync(UnexpectedPage, cancellationToken: cancellation.Token), Throws.TypeOf<OperationCanceledException>());
            Assert.That(calls, Is.Zero);

            using var duringRead = new CancellationTokenSource();
            await Assert.ThatAsync(() => first.ReadAllAsync(async (_, _) =>
            {
                await duringRead.CancelAsync();
                return new PagedResult<int>();
            }, cancellationToken: duringRead.Token), Throws.TypeOf<OperationCanceledException>());
        }
    }
}
