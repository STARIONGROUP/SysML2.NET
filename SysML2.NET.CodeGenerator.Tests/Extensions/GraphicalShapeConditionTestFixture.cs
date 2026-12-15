// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeConditionTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Extensions
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Extensions;

    [TestFixture]
    public class GraphicalShapeConditionTestFixture
    {
        [Test]
        public void VerifyParse()
        {
            Assert.That(() => GraphicalShapeCondition.Parse(null), Throws.TypeOf<ArgumentNullException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => GraphicalShapeCondition.Parse("isReference == true"), Throws.TypeOf<FormatException>());
                Assert.That(() => GraphicalShapeCondition.Parse("isReference = "), Throws.TypeOf<FormatException>());
                Assert.That(() => GraphicalShapeCondition.Parse("nestedPort is nonempty"), Throws.TypeOf<FormatException>());
                Assert.That(() => GraphicalShapeCondition.Parse("isReference = false or owningType is empty"), Throws.TypeOf<FormatException>());
            }

            string[] conditions =
            [
                "ownedMemberFeature.isComposite = true", "direction <> inout", "nestedPort is empty", "chainingFeature is not empty",
                "connectorEnd has at most 2", "owningMembership is kind of VariantMembership", "source is not kind of DecisionNode"
            ];

            GraphicalShapeConditionKind[] kinds =
            [
                GraphicalShapeConditionKind.Is, GraphicalShapeConditionKind.IsNot, GraphicalShapeConditionKind.IsEmpty, GraphicalShapeConditionKind.IsNotEmpty,
                GraphicalShapeConditionKind.HasAtMost, GraphicalShapeConditionKind.IsKindOf, GraphicalShapeConditionKind.IsNotKindOf
            ];

            var pathCondition = GraphicalShapeCondition.Parse(conditions[0]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(Array.ConvertAll(conditions, condition => GraphicalShapeCondition.Parse(condition).Kind), Is.EqualTo(kinds));
                Assert.That(Array.ConvertAll(conditions, condition => GraphicalShapeCondition.Parse(condition).ToString()), Is.EqualTo(conditions));
                Assert.That(pathCondition.QueryPropertyNames(), Is.EqualTo(["ownedMemberFeature", "isComposite"]));
                Assert.That(pathCondition.Value, Is.EqualTo("true"));
                Assert.That(GraphicalShapeCondition.Parse(conditions[2]).Value, Is.Null);
            }
        }
    }
}
