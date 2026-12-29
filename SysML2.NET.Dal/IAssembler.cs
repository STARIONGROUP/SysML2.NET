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
        /// Gets the used commits the loaded commit's references resolve against, in search order
        /// </summary>
        IReadOnlyList<Guid> UsedCommitIds { get; }

        /// <summary>
        /// Gets a read-only view of the store of the elements of used commits
        /// </summary>
        /// <remarks>
        /// The view cannot add, remove or pin elements, but the POCOs it returns stay mutable and are shared by every load that references them.
        /// </remarks>
        IReadOnlyUsedElementStore UsedElements { get; }

        /// <summary>
        /// Empties the store of used elements and resets the used commits, leaving every reference into them unresolved
        /// </summary>
        void ClearUsedElements();

        /// <summary>
        /// Defers the eviction of unpinned used elements until the returned scope, and every other open one, is disposed
        /// </summary>
        /// <returns>The scope, whose disposal evicts what is above the capacity once no scope is open</returns>
        IDisposable DeferUsedElementEviction();

        /// <summary>
        /// Pins under <paramref name="owner"/> every used element the loaded commit's elements reference, and every used element reached from those through explicitly resolved references
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        void PinReferencedUsedElements(Guid owner);

        /// <summary>
        /// Pins under <paramref name="owner"/> the <paramref name="elementIds"/> of <paramref name="usedCommitId"/>, and every used element reached from those through explicitly resolved references
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        /// <param name="usedCommitId">The used commit holding the elements</param>
        /// <param name="elementIds">The identifiers of the elements to pin, stored or not</param>
        void PinUsedElements(Guid owner, Guid usedCommitId, IEnumerable<Guid> elementIds);

        /// <summary>
        /// Queries the used elements the loaded commit's elements reference, each listed once
        /// </summary>
        /// <returns>The keys of the referenced used elements</returns>
        IReadOnlyCollection<(Guid UsedCommitId, Guid ElementId)> QueryReferencedUsedElements();

        /// <summary>
        /// Queries the references of the loaded commit's elements whose target neither the Cache nor the <see cref="UsedCommitIds"/> hold
        /// </summary>
        /// <returns>The unresolved references</returns>
        IReadOnlyList<UnresolvedReference> QueryUnresolvedReferences();

        /// <summary>
        /// Queries the references of explicitly resolved used elements whose target the store does not hold, kept apart from <see cref="QueryUnresolvedReferences"/>
        /// </summary>
        /// <returns>The unresolved references of used elements</returns>
        IReadOnlyList<UnresolvedReference> QueryUnresolvedUsedReferences();

        /// <summary>
        /// Re-applies the references of every element with an unresolved reference whose target is now held
        /// </summary>
        /// <returns>The POCOs whose references were re-applied</returns>
        IReadOnlyList<Core.POCO.Root.Elements.IElement> Relink();

        /// <summary>
        /// Releases the pins held by <paramref name="owner"/>, then evicts what is above the capacity unless a <see cref="DeferUsedElementEviction"/> scope is open
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        /// <returns><c>true</c> when <paramref name="owner"/> held pins</returns>
        bool ReleaseUsedElements(Guid owner);

        /// <summary>
        /// Applies the references of stored used elements on explicit request, so that they stay linked from then on
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the elements</param>
        /// <param name="elementIds">The identifiers of the used elements to resolve; those not stored are ignored</param>
        /// <param name="searchCommitIds">The commits searched after <paramref name="usedCommitId"/>, in order, independent of the loaded commit</param>
        /// <returns>The used POCOs whose references were applied</returns>
        IReadOnlyList<Core.POCO.Root.Elements.IElement> ResolveUsedReferences(Guid usedCommitId, IEnumerable<Guid> elementIds, IEnumerable<Guid> searchCommitIds);

        /// <summary>
        /// Replaces the used commits the loaded commit's references resolve against and re-binds the elements that depend on them
        /// </summary>
        /// <param name="usedCommitIds">The used commits, in search order</param>
        /// <returns>The POCOs whose references were re-applied; empty when the used commits are unchanged</returns>
        IReadOnlyList<Core.POCO.Root.Elements.IElement> SetUsedCommits(IEnumerable<Guid> usedCommitIds);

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

        /// <summary>
        /// Stores the elements of a used commit, re-links the POCOs that were waiting for them, then evicts what is above the capacity unless a <see cref="DeferUsedElementEviction"/> scope is open
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the <paramref name="dtos"/></param>
        /// <param name="dtos">The elements of the used commit</param>
        /// <returns>The POCOs whose references were re-applied</returns>
        IReadOnlyList<Core.POCO.Root.Elements.IElement> SynchronizeUsed(Guid usedCommitId, IEnumerable<Core.DTO.Root.Elements.IElement> dtos);

        /// <summary>
        /// Queries the DTO a stored used element was created from
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the element</param>
        /// <param name="elementId">The identifier of the element</param>
        /// <param name="dto">The DTO, or <c>null</c> when the element is not stored</param>
        /// <returns><c>true</c> when the element is stored</returns>
        bool TryGetUsedElementDto(Guid usedCommitId, Guid elementId, out Core.DTO.Root.Elements.IElement dto);
    }
}
