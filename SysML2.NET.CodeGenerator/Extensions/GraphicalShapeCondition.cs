// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeCondition.cs" company="Starion Group S.A.">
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
    /// A test on one property of the element a shape presents.
    /// </summary>
    public sealed class GraphicalShapeCondition
    {
        /// <summary>
        /// Matches a condition, capturing its property path, its test and the test's operand.
        /// </summary>
        private static readonly Regex ConditionPattern = new(
            @"^(?<path>\w+(?:\.\w+)*) (?:(?<test>=|<>) (?<value>\w+)|(?<test>is not empty|is empty)|(?<test>has at most|is not kind of|is kind of) (?<value>\w+))$",
            RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalShapeCondition" /> class.
        /// </summary>
        /// <param name="propertyPath">The metamodel property, or a dot-separated path of single-valued properties, the condition tests.</param>
        /// <param name="kind">The test applied to the property.</param>
        /// <param name="value">The operand of the test, or <see langword="null" /> for an emptiness test.</param>
        /// <exception cref="ArgumentException">Thrown when the path is blank, or when the operand is blank for a test that needs one.</exception>
        private GraphicalShapeCondition(string propertyPath, GraphicalShapeConditionKind kind, string value)
        {
            if (string.IsNullOrWhiteSpace(propertyPath))
            {
                throw new ArgumentException("The property path is required.", nameof(propertyPath));
            }

            if (kind is not (GraphicalShapeConditionKind.IsEmpty or GraphicalShapeConditionKind.IsNotEmpty) && string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("The test needs an operand.", nameof(value));
            }

            this.PropertyPath = propertyPath;
            this.Kind = kind;
            this.Value = value;
        }

        /// <summary>
        /// Gets the metamodel property, or dot-separated path of single-valued properties, the condition tests.
        /// </summary>
        public string PropertyPath { get; }

        /// <summary>
        /// Gets the test applied to the property.
        /// </summary>
        public GraphicalShapeConditionKind Kind { get; }

        /// <summary>
        /// Gets the operand of the test: a Boolean value, an enumeration literal, a count or a metaclass name; <see langword="null" /> for an emptiness test.
        /// </summary>
        public string Value { get; }

        /// <summary>
        /// Reads a condition written in the form <see cref="ToString" /> returns.
        /// </summary>
        /// <param name="condition">The condition, such as <c>isReference = true</c>, <c>nestedPort is empty</c> or <c>connectorEnd has at most 2</c>.</param>
        /// <returns>The <see cref="GraphicalShapeCondition" />.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="condition" /> is null.</exception>
        /// <exception cref="FormatException">Thrown when <paramref name="condition" /> is not a condition.</exception>
        public static GraphicalShapeCondition Parse(string condition)
        {
            ArgumentNullException.ThrowIfNull(condition);

            var match = ConditionPattern.Match(condition);

            if (!match.Success)
            {
                throw new FormatException($"'{condition}' is not a condition.");
            }

            var kind = match.Groups["test"].Value switch
            {
                "=" => GraphicalShapeConditionKind.Is,
                "<>" => GraphicalShapeConditionKind.IsNot,
                "is empty" => GraphicalShapeConditionKind.IsEmpty,
                "is not empty" => GraphicalShapeConditionKind.IsNotEmpty,
                "has at most" => GraphicalShapeConditionKind.HasAtMost,
                "is kind of" => GraphicalShapeConditionKind.IsKindOf,
                _ => GraphicalShapeConditionKind.IsNotKindOf
            };

            return new GraphicalShapeCondition(match.Groups["path"].Value, kind, match.Groups["value"].Success ? match.Groups["value"].Value : null);
        }

        /// <summary>
        /// Splits <see cref="PropertyPath" /> into the property names it navigates.
        /// </summary>
        /// <returns>The property names, outermost first.</returns>
        public IReadOnlyList<string> QueryPropertyNames() => this.PropertyPath.Split('.');

        /// <summary>
        /// Returns the condition as text.
        /// </summary>
        /// <returns>The condition written as a short test on <see cref="PropertyPath" />, such as <c>isReference = true</c>.</returns>
        public override string ToString()
            => this.Kind switch
            {
                GraphicalShapeConditionKind.Is => $"{this.PropertyPath} = {this.Value}",
                GraphicalShapeConditionKind.IsNot => $"{this.PropertyPath} <> {this.Value}",
                GraphicalShapeConditionKind.IsEmpty => $"{this.PropertyPath} is empty",
                GraphicalShapeConditionKind.IsNotEmpty => $"{this.PropertyPath} is not empty",
                GraphicalShapeConditionKind.HasAtMost => $"{this.PropertyPath} has at most {this.Value}",
                GraphicalShapeConditionKind.IsKindOf => $"{this.PropertyPath} is kind of {this.Value}",
                _ => $"{this.PropertyPath} is not kind of {this.Value}"
            };
    }
}
