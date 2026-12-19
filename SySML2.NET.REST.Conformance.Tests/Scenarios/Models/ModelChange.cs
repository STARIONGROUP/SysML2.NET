// ------------------------------------------------------------------------------------------------
// <copyright file="ModelChange.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.PSM.DTO;

    /// <summary>
    /// The difference between the model at a commit and the model at the next commit
    /// </summary>
    public sealed class ModelChange
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ModelChange"/> class
        /// </summary>
        /// <param name="description">
        /// The description of the commit
        /// </param>
        /// <param name="previous">
        /// The model before the commit, empty for the first commit
        /// </param>
        /// <param name="model">
        /// The model that the commit must result in
        /// </param>
        /// <param name="sentIds">
        /// The identifiers of the elements that the request holds, when the server must work out the rest, or <c>null</c> to
        /// send the whole difference
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="previous"/> or <paramref name="model"/> is <c>null</c>
        /// </exception>
        public ModelChange(string description, IReadOnlyList<IElement> previous, IReadOnlyList<IElement> model, IReadOnlyCollection<Guid> sentIds = null)
        {
            this.Description = description;
            this.Previous = previous ?? throw new ArgumentNullException(nameof(previous));
            this.Model = model ?? throw new ArgumentNullException(nameof(model));
            this.Changed = ModelBuilder.Changed(previous, model);
            this.DeletedIds = [.. previous.Select(element => element.Id).Except(model.Select(element => element.Id))];

            var differentIds = this.Changed.Select(element => element.Id).Concat(this.DeletedIds).ToHashSet();
            this.SentIds = sentIds == null ? differentIds : differentIds.Intersect(sentIds).ToHashSet();
            this.ConsequenceIds = differentIds.Except(this.SentIds).ToHashSet();
        }

        /// <summary>
        /// Gets the description of the commit
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Gets the model before the commit
        /// </summary>
        public IReadOnlyList<IElement> Previous { get; }

        /// <summary>
        /// Gets the model that the commit must result in
        /// </summary>
        public IReadOnlyList<IElement> Model { get; }

        /// <summary>
        /// Gets the elements that the commit creates or updates, as they are after it
        /// </summary>
        public IReadOnlyList<IElement> Changed { get; }

        /// <summary>
        /// Gets the identifiers of the elements that the commit deletes
        /// </summary>
        public IReadOnlyList<Guid> DeletedIds { get; }

        /// <summary>
        /// Gets the identifiers of the elements that the request holds
        /// </summary>
        public IReadOnlySet<Guid> SentIds { get; }

        /// <summary>
        /// Gets the identifiers of the elements that the server must change or delete as a consequence of the request
        /// </summary>
        public IReadOnlySet<Guid> ConsequenceIds { get; }

        /// <summary>
        /// Gets the elements that the request holds as created or updated
        /// </summary>
        public IReadOnlyList<IElement> SentElements => [.. this.Changed.Where(element => this.SentIds.Contains(element.Id))];

        /// <summary>
        /// Gets the identifiers of the elements that the request holds as deleted
        /// </summary>
        public IReadOnlyList<Guid> SentDeletedIds => [.. this.DeletedIds.Where(this.SentIds.Contains)];

        /// <summary>
        /// Describes how data differs between two commits, in the terms of <c>ChangeType</c> of Clause 7.2.3
        /// </summary>
        /// <param name="id">
        /// The identifier of the data
        /// </param>
        /// <param name="isInBase">
        /// Whether the first commit holds the data
        /// </param>
        /// <param name="isInCompare">
        /// Whether the second commit holds the data
        /// </param>
        /// <returns>
        /// The description
        /// </returns>
        public static string Describe(Guid? id, bool isInBase, bool isInCompare) => (isInBase, isInCompare) switch
        {
            (false, true) => $"CREATED {id}",
            (true, true) => $"UPDATED {id}",
            (true, false) => $"DELETED {id}",
            _ => $"NEITHER {id}"
        };

        /// <summary>
        /// Describes every element that differs, sent or not
        /// </summary>
        /// <returns>
        /// The descriptions
        /// </returns>
        public IReadOnlyList<string> Describe()
        {
            var previousIds = this.Previous.Select(element => element.Id).ToHashSet();

            return
            [
                .. this.Changed.Select(element => Describe(element.Id, previousIds.Contains(element.Id), true)),
                .. this.DeletedIds.Select(id => Describe(id, true, false))
            ];
        }

        /// <summary>
        /// Creates the request for the commit
        /// </summary>
        /// <returns>
        /// The <see cref="CommitRequest"/>, in which a deletion has no payload
        /// </returns>
        public CommitRequest ToCommitRequest()
        {
            var request = ModelBuilder.ToCommitRequest(this.SentElements, this.Description);
            request.Change.AddRange(this.SentDeletedIds.Select(id => new DataVersionRequest { Identity = new DataIdentityRequest { Id = id } }));

            return request;
        }
    }
}
