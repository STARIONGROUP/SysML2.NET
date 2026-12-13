// ------------------------------------------------------------------------------------------------
// <copyright file="QueryEvaluation.cs" company="Starion Group S.A.">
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
    using System.Linq;

    using SySML2.NET.REST.Conformance.Tests.Scenarios.Models;

    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;

    /// <summary>
    /// Evaluates the constraint of a query on a model, to obtain the elements that a server must answer
    /// </summary>
    /// <remarks>
    /// Systems Modeling API and Services, Clause 7.1.4, names the operators by their symbols only, and admits more than one
    /// reading: a comparison takes one number, <c>in</c> any of its values, and <c>instanceOf</c> a metaclass of <c>@type</c>
    /// or one that it specializes.
    /// </remarks>
    public static class QueryEvaluation
    {
        /// <summary>
        /// The prefix of the namespaces of the DTO interfaces of the metamodel
        /// </summary>
        private const string DtoNamespacePrefix = "SysML2.NET.Core.DTO.";

        /// <summary>
        /// Gets the identifiers of the elements that satisfy a constraint
        /// </summary>
        /// <param name="constraint">
        /// The constraint, a <see cref="IConstraintRequest"/> or a <see cref="IConstraint"/>
        /// </param>
        /// <param name="elements">
        /// The elements of the model
        /// </param>
        /// <returns>
        /// The identifiers of the matching elements
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="elements"/> is <c>null</c>
        /// </exception>
        public static IReadOnlyList<Guid> Select(object constraint, IEnumerable<DtoElement> elements)
        {
            ArgumentNullException.ThrowIfNull(elements);

            return [.. elements.Where(element => IsMatch(constraint, element)).Select(element => element.Id)];
        }

        /// <summary>
        /// Asserts whether an element satisfies a constraint
        /// </summary>
        /// <param name="constraint">
        /// The constraint, a <see cref="IConstraintRequest"/> or a <see cref="IConstraint"/>
        /// </param>
        /// <param name="element">
        /// The element
        /// </param>
        /// <returns>
        /// <c>true</c> when the element satisfies the constraint
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the constraint is of no known kind, or a comparison does not have exactly one value
        /// </exception>
        public static bool IsMatch(object constraint, DtoElement element)
        {
            ArgumentNullException.ThrowIfNull(element);

            return constraint switch
            {
                CompositeConstraintRequest composite => Join(composite.Operator == CompositeConstraintRequestOperator.and, composite.Constraint, element),
                CompositeConstraint composite => Join(composite.Operator == CompositeConstraintOperator.and, composite.Constraint, element),
                PrimitiveConstraintRequest primitive => (primitive.Inverse == true) ^ Holds(primitive.Property, Enum.Parse<PrimitiveConstraintOperator>(primitive.Operator.ToString()), primitive.Value, element),
                PrimitiveConstraint primitive => primitive.Inverse ^ Holds(primitive.Property, primitive.Operator, primitive.Value, element),
                _ => throw new ArgumentException($"The constraint {constraint} is of no known kind", nameof(constraint))
            };
        }

        /// <summary>
        /// Asserts whether an element satisfies all or any of the composed constraints
        /// </summary>
        /// <param name="isAnd">
        /// <c>true</c> for the <c>and</c> operator, <c>false</c> for <c>or</c>
        /// </param>
        /// <param name="constraints">
        /// The composed constraints
        /// </param>
        /// <param name="element">
        /// The element
        /// </param>
        /// <returns>
        /// <c>true</c> when the element satisfies the composite constraint
        /// </returns>
        private static bool Join(bool isAnd, IEnumerable<IConstraint> constraints, DtoElement element)
        {
            return isAnd ? constraints.All(constraint => IsMatch(constraint, element)) : constraints.Any(constraint => IsMatch(constraint, element));
        }

        /// <summary>
        /// Asserts whether a property of an element satisfies an operator and its values, without inverse
        /// </summary>
        /// <param name="property">
        /// The JSON name of the property
        /// </param>
        /// <param name="constraintOperator">
        /// The operator
        /// </param>
        /// <param name="values">
        /// The values
        /// </param>
        /// <param name="element">
        /// The element
        /// </param>
        /// <returns>
        /// <c>true</c> when the property satisfies the operator
        /// </returns>
        private static bool Holds(string property, PrimitiveConstraintOperator constraintOperator, IReadOnlyList<ConstraintValue> values, DtoElement element)
        {
            if (constraintOperator is not (PrimitiveConstraintOperator.@in or PrimitiveConstraintOperator.instanceOf) && values is not [_])
            {
                throw new ArgumentException($"The operator {constraintOperator} takes exactly one value", nameof(values));
            }

            var value = ValueOf(property, element);

            return constraintOperator switch
            {
                PrimitiveConstraintOperator.equalto => IsEqual(value, values[0]),
                PrimitiveConstraintOperator.@in => values.Any(candidate => IsEqual(value, candidate)),
                PrimitiveConstraintOperator.instanceOf => property == "@type" && values.Any(candidate => candidate.TryGetString(out var metaclass) && IsInstanceOf(element, metaclass)),
                _ => Compare(value, values[0]) is { } comparison && constraintOperator switch
                {
                    PrimitiveConstraintOperator.lessthan => comparison < 0,
                    PrimitiveConstraintOperator.lessthanorequalto => comparison <= 0,
                    PrimitiveConstraintOperator.greaterthan => comparison > 0,
                    _ => comparison >= 0
                }
            };
        }

        /// <summary>
        /// Gets the value of a property of an element by its JSON name
        /// </summary>
        /// <param name="property">
        /// The JSON name of the property
        /// </param>
        /// <param name="element">
        /// The element
        /// </param>
        /// <returns>
        /// The value, or <c>null</c> when the element has no such property
        /// </returns>
        private static object ValueOf(string property, DtoElement element)
        {
            return property switch
            {
                "@type" => element.GetType().Name,
                "@id" => element.Id,
                _ => DtoMetadata.PropertiesOf(element.GetType()).FirstOrDefault(candidate => $"{char.ToLowerInvariant(candidate.Property.Name[0])}{candidate.Property.Name[1..]}" == property)?.ValueOf(element)
            };
        }

        /// <summary>
        /// Asserts whether a property value equals a constraint value
        /// </summary>
        /// <param name="value">
        /// The property value
        /// </param>
        /// <param name="constraintValue">
        /// The constraint value
        /// </param>
        /// <returns>
        /// <c>true</c> when both are equal
        /// </returns>
        private static bool IsEqual(object value, ConstraintValue constraintValue)
        {
            return constraintValue.Match(
                () => value == null,
                flag => value is bool boolean && boolean == flag,
                number => Compare(value, constraintValue) == 0,
                text => value is string or Guid && string.Equals(value.ToString(), text, StringComparison.Ordinal),
                identifier => value is Guid guid && guid == identifier);
        }

        /// <summary>
        /// Compares a numeric property value with a numeric constraint value
        /// </summary>
        /// <param name="value">
        /// The property value
        /// </param>
        /// <param name="constraintValue">
        /// The constraint value
        /// </param>
        /// <returns>
        /// The sign of the comparison, or <c>null</c> when either is not a number
        /// </returns>
        private static int? Compare(object value, ConstraintValue constraintValue)
        {
            if (!constraintValue.TryGetNumber(out var number))
            {
                return null;
            }

            return value switch
            {
                int integer => ((double)integer).CompareTo(number),
                double real => real.CompareTo(number),
                _ => null
            };
        }

        /// <summary>
        /// Asserts whether the metaclass of an element is a metaclass or specializes it
        /// </summary>
        /// <param name="element">
        /// The element
        /// </param>
        /// <param name="metaclass">
        /// The name of the metaclass
        /// </param>
        /// <returns>
        /// <c>true</c> when the element is an instance of the metaclass
        /// </returns>
        private static bool IsInstanceOf(DtoElement element, string metaclass)
        {
            return element.GetType().GetInterfaces().Any(type => type.Name == $"I{metaclass}" && type.Namespace?.StartsWith(DtoNamespacePrefix, StringComparison.Ordinal) == true);
        }
    }
}
