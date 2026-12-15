// ------------------------------------------------------------------------------------------------
// <copyright file="PrimitiveConstraintCloneExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    public class PrimitiveConstraintCloneExtensionsTestFixture
    {
        [Test]
        public void VerifyClone()
        {
            Assert.That(() => ((PrimitiveConstraint)null).Clone(), Throws.TypeOf<ArgumentNullException>());

            var primitiveConstraint = new PrimitiveConstraint();

            Assert.That(primitiveConstraint.Clone().Value, Is.Null);

            var identifier = Guid.NewGuid();

            primitiveConstraint.Inverse = true;
            primitiveConstraint.Operator = PrimitiveConstraintOperator.greaterthan;
            primitiveConstraint.Property = "the property";
            primitiveConstraint.Value = [true, 1.5, "text", identifier, ConstraintValue.Null];

            var clone = primitiveConstraint.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Inverse, Is.True);
                Assert.That(clone.Operator, Is.EqualTo(PrimitiveConstraintOperator.greaterthan));
                Assert.That(clone.Property, Is.EqualTo("the property"));
                Assert.That(clone.Value, Is.Not.SameAs(primitiveConstraint.Value));
                Assert.That(clone.Value, Is.EqualTo(primitiveConstraint.Value));
            }
        }
    }
}
