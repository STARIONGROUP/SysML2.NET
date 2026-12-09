// ------------------------------------------------------------------------------------------------
// <copyright file="ElementReferenceExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Tests.Core.DTO.References
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Kernel.Associations;
    using SysML2.NET.Core.DTO.Kernel.Connectors;
    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Core.DTO.Root.Namespaces;
    using SysML2.NET.Core.DTO.Systems.Connections;
    using SysML2.NET.Core.DTO.Systems.Flows;
    using SysML2.NET.Decorators;
    using SysML2.NET.Extensions.Core.DTO.References;

    using FeatureMembership = SysML2.NET.Core.DTO.Core.Types.FeatureMembership;
    using PartUsage = SysML2.NET.Core.DTO.Systems.Parts.PartUsage;
    using PropertyAttribute = SysML2.NET.Decorators.PropertyAttribute;

    [TestFixture]
    public class ElementReferenceExtensionsTestFixture
    {
        private static readonly string[] ConnectorEndPath = ["connectorEnd", "ownedReferenceSubsetting", "referencedFeature"];

        private static readonly string[] AssociationEndPath = ["associationEnd", "type"];

        private static readonly string[] ConnectionDefinitionEndPath = ["connectionEnd", "definition"];

        private static readonly string[] FlowDefinitionEndPath = ["flowEnd", "definition"];

        private static readonly (string Metaclass, string PropertyName)[] ReferenceSubsettingStorage = [("ReferenceSubsetting", "referencedFeature")];

        private static readonly (string Metaclass, string PropertyName)[] FeatureTypingStorage = [("ConjugatedPortTyping", "conjugatedPortDefinition"), ("FeatureTyping", "type")];

        private static IEnumerable<System.Type> ConcreteElementTypes =>
            typeof(IElement).Assembly.GetTypes()
                .Where(type => type.IsClass && !type.IsAbstract && typeof(IElement).IsAssignableFrom(type))
                .OrderBy(type => type.Name);

        private static IEnumerable<System.Type> ConcreteRelationshipTypes => ConcreteElementTypes.Where(typeof(IRelationship).IsAssignableFrom);

        [Test]
        public void VerifyGetOwner()
        {
            Assert.That(() => ((IElement)null).GetOwner(), Throws.TypeOf<ArgumentNullException>());

            var owningRelationship = Guid.NewGuid();
            var owningRelatedElement = Guid.NewGuid();
            var partUsage = new PartUsage();

            Assert.That(ElementReferenceExtensions.GetOwner(partUsage), Is.Null);

            partUsage.OwningRelationship = owningRelationship;

            Assert.That(ElementReferenceExtensions.GetOwner(partUsage), Is.EqualTo(owningRelationship));

            var featureMembership = new FeatureMembership { OwningRelationship = owningRelationship };

            Assert.That(ElementReferenceExtensions.GetOwner(featureMembership), Is.EqualTo(owningRelationship));

            featureMembership.OwningRelationship = null;
            featureMembership.OwningRelatedElement = owningRelatedElement;

            Assert.That(ElementReferenceExtensions.GetOwner(featureMembership), Is.EqualTo(owningRelatedElement));
        }

        [Test]
        [TestCaseSource(nameof(ConcreteElementTypes))]
        public void VerifyGetStoredReferences(System.Type elementType)
        {
            Assert.That(() => ((IElement)null).GetStoredReferences(), Throws.TypeOf<ArgumentNullException>());

            var element = (IElement)Activator.CreateInstance(elementType);

            Assert.That(element.GetStoredReferences(), Is.Empty);

            foreach (var property in QueryReferenceProperties(elementType))
            {
                property.SetValue(element, CreateReferenceValue(property.PropertyType, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
            }

            var expectedReferences = QueryReferenceProperties(elementType)
                .Where(IsStoredReferenceProperty)
                .SelectMany(property => QueryIdentifiers(property.GetValue(element)).Select(target => (MetamodelName(property), target)))
                .ToList();

            var storedReferences = element.GetStoredReferences();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(storedReferences.Select(reference => (reference.PropertyName, reference.Target)), Is.EquivalentTo(expectedReferences));
                Assert.That(storedReferences.Select(reference => reference.IsRelationshipEnd), Has.All.EqualTo(element is IRelationship));
            }
        }

        [Test]
        [TestCaseSource(nameof(ConcreteRelationshipTypes))]
        public void VerifyGetDerivedRelationshipEnds(System.Type relationshipType)
        {
            Assert.That(() => ((IRelationship)null).GetDerivedRelationshipEnds(), Throws.TypeOf<ArgumentNullException>());

            var relationship = (IRelationship)Activator.CreateInstance(relationshipType);
            var derivedEnds = relationship.GetDerivedRelationshipEnds();

            var (expectedName, expectedPath, expectedStorage) = relationship switch
            {
                IConnector => ("relatedFeature", ConnectorEndPath, ReferenceSubsettingStorage),
                IFlowDefinition => ("relatedType", FlowDefinitionEndPath, FeatureTypingStorage),
                IConnectionDefinition => ("relatedType", ConnectionDefinitionEndPath, FeatureTypingStorage),
                IAssociation => ("relatedType", AssociationEndPath, FeatureTypingStorage),
                _ => (null, null, null)
            };

            if (expectedName == null)
            {
                var hasStoredEnd = QueryReferenceProperties(relationshipType).Any(IsStoredReferenceProperty);

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(derivedEnds, Is.Empty);
                    Assert.That(hasStoredEnd || relationship is IOwningMembership, Is.True, "a relationship without derived ends has a stored end, or ends held through ownership");
                }

                return;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(derivedEnds, Has.Count.EqualTo(1));
                Assert.That(derivedEnds[0].PropertyName, Is.EqualTo(expectedName));
                Assert.That(derivedEnds[0].DerivationPath, Is.EqualTo(expectedPath));
                Assert.That(derivedEnds[0].StoredIn.Select(storing => (storing.Metaclass, storing.PropertyName)), Is.EqualTo(expectedStorage));

                foreach (var storing in derivedEnds[0].StoredIn)
                {
                    var storingType = ConcreteElementTypes.Single(type => type.Name == storing.Metaclass);
                    var storedPropertyNames = QueryReferenceProperties(storingType).Where(IsStoredReferenceProperty).Select(MetamodelName);

                    Assert.That(storedPropertyNames, Does.Contain(storing.PropertyName), storing.Metaclass);
                }
            }
        }

        [Test]
        [TestCaseSource(nameof(ConcreteElementTypes))]
        public void VerifyWithoutReferencesTo(System.Type elementType)
        {
            var original = (IElement)Activator.CreateInstance(elementType);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => ((IElement)null).WithoutReferencesTo(new HashSet<Guid>()), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => original.WithoutReferencesTo(null), Throws.TypeOf<ArgumentNullException>());
            }

            var referenceProperties = QueryReferenceProperties(elementType).ToList();
            var removedIdentifiers = new HashSet<Guid>();
            var isSingleValueRemoved = false;

            foreach (var property in referenceProperties)
            {
                var removed = Guid.NewGuid();
                var kept = Guid.NewGuid();
                removedIdentifiers.Add(removed);
                isSingleValueRemoved = !isSingleValueRemoved;

                property.SetValue(original, CreateReferenceValue(property.PropertyType, isSingleValueRemoved ? removed : kept, removed, kept));
            }

            var originalValues = referenceProperties.ToDictionary(property => property, property => QueryIdentifiers(property.GetValue(original)).ToList());

            var copy = original.WithoutReferencesTo(removedIdentifiers);

            Assert.That(copy, Is.TypeOf(elementType).And.Not.SameAs(original));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(copy.Id, Is.EqualTo(original.Id));

                foreach (var property in referenceProperties)
                {
                    var originalValue = property.GetValue(original);
                    var copiedValue = property.GetValue(copy);

                    Assert.That(QueryIdentifiers(originalValue), Is.EqualTo(originalValues[property]), property.Name);
                    Assert.That(QueryIdentifiers(copiedValue), Is.EqualTo(originalValues[property].Where(identifier => !removedIdentifiers.Contains(identifier))), property.Name);

                    if (copiedValue is IList)
                    {
                        Assert.That(copiedValue, Is.Not.SameAs(originalValue), property.Name);
                    }
                }
            }
        }

        private static IEnumerable<PropertyInfo> QueryReferenceProperties(System.Type elementType)
        {
            return elementType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.Name != nameof(IElement.Id)
                                   && property.GetSetMethod(true) != null
                                   && (property.PropertyType == typeof(Guid) || property.PropertyType == typeof(Guid?) || property.PropertyType == typeof(List<Guid>)));
        }

        private static bool IsStoredReferenceProperty(PropertyInfo property)
        {
            return property.SetMethod is { IsPublic: true }
                   && property.GetCustomAttribute<PropertyAttribute>() is { IsOwnerEnd: false, Aggregation: not AggregationKind.Composite };
        }

        private static object CreateReferenceValue(System.Type propertyType, Guid singleValue, params Guid[] listValues)
        {
            return propertyType == typeof(List<Guid>) ? listValues.ToList() : singleValue;
        }

        private static IEnumerable<Guid> QueryIdentifiers(object value)
        {
            return value switch
            {
                IEnumerable<Guid> identifiers => identifiers,
                Guid identifier when identifier != Guid.Empty => [identifier],
                _ => []
            };
        }

        private static string MetamodelName(PropertyInfo property)
        {
            return char.ToLowerInvariant(property.Name[0]) + property.Name[1..];
        }
    }
}
