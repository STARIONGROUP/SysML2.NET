// ------------------------------------------------------------------------------------------------
// <copyright file="ImpliedSpecializationCacheTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Tests.Implied
{
    using System;
    using System.Collections.Generic;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Semantics.Implied;

    [TestFixture]
    public class ImpliedSpecializationCacheTestFixture
    {
        private Classifier kept;

        private Classifier other;

        [SetUp]
        public void SetUp()
        {
            this.kept = new Classifier();
            this.other = new Classifier();
        }

        [Test]
        public void VerifyOver()
        {
            var cache = new ImpliedSpecializationCache();
            var provider = cache.Over(new StubImpliedRelationshipProvider());
            var selective = new ImpliedSpecializationCache(type => ReferenceEquals(type, this.kept)).Over(new StubImpliedRelationshipProvider());
            var feature = new Feature();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(provider.GetImpliedSpecializations(this.kept)[0].Specific, Is.SameAs(this.kept));
                Assert.That(cache.Over(new StubImpliedRelationshipProvider()).GetImpliedSpecializations(this.kept), Is.SameAs(provider.GetImpliedSpecializations(this.kept)));
                Assert.That(selective.GetImpliedSpecializations(this.kept), Is.SameAs(selective.GetImpliedSpecializations(this.kept)));
                Assert.That(selective.GetImpliedSpecializations(this.other), Is.Not.SameAs(selective.GetImpliedSpecializations(this.other)));

                Assert.That(provider.NotCoveredConstraints, Is.EqualTo(["checkX"]));
                Assert.That(provider.IsConstraintCovered("checkX"), Is.False);
                Assert.That(provider.IsConstraintCovered("checkY"), Is.True);
                Assert.That(provider.GetImpliedRedefinitions(feature)[0].RedefiningFeature, Is.SameAs(feature));
                Assert.That(provider.GetImpliedRelationships(feature)[0].OwningRelatedElement, Is.SameAs(feature));

                Assert.That(() => provider.GetImpliedSpecializations(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => cache.Over(null), Throws.TypeOf<ArgumentNullException>());
            }
        }

        [Test]
        public void VerifyForget()
        {
            var cache = new ImpliedSpecializationCache();
            var provider = cache.Over(new StubImpliedRelationshipProvider());
            var keptBefore = provider.GetImpliedSpecializations(this.kept);
            var otherBefore = provider.GetImpliedSpecializations(this.other);

            cache.Forget([this.other, new Package(), new Classifier()]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(provider.GetImpliedSpecializations(this.kept), Is.SameAs(keptBefore));
                Assert.That(provider.GetImpliedSpecializations(this.other), Is.Not.SameAs(otherBefore));
                Assert.That(() => cache.Forget(null), Throws.TypeOf<ArgumentNullException>());
            }
        }

        private sealed class StubImpliedRelationshipProvider : IImpliedRelationshipProvider
        {
            public IReadOnlyList<string> NotCoveredConstraints => ["checkX"];

            public IReadOnlyList<IRedefinition> GetImpliedRedefinitions(IFeature feature) => [new Redefinition { RedefiningFeature = feature }];

            public IReadOnlyList<IRelationship> GetImpliedRelationships(IElement element)
            {
                var specialization = new Specialization();
                ((IContainedRelationship)specialization).OwningRelatedElement = element;

                return [specialization];
            }

            public IReadOnlyList<ISpecialization> GetImpliedSpecializations(IType type) => [new Specialization { Specific = type }];

            public bool IsConstraintCovered(string constraintName) => constraintName != "checkX";
        }
    }
}
