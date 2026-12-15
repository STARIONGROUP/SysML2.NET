// ------------------------------------------------------------------------------------------------
// <copyright file="IAssembler.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;

    /// <summary>
    /// The purpose of the <see cref="IAssembler"/> is to assemble a SysML2.NET POCO object graph from a
    /// list of data-transfer-objects (DTO)
    /// </summary>
    public interface IAssembler
    {
        /// <summary>
        /// Gets the Cache that contains all the <see cref="Core.POCO.Root.Elements.IElement"/>s
        /// </summary>
        ConcurrentDictionary<Guid, Lazy<Core.POCO.Root.Elements.IElement>> Cache { get; }

        /// <summary>
        /// Synchronize the Cache based on the provided <paramref name="dtos"/>
        /// </summary>
        /// <param name="dtos">
        /// the DTOs used to update the cache with
        /// </param>
        void Synchronize(IEnumerable<Core.DTO.Root.Elements.IElement> dtos);

        /// <summary>
        /// Synchronize the Cache based on the provided <paramref name="dtos"/> and remove the <paramref name="deletedIdentifiers"/> from it
        /// </summary>
        /// <param name="dtos">
        /// the DTOs used to update the cache with
        /// </param>
        /// <param name="deletedIdentifiers">
        /// the identifiers of the deleted elements; an element no longer listed as owned is detached, not deleted
        /// </param>
        void Synchronize(IEnumerable<Core.DTO.Root.Elements.IElement> dtos, IEnumerable<Guid> deletedIdentifiers);

        /// <summary>
        /// Synchronizes element versions, deleting the identities whose payloads are null.
        /// </summary>
        /// <param name="versions">The PIM data versions for one update.</param>
        /// <remarks>
        /// Implementations must validate the entire batch before modifying the cache or its elements.
        /// <see cref="ArgumentException"/> and <see cref="NotSupportedException"/> signal rejection without mutation.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The version sequence is null.</exception>
        /// <exception cref="ArgumentException">A version has a missing, empty, duplicate or mismatched identity.</exception>
        /// <exception cref="NotSupportedException">A payload is not a core element DTO.</exception>
        /// <exception cref="InvalidOperationException">Assembly failed after validation and the cache may be partially updated.</exception>
        void Synchronize(IEnumerable<PIM.DTO.DataVersion> versions);
    }
}
