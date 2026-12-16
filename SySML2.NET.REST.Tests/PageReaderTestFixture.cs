// ------------------------------------------------------------------------------------------------
// <copyright file="PageReaderTestFixture.cs" company="Starion Group S.A.">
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
    using SysML2.NET.REST.Exceptions;

    [TestFixture]
    public class PageReaderTestFixture
    {
        [Test]
        public async Task ReadAllAsync_WithNullDelegate_ThrowsArgumentNullException()
        {
            await Assert.ThatAsync(() => PageReader.ReadAllAsync<int>(null), Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public async Task ReadAllAsync_WithMultiplePages_PreservesOrderAndPageSize()
        {
            var parameters = new QueryParameters { PageSize = 2, PageAfter = new Page("start") };
            var requests = new List<QueryParameters>();
            var pages = new Queue<PagedResult<int>>(
                [new() { Records = [1, 2], Next = new Page("second") }, new() { Next = new Page("third") }, new() { Records = [3, 4] }]);
            using var cancellation = new CancellationTokenSource();

            var records = await PageReader.ReadAllAsync((query, token) =>
            {
                Assert.That(token, Is.EqualTo(cancellation.Token));
                requests.Add(query);
                return Task.FromResult(pages.Dequeue());
            }, parameters, cancellation.Token);

            Assert.That(requests, Has.Count.EqualTo(3));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(records, Is.EqualTo<int[]>([1, 2, 3, 4]));
                Assert.That(requests[0], Is.SameAs(parameters));
                Assert.That(parameters.PageAfter.Value.Token, Is.EqualTo("start"));
                Assert.That(parameters.PageSize, Is.EqualTo(2));
                Assert.That(requests[1].PageSize, Is.EqualTo(2));
                Assert.That(requests[2].PageSize, Is.EqualTo(2));
                Assert.That(requests[1].PageAfter.Value.Token, Is.EqualTo("second"));
                Assert.That(requests[2].PageAfter.Value.Token, Is.EqualTo("third"));
            }
        }

        [Test]
        public async Task ReadAllAsync_WithRepeatedCursor_RejectsLoop()
        {
            var calls = 0;
            var cursor = new Page("again");
            Task<PagedResult<int>> ReadPage(QueryParameters parameters, CancellationToken token)
            {
                calls++;
                return Task.FromResult(new PagedResult<int> { Next = cursor });
            }

            await Assert.ThatAsync(() => PageReader.ReadAllAsync(ReadPage), Throws.TypeOf<RepeatedPageCursorException>().With.Message.Contains("already returned"));
            Assert.That(calls, Is.EqualTo(2));

            calls = 0;
            await Assert.ThatAsync(() => PageReader.ReadAllAsync(ReadPage, new QueryParameters { PageAfter = cursor }),
                Throws.TypeOf<RepeatedPageCursorException>().With.Message.Contains("already returned"));
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public async Task ReadAllAsync_WithFailedSuccessor_PropagatesOriginalError()
        {
            var failure = new HttpRequestException("Request failed");
            await Assert.ThatAsync(() => PageReader.ReadAllAsync((QueryParameters parameters, CancellationToken _) =>
                parameters == null
                    ? Task.FromResult(new PagedResult<int> { Next = new Page("next") })
                    : Task.FromException<PagedResult<int>>(failure)), Throws.Exception.SameAs(failure));
        }

        [Test]
        public async Task ReadAllAsync_WithCancellation_StopsTraversal()
        {
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            await Assert.ThatAsync(() => PageReader.ReadAllAsync<int>((_, _) => throw new InvalidOperationException("No request expected."),
                cancellationToken: cancellation.Token), Throws.TypeOf<OperationCanceledException>());

            using var duringRead = new CancellationTokenSource();
            await Assert.ThatAsync(() => PageReader.ReadAllAsync(async (_, _) =>
            {
                await duringRead.CancelAsync();
                return new PagedResult<int>();
            }, cancellationToken: duringRead.Token), Throws.TypeOf<OperationCanceledException>());
        }
    }
}
