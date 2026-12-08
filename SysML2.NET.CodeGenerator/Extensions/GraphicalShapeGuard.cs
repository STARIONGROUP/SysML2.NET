// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeGuard.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;

    /// <summary>
    /// A condition on a property of the element a shape presents, which selects that shape over the others for the same metaclass.
    /// </summary>
    public sealed class GraphicalShapeGuard
    {
        /// <summary>
        /// Matches a guard condition, capturing its property path, its test and the test's operand.
        /// </summary>
        private static readonly Regex ConditionPattern = new(
            @"^(?<path>\w+(?:\.\w+)*) (?:(?<test>=|<>) (?<value>\w+)|(?<test>is not empty|is empty)|(?<test>has at most|is not kind of|is kind of) (?<value>\w+))$",
            RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalShapeGuard" /> class.
        /// </summary>
        /// <param name="propertyPath">The metamodel property, or a dot-separated path of single-valued properties, the guard tests.</param>
        /// <param name="kind">The test applied to the property.</param>
        /// <param name="value">The operand of the test, or <see langword="null" /> for an emptiness test.</param>
        /// <exception cref="ArgumentException">Thrown when the path is blank, or when the operand is blank for a test that needs one.</exception>
        private GraphicalShapeGuard(string propertyPath, GraphicalShapeGuardKind kind, string value)
        {
            if (string.IsNullOrWhiteSpace(propertyPath))
            {
                throw new ArgumentException("The property path is required.", nameof(propertyPath));
            }

            if (kind is not (GraphicalShapeGuardKind.IsEmpty or GraphicalShapeGuardKind.IsNotEmpty) && string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("The test needs an operand.", nameof(value));
            }

            this.PropertyPath = propertyPath;
            this.Kind = kind;
            this.Value = value;
        }

        /// <summary>
        /// Gets the metamodel property, or dot-separated path of single-valued properties, the guard tests.
        /// </summary>
        public string PropertyPath { get; }

        /// <summary>
        /// Gets the test applied to the property.
        /// </summary>
        public GraphicalShapeGuardKind Kind { get; }

        /// <summary>
        /// Gets the operand of the test: a Boolean value, an enumeration literal, a count or a metaclass name; <see langword="null" /> for an emptiness test.
        /// </summary>
        public string Value { get; }

        /// <summary>
        /// Reads a guard written as a condition, the form <see cref="ToString" /> returns.
        /// </summary>
        /// <param name="condition">The condition, such as <c>isReference = true</c>, <c>nestedPort is empty</c> or <c>connectorEnd has at most 2</c>.</param>
        /// <returns>The <see cref="GraphicalShapeGuard" />.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="condition" /> is null.</exception>
        /// <exception cref="FormatException">Thrown when <paramref name="condition" /> is not a guard condition.</exception>
        public static GraphicalShapeGuard Parse(string condition)
        {
            ArgumentNullException.ThrowIfNull(condition);

            var match = ConditionPattern.Match(condition);

            if (!match.Success)
            {
                throw new FormatException($"'{condition}' is not a guard condition.");
            }

            var kind = match.Groups["test"].Value switch
            {
                "=" => GraphicalShapeGuardKind.Is,
                "<>" => GraphicalShapeGuardKind.IsNot,
                "is empty" => GraphicalShapeGuardKind.IsEmpty,
                "is not empty" => GraphicalShapeGuardKind.IsNotEmpty,
                "has at most" => GraphicalShapeGuardKind.HasAtMost,
                "is kind of" => GraphicalShapeGuardKind.IsKindOf,
                _ => GraphicalShapeGuardKind.IsNotKindOf
            };

            return new GraphicalShapeGuard(match.Groups["path"].Value, kind, match.Groups["value"].Success ? match.Groups["value"].Value : null);
        }

        /// <summary>
        /// Splits <see cref="PropertyPath" /> into the property names it navigates.
        /// </summary>
        /// <returns>The property names, outermost first.</returns>
        public IReadOnlyList<string> QueryPropertyNames() => this.PropertyPath.Split('.');

        /// <summary>
        /// Returns the guard as a condition.
        /// </summary>
        /// <returns>The guard written as a short condition on <see cref="PropertyPath" />, such as <c>isReference = true</c>.</returns>
        public override string ToString()
            => this.Kind switch
            {
                GraphicalShapeGuardKind.Is => $"{this.PropertyPath} = {this.Value}",
                GraphicalShapeGuardKind.IsNot => $"{this.PropertyPath} <> {this.Value}",
                GraphicalShapeGuardKind.IsEmpty => $"{this.PropertyPath} is empty",
                GraphicalShapeGuardKind.IsNotEmpty => $"{this.PropertyPath} is not empty",
                GraphicalShapeGuardKind.HasAtMost => $"{this.PropertyPath} has at most {this.Value}",
                GraphicalShapeGuardKind.IsKindOf => $"{this.PropertyPath} is kind of {this.Value}",
                _ => $"{this.PropertyPath} is not kind of {this.Value}"
            };
    }
}
