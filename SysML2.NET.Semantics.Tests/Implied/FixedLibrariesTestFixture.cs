// ------------------------------------------------------------------------------------------------
// <copyright file="FixedLibrariesTestFixture.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Cases;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Extensions;
    using SysML2.NET.Semantics.Implied;

    [TestFixture]
    public class FixedLibrariesTestFixture
    {
        private Namespace library;

        private CaseDefinition libraryCase;

        private CaseDefinition modelCase;

        private Package libraryPackage;

        [SetUp]
        public void SetUp()
        {
            var libraryGeneral = CreateCase("General");
            this.libraryCase = CreateCase("Specific");
            Specialize(this.libraryCase, libraryGeneral);

            this.libraryPackage = new Package { DeclaredName = "Q" };
            this.libraryPackage.AssignOwnership(new OwningMembership(), libraryGeneral);
            this.libraryPackage.AssignOwnership(new OwningMembership(), this.libraryCase);

            this.library = new Namespace();
            this.library.AssignOwnership(new OwningMembership(), this.libraryPackage);

            this.modelCase = CreateCase("Model");
            Specialize(this.modelCase, this.libraryCase);
        }

        [Test]
        public void VerifyConstructor()
        {
            var fixedLibraries = new FixedLibraries([this.library, this.library]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(fixedLibraries.RootNamespaces, Is.EqualTo([this.library]));
                Assert.That(fixedLibraries.TypeIndex.TryGetType("Q::Specific", out var found), Is.True);
                Assert.That(found, Is.SameAs(this.libraryCase));
                Assert.That(fixedLibraries.TypeIndex.TryGetType("Model", out _), Is.False);
                Assert.That(new FixedLibraries([]).RootNamespaces, Is.Empty);
                Assert.That(() => new FixedLibraries(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new FixedLibraries([null]), Throws.TypeOf<ArgumentException>());
                Assert.That(() => new FixedLibraries([this.libraryPackage]), Throws.TypeOf<ArgumentException>());
            }

            var outsidePackage = new Package { DeclaredName = "Edited" };
            outsidePackage.AssignOwnership(new OwningMembership(), this.modelCase);

            var outside = new Namespace();
            outside.AssignOwnership(new OwningMembership(), outsidePackage);
            Specialize(this.libraryCase, this.modelCase);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new FixedLibraries([this.library]), Throws.TypeOf<ArgumentException>().With.Message.Contains("Q::Specific").And.Message.Contains("Edited::Model"));
                Assert.That(new FixedLibraries([this.library, outside]).RootNamespaces, Has.Count.EqualTo(2));
            }
        }

        [Test]
        public void VerifyContains()
        {
            var fixedLibraries = new FixedLibraries([this.library]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(fixedLibraries.Contains(this.library), Is.True);
                Assert.That(fixedLibraries.Contains(this.libraryCase), Is.True);
                Assert.That(fixedLibraries.Contains(this.libraryCase.OwnedRelationship[0]), Is.True);
                Assert.That(fixedLibraries.Contains(this.modelCase), Is.False);
                Assert.That(fixedLibraries.Contains(null), Is.False);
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
    }
}
