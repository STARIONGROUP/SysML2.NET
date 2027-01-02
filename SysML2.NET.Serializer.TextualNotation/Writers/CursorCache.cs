// ------------------------------------------------------------------------------------------------
// <copyright file="CursorCache.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Writers
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Threading;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// The <see cref="CursorCache"/> provides caching and new cursor creation feature 
    /// </summary>
    public class CursorCache: ICursorCache
    {
        /// <summary>
        /// Gets the caching <see cref="ConcurrentDictionary{TKey,TValue}"/> that keeps track of all initialized CollectionCursor per <see cref="IElement"/>
        /// </summary>
        private readonly ConcurrentDictionary<Guid, Dictionary<string, CollectionCursor<IElement>>> cache = new();

        /// <summary>
        /// The token that cancels the writing that uses the cursors.
        /// </summary>
        private readonly CancellationToken cancellationToken;

        /// <summary>
        /// Initializes a new instance of the <see cref="CursorCache" /> class.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the writing that uses the cursors.</param>
        public CursorCache(CancellationToken cancellationToken = default)
        {
            this.cancellationToken = cancellationToken;
        }

        /// <summary>Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.</summary>
        public void Dispose()
        {
            this.cache.Clear();
        }

        /// <summary>
        /// Gets or create a new cursor an <see cref="IElement"/> identified by its <see cref="Guid"/> based on collection identified by the given <paramref name="collectionName" />.
        /// </summary>
        /// <param name="elementId">The <see cref="Guid"/> of the <see cref="IElement"/></param>
        /// <param name="collectionName">The name the related collection</param>
        /// <param name="elements">The collection of <see cref="IElement"/> that is used if the <see cref="CollectionCursor{T}"/> is not yet created</param>
        /// <returns>The <see cref="CollectionCursor{T}"/></returns>
        /// <exception cref="OperationCanceledException">The writing is cancelled.</exception>
        public CollectionCursor<IElement> GetOrCreateCursor(Guid elementId, string collectionName, IReadOnlyList<IElement> elements)
        {
            this.cancellationToken.ThrowIfCancellationRequested();

            if (this.cache.TryGetValue(elementId, out var cursorsPerCollection))
            {
                if (cursorsPerCollection.TryGetValue(collectionName, out var cursor))
                {
                    return cursor;
                }
                
                cursor = new CollectionCursor<IElement>(elements);
                cursorsPerCollection[collectionName] = cursor;
                return cursor;
            }
            
            var newCursor = new CollectionCursor<IElement>(elements);
            this.cache[elementId] = new Dictionary<string, CollectionCursor<IElement>>() { { collectionName, newCursor } };
            return newCursor;
        }
    }
}
