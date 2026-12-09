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
    using System.Linq;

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
                Assert.That(() => GraphicalShapeGuard.Parse("isReference = false or"), Throws.TypeOf<FormatException>());
                Assert.That(() => GraphicalShapeGuard.Parse("isReference = false or owningType is nothing"), Throws.TypeOf<FormatException>());
                Assert.That(() => GraphicalShapeGuard.Parse("isReference = false  or owningType is empty"), Throws.TypeOf<FormatException>());
            }

            var single = GraphicalShapeGuard.Parse("nestedPort is empty");
            var disjunction = GraphicalShapeGuard.Parse("isReference = false or owningType is not kind of PortUsage or owningType is empty");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(single.Conditions, Has.Count.EqualTo(1));
                Assert.That(single.ToString(), Is.EqualTo("nestedPort is empty"));
                Assert.That(disjunction.Conditions.Select(condition => condition.Kind),
                    Is.EqualTo([GraphicalShapeConditionKind.Is, GraphicalShapeConditionKind.IsNotKindOf, GraphicalShapeConditionKind.IsEmpty]));
                Assert.That(disjunction.Conditions[1].Value, Is.EqualTo("PortUsage"));
                Assert.That(disjunction.ToString(), Is.EqualTo("isReference = false or owningType is not kind of PortUsage or owningType is empty"));
            }
        }
    }
}
