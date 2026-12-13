// ------------------------------------------------------------------------------------------------
// <copyright file="ScenarioQueries.cs" company="Starion Group S.A.">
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

    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;

    /// <summary>
    /// The queries that the scenarios send
    /// </summary>
    public static class ScenarioQueries
    {
        /// <summary>
        /// Gets the names of the properties that each query selects
        /// </summary>
        public static IReadOnlyList<string> SelectedProperties { get; } = ["@id", "@type"];

        /// <summary>
        /// Creates the query for the element with an identifier
        /// </summary>
        /// <param name="elementId">
        /// The identifier of the element
        /// </param>
        /// <returns>
        /// The <see cref="QueryRequest"/>
        /// </returns>
        public static QueryRequest ById(Guid elementId) => Create("by identifier", "@id", elementId.ToString());

        /// <summary>
        /// Creates the query for every external relationship, which Clause 8.1.3 maps <c>getExternalRelationships</c> to
        /// </summary>
        /// <returns>
        /// The <see cref="QueryRequest"/>
        /// </returns>
        public static QueryRequest ExternalRelationships() => Create("external relationships", "@type", "ExternalRelationship");

        /// <summary>
        /// Creates the queries on the KerML model, which together use every operator, inverse and nesting
        /// </summary>
        /// <returns>
        /// The <see cref="QueryRequest"/>s
        /// </returns>
        public static IReadOnlyList<QueryRequest> ModelQueries() =>
        [
            Create("namespaces", Primitive("@type", PrimitiveConstraintOperator.instanceOf, false, "Namespace")),
            Create("literal numbers", Primitive("@type", PrimitiveConstraintOperator.@in, false, "LiteralInteger", "LiteralRational")),
            Create("named Cl", Primitive("declaredName", PrimitiveConstraintOperator.equalto, false, "Cl")),
            Create("true literals", new CompositeConstraintRequest
            {
                Operator = CompositeConstraintRequestOperator.and,
                Constraint = [Primitive("@type", PrimitiveConstraintOperator.equalto, false, "LiteralBoolean"), Primitive("value", PrimitiveConstraintOperator.equalto, false, true)]
            }),
            Create("integers from 2 to 42", new CompositeConstraintRequest
            {
                Operator = CompositeConstraintRequestOperator.and,
                Constraint =
                [
                    Primitive("@type", PrimitiveConstraintOperator.equalto, false, "LiteralInteger"),
                    Primitive("value", PrimitiveConstraintOperator.lessthan, true, 2d),
                    Primitive("value", PrimitiveConstraintOperator.lessthanorequalto, false, 42d)
                ]
            }),
            Create("integers above 1 or rationals of at least 2.5", new CompositeConstraintRequest
            {
                Operator = CompositeConstraintRequestOperator.or,
                Constraint =
                [
                    new CompositeConstraint { Operator = CompositeConstraintOperator.and, Constraint = [Primitive("@type", PrimitiveConstraintOperator.equalto, false, "LiteralInteger"), Primitive("value", PrimitiveConstraintOperator.greaterthan, false, 1d)] },
                    new CompositeConstraint { Operator = CompositeConstraintOperator.and, Constraint = [Primitive("@type", PrimitiveConstraintOperator.equalto, false, "LiteralRational"), Primitive("value", PrimitiveConstraintOperator.greaterthanorequalto, false, 2.5d)] }
                ]
            })
        ];

        /// <summary>
        /// Creates the query for every part definition
        /// </summary>
        /// <returns>
        /// The <see cref="QueryRequest"/>
        /// </returns>
        public static QueryRequest PartDefinitions() => Create("part definitions", "@type", "PartDefinition");

        /// <summary>
        /// Creates the query for every project usage, which Clause 8.1.3 maps <c>getProjectUsages</c> to
        /// </summary>
        /// <returns>
        /// The <see cref="QueryRequest"/>
        /// </returns>
        public static QueryRequest ProjectUsages() => Create("project usages", "@type", "ProjectUsage");

        /// <summary>
        /// Creates a query for the elements whose property equals a value
        /// </summary>
        /// <param name="name">
        /// The name of the query
        /// </param>
        /// <param name="property">
        /// The name of the property
        /// </param>
        /// <param name="value">
        /// The value
        /// </param>
        /// <returns>
        /// The <see cref="QueryRequest"/>
        /// </returns>
        private static QueryRequest Create(string name, string property, string value)
        {
            return Create(name, new PrimitiveConstraintRequest
            {
                Property = property,
                Operator = PrimitiveConstraintRequestOperator.equalto,
                Inverse = false,
                Value = [value]
            });
        }

        /// <summary>
        /// Creates a query for the elements that satisfy a constraint
        /// </summary>
        /// <param name="name">
        /// The name of the query
        /// </param>
        /// <param name="where">
        /// The constraint
        /// </param>
        /// <returns>
        /// The <see cref="QueryRequest"/>
        /// </returns>
        private static QueryRequest Create(string name, IConstraintRequest where)
        {
            return new QueryRequest { Name = name, Select = [.. SelectedProperties], Where = where };
        }

        /// <summary>
        /// Creates a query for the elements that satisfy a primitive constraint
        /// </summary>
        /// <param name="name">
        /// The name of the query
        /// </param>
        /// <param name="where">
        /// The constraint
        /// </param>
        /// <returns>
        /// The <see cref="QueryRequest"/>
        /// </returns>
        private static QueryRequest Create(string name, PrimitiveConstraint where)
        {
            return Create(name, new PrimitiveConstraintRequest
            {
                Property = where.Property,
                Operator = Enum.Parse<PrimitiveConstraintRequestOperator>(where.Operator.ToString()),
                Inverse = where.Inverse,
                Value = where.Value
            });
        }

        /// <summary>
        /// Creates a primitive constraint
        /// </summary>
        /// <param name="property">
        /// The name of the property
        /// </param>
        /// <param name="constraintOperator">
        /// The operator
        /// </param>
        /// <param name="inverse">
        /// Whether the constraint is negated
        /// </param>
        /// <param name="values">
        /// The values
        /// </param>
        /// <returns>
        /// The <see cref="PrimitiveConstraint"/>
        /// </returns>
        private static PrimitiveConstraint Primitive(string property, PrimitiveConstraintOperator constraintOperator, bool inverse, params ConstraintValue[] values)
        {
            return new PrimitiveConstraint { Property = property, Operator = constraintOperator, Inverse = inverse, Value = [.. values] };
        }
    }
}
