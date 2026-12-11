// ------------------------------------------------------------------------------------------------
// <copyright file="PagedResultExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    using SysML2.NET.PSM;

    /// <summary>
    /// Follows REST response cursors without changing the caller's query parameters.
    /// </summary>
    public static class PagedResultExtensions
    {
        /// <summary>
        /// Reads all records from an already retrieved first page and its successors, preserving their order.
        /// </summary>
        /// <typeparam name="T">The record type returned by the endpoint.</typeparam>
        /// <param name="firstPage">The first response page.</param>
        /// <param name="readNextPage">The request for a successor page with its query parameters and cancellation token.</param>
        /// <param name="queryParameters">The parameters used for the first page, or null for endpoint defaults.</param>
        /// <param name="cancellationToken">The token that cancels processing and subsequent requests.</param>
        /// <returns>The records of every page after all requests succeed.</returns>
        /// <exception cref="ArgumentNullException">The first page or request delegate is null.</exception>
        /// <exception cref="InvalidOperationException">A response page or its records are null, or a cursor repeats.</exception>
        /// <exception cref="OperationCanceledException">The operation is cancelled.</exception>
        public static async Task<IReadOnlyList<T>> ReadAllAsync<T>(this PagedResult<T> firstPage,
            Func<QueryParameters, CancellationToken, Task<PagedResult<T>>> readNextPage, QueryParameters queryParameters = null, CancellationToken cancellationToken = default)
        {
            var page = firstPage ?? throw new ArgumentNullException(nameof(firstPage));
            var request = readNextPage ?? throw new ArgumentNullException(nameof(readNextPage));
            var records = new List<T>();
            var readCursors = new HashSet<string>(StringComparer.Ordinal);
            var pageSize = queryParameters?.PageSize ?? 0;

            if (queryParameters?.PageAfter is { } initialCursor)
            {
                readCursors.Add(initialCursor.Token);
            }

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (page.Records == null)
                {
                    throw new InvalidOperationException("A response page must contain a record collection.");
                }

                records.AddRange(page.Records);

                if (page.Next is not { } next)
                {
                    return records;
                }

                if (!readCursors.Add(next.Token))
                {
                    throw new InvalidOperationException("The server linked a page that it already returned.");
                }

                var parameters = new QueryParameters { PageSize = pageSize, PageAfter = next };
                page = await request(parameters, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The page request returned no response.");
            }
        }
    }
}
