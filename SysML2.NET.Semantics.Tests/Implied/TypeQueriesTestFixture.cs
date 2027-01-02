// ------------------------------------------------------------------------------------------------
// <copyright file="TypeQueriesTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Tests.Implied
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Associations;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Systems.Cases;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Extensions;
    using SysML2.NET.Semantics.Implied;

    [TestFixture]
    public class TypeQueriesTestFixture
    {
        private TypeQueries typeQueries;

        [SetUp]
        public void SetUp()
        {
            this.typeQueries = new TypeQueries();
        }

        [Test]
        public void VerifyQueryAllSupertypes()
        {
            var general = new Classifier();
            var middle = new Classifier();
            var specific = new Classifier();
            Specialize(middle, general);
            Specialize(specific, middle);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.typeQueries.QueryAllSupertypes(general), Is.EqualTo([general]));
                Assert.That(this.typeQueries.QueryAllSupertypes(specific), Is.EquivalentTo([specific, middle, general]));
                Assert.That(() => this.typeQueries.QueryAllSupertypes(null), Throws.TypeOf<ArgumentNullException>());
            }
        }

        [Test]
        public void VerifyQueryEndFeatures()
        {
            var general = new Association();
            var specific = new Association();
            Specialize(specific, general);
            specific.AssignOwnership(new FeatureMembership(), new Feature());

            Assert.That(this.typeQueries.QueryEndFeatures(specific), Is.Empty);

            var end = new Feature { IsEnd = true };
            general.AssignOwnership(new EndFeatureMembership(), end);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.typeQueries.QueryEndFeatures(specific), Is.EqualTo([end]));
                Assert.That(() => this.typeQueries.QueryEndFeatures(null), Throws.TypeOf<ArgumentNullException>());
            }
        }

        [Test]
        public void VerifyQueryObjectiveRequirement()
        {
            var caseDefinition = new CaseDefinition();
            var caseUsage = new CaseUsage();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.typeQueries.QueryObjectiveRequirement(caseDefinition), Is.Null);
                Assert.That(this.typeQueries.QueryObjectiveRequirement(caseUsage), Is.Null);
                Assert.That(this.typeQueries.QueryObjectiveRequirement(new Classifier()), Is.Null);
                Assert.That(() => this.typeQueries.QueryObjectiveRequirement(null), Throws.TypeOf<ArgumentNullException>());
            }

            var objectiveOfDefinition = new RequirementUsage();
            caseDefinition.AssignOwnership(new ObjectiveMembership(), objectiveOfDefinition);

            var objectiveOfUsage = new RequirementUsage();
            caseUsage.AssignOwnership(new ObjectiveMembership(), objectiveOfUsage);

            var chained = new Feature();
            chained.AssignOwnership(new FeatureChaining { ChainingFeature = new Feature() });
            chained.AssignOwnership(new FeatureChaining { ChainingFeature = caseUsage });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.typeQueries.QueryObjectiveRequirement(caseDefinition), Is.SameAs(objectiveOfDefinition));
                Assert.That(this.typeQueries.QueryObjectiveRequirement(caseUsage), Is.SameAs(objectiveOfUsage));
                Assert.That(this.typeQueries.QueryObjectiveRequirement(chained), Is.SameAs(objectiveOfUsage));
            }
        }

        [Test]
        public void VerifyQueryParameters()
        {
            var general = new Function();
            var specific = new Function();
            Specialize(specific, general);
            specific.AssignOwnership(new FeatureMembership(), new Feature());

            Assert.That(this.typeQueries.QueryParameters(specific), Is.Empty);

            var inherited = new Feature { Direction = FeatureDirectionKind.In };
            general.AssignOwnership(new FeatureMembership(), inherited);

            var owned = new Feature { Direction = FeatureDirectionKind.Inout };
            specific.AssignOwnership(new FeatureMembership(), owned);
            specific.AssignOwnership(new ReturnParameterMembership(), new Feature { Direction = FeatureDirectionKind.Out });

            var step = new Step();
            var stepParameter = new Feature { Direction = FeatureDirectionKind.In };
            step.AssignOwnership(new FeatureMembership(), stepParameter);

            var classifier = new Classifier();
            var directed = new Feature { Direction = FeatureDirectionKind.Out };
            classifier.AssignOwnership(new FeatureMembership(), directed);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.typeQueries.QueryParameters(specific), Is.EqualTo([owned, inherited]));
                Assert.That(this.typeQueries.QueryParameters(step), Is.EqualTo([stepParameter]));
                Assert.That(this.typeQueries.QueryParameters(classifier), Is.EqualTo([directed]));
                Assert.That(() => this.typeQueries.QueryParameters(null), Throws.TypeOf<ArgumentNullException>());
            }
        }

        [Test]
        public void VerifyQueryResult()
        {
            var function = new Function();
            var expression = new Expression();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.typeQueries.QueryResult(function), Is.Null);
                Assert.That(this.typeQueries.QueryResult(new Classifier()), Is.Null);
                Assert.That(() => this.typeQueries.QueryResult(null), Throws.TypeOf<ArgumentNullException>());
            }

            var functionResult = new Feature { Direction = FeatureDirectionKind.Out };
            function.AssignOwnership(new ReturnParameterMembership(), functionResult);

            var expressionResult = new Feature { Direction = FeatureDirectionKind.Out };
            expression.AssignOwnership(new ReturnParameterMembership(), expressionResult);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.typeQueries.QueryResult(function), Is.SameAs(functionResult));
                Assert.That(this.typeQueries.QueryResult(expression), Is.SameAs(expressionResult));
            }
        }

        private static void Specialize(IClassifier specific, IClassifier general)
        {
            specific.AssignOwnership(new Subclassification { Subclassifier = specific, Superclassifier = general });
        }
    }
}
