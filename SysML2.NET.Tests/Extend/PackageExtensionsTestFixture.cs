// ------------------------------------------------------------------------------------------------
// <copyright file="PackageExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extend
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Metadata;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Extensions;

    using Type = SysML2.NET.Core.POCO.Core.Types.Type;

    [TestFixture]
    public class PackageExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeFilterCondition()
        {
            Assert.That(() => ((IPackage)null).ComputeFilterCondition(), Throws.TypeOf<ArgumentNullException>());

            var package = new Package();

            Assert.That(package.ComputeFilterCondition(), Is.Empty);

            var membership = new ElementFilterMembership();
            var expression = new BooleanExpression();

            var annotation = new Annotation();
            var comment = new Comment();

            package.AssignOwnership(membership, expression);
            package.AssignOwnership(annotation, comment);

            // ElementFilterMembership.condition (ComputeCondition) is implemented — the
            // populated case now returns the owned IExpression directly.
            Assert.That(package.ComputeFilterCondition(), Is.EqualTo([expression]));
        }

        [Test]
        public void VerifyComputeIncludeAsMemberOperation()
        {
            Assert.That(() => ((IPackage)null).ComputeIncludeAsMemberOperation(null), Throws.TypeOf<ArgumentNullException>());

            var package = new Package();
            Assert.That(package.ComputeIncludeAsMemberOperation(null), Is.False);

            var element = new Type();
            Assert.That(package.ComputeIncludeAsMemberOperation(element), Is.True);

            var membership = new ElementFilterMembership();
            var expression = new BooleanExpression();

            package.AssignOwnership(membership, expression);

            // ElementFilterMembership.condition is now implemented. A bare BooleanExpression
            // (no ResultExpressionMembership children) evaluates to [] → CheckCondition returns
            // false → element does not pass all filters → includeAsMember returns false.
            Assert.That(package.ComputeIncludeAsMemberOperation(element), Is.False);
        }

        [Test]
        public void VerifyComputeRedefinedImportedMembershipsOperation()
        {
            Assert.That(() => ((IPackage)null).ComputeRedefinedImportedMembershipsOperation([]), Throws.TypeOf<ArgumentNullException>());

            var package = new Package();

            Assert.That(package.ComputeRedefinedImportedMembershipsOperation([]), Is.Empty);

            // Valid MembershipImport (ImportedMembership wired to a real membership) with no
            // filterConditions: MembershipImport.importedMemberships is non-recursive, so it yields
            // [importedMembership]; Package.importedMemberships aggregates it and, absent any
            // ElementFilterMembership, ComputeRedefinedImportedMembershipsOperation returns it as-is.
            var importedMemberNamespace = new Namespace();
            var importedMembership = new Membership { MemberElement = importedMemberNamespace };
            var importMember = new MembershipImport { ImportedMembership = importedMembership, IsRecursive = false };

            package.AssignOwnership(importMember);
            Assert.That(package.ComputeRedefinedImportedMembershipsOperation([]), Does.Contain(importedMembership));

            // Discrimination: a bare BooleanExpression filterCondition evaluates to [] → CheckCondition
            // returns false → the imported membership fails the filter and is excluded → empty result.
            var membership = new ElementFilterMembership();
            var expression = new BooleanExpression();
            package.AssignOwnership(membership, expression);
            Assert.That(package.ComputeRedefinedImportedMembershipsOperation([]), Is.Empty);
        }

        [Test]
        public void ComputeRedefinedImportedMembershipsOperation_WithFilterDependingOnItself_ReturnsMembership()
        {
            var (package, metadataFeature) = CreatePackageWithSelfDependentFilter();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(metadataFeature.annotatedElement, Has.Count.EqualTo(1));
                Assert.That(package.ComputeRedefinedImportedMembershipsOperation([]), Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void ComputeRedefinedImportedMembershipsOperation_WithinInheritanceScope_DoesNotMakeResultsDependOnReadOrder()
        {
            var (package, metadataFeature) = CreatePackageWithSelfDependentFilter();
            var expectedMemberships = metadataFeature.inheritedMembership;
            var expectedImports = package.importedMembership;

            using (InheritanceScope.Begin())
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(package.importedMembership, Is.EqualTo(expectedImports));
                    Assert.That(metadataFeature.inheritedMembership, Is.EqualTo(expectedMemberships));
                }
            }

            using (InheritanceScope.Begin())
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(metadataFeature.inheritedMembership, Is.EqualTo(expectedMemberships));
                    Assert.That(package.importedMembership, Is.EqualTo(expectedImports));
                }
            }
        }

        [Test]
        public void ComputeVisibleMembershipsOperation_WithDiamondsAboveSelfDependentFilter_ReusesReentrantResults()
        {
            var (package, _) = CreatePackageWithSelfDependentFilter();
            var expectedMemberships = package.VisibleMemberships([], false, false);

            var supertype = new Type();
            supertype.AssignOwnership(new NamespaceImport { ImportedNamespace = package, Visibility = VisibilityKind.Public });
            INamespace importedNamespace = package;

            for (var level = 0; level < 20; level++)
            {
                var importingNamespace = new Namespace();
                var subtype = new Type();

                for (var branch = 0; branch < 2; branch++)
                {
                    var intermediateNamespace = new Namespace();
                    intermediateNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = importedNamespace, Visibility = VisibilityKind.Public });
                    importingNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = intermediateNamespace, Visibility = VisibilityKind.Public });

                    var intermediateType = new Type();
                    intermediateType.AssignOwnership(new Specialization { Specific = intermediateType, General = supertype });
                    subtype.AssignOwnership(new Specialization { Specific = subtype, General = intermediateType });
                }

                importedNamespace = importingNamespace;
                supertype = subtype;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(expectedMemberships, Has.Count.EqualTo(2));
                Assert.That(importedNamespace.VisibleMemberships([], false, false), Is.EqualTo(expectedMemberships));
                Assert.That(supertype.inheritedMembership.Distinct(), Is.EqualTo(expectedMemberships));
            }

            // a shared scope must not take a reused reentrant result for a final one.
            var excludedNamespaces = ExcludedNamespaces.From([]);
            excludedNamespaces.QueryVisibleMemberships(package, false, false);
            var initialReentryCount = DerivationGuard.ReentryCount;
            excludedNamespaces.QueryVisibleMemberships(package, false, false);

            Assert.That(DerivationGuard.ReentryCount, Is.GreaterThan(initialReentryCount));

            using (InheritanceScope.Begin())
            {
                Assert.That(supertype.inheritedMembership.Distinct(), Is.EqualTo(expectedMemberships));
                Assert.That(InheritanceScope.Current.DefaultSignatureResults, Is.Empty);
            }
        }

        private static (Package Package, MetadataFeature MetadataFeature) CreatePackageWithSelfDependentFilter()
        {
            var package = new Package();
            var library = new Package();
            var element = new Namespace { DeclaredName = "annotated" };
            library.AssignOwnership(new OwningMembership { Visibility = VisibilityKind.Public }, element);
            package.AssignOwnership(new NamespaceImport { ImportedNamespace = library, Visibility = VisibilityKind.Public });

            var redefinedFeature = new Feature { DeclaredName = "redefined" };
            var value = new LiteralBoolean { Value = true };
            var redefiningFeature = new Feature { DeclaredName = "redefining" };
            redefiningFeature.AssignOwnership(new Redefinition { RedefiningFeature = redefiningFeature, RedefinedFeature = redefinedFeature });
            redefiningFeature.AssignOwnership(new FeatureValue(), value);

            var metadataType = new Type();
            metadataType.AssignOwnership(new NamespaceImport { ImportedNamespace = package, Visibility = VisibilityKind.Public });
            metadataType.AssignOwnership(new FeatureMembership { Visibility = VisibilityKind.Public }, redefiningFeature);

            var metadataFeature = new MetadataFeature();
            metadataFeature.AssignOwnership(new FeatureTyping { TypedFeature = metadataFeature, Type = metadataType });
            element.AssignOwnership(new Annotation { AnnotatedElement = element }, metadataFeature);

            var condition = new FeatureReferenceExpression();
            condition.AssignOwnership(new Membership { MemberElement = redefinedFeature });
            package.AssignOwnership(new ElementFilterMembership(), condition);

            return (package, metadataFeature);
        }
    }
}
