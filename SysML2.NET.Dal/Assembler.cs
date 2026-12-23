// ------------------------------------------------------------------------------------------------
// <copyright file="Assembler.cs" company="Starion Group S.A.">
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
    using System.Diagnostics;
    using System.Linq;

    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;

    /// <summary>
    /// The purpose of the <see cref="IAssembler"/> is to assemble a SysML2.NET POCO object graph from a
    /// list of data-transfer-objects (DTO)
    /// </summary>
    public class Assembler : IAssembler
    {
        /// <summary>
        /// The empty cache searched when resolving the references of used elements, which never point into a loaded commit
        /// </summary>
        private static readonly ConcurrentDictionary<Guid, Lazy<Core.POCO.Root.Elements.IElement>> NoLoadedElements = new();

        /// <summary>
        /// The <see cref="ILogger"/> used to log
        /// </summary>
        private readonly ILogger<Assembler> logger;

        /// <summary>
        /// The loaded commit's elements with at least one unresolved reference, keyed by element identifier
        /// </summary>
        private readonly Dictionary<Guid, PendingElement> pendingElements = [];

        /// <summary>
        /// The explicitly resolved used elements with at least one unresolved reference, keyed by used commit and element identifier
        /// </summary>
        private readonly Dictionary<(Guid UsedCommitId, Guid ElementId), PendingElement> pendingUsedElements = [];

        /// <summary>
        /// The commits each explicitly resolved used element searches and the used elements it references, keyed by used commit and element identifier
        /// </summary>
        private readonly Dictionary<(Guid UsedCommitId, Guid ElementId), (IReadOnlyList<Guid> SearchCommitIds, IReadOnlyCollection<(Guid UsedCommitId, Guid ElementId)> Targets)> usedElementTargets = [];

        /// <summary>
        /// The DTO of every stored used element, from which its references are applied once explicitly requested
        /// </summary>
        private readonly Dictionary<(Guid UsedCommitId, Guid ElementId), Core.DTO.Root.Elements.IElement> usedElementDtos = [];

        /// <summary>
        /// The store of the elements of used commits, mutated only by this assembler
        /// </summary>
        private readonly UsedElementStore usedElementStore;

        /// <summary>
        /// The loaded commit's elements with at least one reference resolved in a used commit, with their DTO and the used elements they reference, keyed by element identifier
        /// </summary>
        private readonly Dictionary<Guid, (Core.DTO.Root.Elements.IElement Dto, IReadOnlyCollection<(Guid UsedCommitId, Guid ElementId)> UsedElements)> usedLinkedElements = [];

        /// <summary>
        /// The number of open <see cref="DeferUsedElementEviction"/> scopes
        /// </summary>
        private int evictionDeferrals;

        /// <summary>
        /// Initializes a new instance of the <see cref="Assembler"/> class.
        /// </summary>
        /// <param name="loggerFactory">The <see cref="ILoggerFactory"/> used to set up logging, or <c>null</c> to disable logging</param>
        /// <param name="usedElementCapacity">
        /// The number of stored used elements above which unpinned ones are evicted, least recently used first; <c>null</c>, the default, stores them without a cap
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="usedElementCapacity"/> is negative</exception>
        public Assembler(ILoggerFactory loggerFactory = null, int? usedElementCapacity = null)
        {
            this.logger = loggerFactory == null ? NullLogger<Assembler>.Instance : loggerFactory.CreateLogger<Assembler>();
            this.usedElementStore = new UsedElementStore(usedElementCapacity);

            this.Cache = new ConcurrentDictionary<Guid, Lazy<Core.POCO.Root.Elements.IElement>>();
        }

        /// <summary>
        /// Gets the Cache that contains all the <see cref="Core.POCO.Root.Elements.IElement"/>s
        /// </summary>
        public ConcurrentDictionary<Guid, Lazy<Core.POCO.Root.Elements.IElement>> Cache { get; private set; }

        /// <summary>
        /// Gets the used commits the loaded commit's references resolve against, in search order
        /// </summary>
        public IReadOnlyList<Guid> UsedCommitIds { get; private set; } = [];

        /// <summary>
        /// Gets a read-only view of the store of the elements of used commits
        /// </summary>
        /// <remarks>
        /// The view cannot add, remove or pin elements, but the POCOs it returns stay mutable and are shared by every load that references them.
        /// </remarks>
        public IReadOnlyUsedElementStore UsedElements => this.usedElementStore;

        /// <summary>
        /// Empties the store of used elements and resets the used commits, leaving every reference into them unresolved
        /// </summary>
        public void ClearUsedElements()
        {
            this.usedElementStore.Clear();
            this.usedElementDtos.Clear();
            this.usedElementTargets.Clear();
            this.pendingUsedElements.Clear();
            this.UsedCommitIds = [];
            this.RebindDependents();
        }

        /// <summary>
        /// Defers the eviction of unpinned used elements until the returned scope, and every other open one, is disposed
        /// </summary>
        /// <remarks>
        /// Without a scope, eviction runs as soon as <see cref="SynchronizeUsed"/> stores elements, before a caller can pin them.
        /// </remarks>
        /// <returns>The scope, whose disposal evicts what is above the capacity once no scope is open</returns>
        public IDisposable DeferUsedElementEviction()
        {
            this.evictionDeferrals++;
            return new EvictionDeferral(this);
        }

        /// <summary>
        /// Pins under <paramref name="owner"/> every used element the loaded commit's elements reference, and every used element reached from those through explicitly resolved references
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="owner"/> is empty</exception>
        public void PinReferencedUsedElements(Guid owner)
        {
            if (owner == Guid.Empty)
            {
                throw new ArgumentException("A pin owner identifier is required", nameof(owner));
            }

            this.PinWithTargets(owner, this.QueryReferencedUsedElements());
        }

        /// <summary>
        /// Pins under <paramref name="owner"/> the <paramref name="elementIds"/> of <paramref name="usedCommitId"/>, and every used element reached from those through explicitly resolved references
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        /// <param name="usedCommitId">The used commit holding the elements</param>
        /// <param name="elementIds">The identifiers of the elements to pin, stored or not</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="owner"/> or <paramref name="usedCommitId"/> is empty</exception>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="elementIds"/> is null</exception>
        public void PinUsedElements(Guid owner, Guid usedCommitId, IEnumerable<Guid> elementIds)
        {
            if (owner == Guid.Empty)
            {
                throw new ArgumentException("A pin owner identifier is required", nameof(owner));
            }

            if (usedCommitId == Guid.Empty)
            {
                throw new ArgumentException("A used commit identifier is required", nameof(usedCommitId));
            }

#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(elementIds);
#else
            if (elementIds == null)
            {
                throw new ArgumentNullException(nameof(elementIds));
            }
#endif

            this.PinWithTargets(owner, elementIds.Select(elementId => (usedCommitId, elementId)));
        }

        /// <summary>
        /// Queries the used elements the loaded commit's elements reference, each listed once
        /// </summary>
        /// <returns>The keys of the referenced used elements</returns>
        public IReadOnlyCollection<(Guid UsedCommitId, Guid ElementId)> QueryReferencedUsedElements() => this.usedLinkedElements.Values.SelectMany(link => link.UsedElements).ToHashSet();

        /// <summary>
        /// Queries the references of the loaded commit's elements whose target neither the Cache nor the <see cref="UsedCommitIds"/> hold
        /// </summary>
        /// <remarks>
        /// The references of one element keep the order of its DTO.
        /// </remarks>
        /// <returns>The unresolved references</returns>
        public IReadOnlyList<UnresolvedReference> QueryUnresolvedReferences() => [.. this.pendingElements.Values.SelectMany(pending => pending.UnresolvedReferences)];

        /// <summary>
        /// Queries the references of explicitly resolved used elements whose target the store does not hold, kept apart from <see cref="QueryUnresolvedReferences"/>
        /// </summary>
        /// <returns>The unresolved references of used elements</returns>
        public IReadOnlyList<UnresolvedReference> QueryUnresolvedUsedReferences() => [.. this.pendingUsedElements.Values.SelectMany(pending => pending.UnresolvedReferences)];

        /// <summary>
        /// Re-applies the references of every element with an unresolved reference whose target is now held
        /// </summary>
        /// <remarks>
        /// References are re-applied from the element's DTO, which keeps the identifiers the POCO cannot hold and the order of its collections.
        /// </remarks>
        /// <returns>The POCOs whose references were re-applied</returns>
        public IReadOnlyList<Core.POCO.Root.Elements.IElement> Relink()
        {
            var relinked = new List<Core.POCO.Root.Elements.IElement>();
            var loadedLookup = new ElementLookup(this.Cache, this.usedElementStore, this.UsedCommitIds);

            foreach (var (elementId, pending) in this.pendingElements.Where(entry => HasResolvableTarget(entry.Value, loadedLookup)).ToList())
            {
                if (!this.Cache.TryGetValue(elementId, out var lazyPoco))
                {
                    this.pendingElements.Remove(elementId);
                    continue;
                }

                this.ApplyReferences(lazyPoco.Value, pending.Dto);
                relinked.Add(lazyPoco.Value);
            }

            foreach (var (key, pending) in this.pendingUsedElements.Where(entry => HasResolvableTarget(entry.Value, this.CreateUsedLookup(entry.Key.UsedCommitId, entry.Value.SearchCommitIds))).ToList())
            {
                if (!this.usedElementStore.TryGetElement(key.UsedCommitId, key.ElementId, out var poco))
                {
                    this.pendingUsedElements.Remove(key);
                    continue;
                }

                this.ApplyUsedReferences(key.UsedCommitId, poco, pending.Dto, pending.SearchCommitIds);
                relinked.Add(poco);
            }

            return relinked;
        }

        /// <summary>
        /// Releases the pins held by <paramref name="owner"/>, then evicts what is above the capacity unless a <see cref="DeferUsedElementEviction"/> scope is open
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        /// <returns><c>true</c> when <paramref name="owner"/> held pins</returns>
        public bool ReleaseUsedElements(Guid owner)
        {
            var isReleased = this.usedElementStore.Release(owner);

            if (isReleased)
            {
                this.TrimUsedElements();
            }

            return isReleased;
        }

        /// <summary>
        /// Applies the references of stored used elements on explicit request, so that they stay linked from then on
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the elements</param>
        /// <param name="elementIds">The identifiers of the used elements to resolve; those not stored are ignored</param>
        /// <param name="searchCommitIds">The commits searched after <paramref name="usedCommitId"/>, in order, independent of the loaded commit</param>
        /// <remarks>
        /// The misses go to <see cref="QueryUnresolvedUsedReferences"/> and are re-linked by <see cref="Relink"/> once their targets are stored.
        /// </remarks>
        /// <returns>The used POCOs whose references were applied</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="usedCommitId"/> is empty</exception>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="elementIds"/> or <paramref name="searchCommitIds"/> is null</exception>
        public IReadOnlyList<Core.POCO.Root.Elements.IElement> ResolveUsedReferences(Guid usedCommitId, IEnumerable<Guid> elementIds, IEnumerable<Guid> searchCommitIds)
        {
            if (usedCommitId == Guid.Empty)
            {
                throw new ArgumentException("A used commit identifier is required", nameof(usedCommitId));
            }

#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(elementIds);
            ArgumentNullException.ThrowIfNull(searchCommitIds);
#else
            if (elementIds == null)
            {
                throw new ArgumentNullException(nameof(elementIds));
            }

            if (searchCommitIds == null)
            {
                throw new ArgumentNullException(nameof(searchCommitIds));
            }
#endif

            var searchOrder = searchCommitIds.Distinct().ToList();
            var resolved = new List<Core.POCO.Root.Elements.IElement>();

            foreach (var elementId in elementIds.Distinct())
            {
                if (this.usedElementStore.TryGetElement(usedCommitId, elementId, out var poco) && this.usedElementDtos.TryGetValue((usedCommitId, elementId), out var dto))
                {
                    this.ApplyUsedReferences(usedCommitId, poco, dto, searchOrder);
                    resolved.Add(poco);
                }
            }

            return resolved;
        }

        /// <summary>
        /// Replaces the used commits the loaded commit's references resolve against and re-binds the elements that depend on them
        /// </summary>
        /// <param name="usedCommitIds">The used commits, in search order</param>
        /// <remarks>
        /// Every element with a reference resolved in a used commit, or still unresolved, is re-applied from its DTO, so no reference keeps pointing into a commit left out.
        /// When commits are only appended, existing resolutions cannot change and only the unresolved references are re-linked.
        /// </remarks>
        /// <returns>The POCOs whose references were re-applied; empty when the used commits are unchanged</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="usedCommitIds"/> is null</exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="usedCommitIds"/> contains an empty identifier</exception>
        public IReadOnlyList<Core.POCO.Root.Elements.IElement> SetUsedCommits(IEnumerable<Guid> usedCommitIds)
        {
#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(usedCommitIds);
#else
            if (usedCommitIds == null)
            {
                throw new ArgumentNullException(nameof(usedCommitIds));
            }
#endif

            var commits = usedCommitIds.Distinct().ToList();

            if (commits.Contains(Guid.Empty))
            {
                throw new ArgumentException("A used commit identifier may not be empty", nameof(usedCommitIds));
            }

            if (commits.SequenceEqual(this.UsedCommitIds))
            {
                return [];
            }

            var isAppended = commits.Count > this.UsedCommitIds.Count && commits.Take(this.UsedCommitIds.Count).SequenceEqual(this.UsedCommitIds);

            this.UsedCommitIds = commits;

            return isAppended ? this.Relink() : this.RebindDependents();
        }

        /// <summary>
        /// Synchronize the Cache based on the provided <paramref name="dtos"/>, deleting nothing
        /// </summary>
        /// <param name="dtos">
        /// the DTOs used to update the cache with
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="dtos"/> is null
        /// </exception>
        public void Synchronize(IEnumerable<Core.DTO.Root.Elements.IElement> dtos)
        {
            this.Synchronize(dtos, []);
        }

        /// <summary>
        /// Synchronize the Cache based on the provided <paramref name="dtos"/> and remove the <paramref name="deletedIdentifiers"/> from it
        /// </summary>
        /// <param name="dtos">
        /// the DTOs used to update the cache with
        /// </param>
        /// <param name="deletedIdentifiers">
        /// the identifiers of the deleted elements, such as those of the commit change entries that carry no payload
        /// </param>
        /// <remarks>
        /// When <paramref name="dtos"/> carries more than one DTO with the same identifier, the first occurrence
        /// is the one that is added to the Cache and every subsequent duplicate is ignored. Only the
        /// <paramref name="deletedIdentifiers"/> leave the Cache: an element that a DTO no longer lists as owned is detached, not deleted.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="dtos"/> or <paramref name="deletedIdentifiers"/> is null
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Thrown when an identifier is both carried by a DTO and listed as deleted
        /// </exception>
        public void Synchronize(IEnumerable<Core.DTO.Root.Elements.IElement> dtos, IEnumerable<Guid> deletedIdentifiers)
        {
            if (dtos == null)
            {
                throw new ArgumentNullException(nameof(dtos), $"The {nameof(dtos)} may not be null");
            }

            if (deletedIdentifiers == null)
            {
                throw new ArgumentNullException(nameof(deletedIdentifiers), $"The {nameof(deletedIdentifiers)} may not be null");
            }

            // the DTOs are walked several times, materialize once so that a lazy sequence is not re-evaluated on every pass
            var elements = dtos as IReadOnlyList<Core.DTO.Root.Elements.IElement> ?? dtos.ToList();
            var deleted = new HashSet<Guid>(deletedIdentifiers);
            var contradiction = deleted.Count == 0 ? null : elements.FirstOrDefault(dto => deleted.Contains(dto.Id));

            if (contradiction != null)
            {
                throw new ArgumentException($"The element with identifier {contradiction.Id} is both provided and deleted", nameof(deletedIdentifiers));
            }

            var sw = Stopwatch.StartNew();

            var deletedCount = this.RemoveDeletedElements(deleted);

            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug("A total of {DeletedCount} POCOs have been removed from the Cache in {Elapsed} [ms]", deletedCount, sw.ElapsedMilliseconds);
            }

            sw.Restart();
            this.logger.LogDebug("Update value properties of existing POCOs");

            foreach (var dto in elements)
            {
                if (this.Cache.TryGetValue(dto.Id, out var lazyPoco))
                {
                    lazyPoco.Value.UpdateValueProperties(dto);
                }
            }

            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug("Value properties updated in {Elapsed} [ms]", sw.ElapsedMilliseconds);
            }

            sw.Restart();
            this.logger.LogDebug("Add new POCOs to dictionary based on DTOs");

            var elementFactory = new ElementFactory();
            var addedCount = 0;

            foreach (var dto in elements.Where(element => !this.Cache.ContainsKey(element.Id)))
            {
                var poco = elementFactory.Create(dto);

                this.Cache.AddOrUpdate(poco.Id, new Lazy<Core.POCO.Root.Elements.IElement>(() => poco), (key, oldValue) => oldValue);

                addedCount++;

                if (this.logger.IsEnabled(LogLevel.Trace))
                {
                    this.logger.LogTrace("{PocoType}:{Identifier} added to Cache", poco.GetType().Name, poco.Id);
                }
            }

            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug("A total of {AddedCount} POCOs have been added to the Cache in {Elapsed} [ms]", addedCount, sw.ElapsedMilliseconds);
            }

            sw.Restart();
            this.logger.LogDebug("Update POCO reference properties");

            foreach (var dto in elements)
            {
                if (this.Cache.TryGetValue(dto.Id, out var lazyPoco))
                {
                    this.ApplyReferences(lazyPoco.Value, dto);
                }
            }

            var relinkedCount = this.Relink().Count;

            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug("POCO reference properties updated and {RelinkedCount} POCOs re-linked in {Elapsed} [ms]", relinkedCount, sw.ElapsedMilliseconds);
            }

            sw.Stop();
        }

        /// <summary>
        /// Synchronizes PIM data versions after validating the complete sequence.
        /// </summary>
        /// <param name="versions">The data versions whose null payloads identify deletions.</param>
        /// <remarks>
        /// Validation failures leave the cache and its elements unchanged.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The version sequence is null.</exception>
        /// <exception cref="ArgumentException">A version has a missing, empty, duplicate or mismatched identity.</exception>
        /// <exception cref="NotSupportedException">A payload is not a core element DTO.</exception>
        /// <exception cref="InvalidOperationException">Assembly failed after validation and the cache may be partially updated.</exception>
        public void Synchronize(IEnumerable<PIM.DTO.DataVersion> versions)
        {
            versions = versions ?? throw new ArgumentNullException(nameof(versions));

            var changes = versions as IReadOnlyList<PIM.DTO.DataVersion> ?? versions.ToList();
            var identities = new HashSet<Guid>();

            foreach (var version in changes)
            {
                if (version?.Identity == null || version.Identity.Id == Guid.Empty || !identities.Add(version.Identity.Id))
                {
                    throw new ArgumentException("Every version must have a nonempty, unique data identity.", nameof(versions));
                }

                if (version.Payload == null)
                {
                    continue;
                }

                if (version.Payload is not Core.DTO.Root.Elements.IElement element)
                {
                    throw new NotSupportedException("The assembler accepts only core element DTO payloads.");
                }

                if (element.Id != version.Identity.Id)
                {
                    throw new ArgumentException("An element payload must match its data identity.", nameof(versions));
                }
            }

            try
            {
                this.Synchronize(changes.Select(version => version.Payload).OfType<Core.DTO.Root.Elements.IElement>(),
                    changes.Where(version => version.Payload == null).Select(version => version.Identity.Id));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                throw new InvalidOperationException("Assembly failed after version validation.", exception);
            }
        }

        /// <summary>
        /// Stores the elements of a used commit, then re-links the POCOs that were waiting for them
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the <paramref name="dtos"/></param>
        /// <param name="dtos">The elements of the used commit</param>
        /// <remarks>
        /// A commit is immutable, so an element already stored for <paramref name="usedCommitId"/> is kept, with any references applied by <see cref="ResolveUsedReferences"/>, and its DTO ignored.
        /// The references of a new used element stay unresolved, even when their targets are stored, until <see cref="ResolveUsedReferences"/> is called for it.
        /// What is above the capacity is then evicted, unless a <see cref="DeferUsedElementEviction"/> scope is open.
        /// </remarks>
        /// <returns>The POCOs whose references were re-applied</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="usedCommitId"/> is empty</exception>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="dtos"/> is null</exception>
        public IReadOnlyList<Core.POCO.Root.Elements.IElement> SynchronizeUsed(Guid usedCommitId, IEnumerable<Core.DTO.Root.Elements.IElement> dtos)
        {
            if (usedCommitId == Guid.Empty)
            {
                throw new ArgumentException("A used commit identifier is required", nameof(usedCommitId));
            }

#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(dtos);
#else
            if (dtos == null)
            {
                throw new ArgumentNullException(nameof(dtos));
            }
#endif

            var elementFactory = new ElementFactory();
            var addedCount = 0;

            foreach (var dto in dtos.Where(dto => !this.usedElementStore.TryGetElement(usedCommitId, dto.Id, out _)))
            {
                this.usedElementStore.Add(usedCommitId, elementFactory.Create(dto));
                this.usedElementDtos[(usedCommitId, dto.Id)] = dto;
                addedCount++;
            }

            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug("A total of {AddedCount} used elements of commit {UsedCommitId} have been stored", addedCount, usedCommitId);
            }

            var relinked = this.Relink();
            this.TrimUsedElements();

            return relinked;
        }

        /// <summary>
        /// Queries the DTO a stored used element was created from
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the element</param>
        /// <param name="elementId">The identifier of the element</param>
        /// <param name="dto">The DTO, or <c>null</c> when the element is not stored</param>
        /// <returns><c>true</c> when the element is stored</returns>
        public bool TryGetUsedElementDto(Guid usedCommitId, Guid elementId, out Core.DTO.Root.Elements.IElement dto) => this.usedElementDtos.TryGetValue((usedCommitId, elementId), out dto);

        /// <summary>
        /// Asserts whether the <paramref name="lookup"/> now holds the target of one of the unresolved references of <paramref name="pending"/>.
        /// </summary>
        /// <param name="pending">The element waiting for its targets</param>
        /// <param name="lookup">The lookup the targets are searched in</param>
        /// <returns><c>true</c> when at least one target is held</returns>
        private static bool HasResolvableTarget(PendingElement pending, ElementLookup lookup)
        {
            return pending.UnresolvedReferences.Any(unresolved => lookup.TryGetElement(unresolved.TargetId, out _));
        }

        /// <summary>
        /// Records the references the <paramref name="lookup"/> could not resolve for an element, or forgets the element when it has none.
        /// </summary>
        /// <typeparam name="TKey">The type of the key of the <paramref name="pending"/> elements</typeparam>
        /// <param name="pending">The elements waiting for their targets</param>
        /// <param name="key">The key of the element</param>
        /// <param name="dto">The DTO the element's references were applied from</param>
        /// <param name="lookup">The lookup the references were applied with</param>
        /// <param name="searchCommitIds">The commits searched after a used element's own commit, or empty for an element of the loaded commit</param>
        private static void Track<TKey>(Dictionary<TKey, PendingElement> pending, TKey key, Core.DTO.Root.Elements.IElement dto, ElementLookup lookup, IReadOnlyList<Guid> searchCommitIds)
        {
            if (lookup.UnresolvedReferences.Count == 0)
            {
                pending.Remove(key);
                return;
            }

            pending[key] = new PendingElement(dto, lookup.UnresolvedReferences, searchCommitIds);
        }

        /// <summary>
        /// Applies the references of a DTO to a POCO of the loaded commit and records those it could not resolve or resolved in a used commit.
        /// </summary>
        /// <param name="poco">The POCO of the loaded commit</param>
        /// <param name="dto">The DTO of the <paramref name="poco"/></param>
        private void ApplyReferences(Core.POCO.Root.Elements.IElement poco, Core.DTO.Root.Elements.IElement dto)
        {
            var lookup = new ElementLookup(this.Cache, this.usedElementStore, this.UsedCommitIds);
            poco.UpdateReferenceProperties(dto, lookup);
            Track(this.pendingElements, poco.Id, dto, lookup, []);

            if (lookup.ResolvedUsedElements.Count > 0)
            {
                this.usedLinkedElements[poco.Id] = (dto, lookup.ResolvedUsedElements);
            }
            else
            {
                this.usedLinkedElements.Remove(poco.Id);
            }
        }

        /// <summary>
        /// Applies the references of a DTO to a used POCO and records those it could not resolve.
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the <paramref name="poco"/></param>
        /// <param name="poco">The used POCO</param>
        /// <param name="dto">The DTO of the <paramref name="poco"/></param>
        /// <param name="searchCommitIds">The commits searched after <paramref name="usedCommitId"/>, in order</param>
        private void ApplyUsedReferences(Guid usedCommitId, Core.POCO.Root.Elements.IElement poco, Core.DTO.Root.Elements.IElement dto, IReadOnlyList<Guid> searchCommitIds)
        {
            var lookup = this.CreateUsedLookup(usedCommitId, searchCommitIds);
            poco.UpdateReferenceProperties(dto, lookup);
            Track(this.pendingUsedElements, (usedCommitId, poco.Id), dto, lookup, searchCommitIds);
            this.usedElementTargets[(usedCommitId, poco.Id)] = (searchCommitIds, lookup.ResolvedUsedElements);
        }

        /// <summary>
        /// Creates the lookup that resolves the references of an element of <paramref name="usedCommitId"/>.
        /// </summary>
        /// <param name="usedCommitId">The used commit holding the element</param>
        /// <param name="searchCommitIds">The commits searched after <paramref name="usedCommitId"/>, in order</param>
        /// <returns>A lookup over <paramref name="usedCommitId"/>, then the <paramref name="searchCommitIds"/></returns>
        private ElementLookup CreateUsedLookup(Guid usedCommitId, IReadOnlyList<Guid> searchCommitIds)
        {
            return new ElementLookup(NoLoadedElements, this.usedElementStore, [usedCommitId, .. searchCommitIds]);
        }

        /// <summary>
        /// Closes one <see cref="DeferUsedElementEviction"/> scope, evicting what is above the capacity once none is open
        /// </summary>
        private void EndEvictionDeferral()
        {
            this.evictionDeferrals--;
            this.TrimUsedElements();
        }

        /// <summary>
        /// Drops what the assembler records about evicted used elements and re-applies the references of the elements that pointed to them
        /// </summary>
        /// <param name="evicted">The keys of the evicted used elements</param>
        private void ForgetEvictedUsedElements(IReadOnlyCollection<(Guid UsedCommitId, Guid ElementId)> evicted)
        {
            var evictedKeys = evicted.ToHashSet();

            foreach (var key in evictedKeys)
            {
                this.usedElementDtos.Remove(key);
                this.usedElementTargets.Remove(key);
                this.pendingUsedElements.Remove(key);
            }

            foreach (var (key, resolution) in this.usedElementTargets.Where(entry => entry.Value.Targets.Any(evictedKeys.Contains)).ToList())
            {
                if (this.usedElementStore.TryGetElement(key.UsedCommitId, key.ElementId, out var poco) && this.usedElementDtos.TryGetValue(key, out var dto))
                {
                    this.ApplyUsedReferences(key.UsedCommitId, poco, dto, resolution.SearchCommitIds);
                }
            }

            foreach (var (elementId, link) in this.usedLinkedElements.Where(entry => entry.Value.UsedElements.Any(evictedKeys.Contains)).ToList())
            {
                if (this.Cache.TryGetValue(elementId, out var lazyPoco))
                {
                    this.ApplyReferences(lazyPoco.Value, link.Dto);
                }
            }
        }

        /// <summary>
        /// Pins under <paramref name="owner"/> the <paramref name="keys"/> and every used element reached from them through explicitly resolved references
        /// </summary>
        /// <param name="owner">The identifier of the pin owner</param>
        /// <param name="keys">The keys of the used elements to pin</param>
        private void PinWithTargets(Guid owner, IEnumerable<(Guid UsedCommitId, Guid ElementId)> keys)
        {
            var pinned = keys.ToHashSet();
            var reached = new Queue<(Guid UsedCommitId, Guid ElementId)>(pinned);

            while (reached.Count > 0)
            {
                if (this.usedElementTargets.TryGetValue(reached.Dequeue(), out var resolution))
                {
                    foreach (var target in resolution.Targets.Where(pinned.Add))
                    {
                        reached.Enqueue(target);
                    }
                }
            }

            foreach (var referenced in pinned.GroupBy(element => element.UsedCommitId))
            {
                this.usedElementStore.Pin(owner, referenced.Key, referenced.Select(element => element.ElementId));
            }
        }

        /// <summary>
        /// Re-applies every loaded element with a reference resolved in a used commit, or still unresolved, against the current used commits.
        /// </summary>
        /// <returns>The POCOs whose references were re-applied</returns>
        private List<Core.POCO.Root.Elements.IElement> RebindDependents()
        {
            var dependents = this.pendingElements
                .Where(entry => !this.usedLinkedElements.ContainsKey(entry.Key))
                .Select(entry => new KeyValuePair<Guid, Core.DTO.Root.Elements.IElement>(entry.Key, entry.Value.Dto))
                .Concat(this.usedLinkedElements.Select(entry => new KeyValuePair<Guid, Core.DTO.Root.Elements.IElement>(entry.Key, entry.Value.Dto)))
                .ToList();

            var rebound = new List<Core.POCO.Root.Elements.IElement>();

            foreach (var (elementId, dto) in dependents)
            {
                if (this.Cache.TryGetValue(elementId, out var lazyPoco))
                {
                    this.ApplyReferences(lazyPoco.Value, dto);
                    rebound.Add(lazyPoco.Value);
                }
            }

            rebound.AddRange(this.Relink());

            return rebound;
        }

        /// <summary>
        /// Removes the elements identified by <paramref name="deletedIdentifiers"/> from the Cache and from their owners.
        /// </summary>
        /// <param name="deletedIdentifiers">The identifiers of the deleted elements</param>
        /// <returns>The number of POCOs removed from the Cache</returns>
        private int RemoveDeletedElements(HashSet<Guid> deletedIdentifiers)
        {
            var deletedCount = 0;

            foreach (var identifier in deletedIdentifiers)
            {
                this.pendingElements.Remove(identifier);
                this.usedLinkedElements.Remove(identifier);

                if (!this.Cache.TryRemove(identifier, out var deletedLazyPoco))
                {
                    if (this.logger.IsEnabled(LogLevel.Warning))
                    {
                        this.logger.LogWarning("The element with identifier {Identifier} was not deleted as it could not be found in the cache", identifier);
                    }

                    continue;
                }

                Extensions.ElementExtensions.DetachFromOwner(deletedLazyPoco.Value);
                deletedCount++;

                if (this.logger.IsEnabled(LogLevel.Trace))
                {
                    this.logger.LogTrace("{PocoType} with identifier {Identifier} was deleted", deletedLazyPoco.Value.GetType().Name, identifier);
                }
            }

            return deletedCount;
        }

        /// <summary>
        /// Evicts the unpinned used elements above the capacity, unless a <see cref="DeferUsedElementEviction"/> scope is open, and logs when pinned ones alone exceed it
        /// </summary>
        private void TrimUsedElements()
        {
            if (this.evictionDeferrals > 0)
            {
                return;
            }

            var evicted = this.usedElementStore.Trim();

            if (evicted.Count > 0)
            {
                this.ForgetEvictedUsedElements(evicted);
            }

            if (this.usedElementStore.Count > this.usedElementStore.Capacity && this.logger.IsEnabled(LogLevel.Warning))
            {
                this.logger.LogWarning("{PinnedCount} pinned used elements are kept above the capacity of {Capacity}", this.usedElementStore.Count, this.usedElementStore.Capacity);
            }
        }

        /// <summary>
        /// A scope of <see cref="DeferUsedElementEviction"/>, closed once whatever the number of disposals.
        /// </summary>
        private sealed class EvictionDeferral : IDisposable
        {
            /// <summary>
            /// The assembler whose eviction is deferred, or <c>null</c> once the scope is closed.
            /// </summary>
            private Assembler assembler;

            /// <summary>
            /// Initializes a new instance of the <see cref="EvictionDeferral"/> class.
            /// </summary>
            /// <param name="assembler">The assembler whose eviction is deferred</param>
            public EvictionDeferral(Assembler assembler)
            {
                this.assembler = assembler;
            }

            /// <summary>
            /// Closes the scope, evicting what is above the capacity once no other scope is open.
            /// </summary>
            public void Dispose()
            {
                var deferring = this.assembler;
                this.assembler = null;
                deferring?.EndEvictionDeferral();
            }
        }

        /// <summary>
        /// An element with unresolved references, with the DTO they are re-applied from.
        /// </summary>
        private sealed class PendingElement
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="PendingElement"/> class.
            /// </summary>
            /// <param name="dto">The DTO the element's references are re-applied from</param>
            /// <param name="unresolvedReferences">The references that could not be resolved, in DTO order</param>
            /// <param name="searchCommitIds">The commits searched after a used element's own commit, or empty for an element of the loaded commit</param>
            public PendingElement(Core.DTO.Root.Elements.IElement dto, IReadOnlyList<UnresolvedReference> unresolvedReferences, IReadOnlyList<Guid> searchCommitIds)
            {
                this.Dto = dto;
                this.UnresolvedReferences = unresolvedReferences;
                this.SearchCommitIds = searchCommitIds;
            }

            /// <summary>
            /// Gets the commits searched after a used element's own commit, or empty for an element of the loaded commit
            /// </summary>
            public IReadOnlyList<Guid> SearchCommitIds { get; }

            /// <summary>
            /// Gets the DTO the element's references are re-applied from
            /// </summary>
            public Core.DTO.Root.Elements.IElement Dto { get; }

            /// <summary>
            /// Gets the references that could not be resolved, in DTO order
            /// </summary>
            public IReadOnlyList<UnresolvedReference> UnresolvedReferences { get; }
        }
    }
}
