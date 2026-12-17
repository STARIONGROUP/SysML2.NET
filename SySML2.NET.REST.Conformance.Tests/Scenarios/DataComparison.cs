// ------------------------------------------------------------------------------------------------
// <copyright file="DataComparison.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    using SysML2.NET.Common;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.Serializer.Json;

    /// <summary>
    /// Compares the data that a server answers with the data that was sent to it
    /// </summary>
    public static class DataComparison
    {
        /// <summary>
        /// The number of characters that a message shows of a value
        /// </summary>
        private const int MaximumValueLength = 160;

        /// <summary>
        /// Compares data by identifier, and then property by property without the derived properties
        /// </summary>
        /// <param name="expected">
        /// The data that was sent
        /// </param>
        /// <param name="actual">
        /// The data that a server answered
        /// </param>
        /// <returns>
        /// The differences, one for each kind of data and property with an example, empty when the data is the same
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="expected"/> is <c>null</c>
        /// </exception>
        public static IReadOnlyList<string> QueryDifferences(IReadOnlyCollection<IIdentified> expected, IEnumerable<IIdentified> actual)
        {
            ArgumentNullException.ThrowIfNull(expected);

            var actualById = actual.ToLookup(data => data.Id);
            var expectedIds = expected.Select(data => data.Id).ToHashSet();

            var unmatched = expected.Where(data => actualById[data.Id].Count() != 1).Select(data => $"expected 1, got {actualById[data.Id].Count()}: {data.GetType().Name} {data.Id}")
                .Concat(actualById.Where(group => !expectedIds.Contains(group.Key)).Select(group => $"expected 0, got {group.Count()}: {group.First().GetType().Name} {group.Key}"));

            var properties = expected.Where(data => actualById[data.Id].Count() == 1)
                .SelectMany(data => QueryPropertyDifferences(data, actualById[data.Id].Single()))
                .GroupBy(difference => difference.Property)
                .Select(group => $"{group.Key} differs on {group.Count()} elements, for example {group.First().Detail}");

            return [.. unmatched, .. properties];
        }

        /// <summary>
        /// Compares two versions of the same data
        /// </summary>
        /// <param name="expected">
        /// The data that was sent
        /// </param>
        /// <param name="actual">
        /// The data that a server answered
        /// </param>
        /// <returns>
        /// The kind of data and name of each property that differs, with both values
        /// </returns>
        private static IEnumerable<(string Property, string Detail)> QueryPropertyDifferences(IIdentified expected, IIdentified actual)
        {
            var expectedJson = JsonNode.Parse(Serialize(expected)).AsObject();
            var actualJson = JsonNode.Parse(Serialize(actual)).AsObject();

            return expectedJson.Select(property => property.Key).Union(actualJson.Select(property => property.Key))
                .Where(name => !JsonNode.DeepEquals(expectedJson[name], actualJson[name]))
                .Select(name => ($"{expected.GetType().Name}.{name}", $"{expected.Id}: expected {Shorten(expectedJson[name])}, got {Shorten(actualJson[name])}"));
        }

        /// <summary>
        /// Serializes data without its derived properties, which a server need not keep up to date
        /// </summary>
        /// <param name="data">
        /// The data
        /// </param>
        /// <returns>
        /// The JSON
        /// </returns>
        private static string Serialize(IIdentified data)
        {
            using var stream = new MemoryStream();
            var serializer = new Serializer();

            if (data is IResponse response)
            {
                serializer.SerializeResponse(response, SerializationModeKind.JSON, false, stream, new JsonWriterOptions());
            }
            else
            {
                serializer.Serialize(data, SerializationModeKind.JSON, false, stream, new JsonWriterOptions());
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }

        /// <summary>
        /// Shortens a value for a message
        /// </summary>
        /// <param name="value">
        /// The value
        /// </param>
        /// <returns>
        /// The JSON of the value, cut off after <see cref="MaximumValueLength"/> characters
        /// </returns>
        private static string Shorten(JsonNode value)
        {
            var text = value?.ToJsonString() ?? "null";

            return text.Length > MaximumValueLength ? $"{text[..MaximumValueLength]}…" : text;
        }
    }
}
