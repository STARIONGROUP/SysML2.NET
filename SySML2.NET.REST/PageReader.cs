// ------------------------------------------------------------------------------------------------
// <copyright file="PageReader.cs" company="Starion Group S.A.">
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
    using SysML2.NET.REST.Exceptions;

    /// <summary>
    /// Reads paginated REST responses in cursor order.
    /// </summary>
    public static class PageReader
    {
        /// <summary>
        /// Requests the first page and follows its successors without changing the caller's parameters.
        /// </summary>
        /// <typeparam name="T">The record type returned by the endpoint.</typeparam>
        /// <param name="readPage">The request for one page.</param>
        /// <param name="queryParameters">The first request's parameters, or null for endpoint defaults.</param>
        /// <param name="cancellationToken">The token that cancels traversal and requests.</param>
        /// <returns>The records in response order after every page succeeds.</returns>
        /// <exception cref="ArgumentNullException">The request delegate is null.</exception>
        /// <exception cref="RepeatedPageCursorException">The server links to a cursor already used in this traversal.</exception>
        /// <exception cref="OperationCanceledException">The operation is cancelled.</exception>
        public static async Task<IReadOnlyList<T>> ReadAllAsync<T>(Func<QueryParameters, CancellationToken, Task<PagedResult<T>>> readPage,
            QueryParameters queryParameters = null, CancellationToken cancellationToken = default)
        {
            readPage = readPage ?? throw new ArgumentNullException(nameof(readPage));

            var records = new List<T>();
            var readCursors = new HashSet<string>(StringComparer.Ordinal);
            var pageSize = queryParameters?.PageSize ?? 0;
            var parameters = queryParameters;

            if (parameters?.PageAfter is { } initialCursor)
            {
                readCursors.Add(initialCursor.Token);
            }

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var page = await readPage(parameters, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                records.AddRange(page.Records);

                if (page.Next is not { } next)
                {
                    return records;
                }

                if (!readCursors.Add(next.Token))
                {
                    throw new RepeatedPageCursorException("The server linked a page that it already returned.");
                }

                parameters = new QueryParameters { PageSize = pageSize, PageAfter = next };
            }
        }
    }
}
