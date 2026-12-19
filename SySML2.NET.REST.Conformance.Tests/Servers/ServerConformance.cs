// ------------------------------------------------------------------------------------------------
// <copyright file="ServerConformance.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The set of <see cref="ConformancePoint"/>s a server claims, where a claim on a whole service includes its read conformance
    /// </summary>
    public sealed class ServerConformance
    {
        /// <summary>
        /// The read conformance point included in each whole-service conformance point
        /// </summary>
        private static readonly Dictionary<ConformancePoint, ConformancePoint> ReadPointOfService = new()
        {
            [ConformancePoint.ProjectService] = ConformancePoint.ProjectServiceRead,
            [ConformancePoint.ProjectDataVersioningService] = ConformancePoint.ProjectDataVersioningServiceRead,
            [ConformancePoint.QueryService] = ConformancePoint.QueryServiceRead,
            [ConformancePoint.ProjectUsageService] = ConformancePoint.ProjectUsageServiceRead
        };

        /// <summary>
        /// Initializes a new instance of the <see cref="ServerConformance"/> class
        /// </summary>
        /// <param name="claimedPoints">
        /// The conformance points the server claims
        /// </param>
        private ServerConformance(IEnumerable<ConformancePoint> claimedPoints)
        {
            var points = claimedPoints.ToHashSet();
            points.UnionWith(points.Where(ReadPointOfService.ContainsKey).Select(point => ReadPointOfService[point]).ToList());

            this.ClaimedPoints = points;
        }

        /// <summary>
        /// Gets the claimed conformance points, read conformance included
        /// </summary>
        public IReadOnlySet<ConformancePoint> ClaimedPoints { get; }

        /// <summary>
        /// Parses a comma-separated list of <see cref="ConformancePoint"/> names, where a missing or blank list claims every point
        /// </summary>
        /// <param name="claim">
        /// The comma-separated names, matched case-insensitively
        /// </param>
        /// <returns>
        /// The parsed <see cref="ServerConformance"/>
        /// </returns>
        /// <exception cref="FormatException">
        /// Thrown when a name is not a <see cref="ConformancePoint"/>
        /// </exception>
        public static ServerConformance Parse(string claim)
        {
            if (string.IsNullOrWhiteSpace(claim))
            {
                return new ServerConformance(Enum.GetValues<ConformancePoint>());
            }

            var names = claim.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var unknownNames = names.Where(name => !Enum.TryParse<ConformancePoint>(name, true, out _)).ToList();

            return unknownNames.Count == 0
                ? new ServerConformance(names.Select(name => Enum.Parse<ConformancePoint>(name, true)))
                : throw new FormatException($"Unknown conformance point(s) {string.Join(", ", unknownNames)}; expected any of {string.Join(", ", Enum.GetNames<ConformancePoint>())}");
        }

        /// <summary>
        /// Gets the points of <paramref name="requiredPoints"/> the server does not claim
        /// </summary>
        /// <param name="requiredPoints">
        /// The conformance points an operation needs
        /// </param>
        /// <returns>
        /// The unclaimed points, empty when every required point is claimed
        /// </returns>
        public IReadOnlyList<ConformancePoint> QueryUnclaimed(IEnumerable<ConformancePoint> requiredPoints)
        {
            return requiredPoints.Where(point => !this.ClaimedPoints.Contains(point)).ToList();
        }
    }
}
