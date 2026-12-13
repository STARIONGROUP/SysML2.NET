// ------------------------------------------------------------------------------------------------
// <copyright file="ModelCoverage.cs" company="Starion Group S.A.">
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

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;

    /// <summary>
    /// The parts of the metamodel that a sequence of commits leaves out: metaclasses without an instance, properties never
    /// sent with another value than their default or never changed, and enumeration literals never sent
    /// </summary>
    public sealed class ModelCoverage
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ModelCoverage"/> class
        /// </summary>
        /// <param name="commits">
        /// The elements that each commit sends
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="commits"/> is <c>null</c>
        /// </exception>
        public ModelCoverage(IEnumerable<IReadOnlyList<DtoElement>> commits)
        {
            ArgumentNullException.ThrowIfNull(commits);

            var elements = commits.SelectMany(commit => commit).ToList();
            var versions = elements.GroupBy(element => element.Id).Select(version => version.ToList()).ToList();
            var metaclasses = elements.Select(element => element.GetType()).ToHashSet();
            var exempted = DtoMetadata.DeclaredProperties.Where(property => !FixedProperties.ContainsKey(property.Name)).ToList();

            this.MissingMetaclasses = [.. DtoMetadata.ConcreteClasses.Where(type => !metaclasses.Contains(type)).Select(type => type.Name)];

            this.UnsetProperties = [.. exempted
                .Where(property => !elements.Exists(element => property.Interface.IsInstanceOfType(element) && !DtoMetadata.ValueEquals(property.ValueOf(element), property.ValueOf(Activator.CreateInstance(element.GetType())))))
                .Select(property => property.Name)];

            this.UnchangedProperties = [.. exempted
                .Where(property => !UnchangeableProperties.ContainsKey(property.Name))
                .Where(property => !versions.Exists(version => property.Interface.IsInstanceOfType(version[0]) && version.Skip(1).Any(later => !DtoMetadata.ValueEquals(property.ValueOf(later), property.ValueOf(version[0])))))
                .Select(property => property.Name)];

            var enumerations = DtoMetadata.DeclaredProperties.Where(property => (Nullable.GetUnderlyingType(property.Property.PropertyType) ?? property.Property.PropertyType).IsEnum).ToList();
            var sentLiterals = elements.SelectMany(element => enumerations.Where(property => property.Interface.IsInstanceOfType(element)).Select(property => property.ValueOf(element))).Where(literal => literal != null).ToHashSet();

            this.MissingLiterals = [.. enumerations
                .Select(property => Nullable.GetUnderlyingType(property.Property.PropertyType) ?? property.Property.PropertyType)
                .Distinct()
                .SelectMany(enumeration => Enum.GetValues(enumeration).Cast<object>())
                .Where(literal => !sentLiterals.Contains(literal))
                .Select(literal => $"{literal.GetType().Name}.{literal}")];
        }

        /// <summary>
        /// Gets the properties whose value a constraint of the metamodel fixes to their default, by the constraint
        /// </summary>
        public static IReadOnlyDictionary<string, string> FixedProperties { get; } = new Dictionary<string, string>
        {
            ["CollectExpression.Operator"] = "KerML validateCollectExpressionOperator",
            ["FeatureChainExpression.Operator"] = "KerML validateFeatureChainExpressionOperator",
            ["IndexExpression.Operator"] = "KerML validateIndexExpressionOperator",
            ["SelectExpression.Operator"] = "KerML validateSelectExpressionOperator",
            ["ConnectionDefinition.IsSufficient"] = "SysML validateConnectionDefinitionIsSufficient",
            ["EnumerationDefinition.IsVariation"] = "SysML validateEnumerationDefinitionIsVariation",
            ["Expose.IsImportAll"] = "SysML validateExposeIsImportAll",
            ["Expose.Visibility"] = "SysML validateExposeVisibility",
            ["FramedConcernMembership.Kind"] = "SysML validateFramedConcernMembershipConstraintKind",
            ["RequirementVerificationMembership.Kind"] = "SysML validateRequirementVerificationMembershipKind"
        };

        /// <summary>
        /// Gets the properties that the metamodel forbids to change, by the clause that says so
        /// </summary>
        public static IReadOnlyDictionary<string, string> UnchangeableProperties { get; } = new Dictionary<string, string>
        {
            ["Element.ElementId"] = "KerML 8.3.2.1.2: it must not change during the lifetime of the Element"
        };

        /// <summary>
        /// Gets the names of the concrete metaclasses of which no instance is sent
        /// </summary>
        public IReadOnlyList<string> MissingMetaclasses { get; }

        /// <summary>
        /// Gets the names of the enumeration literals that no property is sent with
        /// </summary>
        public IReadOnlyList<string> MissingLiterals { get; }

        /// <summary>
        /// Gets the names of the properties that no commit changes, other than the fixed and the unchangeable ones
        /// </summary>
        public IReadOnlyList<string> UnchangedProperties { get; }

        /// <summary>
        /// Gets the names of the properties never sent with another value than their default, other than the fixed ones
        /// </summary>
        public IReadOnlyList<string> UnsetProperties { get; }
    }
}
