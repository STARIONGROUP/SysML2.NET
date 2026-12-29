// ------------------------------------------------------------------------------------------------
// <copyright file="ExpressionExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extend
{
    using System.Linq;
    using System;
    using System.Collections.Generic;

    using NUnit.Framework;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Extensions;

    using Type = SysML2.NET.Core.POCO.Core.Types.Type;

    [TestFixture]
    public class ExpressionExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeCheckConditionOperation()
        {
            // Null guard on subject.
            Assert.That(() => ((IExpression)null).ComputeCheckConditionOperation(null), Throws.TypeOf<ArgumentNullException>());

            var expression = new Expression();

            // target == null: forwarded to Evaluate; empty-resultExprs branch returns [] → false (Count != 1).
            Assert.That(expression.ComputeCheckConditionOperation(null), Is.False);

            // Empty: Evaluate returns [] (no ResultExpressionMembership) → false (Count != 1).
            Assert.That(expression.ComputeCheckConditionOperation(null), Is.False);

            // Populated case: ResultExpressionMembership wired — Evaluate delegates through the inner
            // (empty) Expression and returns the empty list. CheckCondition requires Count == 1 AND
            // a LiteralBoolean { Value: true }, so it returns false.
            var expressionWithRem = new Expression();
            var resultExprMembership = new ResultExpressionMembership();
            var innerExpression = new Expression();
            expressionWithRem.AssignOwnership(resultExprMembership, innerExpression);

            Assert.That(expressionWithRem.ComputeCheckConditionOperation(null), Is.False);
        }

        [Test]
        public void VerifyComputeEvaluateOperation()
        {
            // Null guard on subject.
            Assert.That(() => ((IExpression)null).ComputeEvaluateOperation(null), Throws.TypeOf<ArgumentNullException>());

            var expression = new Expression();

            // target == null is permitted for the empty branch (base body doesn't dereference target).
            Assert.That(() => expression.ComputeEvaluateOperation(null), Throws.Nothing);

            // Empty: no IResultExpressionMembership in ownedFeatureMembership → returns empty list.
            Assert.That(expression.ComputeEvaluateOperation(null), Is.Empty);

            // Discrimination: FeatureMembership with non-ResultExpressionMembership type → still empty.
            var plainMembership = new FeatureMembership();
            var plainFeature = new Feature();
            expression.AssignOwnership(plainMembership, plainFeature);

            Assert.That(expression.ComputeEvaluateOperation(null), Is.Empty);

            // Populated case: ResultExpressionMembership wired — the production code resolves
            // resultExpressionMembership.ownedResultExpression (the inner Expression) and recursively
            // calls Evaluate on it. The inner Expression is itself empty (no nested
            // ResultExpressionMembership), so its Evaluate returns the empty list.
            var expressionWithRem = new Expression();
            var resultExprMembership = new ResultExpressionMembership();
            var innerExpression = new Expression();
            expressionWithRem.AssignOwnership(resultExprMembership, innerExpression);

            Assert.That(expressionWithRem.ComputeEvaluateOperation(null), Is.Empty);
        }

        [Test]
        public void VerifyComputeFunction()
        {
            Assert.That(() => ((IExpression)null).ComputeFunction(), Throws.TypeOf<ArgumentNullException>());

            var expression = new Expression();

            // Empty: no typings → null.
            Assert.That(expression.ComputeFunction(), Is.Null);

            // Negative: FeatureTyping pointing at a non-Function Type → null.
            var nonFunctionType = new Type();
            var typingToNonFunction = new FeatureTyping { Type = nonFunctionType };
            expression.AssignOwnership(typingToNonFunction);

            Assert.That(expression.ComputeFunction(), Is.Null);

            // Positive: FeatureTyping pointing at a Function → that Function returned.
            var function1 = new Function();
            var typingToFunction1 = new FeatureTyping { Type = function1 };
            expression.AssignOwnership(typingToFunction1);

            Assert.That(expression.ComputeFunction(), Is.SameAs(function1));

            var function2 = new Function();
            var typingToFunction2 = new FeatureTyping { Type = function2 };
            expression.AssignOwnership(typingToFunction2);

            Assert.That(expression.ComputeFunction(), Is.SameAs(function1));
        }

        [Test]
        public void VerifyComputeIsModelLevelEvaluable()
        {
            Assert.That(() => ((IExpression)null).ComputeIsModelLevelEvaluable(), Throws.TypeOf<ArgumentNullException>());

            var expression = new Expression();

            // Empty/default: no ownedSpecialization, no ownedFeature → true (vacuous forAll).
            Assert.That(expression.ComputeIsModelLevelEvaluable(), Is.True);

            // One implied specialization (IsImplied = true) → still true.
            var impliedSpecialization = new Specialization { IsImplied = true, Specific = expression };
            expression.AssignOwnership(impliedSpecialization);

            Assert.That(expression.ComputeIsModelLevelEvaluable(), Is.True);

            // One non-implied specialization → false (early return from forAll).
            var expressionWithNonImplied = new Expression();
            var nonImpliedSpecialization = new Specialization { IsImplied = false, Specific = expressionWithNonImplied };
            expressionWithNonImplied.AssignOwnership(nonImpliedSpecialization);

            Assert.That(expressionWithNonImplied.ComputeIsModelLevelEvaluable(), Is.False);
        }

        [Test]
        public void VerifyComputeModelLevelEvaluableOperation()
        {
            // Null guard on subject.
            Assert.That(() => ((IExpression)null).ComputeModelLevelEvaluableOperation(new List<IFeature>()), Throws.TypeOf<ArgumentNullException>());

            var expression = new Expression();

            // visited == null must NOT throw (production coalesces null to empty list).
            Assert.That(() => expression.ComputeModelLevelEvaluableOperation(null), Throws.Nothing);

            // Empty Expression (no specializations, no features) → true.
            Assert.That(expression.ComputeModelLevelEvaluableOperation([]), Is.True);

            // One implied specialization, no features → true.
            var impliedSpec = new Specialization { IsImplied = true, Specific = expression };
            expression.AssignOwnership(impliedSpec);

            Assert.That(expression.ComputeModelLevelEvaluableOperation([]), Is.True);

            // One non-implied specialization → false (early return).
            var expressionNonImplied = new Expression();
            var nonImpliedSpec = new Specialization { IsImplied = false, Specific = expressionNonImplied };
            expressionNonImplied.AssignOwnership(nonImpliedSpec);

            Assert.That(expressionNonImplied.ComputeModelLevelEvaluableOperation([]), Is.False);

            // ownedFeature with Direction = In (BRANCH_A satisfied via in-parameter) → true.
            var expressionInParam = new Expression();
            var inParamFeature = new Feature { Direction = FeatureDirectionKind.In };
            var inParamMembership = new FeatureMembership();
            expressionInParam.AssignOwnership(inParamMembership, inParamFeature);

            Assert.That(expressionInParam.ComputeModelLevelEvaluableOperation([]), Is.True);

            // ownedFeature equal to result (owned via ReturnParameterMembership) → BRANCH_A via f = result → true.
            var expressionResult = new Expression();
            var resultFeature = new Feature();
            var returnParamMembership = new ReturnParameterMembership();
            expressionResult.AssignOwnership(returnParamMembership, resultFeature);

            Assert.That(expressionResult.ComputeModelLevelEvaluableOperation([]), Is.True);

            // ownedFeature with Direction = Out and not result, no nested features → BRANCH_A fails, BRANCH_B fails → false.
            var expressionOutParam = new Expression();
            var outFeature = new Feature { Direction = FeatureDirectionKind.Out };
            var outMembership = new FeatureMembership();
            expressionOutParam.AssignOwnership(outMembership, outFeature);

            Assert.That(expressionOutParam.ComputeModelLevelEvaluableOperation([]), Is.False);

            // ownedFeature with a nested owned feature → BRANCH_A fails (hasNoNestedFeatures = false),
            // BRANCH_B also fails (not ResultExpressionMembership) → false.
            var expressionNestedFeature = new Expression();
            var featureWithNested = new Feature { Direction = FeatureDirectionKind.In };
            var nestedChild = new Feature();
            var nestedChildMembership = new FeatureMembership();
            featureWithNested.AssignOwnership(nestedChildMembership, nestedChild);

            var outerMembership = new FeatureMembership();
            expressionNestedFeature.AssignOwnership(outerMembership, featureWithNested);

            Assert.That(expressionNestedFeature.ComputeModelLevelEvaluableOperation([]), Is.False);

            // ownedFeature carrying a FeatureValue → BRANCH_A fails on the KerML §8.3.4.7.3 rule that a
            // parameter must have no FeatureValue, and BRANCH_B fails (not a ResultExpressionMembership).
            var expressionWithValuation = new Expression();
            var featureWithValuation = new Feature { Direction = FeatureDirectionKind.In };
            var featureValue = new FeatureValue();
            var featureValueExpr = new Expression();
            featureWithValuation.AssignOwnership(featureValue, featureValueExpr);

            var valuationMembership = new FeatureMembership();
            expressionWithValuation.AssignOwnership(valuationMembership, featureWithValuation);

            Assert.That(expressionWithValuation.ComputeModelLevelEvaluableOperation([]), Is.False);

            // BRANCH_B: ownedFeature owned via ResultExpressionMembership — passes branchB.
            // The inner Expression is empty (no specializations, no features), so its recursive
            // ModelLevelEvaluable call returns true; the outer Expression's single owned feature
            // satisfies branchB (owningFeatureMembership is IResultExpressionMembership AND
            // innerExpression.ModelLevelEvaluable is true). Outer returns true.
            var expressionBranchB = new Expression();
            var innerExpression = new Expression();
            var resultExprMembershipB = new ResultExpressionMembership();
            expressionBranchB.AssignOwnership(resultExprMembershipB, innerExpression);

            Assert.That(expressionBranchB.ComputeModelLevelEvaluableOperation([]), Is.True);
        }

        [Test]
        public void VerifyComputeResult()
        {
            Assert.That(() => ((IExpression)null).ComputeResult(), Throws.TypeOf<ArgumentNullException>());

            var expression = new Expression();

            // Empty: no featureMembership → null.
            Assert.That(expression.ComputeResult(), Is.Null);

            // Negative: FeatureMembership with non-ReturnParameterMembership → null.
            var featureMembership = new FeatureMembership();
            var plainFeature = new Feature();
            expression.AssignOwnership(featureMembership, plainFeature);

            Assert.That(expression.ComputeResult(), Is.Null);

            // Positive: one ReturnParameterMembership with ownedMemberParameter set → that Feature returned.
            var resultFeature = new Feature();
            var returnParamMembership = new ReturnParameterMembership();
            expression.AssignOwnership(returnParamMembership, resultFeature);

            Assert.That(expression.ComputeResult(), Is.SameAs(resultFeature));

            // Multiple ReturnParameterMemberships (illegal per OCL validation but tolerated) → first returned.
            var secondResultFeature = new Feature();
            var secondReturnParamMembership = new ReturnParameterMembership();
            expression.AssignOwnership(secondReturnParamMembership, secondResultFeature);

            Assert.That(expression.ComputeResult(), Is.SameAs(resultFeature));

            var unresolvedFirstExpression = new Expression();
            ((IContainedElement)unresolvedFirstExpression).OwnedRelationship.Add(new ReturnParameterMembership());
            var resolvedFeature = new Feature();
            unresolvedFirstExpression.AssignOwnership(new ReturnParameterMembership(), resolvedFeature);

            Assert.That(unresolvedFirstExpression.ComputeResult(), Is.SameAs(resolvedFeature));
        }

        [Test]
        public void ComputeExpressionOperations_WithDeeplyNestedOrCircularResultExpressions_ReturnResult()
        {
            var expressions = Enumerable.Range(0, 10_000).Select(_ => new Expression()).ToList();

            for (var expressionIndex = expressions.Count - 2; expressionIndex >= 0; expressionIndex--)
            {
                expressions[expressionIndex].AssignOwnership(new ResultExpressionMembership(), expressions[expressionIndex + 1]);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(expressions[0].ComputeModelLevelEvaluableOperation([]), Is.True);
                Assert.That(expressions[0].ComputeEvaluateOperation(null), Is.Empty);
            }

            var literal = new LiteralBoolean();
            expressions[^1].AssignOwnership(new ResultExpressionMembership(), literal);

            Assert.That(expressions[0].ComputeEvaluateOperation(null), Is.EqualTo([literal]));

            List<Expression> circularExpressions = [new(), new()];

            for (var expressionIndex = 0; expressionIndex < circularExpressions.Count; expressionIndex++)
            {
                var membership = new ResultExpressionMembership();
                SysML2.NET.Extensions.ElementExtensions.SynchronizeOwnedRelationships(circularExpressions[expressionIndex], [membership]);
                SysML2.NET.Extensions.ElementExtensions.SynchronizeOwnedRelatedElements(membership, [circularExpressions[1 - expressionIndex]]);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(circularExpressions[0].ComputeModelLevelEvaluableOperation([]), Is.False);
                Assert.That(circularExpressions[0].ComputeEvaluateOperation(null), Is.Empty);
            }
        }

        [Test]
        public void ComputeExpressionOperations_WithOperandOfAnotherMetaclass_UseItsRedefinition()
        {
            var operand = new RedefiningExpression { IsEvaluable = true };
            var expression = new Expression();
            expression.AssignOwnership(new ResultExpressionMembership(), operand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(expression.ComputeModelLevelEvaluableOperation([]), Is.True);
                Assert.That(expression.ComputeEvaluateOperation(null), Is.EqualTo([operand]));
            }

            operand.IsEvaluable = false;

            Assert.That(expression.ComputeModelLevelEvaluableOperation([]), Is.False);
        }

        private sealed class RedefiningExpression : Expression, IExpression
        {
            public bool IsEvaluable { get; set; }

            bool IExpression.ModelLevelEvaluable(List<IFeature> visited) => this.IsEvaluable;

            List<IElement> IExpression.Evaluate(IElement target) => [this];
        }
    }
}
