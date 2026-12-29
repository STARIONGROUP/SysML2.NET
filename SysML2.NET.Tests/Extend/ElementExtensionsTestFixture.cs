// ------------------------------------------------------------------------------------------------
// <copyright file="ElementExtensionsTestFixture.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Extensions;

    [TestFixture]
    public class ElementExtensionsTestFixture
    {
        [Test]
        public void VerifyComputeDocumentation()
        {
            Assert.That(() => ((IElement)null).ComputeDocumentation(), Throws.TypeOf<ArgumentNullException>());

            var element = new Definition();
            var documentation = new Documentation();
            var annotation = new Annotation();
            
            Assert.That(element.ComputeDocumentation, Has.Count.EqualTo(0));

            element.AssignOwnership(annotation, documentation);

            Assert.That(element.ComputeDocumentation(), Is.EquivalentTo([documentation]));
        }
        
        [Test]
        public void VerifyComputeIsLibraryElement()
        {
            Assert.That(() => ((IElement)null).ComputeIsLibraryElement(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();
            var documentation = new Documentation();
            var annotation = new Annotation();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(element.ComputeIsLibraryElement, Is.False);
                Assert.That(documentation.ComputeIsLibraryElement, Is.False);
            }

            element.AssignOwnership(annotation, documentation);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(element.ComputeIsLibraryElement, Is.False);
                Assert.That(documentation.ComputeIsLibraryElement, Is.False);
            }
        }
        
        [Test]
        public void VerifyComputeName()
        {
            Assert.That(() => ((IElement)null).ComputeName(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();

            Assert.That(element.ComputeName, Is.Null);
            
            element.DeclaredName = "definitionName";
            Assert.That(element.ComputeName, Is.EqualTo("definitionName"));
        }
        
        [Test]
        public void VerifyComputeOwnedAnnotation()
        {
            Assert.That(() => ((IElement)null).ComputeOwnedAnnotation(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();
            var documentation = new Documentation();
            var annotation = new Annotation();
            element.AssignOwnership(annotation, documentation);
            Assert.That(element.ComputeOwnedAnnotation, Has.Count.EqualTo(0));
            
            annotation.AnnotatedElement =  element;
            Assert.That(element.ComputeOwnedAnnotation, Is.EquivalentTo([annotation]));
        }
        
        [Test]
        public void VerifyComputeOwnedElement()
        {
            Assert.That(() => ((IElement)null).ComputeOwnedElement(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();
            var documentation = new Documentation();
            var annotation = new Annotation();
            Assert.That(element.ComputeOwnedElement, Has.Count.EqualTo(0));
            
            element.AssignOwnership(annotation, documentation);
            Assert.That(element.ComputeDocumentation, Is.EquivalentTo([documentation]));
        }
        
        [Test]
        public void VerifyComputeOwner()
        {
            Assert.That(() => ((IElement)null).ComputeOwner(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();
            var documentation = new Documentation();
            var annotation = new Annotation();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(element.ComputeOwner, Is.Null);
                Assert.That(documentation.ComputeOwner, Is.Null);
            }
            
            element.AssignOwnership(annotation, documentation);
            
            using (Assert.EnterMultipleScope())
            {
                Assert.That(element.ComputeOwner, Is.Null);
                Assert.That(documentation.ComputeOwner, Is.EqualTo(element));
            }        
        }
        
        [Test]
        public void VerifyComputeOwningMembership()
        {
            Assert.That(() => ((IElement)null).ComputeOwningMembership(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();
            var documentation = new Documentation();
            var annotation = new Annotation();
            
            Assert.That(documentation.ComputeOwningMembership, Is.Null);
            
            element.AssignOwnership(annotation, documentation);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(documentation.ComputeOwningMembership, Is.Null);
                Assert.That(element.ComputeOwningMembership, Is.Null);
            }

            var membership = new OwningMembership();
            var namespaceElement = new Namespace();
            
            namespaceElement.AssignOwnership(membership, element);
            Assert.That(element.ComputeOwningMembership, Is.EqualTo(membership));
        }
        
        [Test]
        public void VerifyComputeOwningNamespace()
        {
            Assert.That(() => ((IElement)null).ComputeOwningNamespace(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();
            var documentation = new Documentation();
            var annotation = new Annotation();
            element.AssignOwnership(annotation, documentation);
            
            Assert.That(documentation.ComputeOwningNamespace, Is.Null);
            var membership = new OwningMembership();
            var namespaceElement = new Namespace();
            
            namespaceElement.AssignOwnership(membership, element);
            Assert.That(element.ComputeOwningNamespace, Is.EqualTo(namespaceElement));
        }
        
        [Test]
        public void VerifyComputeQualifiedName()
        {
            Assert.That(() => ((IElement)null).ComputeQualifiedName(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();

            Assert.That(element.ComputeQualifiedName, Is.Null);
            
            var membership = new OwningMembership();
            var secondMembership = new OwningMembership();

            var namespaceElement = new Namespace();
            
            namespaceElement.AssignOwnership(membership, element);
            element.DeclaredName = "name";
            
            Assert.That(element.ComputeQualifiedName, Is.EqualTo("name"));
            
            var secondElement = new Definition()
            {
                DeclaredName = "name"
            };
            
            namespaceElement.AssignOwnership(secondMembership, secondElement);
            
            using (Assert.EnterMultipleScope())
            {
                Assert.That(element.ComputeQualifiedName, Is.EqualTo("name"));
                Assert.That(secondElement.ComputeQualifiedName, Is.Null);
            }

            var packageOwner = new Package()
            {
                DeclaredName = "owner"
            };

            var packageMembership = new OwningMembership();
            packageOwner.AssignOwnership(packageMembership, namespaceElement);
            
            Assert.That(element.ComputeQualifiedName, Is.Null);

            namespaceElement.DeclaredName = "namespace";
            Assert.That(element.ComputeQualifiedName, Is.EqualTo("namespace::name"));
        }
        
        [Test]
        public void VerifyComputeShortName()
        {
            Assert.That(() => ((IElement)null).ComputeShortName(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();

            Assert.That(element.ComputeShortName, Is.Null);

            element.DeclaredShortName = "shortName";
            Assert.That(element.ComputeShortName, Is.EqualTo("shortName"));
        }
        
        [Test]
        public void VerifyComputeTextualRepresentation()
        {
            Assert.That(() => ((IElement)null).ComputeTextualRepresentation(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();
            var textualRepresentation = new TextualRepresentation();
            var annotation = new Annotation();
            
            Assert.That(element.ComputeTextualRepresentation, Has.Count.EqualTo(0));

            element.AssignOwnership(annotation, textualRepresentation);

            Assert.That(element.ComputeTextualRepresentation(), Is.EquivalentTo([textualRepresentation]));
        }

        [Test]
        public void VerifyComputePathOperation()
        {
            Assert.That(() => ((IElement)null).ComputePathOperation(), Throws.TypeOf<ArgumentNullException>());
            
            var element = new Definition();

            Assert.That(element.ComputePathOperation, Is.Empty);
            element.DeclaredName = "name";

            Assert.That(element.ComputePathOperation, Is.Empty);
            
            var membership = new OwningMembership();
            var secondMembership = new OwningMembership();
            var namespaceElement = new Namespace();
            
            namespaceElement.AssignOwnership(membership, element);
            
            Assert.That(element.ComputePathOperation, Is.EqualTo("name"));

            var secondElement = new Definition()
            {
                DeclaredName = "name"
            };
            
            namespaceElement.AssignOwnership(secondMembership, secondElement);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(element.ComputePathOperation, Is.EqualTo("name"));
                Assert.That(secondElement.ComputePathOperation(), Is.EqualTo("/2/1"));
            }

            namespaceElement.DeclaredName = "namespace";
            membership.DeclaredName = "firstMember";
            secondMembership.DeclaredName = "secondMember";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(element.ComputePathOperation, Is.EqualTo("name"));
                Assert.That(secondElement.ComputePathOperation(), Is.EqualTo("/2/1"));
            }
        }

        [Test]
        public void VerifyComputeEscapedNameOperation()
        {
            Assert.That(() => ((IElement)null).ComputeEscapedNameOperation(), Throws.TypeOf<ArgumentNullException>());

            var element = new Definition()
            {
                DeclaredName = "basic"
            };

            Assert.That(element.ComputeEscapedNameOperation, Is.EqualTo("basic"));

            element.DeclaredName = "non basic";
            Assert.That(element.ComputeEscapedNameOperation, Is.EqualTo("\'non basic\'"));
        }

        [Test]
        public void VerifyValidateIsImpliedIncluded()
        {
            Assert.That(() => ((IElement)null).ValidateIsImpliedIncluded(), Throws.TypeOf<ArgumentNullException>());

            var element = new Definition();

            Assert.That(element.ValidateIsImpliedIncluded, Is.True);

            var annotation = new Annotation();
            var documentation = new Documentation();
            element.AssignOwnership(annotation, documentation);

            Assert.That(element.ValidateIsImpliedIncluded, Is.True);

            annotation.IsImplied = true;

            Assert.That(element.ValidateIsImpliedIncluded, Is.False);

            element.IsImpliedIncluded = true;

            Assert.That(element.ValidateIsImpliedIncluded, Is.True);
        }

        [Test]
        public void ComputeOwnershipOperations_WithDeeplyNestedNamespaces_ReturnResult()
        {
            var namespaces = CreateNestedNamespaces(5_000);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaces[^1].ComputeQualifiedName(), Is.EqualTo(string.Join("::", Enumerable.Repeat("n", 4_999))));
                Assert.That(namespaces[^1].ComputeLibraryNamespaceOperation(), Is.Null);
            }

            var libraryPackage = new LibraryPackage();
            libraryPackage.AssignOwnership(new OwningMembership(), namespaces[0]);

            Assert.That(namespaces[^1].ComputeLibraryNamespaceOperation(), Is.SameAs(libraryPackage));

            var unnamedNamespaces = CreateNestedNamespaces(1_000);
            unnamedNamespaces[1].DeclaredName = null;

            Assert.That(unnamedNamespaces[^1].ComputePathOperation(), Is.EqualTo(string.Concat(Enumerable.Repeat("/1", 1_998))));
        }

        [Test]
        public void ComputeOwnershipOperations_WithCircularOwnership_Terminate()
        {
            var namespaces = CreateCircularNamespaces();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(namespaces[0].ComputeQualifiedName(), Is.Null);
                Assert.That(namespaces[0].ComputeLibraryNamespaceOperation(), Is.Null);
                Assert.That(namespaces[0].ComputePathOperation(), Does.Match("^(/1)+$"));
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
    }
}
