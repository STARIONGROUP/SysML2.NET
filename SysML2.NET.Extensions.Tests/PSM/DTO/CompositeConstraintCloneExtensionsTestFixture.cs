// ------------------------------------------------------------------------------------------------
// <copyright file="CompositeConstraintCloneExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Tests.PSM.DTO
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Extensions.PSM.DTO;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;

    [TestFixture]
    public class CompositeConstraintCloneExtensionsTestFixture
    {
        [Test]
        public void VerifyClone()
        {
            Assert.That(() => ((CompositeConstraint)null).Clone(), Throws.TypeOf<ArgumentNullException>());

            var compositeConstraint = new CompositeConstraint { Operator = CompositeConstraintOperator.or };

            var clone = compositeConstraint.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Operator, Is.EqualTo(CompositeConstraintOperator.or));
                Assert.That(clone.Constraint, Is.Not.SameAs(compositeConstraint.Constraint));
                Assert.That(clone.Constraint, Has.Count.EqualTo(0));
            }

            var primitiveConstraint = new PrimitiveConstraint { Property = "name", Value = ["the name"] };
            var nestedConstraint = new CompositeConstraint { Constraint = [new PrimitiveConstraint { Property = "nested" }] };

            compositeConstraint.Constraint = [primitiveConstraint, nestedConstraint, null];

            clone = compositeConstraint.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Constraint, Has.Count.EqualTo(3));
                Assert.That(clone.Constraint[0], Is.Not.SameAs(primitiveConstraint));
                Assert.That(clone.Constraint[0], Is.TypeOf<PrimitiveConstraint>());
                Assert.That(((PrimitiveConstraint)clone.Constraint[0]).Property, Is.EqualTo("name"));
                Assert.That(((PrimitiveConstraint)clone.Constraint[0]).Value, Is.Not.SameAs(primitiveConstraint.Value));
                Assert.That(((PrimitiveConstraint)clone.Constraint[0]).Original, Is.SameAs(primitiveConstraint));
                Assert.That(clone.Constraint[1], Is.Not.SameAs(nestedConstraint));
                Assert.That(((CompositeConstraint)clone.Constraint[1]).Constraint[0], Is.Not.SameAs(nestedConstraint.Constraint[0]));
                Assert.That(clone.Constraint[2], Is.Null);
            }
        }
    }
}
