// ------------------------------------------------------------------------------------------------
// <copyright file="ServerReport.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using SySML2.NET.REST.Conformance.Tests.Servers;

    /// <summary>
    /// The report of one run against a server in Markdown, which is written to a file because the test runner drops
    /// what is written after the last test
    /// </summary>
    /// <param name="Server">
    /// The server
    /// </param>
    /// <param name="SeedProjectId">
    /// The identifier of the project that held the seed model
    /// </param>
    /// <param name="ObservedDeviations">
    /// The known deviations that were observed
    /// </param>
    /// <param name="UntriagedObservations">
    /// The unmet expectations that no known deviation explained
    /// </param>
    /// <param name="UnobservedDeviations">
    /// The known deviations that were not observed
    /// </param>
    /// <param name="RemainingProjectIds">
    /// The identifiers of the created projects that could not be deleted
    /// </param>
    /// <param name="UncoveredOperations">
    /// The operations that the run did not call with every outcome they declare
    /// </param>
    public sealed record ServerReport(ITestServer Server, Guid SeedProjectId, IReadOnlyList<ServerDeviation> ObservedDeviations, IReadOnlyList<string> UntriagedObservations, IReadOnlyList<ServerDeviation> UnobservedDeviations, IReadOnlyList<Guid> RemainingProjectIds, IReadOnlyList<string> UncoveredOperations)
    {
        /// <summary>
        /// Returns the Markdown of the report
        /// </summary>
        /// <returns>
        /// A heading for the server and one section per kind of finding
        /// </returns>
        public override string ToString()
        {
            List<string> lines =
            [
                $"## {this.Server.Name} {this.Server.Version}",
                string.Empty,
                $"Seed project: `{this.SeedProjectId}`",
                .. Section($"Unknown deviations, to be triaged: {this.UntriagedObservations.Count}", this.UntriagedObservations.Select(observation => $"    {observation}")),
                .. Section($"Known deviations observed: {this.ObservedDeviations.Count} of {this.Server.Deviations.Count}", this.ObservedDeviations.Select(FormatDeviation)),
                .. Section($"Known deviations not observed: {this.UnobservedDeviations.Count}", this.UnobservedDeviations.Select(FormatDeviation)),
                .. Section($"Projects left on the server: {this.RemainingProjectIds.Count}", this.RemainingProjectIds.Select(projectId => $"- `{projectId}`")),
                .. Section($"Operations not covered: {this.UncoveredOperations.Count}", this.UncoveredOperations.Select(operation => $"- `{operation}`"))
            ];

            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// Writes the report to <c>conformance-{server}.md</c>, replacing the report of an earlier run
        /// </summary>
        /// <param name="directory">
        /// The directory to write to
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        public Task WriteAsync(string directory)
        {
            return File.WriteAllTextAsync(Path.Combine(directory, $"conformance-{this.Server.Name}.md"), $"{this}{Environment.NewLine}{Environment.NewLine}Run: {DateTimeOffset.Now:u}{Environment.NewLine}");
        }

        /// <summary>
        /// Formats a known deviation as a list item that links to its upstream issue
        /// </summary>
        /// <param name="deviation">
        /// The known deviation
        /// </param>
        /// <returns>
        /// The list item
        /// </returns>
        private static string FormatDeviation(ServerDeviation deviation)
        {
            return deviation.UpstreamIssue == null ? $"- {deviation.Title} (not reported upstream)" : $"- [{deviation.Title}]({deviation.UpstreamIssue})";
        }

        /// <summary>
        /// Creates a section with a heading, followed by its items when there are any
        /// </summary>
        /// <param name="heading">
        /// The heading, which states the number of items
        /// </param>
        /// <param name="items">
        /// The formatted items
        /// </param>
        /// <returns>
        /// The lines of the section
        /// </returns>
        private static IEnumerable<string> Section(string heading, IEnumerable<string> items)
        {
            List<string> itemLines = [.. items];

            return itemLines.Count == 0 ? [string.Empty, $"### {heading}"] : [string.Empty, $"### {heading}", string.Empty, .. itemLines];
        }
    }
}
