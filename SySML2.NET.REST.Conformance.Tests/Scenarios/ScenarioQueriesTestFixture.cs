// ------------------------------------------------------------------------------------------------
// <copyright file="ScenarioQueriesTestFixture.cs" company="Starion Group S.A.">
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

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Scenarios.Models;

    using SysML2.NET.Core.DTO.Kernel.Expressions;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;

    [TestFixture]
    public class ScenarioQueriesTestFixture
    {
        [Test]
        public void VerifyModelQueries()
        {
            var queries = ScenarioQueries.ModelQueries();
            var constraints = queries.SelectMany(query => Flatten(query.Where)).ToList();
            var primitives = constraints.OfType<PrimitiveConstraint>().Select(primitive => (primitive.Operator, primitive.Inverse))
                .Concat(constraints.OfType<PrimitiveConstraintRequest>().Select(primitive => (Enum.Parse<PrimitiveConstraintOperator>(primitive.Operator.ToString()), primitive.Inverse == true)))
                .ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(queries.Select(query => query.Name), Is.Unique);
                Assert.That(queries.Select(query => query.Select), Has.All.EquivalentTo(ScenarioQueries.SelectedProperties));
                Assert.That(primitives.Select(primitive => primitive.Item1).Distinct(), Is.EquivalentTo(Enum.GetValues<PrimitiveConstraintOperator>()), "every operator");
                Assert.That(primitives.Select(primitive => primitive.Item2), Does.Contain(true), "an inverse constraint");
                Assert.That(constraints.OfType<CompositeConstraintRequest>().Select(composite => composite.Operator).Distinct(), Is.EquivalentTo(Enum.GetValues<CompositeConstraintRequestOperator>()), "both join operators");
                Assert.That(constraints.OfType<CompositeConstraint>(), Is.Not.Empty, "a nested composite constraint");
            }

            var root = new RootModel();
            _ = new KernelModel(root, new CoreModel(root));
            var model = root.Builder.ToDtos();

            using (Assert.EnterMultipleScope())
            {
                foreach (var query in queries)
                {
                    var selected = QueryEvaluation.Select(query.Where, model);

                    Assert.That(selected, Is.Not.Empty, query.Name);
                    Assert.That(selected, Has.Count.LessThan(model.Count), query.Name);
                }

                var integers = model.OfType<LiteralInteger>().ToList();
                var fromTwoToFortyTwo = queries.Single(query => query.Name == "integers from 2 to 42");

                Assert.That(QueryEvaluation.Select(fromTwoToFortyTwo.Where, model), Is.EquivalentTo(integers.Where(literal => literal.Value is >= 2 and <= 42).Select(literal => literal.Id)));
                Assert.That(integers.Select(literal => literal.Value), Does.Contain(1).And.Contain(2).And.Contain(42), "the model holds the bounds of the queries");
            }
        }

        private static IEnumerable<object> Flatten(object constraint)
        {
            IEnumerable<IConstraint> composed = constraint switch
            {
                CompositeConstraintRequest composite => composite.Constraint,
                CompositeConstraint composite => composite.Constraint,
                _ => []
            };

            return composed.SelectMany(Flatten).Prepend(constraint);
        }
    }
}
