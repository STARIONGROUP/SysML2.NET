// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeGuardTestFixture.cs" company="Starion Group S.A.">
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
    public class GraphicalShapeGuardTestFixture
    {
        [Test]
        public void VerifyParse()
        {
            Assert.That(() => GraphicalShapeGuard.Parse(null), Throws.TypeOf<ArgumentNullException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => GraphicalShapeGuard.Parse("isReference == true"), Throws.TypeOf<FormatException>());
                Assert.That(() => GraphicalShapeGuard.Parse("isReference = "), Throws.TypeOf<FormatException>());
                Assert.That(() => GraphicalShapeGuard.Parse("nestedPort is nonempty"), Throws.TypeOf<FormatException>());
            }

            string[] conditions =
            [
                "ownedMemberFeature.isComposite = true", "direction <> inout", "nestedPort is empty", "chainingFeature is not empty",
                "connectorEnd has at most 2", "owningMembership is kind of VariantMembership", "source is not kind of DecisionNode"
            ];

            GraphicalShapeGuardKind[] kinds =
            [
                GraphicalShapeGuardKind.Is, GraphicalShapeGuardKind.IsNot, GraphicalShapeGuardKind.IsEmpty, GraphicalShapeGuardKind.IsNotEmpty,
                GraphicalShapeGuardKind.HasAtMost, GraphicalShapeGuardKind.IsKindOf, GraphicalShapeGuardKind.IsNotKindOf
            ];

            var guard = GraphicalShapeGuard.Parse(conditions[0]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(Array.ConvertAll(conditions, condition => GraphicalShapeGuard.Parse(condition).Kind), Is.EqualTo(kinds));
                Assert.That(Array.ConvertAll(conditions, condition => GraphicalShapeGuard.Parse(condition).ToString()), Is.EqualTo(conditions));
                Assert.That(guard.QueryPropertyNames(), Is.EqualTo(["ownedMemberFeature", "isComposite"]));
                Assert.That(guard.Value, Is.EqualTo("true"));
                Assert.That(GraphicalShapeGuard.Parse(conditions[2]).Value, Is.Null);
            }
        }
    }
}
