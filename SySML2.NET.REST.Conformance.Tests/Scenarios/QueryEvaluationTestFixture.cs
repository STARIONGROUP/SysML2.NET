// ------------------------------------------------------------------------------------------------
// <copyright file="QueryEvaluationTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Kernel.Expressions;
    using SysML2.NET.Core.DTO.Kernel.Packages;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.PSM.Enumerations;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;

    [TestFixture]
    public class QueryEvaluationTestFixture
    {
        private static readonly Package Package = new() { Id = Guid.NewGuid(), DeclaredName = "P" };

        private static readonly LiteralInteger One = new() { Id = Guid.NewGuid(), Value = 1 };

        private static readonly LiteralInteger Five = new() { Id = Guid.NewGuid(), Value = 5 };

        private static readonly LiteralRational Rational = new() { Id = Guid.NewGuid(), Value = 2.5 };

        private static readonly LiteralBoolean True = new() { Id = Guid.NewGuid(), Value = true };

        private static readonly DtoElement[] Model = [Package, One, Five, Rational, True];

        [Test]
        public void VerifyIsMatch()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => QueryEvaluation.IsMatch(Primitive("@type", PrimitiveConstraintOperator.equalto, false, "Package"), null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => QueryEvaluation.IsMatch("no constraint", Package), Throws.TypeOf<ArgumentException>());
                Assert.That(() => QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.lessthan, false, 1d, 2d), One), Throws.TypeOf<ArgumentException>());
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(QueryEvaluation.IsMatch(Primitive("@type", PrimitiveConstraintOperator.equalto, false, "Package"), Package), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("@type", PrimitiveConstraintOperator.equalto, false, "Namespace"), Package), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("@type", PrimitiveConstraintOperator.instanceOf, false, "Namespace"), Package), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("@type", PrimitiveConstraintOperator.instanceOf, false, "Expression"), Package), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("declaredName", PrimitiveConstraintOperator.instanceOf, false, "Namespace"), Package), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("@id", PrimitiveConstraintOperator.equalto, false, Package.Id), Package), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("@id", PrimitiveConstraintOperator.equalto, false, Package.Id.ToString()), Package), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("declaredName", PrimitiveConstraintOperator.equalto, false, "P"), Package), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("declaredName", PrimitiveConstraintOperator.equalto, false, "p"), Package), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("unknown", PrimitiveConstraintOperator.equalto, false, ConstraintValue.Null), Package), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.equalto, false, true), True), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.equalto, false, false), True), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.equalto, false, 5d), Five), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.lessthan, false, 5d), Five), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.lessthanorequalto, false, 5d), Five), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.greaterthan, false, 2d), Rational), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.greaterthanorequalto, false, 2.5d), Rational), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.greaterthan, false, "2"), Rational), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.greaterthan, false, 0d), Package), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.lessthan, true, 2d), One), Is.False);
                Assert.That(QueryEvaluation.IsMatch(Primitive("value", PrimitiveConstraintOperator.lessthan, true, 2d), Five), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("@type", PrimitiveConstraintOperator.@in, false, "LiteralInteger", "LiteralRational"), Rational), Is.True);
                Assert.That(QueryEvaluation.IsMatch(Primitive("@type", PrimitiveConstraintOperator.@in, false, "LiteralInteger", "LiteralRational"), True), Is.False);
                Assert.That(QueryEvaluation.IsMatch(new PrimitiveConstraintRequest { Property = "value", Operator = PrimitiveConstraintRequestOperator.greaterthan, Value = [1d] }, Five), Is.True);
                Assert.That(QueryEvaluation.IsMatch(new PrimitiveConstraintRequest { Property = "value", Operator = PrimitiveConstraintRequestOperator.greaterthan, Inverse = true, Value = [1d] }, Five), Is.False);
            }

            var andComposite = new CompositeConstraint { Operator = CompositeConstraintOperator.and, Constraint = [Primitive("@type", PrimitiveConstraintOperator.equalto, false, "LiteralInteger"), Primitive("value", PrimitiveConstraintOperator.greaterthan, false, 1d)] };
            var orRequest = new CompositeConstraintRequest { Operator = CompositeConstraintRequestOperator.or, Constraint = [andComposite, Primitive("@type", PrimitiveConstraintOperator.equalto, false, "Package")] };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(QueryEvaluation.IsMatch(andComposite, Five), Is.True);
                Assert.That(QueryEvaluation.IsMatch(andComposite, One), Is.False);
                Assert.That(QueryEvaluation.IsMatch(orRequest, Package), Is.True);
                Assert.That(QueryEvaluation.IsMatch(orRequest, One), Is.False);
                Assert.That(QueryEvaluation.IsMatch(new CompositeConstraintRequest { Operator = CompositeConstraintRequestOperator.and, Constraint = [andComposite] }, Five), Is.True);
            }
        }

        [Test]
        public void VerifySelect()
        {
            Assert.That(() => QueryEvaluation.Select(Primitive("@type", PrimitiveConstraintOperator.equalto, false, "Package"), null), Throws.TypeOf<ArgumentNullException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(QueryEvaluation.Select(Primitive("@type", PrimitiveConstraintOperator.equalto, false, "Feature"), Model), Is.Empty);
                Assert.That(QueryEvaluation.Select(Primitive("@type", PrimitiveConstraintOperator.instanceOf, false, "Expression"), Model), Is.EquivalentTo([One.Id, Five.Id, Rational.Id, True.Id]));
                Assert.That(QueryEvaluation.Select(Primitive("value", PrimitiveConstraintOperator.greaterthanorequalto, false, 2.5d), Model), Is.EquivalentTo([Five.Id, Rational.Id]));
            }
        }

        private static PrimitiveConstraint Primitive(string property, PrimitiveConstraintOperator constraintOperator, bool inverse, params ConstraintValue[] values)
        {
            return new PrimitiveConstraint { Property = property, Operator = constraintOperator, Inverse = inverse, Value = [.. values] };
        }
    }
}
