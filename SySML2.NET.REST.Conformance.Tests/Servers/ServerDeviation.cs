// ------------------------------------------------------------------------------------------------
// <copyright file="ServerDeviation.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System;

    /// <summary>
    /// A known way in which a server deviates from the specification
    /// </summary>
    public sealed class ServerDeviation
    {
        /// <summary>
        /// Gets the short name of the deviation
        /// </summary>
        public required string Title { get; init; }

        /// <summary>
        /// Gets the operations that show the deviation
        /// </summary>
        public required string Operations { get; init; }

        /// <summary>
        /// Gets what the specification requires
        /// </summary>
        public required string Expected { get; init; }

        /// <summary>
        /// Gets what the server does
        /// </summary>
        public required string Observed { get; init; }

        /// <summary>
        /// Gets the part of the specification that requires it
        /// </summary>
        public required string Specification { get; init; }

        /// <summary>
        /// Gets the issue that reports the deviation to the project of the server, or <c>null</c> when it is not reported
        /// </summary>
        public string UpstreamIssue { get; init; }

        /// <summary>
        /// Gets how the specification document and the OpenAPI document conflict on the subject, or <c>null</c> when they agree
        /// </summary>
        public string SpecificationConflict { get; init; }

        /// <summary>
        /// Gets a value indicating whether a response with this deviation cannot be read by a conforming client
        /// </summary>
        public bool PreventsReading { get; init; }

        /// <summary>
        /// Gets the predicate that decides whether the deviation explains an observation
        /// </summary>
        public required Predicate<Observation> Explains { get; init; }

        /// <summary>
        /// Returns the deviation for a report
        /// </summary>
        /// <returns>
        /// The title and the upstream issue
        /// </returns>
        public override string ToString() => $"{this.Title} ({this.UpstreamIssue ?? "not reported upstream"})";
    }
}
