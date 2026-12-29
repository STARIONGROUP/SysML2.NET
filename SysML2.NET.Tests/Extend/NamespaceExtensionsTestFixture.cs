// ------------------------------------------------------------------------------------------------
// <copyright file="NamespaceExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extend
{
    using System.Collections.Generic;
    using System.Linq;
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Extensions;

    using Type = SysML2.NET.Core.POCO.Core.Types.Type;

    [TestFixture]
    public class NamespaceExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeImportedMembership()
        {
            Assert.That(() => ((INamespace)null).ComputeImportedMembership(), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(namespaceElement.ComputeImportedMembership(), Has.Count.EqualTo(0));

            var importedNamespace = new Namespace();
            var importedElement = new Definition { DeclaredName = "imported" };
            var importedMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            importedNamespace.AssignOwnership(importedMembership, importedElement);

            var namespaceImport = new NamespaceImport { ImportedNamespace = importedNamespace };
            namespaceElement.AssignOwnership(namespaceImport);

            Assert.That(namespaceElement.ComputeImportedMembership(), Is.EquivalentTo([importedMembership]));
        }

        [Test]
        public void VerifyComputeImportedMembershipsOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeImportedMembershipsOperation([]), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(namespaceElement.ComputeImportedMembershipsOperation([]), Has.Count.EqualTo(0));

            var importedNamespace = new Namespace();
            var importedElement = new Definition { DeclaredName = "imported" };
            var importedMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            importedNamespace.AssignOwnership(importedMembership, importedElement);

            var namespaceImport = new NamespaceImport { ImportedNamespace = importedNamespace };
            namespaceElement.AssignOwnership(namespaceImport);

            Assert.That(namespaceElement.ComputeImportedMembershipsOperation([]), Is.EquivalentTo([importedMembership]));

            var collidingElement = new Definition { DeclaredName = "imported" };
            var ownedMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            namespaceElement.AssignOwnership(ownedMembership, collidingElement);

            // Clause B (cross-comparisons): import and owned share both metaclass (Definition)
            // and MemberName ("imported"), so they are NOT distinguishable -> import excluded.
            Assert.That(namespaceElement.ComputeImportedMembershipsOperation([]), Has.Count.EqualTo(0));

            // Clause C (metaclass non-conformance): wire a second importedNamespace whose owned member is a
            // Comment named "imported". It collides on MemberName with the owned Definition above, but
            // Comment specializes AnnotatingElement while Definition specializes Classifier, so neither
            // metaclass conforms to the other and per Membership::isDistinguishableFrom Clause C the pair IS
            // distinguishable — the import must surface. A Namespace would NOT serve here: Definition
            // specializes Type and so conforms to Namespace.
            var crossMetaclassNamespace = new Namespace();
            var crossMetaclassElement = new Comment { DeclaredName = "imported" };
            var crossMetaclassMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            crossMetaclassNamespace.AssignOwnership(crossMetaclassMembership, crossMetaclassElement);

            var crossMetaclassImport = new NamespaceImport { ImportedNamespace = crossMetaclassNamespace };
            namespaceElement.AssignOwnership(crossMetaclassImport);

            Assert.That(
                namespaceElement.ComputeImportedMembershipsOperation([]),
                Is.EquivalentTo([crossMetaclassMembership]));

            ImportMember(namespaceElement, new Definition { DeclaredName = "shortNameCollision", DeclaredShortName = "imported" });

            Assert.That(namespaceElement.ComputeImportedMembershipsOperation([]), Is.EquivalentTo([crossMetaclassMembership]));

            var firstMembership = ImportMember(namespaceElement, new Definition { DeclaredName = "first" });
            var secondMembership = ImportMember(namespaceElement, new Definition { DeclaredName = "second" });

            Assert.That(namespaceElement.ComputeImportedMembershipsOperation([]), Is.EquivalentTo([crossMetaclassMembership, firstMembership, secondMembership]));

            ImportMember(namespaceElement, new Definition { DeclaredName = "first" });

            Assert.That(namespaceElement.ComputeImportedMembershipsOperation([]), Is.EquivalentTo([crossMetaclassMembership, secondMembership]));

            ImportMember(namespaceElement, new Definition { DeclaredName = "third", DeclaredShortName = "second" });

            Assert.That(namespaceElement.ComputeImportedMembershipsOperation([]), Is.EquivalentTo([crossMetaclassMembership]));
        }

        [Test]
        public void VerifyComputeMember()
        {
            Assert.That(() => ((INamespace)null).ComputeMember(), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(namespaceElement.ComputeMember(), Has.Count.EqualTo(0));

            var element = new Definition();
            var membership = new OwningMembership();
            namespaceElement.AssignOwnership(membership, element);

            Assert.That(namespaceElement.ComputeMember(), Is.EquivalentTo([element]));

            namespaceElement.AssignOwnership(new Membership());

            Assert.That(namespaceElement.ComputeMember(), Is.EquivalentTo([element]));
        }

        [Test]
        public void VerifyComputeMembership()
        {
            Assert.That(() => ((INamespace)null).ComputeMembership(), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(namespaceElement.ComputeMembership(), Has.Count.EqualTo(0));

            var element = new Definition();
            var membership = new OwningMembership();
            namespaceElement.AssignOwnership(membership, element);

            Assert.That(namespaceElement.ComputeMembership(), Is.EquivalentTo([membership]));

            // `membership` is a derived UNION and its subsets are ownedMembership, importedMembership and
            // — when the Namespace is a Type — inheritedMembership (KerML §8.2.3.5.3: memberships "include
            // owned, imported and (if the Namespace is a Type) inherited"). Omitting the inherited subset
            // makes ResolveLocal, ComputeMember and NamesOf blind to everything a Type inherits.
            var supertype = new Type();
            var inheritedFeature = new Feature { DeclaredName = "inherited" };
            var inheritedMembership = new FeatureMembership { Visibility = VisibilityKind.Public };
            supertype.AssignOwnership(inheritedMembership, inheritedFeature);

            var subtype = new Type();
            subtype.AssignOwnership(new Specialization { Specific = subtype, General = supertype });

            var ownFeature = new Feature { DeclaredName = "own" };
            var ownMembership = new FeatureMembership { Visibility = VisibilityKind.Public };
            subtype.AssignOwnership(ownMembership, ownFeature);

            Assert.That(subtype.ComputeMembership(), Is.EquivalentTo([ownMembership, inheritedMembership]));
        }

        [Test]
        public void VerifyComputeMembershipsOfVisibilityOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeMembershipsOfVisibilityOperation(null, []), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();
            var publicElement = new Definition();
            var privateElement = new Definition();
            var publicMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            var privateMembership = new OwningMembership { Visibility = VisibilityKind.Private };

            namespaceElement.AssignOwnership(publicMembership, publicElement);
            namespaceElement.AssignOwnership(privateMembership, privateElement);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaceElement.ComputeMembershipsOfVisibilityOperation(null, []), Has.Count.EqualTo(2));
                Assert.That(namespaceElement.ComputeMembershipsOfVisibilityOperation(VisibilityKind.Public, []), Is.EquivalentTo([publicMembership]));
                Assert.That(namespaceElement.ComputeMembershipsOfVisibilityOperation(VisibilityKind.Private, []), Is.EquivalentTo([privateMembership]));
                Assert.That(namespaceElement.ComputeMembershipsOfVisibilityOperation(VisibilityKind.Protected, []), Has.Count.EqualTo(0));
            }
        }

        [Test]
        public void VerifyComputeNamesOfOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeNamesOfOperation(new Definition()), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(() => namespaceElement.ComputeNamesOfOperation(null), Throws.TypeOf<ArgumentNullException>());

            var element = new Definition();

            Assert.That(namespaceElement.ComputeNamesOfOperation(element), Has.Count.EqualTo(0));

            var membership = new Membership { MemberName = "elementName", MemberShortName = "en", MemberElement = element };
            namespaceElement.AssignOwnership(membership);

            Assert.That(namespaceElement.ComputeNamesOfOperation(element), Is.EquivalentTo(["en", "elementName"]));

            membership.MemberShortName = null;

            Assert.That(namespaceElement.ComputeNamesOfOperation(element), Is.EquivalentTo(["elementName"]));
        }

        [Test]
        public void VerifyComputeOwnedImport()
        {
            Assert.That(() => ((INamespace)null).ComputeOwnedImport(), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(namespaceElement.ComputeOwnedImport(), Has.Count.EqualTo(0));

            var namespaceImport = new NamespaceImport();
            namespaceElement.AssignOwnership(namespaceImport);

            Assert.That(namespaceElement.ComputeOwnedImport(), Is.EquivalentTo([namespaceImport]));
        }

        [Test]
        public void VerifyComputeOwnedMember()
        {
            Assert.That(() => ((INamespace)null).ComputeOwnedMember(), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(namespaceElement.ComputeOwnedMember(), Has.Count.EqualTo(0));

            var element = new Definition();
            var membership = new OwningMembership();
            namespaceElement.AssignOwnership(membership, element);

            Assert.That(namespaceElement.ComputeOwnedMember(), Is.EquivalentTo([element]));

            ((IContainedElement)namespaceElement).OwnedRelationship.Add(new OwningMembership());

            Assert.That(namespaceElement.ComputeOwnedMember(), Is.EquivalentTo([element]));
        }

        [Test]
        public void VerifyComputeOwnedMembership()
        {
            Assert.That(() => ((INamespace)null).ComputeOwnedMembership(), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(namespaceElement.ComputeOwnedMembership(), Has.Count.EqualTo(0));

            var element = new Definition();
            var membership = new OwningMembership();
            namespaceElement.AssignOwnership(membership, element);

            Assert.That(namespaceElement.ComputeOwnedMembership(), Is.EquivalentTo([membership]));
        }

        [Test]
        public void VerifyComputeQualificationOfOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeQualificationOfOperation("name"), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaceElement.ComputeQualificationOfOperation(null), Is.Null);
                Assert.That(namespaceElement.ComputeQualificationOfOperation("  "), Is.Null);
                Assert.That(namespaceElement.ComputeQualificationOfOperation("simpleName"), Is.Null);
                Assert.That(namespaceElement.ComputeQualificationOfOperation("a::b"), Is.EqualTo("a"));
                Assert.That(namespaceElement.ComputeQualificationOfOperation("a::b::c"), Is.EqualTo("a::b"));
                Assert.That(namespaceElement.ComputeQualificationOfOperation("'a::b'::c"), Is.EqualTo("'a::b'"));
                Assert.That(namespaceElement.ComputeQualificationOfOperation("a::'b::c'"), Is.EqualTo("a"));
            }
        }

        [Test]
        public void VerifyComputeResolveGlobalOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeResolveGlobalOperation("name"), Throws.TypeOf<ArgumentNullException>());

            var rootNamespace = new Namespace();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rootNamespace.ComputeResolveGlobalOperation(null), Is.Null);
                Assert.That(rootNamespace.ComputeResolveGlobalOperation("  "), Is.Null);
            }

            var childNamespace = new Namespace { DeclaredName = "child" };
            var childMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            rootNamespace.AssignOwnership(childMembership, childNamespace);

            var element = new Definition { DeclaredName = "leaf" };
            var elementMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            childNamespace.AssignOwnership(elementMembership, element);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(childNamespace.ComputeResolveGlobalOperation("child"), Is.EqualTo(childMembership));
                Assert.That(childNamespace.ComputeResolveGlobalOperation("child::leaf"), Is.EqualTo(elementMembership));
                Assert.That(childNamespace.ComputeResolveGlobalOperation("nonExistent"), Is.Null);
            }
        }

        [Test]
        public void VerifyComputeResolveLocalOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeResolveLocalOperation("name"), Throws.TypeOf<ArgumentNullException>());

            var rootNamespace = new Namespace();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rootNamespace.ComputeResolveLocalOperation(null), Is.Null);
                Assert.That(rootNamespace.ComputeResolveLocalOperation("  "), Is.Null);
            }

            var element = new Definition { DeclaredName = "myElement" };
            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            rootNamespace.AssignOwnership(membership, element);

            Assert.That(rootNamespace.ComputeResolveLocalOperation("myElement"), Is.EqualTo(membership));

            var childNamespace = new Namespace();
            var childOwning = new OwningMembership { Visibility = VisibilityKind.Public };
            rootNamespace.AssignOwnership(childOwning, childNamespace);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(childNamespace.ComputeResolveLocalOperation("myElement"), Is.EqualTo(membership));
                Assert.That(childNamespace.ComputeResolveLocalOperation("nonExistent"), Is.Null);
            }

            // Local resolution is visibility-BLIND (KerML §8.2.3.5.3) — it searches every membership of
            // the Namespace, so a private owned member resolves in its own Namespace. That is what
            // distinguishes it from visible resolution, which admits public memberships only.
            var privateElement = new Definition { DeclaredName = "hidden", DeclaredShortName = "h" };
            var privateMembership = new OwningMembership { Visibility = VisibilityKind.Private };
            childNamespace.AssignOwnership(privateMembership, privateElement);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(childNamespace.ComputeResolveLocalOperation("hidden"), Is.EqualTo(privateMembership));
                Assert.That(childNamespace.ComputeResolveLocalOperation("h"), Is.EqualTo(privateMembership));
            }
        }

        [Test]
        public void VerifyComputeResolveOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeResolveOperation("name"), Throws.TypeOf<ArgumentNullException>());

            var rootNamespace = new Namespace();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rootNamespace.ComputeResolveOperation(null), Is.Null);
                Assert.That(rootNamespace.ComputeResolveOperation("  "), Is.Null);
            }

            var childNamespace = new Namespace { DeclaredName = "child" };
            var childMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            rootNamespace.AssignOwnership(childMembership, childNamespace);

            var element = new Definition { DeclaredName = "leaf" };
            var elementMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            childNamespace.AssignOwnership(elementMembership, element);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rootNamespace.ComputeResolveOperation("child"), Is.EqualTo(childMembership));
                Assert.That(rootNamespace.ComputeResolveOperation("child::leaf"), Is.EqualTo(elementMembership));
                Assert.That(rootNamespace.ComputeResolveOperation("child::nonExistent"), Is.Null);
                Assert.That(rootNamespace.ComputeResolveOperation("nonExistent::leaf"), Is.Null);
            }
        }

        [Test]
        public void VerifyComputeResolveVisibleOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeResolveVisibleOperation("name"), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaceElement.ComputeResolveVisibleOperation(null), Is.Null);
                Assert.That(namespaceElement.ComputeResolveVisibleOperation("  "), Is.Null);
            }

            var element = new Definition { DeclaredName = "myElement" };
            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            namespaceElement.AssignOwnership(membership, element);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaceElement.ComputeResolveVisibleOperation("myElement"), Is.EqualTo(membership));
                Assert.That(namespaceElement.ComputeResolveVisibleOperation("nonExistent"), Is.Null);
            }

            membership.Visibility = VisibilityKind.Private;

            Assert.That(namespaceElement.ComputeResolveVisibleOperation("myElement"), Is.Null);
        }

        [Test]
        public void VerifyComputeUnqualifiedNameOfOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeUnqualifiedNameOfOperation("name"), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation(null), Is.Null);
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation("  "), Is.Null);
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation("simpleName"), Is.EqualTo("simpleName"));
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation("a::b"), Is.EqualTo("b"));
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation("a::b::c"), Is.EqualTo("c"));
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation("a::'non basic'"), Is.EqualTo("non basic"));
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation("a::'it\\'s'"), Is.EqualTo("it's"));
                Assert.That(namespaceElement.ComputeUnqualifiedNameOfOperation("'a::b'::c"), Is.EqualTo("c"));
            }
        }

        [Test]
        public void VerifyComputeVisibilityOfOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeVisibilityOfOperation(new Membership()), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();

            Assert.That(() => namespaceElement.ComputeVisibilityOfOperation(null), Throws.TypeOf<ArgumentNullException>());

            var element = new Definition();
            var membership = new OwningMembership();
            namespaceElement.AssignOwnership(membership, element);

            Assert.That(namespaceElement.ComputeVisibilityOfOperation(membership), Is.EqualTo(VisibilityKind.Public));

            membership.Visibility = VisibilityKind.Private;

            Assert.That(namespaceElement.ComputeVisibilityOfOperation(membership), Is.EqualTo(VisibilityKind.Private));

            var unrelatedMembership = new Membership();

            Assert.That(namespaceElement.ComputeVisibilityOfOperation(unrelatedMembership), Is.EqualTo(VisibilityKind.Private));
        }

        [Test]
        public void VerifyComputeVisibleMembershipsOperation()
        {
            Assert.That(() => ((INamespace)null).ComputeVisibleMembershipsOperation([], false, false), Throws.TypeOf<ArgumentNullException>());

            var namespaceElement = new Namespace();
            var element = new Definition();
            var publicMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            var privateMembership = new OwningMembership { Visibility = VisibilityKind.Private };
            var privateElement = new Definition();

            namespaceElement.AssignOwnership(publicMembership, element);
            namespaceElement.AssignOwnership(privateMembership, privateElement);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaceElement.ComputeVisibleMembershipsOperation([], false, true), Has.Count.EqualTo(2));
                Assert.That(namespaceElement.ComputeVisibleMembershipsOperation([], false, false), Is.EquivalentTo([publicMembership]));
            }

            var nestedNamespace = new Namespace();
            var nestedElement = new Definition();
            var nestedMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            nestedNamespace.AssignOwnership(nestedMembership, nestedElement);

            var nestedOwning = new OwningMembership { Visibility = VisibilityKind.Public };
            namespaceElement.AssignOwnership(nestedOwning, nestedNamespace);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaceElement.ComputeVisibleMembershipsOperation([], false, false), Has.Count.EqualTo(2));

                // recursive case: public ownedMemberships of the outer namespace, plus visible
                // memberships harvested from each public nested INamespace.
                Assert.That(namespaceElement.ComputeVisibleMembershipsOperation([], true, false), Is.EquivalentTo([publicMembership, nestedOwning, nestedMembership]));
            }

            // Namespace::visibleMemberships is membershipsOfVisibility(...), NOT `membership`. For a Type
            // the two differ: `membership` carries inheritedMembership, which Type::visibleMemberships adds
            // back separately with `excluded->including(self)` threaded into the recursion. Sourcing the
            // Namespace-level operation from `membership` would both double-count the inherited part and
            // discard that cycle guard.
            var supertype = new Type();
            var inheritedMembership = new FeatureMembership { Visibility = VisibilityKind.Public };
            supertype.AssignOwnership(inheritedMembership, new Feature { DeclaredName = "inherited" });

            var subtype = new Type();
            subtype.AssignOwnership(new Specialization { Specific = subtype, General = supertype });

            var ownMembership = new FeatureMembership { Visibility = VisibilityKind.Public };
            subtype.AssignOwnership(ownMembership, new Feature { DeclaredName = "own" });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(subtype.ComputeVisibleMembershipsOperation([], false, true), Is.EquivalentTo([ownMembership]));
                Assert.That(subtype.VisibleMemberships([], false, true), Is.EquivalentTo([ownMembership, inheritedMembership]));
            }

            // The recursive branch must descend with `excluded->including(self)`. Here `inner` is a public
            // owned Namespace of `outer` that imports `outer` back with `import all`, so without self in
            // the excluded set the descent round-trips: outer's PRIVATE membership is re-imported into
            // `inner` (an `import all` sees it) and climbs back out as one of outer's own VISIBLE
            // memberships. KerML §8.2.3.5.1 makes this guard normative, not defensive.
            var outerNamespace = new Namespace { DeclaredName = "outer" };
            var innerNamespace = new Namespace { DeclaredName = "inner" };
            var innerOwning = new OwningMembership { Visibility = VisibilityKind.Public };
            outerNamespace.AssignOwnership(innerOwning, innerNamespace);

            var secretMembership = new OwningMembership { Visibility = VisibilityKind.Private };
            outerNamespace.AssignOwnership(secretMembership, new Definition { DeclaredName = "secret" });

            var innerMemberMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            innerNamespace.AssignOwnership(innerMemberMembership, new Definition { DeclaredName = "innerMember" });

            innerNamespace.AssignOwnership(new NamespaceImport
            {
                ImportedNamespace = outerNamespace,
                IsImportAll = true,
                Visibility = VisibilityKind.Public
            });

            Assert.That(
                outerNamespace.ComputeVisibleMembershipsOperation([], true, false),
                Is.EquivalentTo([innerOwning, innerMemberMembership]));
        }

        [Test]
        public void ComputeResolveOperations_WithDeeplyNestedNamespaces_ReturnResolvedMembership()
        {
            var namespaces = CreateNestedNamespaces(20_000);
            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            namespaces[1].AssignOwnership(membership, new Namespace { DeclaredName = "target" });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaces[^1].ComputeResolveLocalOperation("target"), Is.SameAs(membership));
                Assert.That(namespaces[^1].ComputeResolveLocalOperation("missing"), Is.Null);
                Assert.That(namespaces[^1].ComputeResolveGlobalOperation("n::target"), Is.SameAs(membership));
                Assert.That(namespaces[^1].ComputeResolveOperation(string.Join("::", Enumerable.Repeat("missing", 5_000))), Is.Null);
                Assert.That(namespaces[0].ComputeResolveOperation(string.Join("::", Enumerable.Repeat("n", 100))), Is.SameAs(namespaces[100].OwningRelationship));
            }
        }

        [Test]
        public void ComputeVisibleMembershipsOperation_WithDeepNestingOrImportChain_ReturnsAllMemberships()
        {
            var namespaces = CreateNestedNamespaces(2_000);

            Assert.That(namespaces[0].ComputeVisibleMembershipsOperation([], true, false), Has.Count.EqualTo(1_999));

            var importingNamespaces = Enumerable.Range(0, 2_000).Select(_ => new Namespace()).ToList();

            for (var namespaceIndex = 0; namespaceIndex < importingNamespaces.Count - 1; namespaceIndex++)
            {
                importingNamespaces[namespaceIndex].AssignOwnership(new NamespaceImport
                {
                    ImportedNamespace = importingNamespaces[namespaceIndex + 1], Visibility = VisibilityKind.Public
                });
            }

            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            importingNamespaces[^1].AssignOwnership(membership, new Namespace { DeclaredName = "imported" });

            Assert.That(importingNamespaces[0].ComputeVisibleMembershipsOperation([], false, false), Is.EqualTo([membership]));
        }

        [Test]
        public void ComputeVisibleMembershipsOperation_WithStackedDiamonds_ResolvesEachNamespaceOnce()
        {
            var rootNamespace = new Namespace();
            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            rootNamespace.AssignOwnership(membership, new Namespace { DeclaredName = "imported" });

            var importingNamespace = rootNamespace;

            for (var level = 0; level < 22; level++)
            {
                var leftNamespace = CreateImportingNamespace(importingNamespace);
                var rightNamespace = CreateImportingNamespace(importingNamespace);
                importingNamespace = CreateImportingNamespace(leftNamespace, rightNamespace);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(importingNamespace.ComputeVisibleMembershipsOperation([], false, false), Is.EqualTo([membership]));
                Assert.That(importingNamespace.ComputeVisibleMembershipsOperation([rootNamespace], false, false), Is.Empty);
            }

            // the cycle excludes the subject from every path that reaches it again.
            rootNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = importingNamespace, Visibility = VisibilityKind.Public });

            Assert.That(importingNamespace.ComputeVisibleMembershipsOperation([], false, false), Is.EqualTo([membership]));
        }

        [Test]
        public void ComputeVisibleMembershipsOperation_WithDiamondContainingCycle_ResolvesAgainWhenExclusionsDiffer()
        {
            var firstNamespace = new Namespace();
            var firstMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            firstNamespace.AssignOwnership(firstMembership, new Namespace { DeclaredName = "first" });

            var secondNamespace = new Namespace();
            var secondMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            secondNamespace.AssignOwnership(secondMembership, new Namespace { DeclaredName = "second" });

            firstNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = secondNamespace, Visibility = VisibilityKind.Public });
            secondNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = firstNamespace, Visibility = VisibilityKind.Public });

            var excludedNamespaces = ExcludedNamespaces.From([]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(excludedNamespaces.Including(firstNamespace).QueryVisibleMemberships(secondNamespace, false, false), Is.EqualTo([secondMembership]));
                Assert.That(excludedNamespaces.QueryVisibleMemberships(secondNamespace, false, false), Is.EqualTo([secondMembership, firstMembership]));

                var laterExcludedNamespaces = ExcludedNamespaces.From([]);
                Assert.That(laterExcludedNamespaces.QueryVisibleMemberships(secondNamespace, false, false), Is.EqualTo([secondMembership, firstMembership]));
                Assert.That(laterExcludedNamespaces.Including(firstNamespace).QueryVisibleMemberships(secondNamespace, false, false), Is.EqualTo([secondMembership]));

                Assert.That(CreateImportingNamespace(firstNamespace, secondNamespace).ComputeVisibleMembershipsOperation([], false, false),
                    Is.EquivalentTo([firstMembership, secondMembership]));
            }
        }

        [Test]
        public void ComputeVisibleMembershipsOperation_WithNamespacesThatAllImportEachOther_ReturnsAllDistinguishableMemberships()
        {
            var importedNamespaces = Enumerable.Range(0, 24).Select(_ => new Namespace()).ToList();
            var memberships = importedNamespaces.Select(_ => new OwningMembership { Visibility = VisibilityKind.Public }).ToList();

            for (var namespaceIndex = 0; namespaceIndex < importedNamespaces.Count; namespaceIndex++)
            {
                var importingNamespace = importedNamespaces[namespaceIndex];
                importingNamespace.AssignOwnership(memberships[namespaceIndex], new Namespace { DeclaredName = $"member{namespaceIndex}" });

                foreach (var importedNamespace in importedNamespaces.Where(importedNamespace => importedNamespace != importingNamespace))
                {
                    importingNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = importedNamespace, Visibility = VisibilityKind.Public });
                }
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(importedNamespaces[0].ComputeVisibleMembershipsOperation([], false, false), Is.EquivalentTo(memberships));

                Assert.That(importedNamespaces[0].ComputeVisibleMembershipsOperation([importedNamespaces[1]], false, false),
                    Is.EquivalentTo(memberships.Where(membership => membership != memberships[1])));
            }

            var firstNamespace = new Namespace();
            var secondNamespace = CreateImportingNamespace(firstNamespace);
            firstNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = secondNamespace, Visibility = VisibilityKind.Public });

            var distinguishableMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            firstNamespace.AssignOwnership(distinguishableMembership, new Namespace { DeclaredName = "distinguishable" });
            firstNamespace.AssignOwnership(new OwningMembership { Visibility = VisibilityKind.Public }, new Namespace { DeclaredName = "same" });
            secondNamespace.AssignOwnership(new OwningMembership { Visibility = VisibilityKind.Public }, new Namespace { DeclaredName = "same" });

            Assert.That(CreateImportingNamespace(firstNamespace, secondNamespace).ComputeVisibleMembershipsOperation([], false, false),
                Is.EqualTo([distinguishableMembership]));
        }

        [Test]
        public void ComputeVisibleMembershipsOperation_WithOwnedNamespaceThatImportsItsOwner_ReusesResultsOfDiamonds()
        {
            var owningNamespace = new Namespace();
            var rootNamespace = new Namespace();
            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            rootNamespace.AssignOwnership(membership, new Namespace { DeclaredName = "imported" });
            rootNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = owningNamespace, Visibility = VisibilityKind.Public, IsRecursive = true });

            var importedNamespace = rootNamespace;

            for (var level = 0; level < 20; level++)
            {
                importedNamespace = CreateImportingNamespace(CreateImportingNamespace(importedNamespace), CreateImportingNamespace(importedNamespace));
            }

            var ownedNamespace = CreateImportingNamespace(importedNamespace);
            ownedNamespace.DeclaredName = "owned";
            var ownedMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            owningNamespace.AssignOwnership(ownedMembership, ownedNamespace);

            Assert.That(ownedNamespace.ComputeVisibleMembershipsOperation([], false, false), Is.EquivalentTo([membership, ownedMembership]));
        }

        private static OwningMembership ImportMember(Namespace importingNamespace, Definition member)
        {
            var importedNamespace = new Namespace();
            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            importedNamespace.AssignOwnership(membership, member);
            importingNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = importedNamespace });

            return membership;
        }

        private static Namespace CreateImportingNamespace(params Namespace[] importedNamespaces)
        {
            var importingNamespace = new Namespace();

            foreach (var importedNamespace in importedNamespaces)
            {
                importingNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = importedNamespace, Visibility = VisibilityKind.Public });
            }

            return importingNamespace;
        }

        [Test]
        public void ComputeNamespaceOperations_WithCircularOwnership_Terminate()
        {
            var namespaces = CreateCircularNamespaces();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaces[0].ComputeResolveLocalOperation("missing"), Is.Null);
                Assert.That(namespaces[0].ComputeResolveLocalOperation("first"), Is.SameAs(namespaces[0].OwningRelationship));
                Assert.That(namespaces[0].ComputeResolveGlobalOperation("missing"), Is.Null);
                Assert.That(namespaces[0].ComputeVisibleMembershipsOperation([], true, false),
                    Is.EquivalentTo([namespaces[0].OwningRelationship, namespaces[1].OwningRelationship]));
            }
        }

        private static List<Namespace> CreateNestedNamespaces(int depth)
        {
            var namespaces = Enumerable.Range(0, depth).Select(_ => new Namespace { DeclaredName = "n" }).ToList();

            for (var namespaceIndex = depth - 2; namespaceIndex >= 0; namespaceIndex--)
            {
                namespaces[namespaceIndex].AssignOwnership(new OwningMembership { Visibility = VisibilityKind.Public }, namespaces[namespaceIndex + 1]);
            }

            return namespaces;
        }

        private static List<Namespace> CreateCircularNamespaces()
        {
            List<Namespace> namespaces = [new() { DeclaredName = "first" }, new() { DeclaredName = "second" }];

            for (var namespaceIndex = 0; namespaceIndex < namespaces.Count; namespaceIndex++)
            {
                var membership = new OwningMembership { Visibility = VisibilityKind.Public };
                SysML2.NET.Extensions.ElementExtensions.SynchronizeOwnedRelationships(namespaces[namespaceIndex], [membership]);
                SysML2.NET.Extensions.ElementExtensions.SynchronizeOwnedRelatedElements(membership, [namespaces[1 - namespaceIndex]]);
            }

            return namespaces;
        }

        [Test]
        public void ComputeMembershipsOfVisibilityOperation_WithMixedVisibilities_ResolvesEachImportOnce()
        {
            var importedNamespace = new Namespace();
            var membership = new OwningMembership { Visibility = VisibilityKind.Public };
            importedNamespace.AssignOwnership(membership, new Namespace { DeclaredName = "public" });

            var privatelyImportedNamespace = new Namespace();
            var privatelyImportedMembership = new OwningMembership { Visibility = VisibilityKind.Public };
            privatelyImportedNamespace.AssignOwnership(privatelyImportedMembership, new Namespace { DeclaredName = "private" });

            for (var level = 0; level < 200; level++)
            {
                var importingNamespace = new Namespace();
                importingNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = importedNamespace, Visibility = VisibilityKind.Public });
                importingNamespace.AssignOwnership(new NamespaceImport { ImportedNamespace = privatelyImportedNamespace, Visibility = VisibilityKind.Private });
                importedNamespace = importingNamespace;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(importedNamespace.ComputeMembershipsOfVisibilityOperation(VisibilityKind.Public, []), Is.EqualTo([membership]));
                Assert.That(importedNamespace.ComputeMembershipsOfVisibilityOperation(VisibilityKind.Private, []), Is.EqualTo([privatelyImportedMembership]));
                Assert.That(importedNamespace.ComputeMembershipsOfVisibilityOperation(VisibilityKind.Protected, []), Is.Empty);
                Assert.That(importedNamespace.ComputeMembershipsOfVisibilityOperation(null, []), Is.EquivalentTo([membership, privatelyImportedMembership]));
            }
        }
    }
}
