// ------------------------------------------------------------------------------------------------
// <copyright file="ModelBuilder.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Extensions;
    using SysML2.NET.Extensions.Core.DTO.Comparers;
    using SysML2.NET.PSM.DTO;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;
    using PocoElement = SysML2.NET.Core.POCO.Root.Elements.IElement;
    using PocoRelationship = SysML2.NET.Core.POCO.Root.Elements.IRelationship;

    /// <summary>
    /// Builds the model of the scenario step by step: POCOs with deterministic ids, wired by the caller with
    /// <c>AssignOwnership</c>, then converted to DTOs, including derived values, once a step is complete
    /// </summary>
    /// <remarks>
    /// The DTOs are produced from POCOs because a DTO cannot hold the values of members that a derived property
    /// redefines, such as <c>OwningMembership.memberElement</c>, which the payload must still carry. One builder holds
    /// the whole model, so a later step can wire into the elements of an earlier one.
    /// </remarks>
    public sealed class ModelBuilder
    {
        /// <summary>
        /// The prefix of the names that the ids of the current step are derived from
        /// </summary>
        private string scope;

        /// <summary>
        /// The namespace UUID that the ids are derived in
        /// </summary>
        private readonly Guid namespaceId;

        /// <summary>
        /// The created elements with their conversion, in creation order
        /// </summary>
        private readonly List<(string Name, PocoElement Poco, Func<DtoElement> Convert)> entries = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="ModelBuilder"/> class
        /// </summary>
        /// <param name="scope">
        /// The prefix of the names that the ids of the first step are derived from, e.g. the step name
        /// </param>
        public ModelBuilder(string scope) : this(scope, DeterministicGuid.ScenarioNamespace)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ModelBuilder"/> class that derives its ids in a namespace of its own
        /// </summary>
        /// <param name="scope">
        /// The prefix of the names that the ids of the first step are derived from, e.g. the step name
        /// </param>
        /// <param name="namespaceId">
        /// The namespace UUID that the ids are derived in, e.g. the identifier of the project the model is committed to
        /// </param>
        public ModelBuilder(string scope, Guid namespaceId)
        {
            this.scope = scope;
            this.namespaceId = namespaceId;
        }

        /// <summary>
        /// Gets every created element, in creation order, with the scoped name its id is derived from
        /// </summary>
        public IReadOnlyList<(string Name, PocoElement Element)> Elements => [.. this.entries.Select(entry => (entry.Name, entry.Poco))];

        /// <summary>
        /// Selects the elements that a commit must send: those that are new, or whose DTO differs from the one of the
        /// previous commit under <c>ComparerProvider</c>
        /// </summary>
        /// <param name="previous">
        /// The model at the previous commit
        /// </param>
        /// <param name="current">
        /// The model as it must be after the commit
        /// </param>
        /// <returns>
        /// The new and changed elements of <paramref name="current"/>, in its order
        /// </returns>
        public static IReadOnlyList<DtoElement> Changed(IReadOnlyList<DtoElement> previous, IReadOnlyList<DtoElement> current)
        {
            var previousById = previous.ToDictionary(element => element.Id);

            return current
                .Where(element => !previousById.TryGetValue(element.Id, out var before) || before.GetType() != element.GetType() || !ComparerProvider.Resolve(element).Equals(before, element))
                .ToList();
        }

        /// <summary>
        /// Creates the commit request that creates or replaces the given elements
        /// </summary>
        /// <param name="elements">
        /// The DTOs to commit
        /// </param>
        /// <param name="description">
        /// The description of the commit
        /// </param>
        /// <returns>
        /// The <see cref="CommitRequest"/>, one change per element
        /// </returns>
        public static CommitRequest ToCommitRequest(IEnumerable<DtoElement> elements, string description)
        {
            return new CommitRequest
            {
                Description = description,
                Change = elements.Select(element => new DataVersionRequest
                {
                    Identity = new DataIdentityRequest { Id = element.Id },
                    Payload = element
                }).ToList()
            };
        }

        /// <summary>
        /// Starts the next step: the ids of the elements created from now on are derived from names in
        /// <paramref name="stepScope"/>
        /// </summary>
        /// <param name="stepScope">
        /// The prefix of the names of the step, e.g. <c>core</c>
        /// </param>
        public void BeginStep(string stepScope)
        {
            this.scope = stepScope;
        }

        /// <summary>
        /// Creates a POCO with a deterministic <c>Id</c> and <c>ElementId</c>, and records its conversion to a DTO
        /// </summary>
        /// <typeparam name="TPoco">
        /// The POCO type
        /// </typeparam>
        /// <param name="name">
        /// The name the id is derived from, unique within the scope
        /// </param>
        /// <param name="toDto">
        /// The generated <c>ToDto</c> extension of <typeparamref name="TPoco"/>, e.g. <c>PackageExtensions.ToDto</c>
        /// </param>
        /// <returns>
        /// The created POCO
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="name"/> is already used in the scope
        /// </exception>
        public TPoco Create<TPoco>(string name, DtoConversion<TPoco> toDto) where TPoco : PocoElement, new()
        {
            var scopedName = $"{this.scope}/{name}";

            if (this.entries.Exists(entry => entry.Name == scopedName))
            {
                throw new ArgumentException($"The name {name} is already used in scope {this.scope}", nameof(name));
            }

            var poco = new TPoco
            {
                Id = DeterministicGuid.Create(this.namespaceId, scopedName)
            };

            poco.ElementId = poco.Id.ToString();

            this.entries.Add((scopedName, poco, () => toDto(poco, true, null)));

            return poco;
        }

        /// <summary>
        /// Deletes an element with everything that goes with it: what it owns, and the relationships that have it as target,
        /// transitively
        /// </summary>
        /// <param name="element">
        /// The element
        /// </param>
        /// <exception cref="ArgumentException">
        /// Thrown when this builder did not create the element
        /// </exception>
        public void Delete(PocoElement element)
        {
            if (!this.entries.Exists(entry => entry.Poco == element))
            {
                throw new ArgumentException("The element is not in the model", nameof(element));
            }

            var relationships = this.entries.Select(entry => entry.Poco).OfType<PocoRelationship>().ToList();
            var deleted = new HashSet<PocoElement> { element };
            var pending = new Queue<PocoElement>(deleted);

            while (pending.TryDequeue(out var current))
            {
                var incoming = relationships.Where(relationship => relationship.Target.Contains(current));
                var ownedRelated = (current as PocoRelationship)?.OwnedRelatedElement ?? [];

                foreach (var next in incoming.Concat(current.OwnedRelationship).Concat(ownedRelated).Where(deleted.Add))
                {
                    pending.Enqueue(next);
                }
            }

            foreach (var relationship in deleted.OfType<PocoRelationship>().Where(relationship => relationship.OwningRelatedElement is { } owner && !deleted.Contains(owner)))
            {
                relationship.OwningRelatedElement.RemoveOwnedRelationship(relationship);
            }

            this.entries.RemoveAll(entry => deleted.Contains(entry.Poco));
        }

        /// <summary>
        /// Finds a created element by the scoped name its id is derived from, e.g. <c>core/f</c>
        /// </summary>
        /// <typeparam name="TPoco">
        /// The POCO type of the element
        /// </typeparam>
        /// <param name="scopedName">
        /// The scope and name of the element
        /// </param>
        /// <returns>
        /// The element
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when no element of <typeparamref name="TPoco"/> was created under <paramref name="scopedName"/>
        /// </exception>
        public TPoco Find<TPoco>(string scopedName) where TPoco : PocoElement
        {
            return this.entries.Find(entry => entry.Name == scopedName).Poco is TPoco element
                ? element
                : throw new ArgumentException($"No {typeof(TPoco).Name} was created as {scopedName}", nameof(scopedName));
        }

        /// <summary>
        /// Converts every created POCO to its DTO, including derived values
        /// </summary>
        /// <returns>
        /// The DTOs, in creation order
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when an element cannot be converted, naming that element
        /// </exception>
        public IReadOnlyList<DtoElement> ToDtos()
        {
            return [.. this.entries.Select(entry => Convert(entry.Name, entry.Convert))];
        }

        /// <summary>
        /// Converts one element, naming it when that fails
        /// </summary>
        /// <param name="name">
        /// The scoped name of the element
        /// </param>
        /// <param name="convert">
        /// The conversion of the element
        /// </param>
        /// <returns>
        /// The DTO
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the element cannot be converted
        /// </exception>
        private static DtoElement Convert(string name, Func<DtoElement> convert)
        {
            try
            {
                return convert();
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException($"{name} cannot be converted to a DTO: {exception.Message}", exception);
            }
        }
    }
}
