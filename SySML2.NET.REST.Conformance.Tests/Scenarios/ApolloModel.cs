// ------------------------------------------------------------------------------------------------
// <copyright file="ApolloModel.cs" company="Starion Group S.A.">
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

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Serializer.Json;

    /// <summary>
    /// The excerpt of the Apollo 11 SysML v2 Model of Airbus in <c>Scenarios/Data/Apollo11</c>, which is licensed under
    /// the Mozilla Public License 2.0
    /// </summary>
    public static class ApolloModel
    {
        /// <summary>
        /// The elements, read on first use
        /// </summary>
        private static readonly Lazy<IReadOnlyList<IElement>> LazyElements = new(ReadElements);

        /// <summary>
        /// Gets the names of the packages, each one after the packages it depends on
        /// </summary>
        public static IReadOnlyList<string> PackageNames { get; } =
        [
            "CoSMAQuantitiesAndUnitsPackage",
            "CoSMAPackage",
            "StakeholderNeedsPackage",
            "StakeholderPackage",
            "CapabilitiesPackage",
            "OperationsPackage",
            "MissionPhasesPackage",
            "TechnicalPortsPackage"
        ];

        /// <summary>
        /// Gets the mandatory derived properties that <c>elements.json</c> leaves empty
        /// </summary>
        public static IReadOnlyCollection<string> UnderivedProperties { get; } =
        [
            "conjugatedPortDefinition",
            "eventOccurrence",
            "exhibitedState",
            "instantiatedType",
            "performedAction",
            "portDefinition",
            "result",
            "subjectParameter"
        ];

        /// <summary>
        /// Gets the paths of the textual notation, in the order of <see cref="PackageNames"/>
        /// </summary>
        public static IReadOnlyList<string> Paths => [.. PackageNames.Select(name => QueryPath($"{name}.sysml"))];

        /// <summary>
        /// Gets the elements
        /// </summary>
        public static IReadOnlyList<IElement> Elements => LazyElements.Value;

        /// <summary>
        /// Describes an element by what does not depend on its identifier
        /// </summary>
        /// <param name="element">
        /// The element
        /// </param>
        /// <returns>
        /// The metaclass, the declared name and the number of owned relationships
        /// </returns>
        public static string Describe(IElement element)
        {
            ArgumentNullException.ThrowIfNull(element);

            return $"{element.GetType().Name} '{element.DeclaredName}' with {element.OwnedRelationship.Count} owned relationships";
        }

        /// <summary>
        /// Compares elements that carry identifiers of their own with the model
        /// </summary>
        /// <param name="actual">
        /// The elements that a server answered
        /// </param>
        /// <returns>
        /// The differences by <see cref="Describe"/>, empty when the elements are those of the model
        /// </returns>
        public static IReadOnlyList<string> QueryDescriptionDifferences(IEnumerable<IElement> actual)
        {
            var expectedCounts = Elements.CountBy(Describe).ToDictionary();
            var actualCounts = actual.CountBy(Describe).ToDictionary();

            return
            [
                .. expectedCounts.Keys.Union(actualCounts.Keys)
                    .Select(text => (Text: text, Expected: expectedCounts.GetValueOrDefault(text), Actual: actualCounts.GetValueOrDefault(text)))
                    .Where(entry => entry.Expected != entry.Actual)
                    .Select(entry => $"expected {entry.Expected}, got {entry.Actual}: {entry.Text}")
            ];
        }

        /// <summary>
        /// Queries whether a response lacks no more than what <c>elements.json</c> lacks
        /// </summary>
        /// <param name="violation">
        /// The violation of a response
        /// </param>
        /// <returns>
        /// <c>true</c> when every missing property is one of the <see cref="UnderivedProperties"/>
        /// </returns>
        public static bool IsInherent(ContractViolation violation)
        {
            return violation?.Error is { Keyword: "required" } error && error.MissingProperties.Count > 0 && error.MissingProperties.All(UnderivedProperties.Contains);
        }

        /// <summary>
        /// Gets the path of a file of the model in the output folder
        /// </summary>
        /// <param name="fileName">
        /// The name of the file
        /// </param>
        /// <returns>
        /// The path
        /// </returns>
        private static string QueryPath(string fileName) => Path.Combine(TestContext.CurrentContext.TestDirectory, "Scenarios", "Data", "Apollo11", fileName);

        /// <summary>
        /// Reads the elements from <c>elements.json</c>
        /// </summary>
        /// <returns>
        /// The elements
        /// </returns>
        private static List<IElement> ReadElements()
        {
            using var stream = File.OpenRead(QueryPath("elements.json"));

            return [.. new DeSerializer().DeSerialize(stream, SerializationModeKind.JSON, SerializationTargetKind.PSM, true).Cast<IElement>()];
        }
    }
}
