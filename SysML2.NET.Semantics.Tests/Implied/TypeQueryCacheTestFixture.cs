// ------------------------------------------------------------------------------------------------
// <copyright file="TypeQueryCacheTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Tests.Implied
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Systems.Cases;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Extensions;
    using SysML2.NET.Semantics.Implied;

    [TestFixture]
    public class TypeQueryCacheTestFixture
    {
        private CaseDefinition kept;

        private CaseDefinition other;

        [SetUp]
        public void SetUp()
        {
            var general = CreateCase("General");

            this.kept = CreateCase("Kept");
            Specialize(this.kept, general);

            this.other = CreateCase("Other");
            Specialize(this.other, this.kept);
        }

        [Test]
        public void VerifyOver()
        {
            var cache = new TypeQueryCache(type => ReferenceEquals(type, this.kept));
            var counting = new CountingTypeQueries();
            var typeQueries = cache.Over(counting);
            var direct = new TypeQueries();

            foreach (var type in new[] { this.kept, this.other, this.kept, this.other })
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(typeQueries.QueryAllSupertypes(type), Is.EqualTo(direct.QueryAllSupertypes(type)));
                    Assert.That(typeQueries.QueryEndFeatures(type), Is.EqualTo(direct.QueryEndFeatures(type)).And.Not.Empty);
                    Assert.That(typeQueries.QueryObjectiveRequirement(type), Is.SameAs(direct.QueryObjectiveRequirement(type)).And.Not.Null);
                    Assert.That(typeQueries.QueryParameters(type), Is.EqualTo(direct.QueryParameters(type)).And.Not.Empty);
                    Assert.That(typeQueries.QueryResult(type), Is.SameAs(direct.QueryResult(type)).And.Not.Null);
                }
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(counting.Asked.Where(asked => ReferenceEquals(asked.Type, this.kept)).Select(asked => asked.Count), Is.EqualTo([1, 1, 1, 1, 1]));
                Assert.That(counting.Asked.Where(asked => ReferenceEquals(asked.Type, this.other)).Select(asked => asked.Count), Is.EqualTo([2, 2, 2, 2, 2]));
                Assert.That(() => typeQueries.QueryParameters(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => cache.Over(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new TypeQueryCache(null), Throws.TypeOf<ArgumentNullException>());
            }

            var addedParameter = new Feature { Direction = FeatureDirectionKind.In };
            this.other.AssignOwnership(new FeatureMembership(), addedParameter);

            Assert.That(typeQueries.QueryParameters(this.other), Does.Contain(addedParameter));
        }

        [Test]
        public void Over_WithATypeWithoutAnAnswer_AsksOnce()
        {
            var counting = new CountingTypeQueries();
            var classifier = new Classifier { DeclaredName = "Plain" };
            var typeQueries = new TypeQueryCache(type => ReferenceEquals(type, classifier)).Over(counting);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(typeQueries.QueryResult(classifier), Is.Null);
                Assert.That(typeQueries.QueryResult(classifier), Is.Null);
                Assert.That(typeQueries.QueryObjectiveRequirement(classifier), Is.Null);
                Assert.That(typeQueries.QueryObjectiveRequirement(classifier), Is.Null);
                Assert.That(counting.Asked.Select(asked => asked.Count), Is.EqualTo([1, 1]));
            }
        }

        [Test]
        public void Over_FromSeveralThreads_GivesOneAnswer()
        {
            var cache = new TypeQueryCache(type => ReferenceEquals(type, this.kept));
            var expected = new TypeQueries().QueryParameters(this.kept);
            var answers = new ConcurrentBag<IReadOnlyList<IFeature>>();

            Parallel.For(0, 64, _ => answers.Add(cache.Over(new TypeQueries()).QueryParameters(this.kept)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(answers, Has.Count.EqualTo(64));
                Assert.That(answers, Has.All.EqualTo(expected));
                Assert.That(answers.Distinct().ToList(), Has.Count.EqualTo(1));
            }
        }

        private static CaseDefinition CreateCase(string name)
        {
            var caseDefinition = new CaseDefinition { DeclaredName = name };
            caseDefinition.AssignOwnership(new FeatureMembership(), new Feature { Direction = FeatureDirectionKind.In });
            caseDefinition.AssignOwnership(new EndFeatureMembership(), new Feature { IsEnd = true });
            caseDefinition.AssignOwnership(new ReturnParameterMembership(), new Feature { Direction = FeatureDirectionKind.Out });
            caseDefinition.AssignOwnership(new ObjectiveMembership(), new RequirementUsage());

            return caseDefinition;
        }

        private static void Specialize(IClassifier specific, IClassifier general)
        {
            specific.AssignOwnership(new Subclassification { Subclassifier = specific, Superclassifier = general });
        }

        private sealed class CountingTypeQueries : ITypeQueries
        {
            private readonly TypeQueries typeQueries = new();

            private readonly Dictionary<(string Question, IType Type), int> counts = [];

            public IEnumerable<(IType Type, int Count)> Asked => this.counts.Select(entry => (entry.Key.Type, entry.Value));

            public IReadOnlyList<IType> QueryAllSupertypes(IType type) => this.Count(nameof(this.QueryAllSupertypes), type).QueryAllSupertypes(type);

            public IReadOnlyList<IFeature> QueryEndFeatures(IType type) => this.Count(nameof(this.QueryEndFeatures), type).QueryEndFeatures(type);

            public IRequirementUsage QueryObjectiveRequirement(IType type) => this.Count(nameof(this.QueryObjectiveRequirement), type).QueryObjectiveRequirement(type);

            public IReadOnlyList<IFeature> QueryParameters(IType type) => this.Count(nameof(this.QueryParameters), type).QueryParameters(type);

            public IFeature QueryResult(IType type) => this.Count(nameof(this.QueryResult), type).QueryResult(type);

            private TypeQueries Count(string question, IType type)
            {
                this.counts[(question, type)] = this.counts.GetValueOrDefault((question, type)) + 1;

                return this.typeQueries;
            }
        }
    }
}
