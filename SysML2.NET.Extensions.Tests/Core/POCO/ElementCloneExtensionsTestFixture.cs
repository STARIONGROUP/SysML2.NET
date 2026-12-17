// ------------------------------------------------------------------------------------------------
// <copyright file="ElementCloneExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Tests.Core.POCO
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Extensions.Core.POCO;

    using FeatureMembership = SysML2.NET.Core.POCO.Core.Types.FeatureMembership;

    [TestFixture]
    public class ElementCloneExtensionsTestFixture
    {
        private static IEnumerable<Type> ConcreteElementTypes =>
            typeof(IElement).Assembly.GetTypes()
                .Where(type => type.IsClass && !type.IsAbstract && typeof(IElement).IsAssignableFrom(type))
                .OrderBy(type => type.Name);

        [Test]
        [TestCaseSource(nameof(ConcreteElementTypes))]
        public void VerifyClone(Type elementType)
        {
            Assert.That(() => ((IElement)null).Clone(), Throws.TypeOf<ArgumentNullException>());

            var original = (IElement)Activator.CreateInstance(elementType);

            var storedProperties = elementType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.SetMethod is { IsPublic: true })
                .ToList();

            foreach (var property in storedProperties)
            {
                property.SetValue(original, CreateDistinctValue(property.PropertyType, property.GetValue(original)));
            }

            var clone = original.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone, Is.TypeOf(elementType).And.Not.SameAs(original));
                Assert.That(original.Clone(true), Is.TypeOf(elementType).And.Not.SameAs(original));
                Assert.That(original.Original, Is.Null);
                Assert.That(clone.Original, Is.SameAs(original));
                Assert.That(clone.Clone().Original, Is.SameAs(original));
                Assert.That(clone.OwningRelationship, Is.Null);

                foreach (var property in storedProperties)
                {
                    var originalValue = property.GetValue(original);
                    var clonedValue = property.GetValue(clone);

                    Assert.That(clonedValue, Is.EqualTo(originalValue), property.Name);

                    if (originalValue is IList)
                    {
                        Assert.That(clonedValue, Is.Not.SameAs(originalValue), property.Name);
                    }
                }
            }

            var collectionProperties = storedProperties.Where(property => typeof(IList).IsAssignableFrom(property.PropertyType)).ToList();

            foreach (var property in collectionProperties)
            {
                property.SetValue(original, null);
            }

            clone = original.Clone();

            using (Assert.EnterMultipleScope())
            {
                foreach (var property in collectionProperties)
                {
                    Assert.That(property.GetValue(clone), Is.Empty, property.Name);
                }
            }
        }

        [Test]
        public void Clone_OfOwnedElement_LinksOwnerOneWayAndRepointsReferencesInsideTheClonedSubtree()
        {
            Assert.That(() => ((PartDefinition)null).Clone(), Throws.TypeOf<ArgumentNullException>());

            var package = new Package { DeclaredName = "Root" };
            var vehicle = new PartDefinition { DeclaredName = "Vehicle" };
            var vehicleMembership = new OwningMembership();
            package.AssignOwnership(vehicleMembership, vehicle);

            var wheel = new PartDefinition { DeclaredName = "Wheel" };
            package.AssignOwnership(new OwningMembership(), wheel);

            var engineDefinition = new PartDefinition { DeclaredName = "Engine" };
            vehicle.AssignOwnership(new OwningMembership(), engineDefinition);

            var engine = new PartUsage { DeclaredName = "engine" };
            vehicle.AssignOwnership(new FeatureMembership(), engine);
            var engineTyping = new FeatureTyping { Type = engineDefinition, TypedFeature = engine };
            engine.AssignOwnership(engineTyping);

            var frontWheel = new PartUsage { DeclaredName = "frontWheel" };
            vehicle.AssignOwnership(new FeatureMembership(), frontWheel);
            var frontWheelTyping = new FeatureTyping { Type = wheel, TypedFeature = frontWheel };
            frontWheel.AssignOwnership(frontWheelTyping);

            var shallowClone = vehicle.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(shallowClone, Is.Not.SameAs(vehicle));
                Assert.That(shallowClone.Id, Is.EqualTo(vehicle.Id));
                Assert.That(shallowClone.Original, Is.SameAs(vehicle));
                Assert.That(shallowClone.OwnedRelationship, Is.Empty);
                Assert.That(shallowClone.OwningRelationship, Is.SameAs(vehicleMembership));
                Assert.That(shallowClone.owningNamespace, Is.SameAs(package));
                Assert.That(vehicleMembership.OwnedRelatedElement, Is.EqualTo([vehicle]));
                Assert.That(package.ownedMember, Is.EquivalentTo([vehicle, wheel]));
            }

            var shallowTyping = engineTyping.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(shallowTyping.Type, Is.SameAs(engineDefinition));
                Assert.That(shallowTyping.TypedFeature, Is.SameAs(engine));
                Assert.That(shallowTyping.OwningRelatedElement, Is.SameAs(engine));
                Assert.That(engine.OwnedRelationship, Is.EqualTo([engineTyping]));
            }

            var originalName = vehicle.name;
            var originalQualifiedName = vehicle.qualifiedName;
            var originalOwningNamespace = vehicle.owningNamespace;
            var originalPackageMembers = package.ownedMember.ToList();

            var deepClone = vehicle.Clone(true);
            var clonedEngineDefinition = deepClone.OwnedRelationship[0].OwnedRelatedElement[0];
            var clonedEngine = deepClone.OwnedRelationship[1].OwnedRelatedElement[0];
            var clonedEngineTyping = (FeatureTyping)clonedEngine.OwnedRelationship[0];
            var clonedFrontWheel = deepClone.OwnedRelationship[2].OwnedRelatedElement[0];
            var clonedFrontWheelTyping = (FeatureTyping)clonedFrontWheel.OwnedRelationship[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(deepClone.OwnedRelationship, Has.Count.EqualTo(3));
                Assert.That(clonedEngineDefinition, Is.Not.SameAs(engineDefinition));
                Assert.That(clonedEngineDefinition.Original, Is.SameAs(engineDefinition));
                Assert.That(clonedEngine.Original, Is.SameAs(engine));
                Assert.That(clonedEngine.owningNamespace, Is.SameAs(deepClone));
                Assert.That(clonedEngineTyping.Original, Is.SameAs(engineTyping));
                Assert.That(clonedEngineTyping.Type, Is.SameAs(clonedEngineDefinition));
                Assert.That(clonedEngineTyping.TypedFeature, Is.SameAs(clonedEngine));
                Assert.That(clonedFrontWheelTyping.Type, Is.SameAs(wheel));
                Assert.That(clonedFrontWheelTyping.TypedFeature, Is.SameAs(clonedFrontWheel));
                Assert.That(engineTyping.Type, Is.SameAs(engineDefinition));
                Assert.That(engineTyping.TypedFeature, Is.SameAs(engine));
                Assert.That(vehicle.name, Is.EqualTo(originalName));
                Assert.That(vehicle.qualifiedName, Is.EqualTo(originalQualifiedName));
                Assert.That(vehicle.owningNamespace, Is.SameAs(originalOwningNamespace));
                Assert.That(package.ownedMember, Is.EqualTo(originalPackageMembers));
                Assert.That(deepClone.name, Is.EqualTo(vehicle.name));
                Assert.That(deepClone.owningNamespace, Is.SameAs(vehicle.owningNamespace));
                Assert.That(deepClone.qualifiedName, Is.Null);
                Assert.That(clonedEngine.qualifiedName, Is.Null);
            }

            deepClone.DeclaredName = "Car";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(vehicle.name, Is.EqualTo(originalName));
                Assert.That(vehicle.qualifiedName, Is.EqualTo(originalQualifiedName));
                Assert.That(vehicle.owningNamespace, Is.SameAs(originalOwningNamespace));
                Assert.That(package.ownedMember, Is.EqualTo(originalPackageMembers));
                Assert.That(deepClone.name, Is.EqualTo("Car"));
                Assert.That(deepClone.qualifiedName, Is.Null);
            }
        }

        private static object CreateDistinctValue(Type propertyType, object currentValue)
        {
            var valueType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

            return valueType switch
            {
                { IsEnum: true } => Enum.GetValues(valueType).Cast<object>().First(value => !value.Equals(currentValue)),
                _ when valueType == typeof(bool) => !(bool)currentValue,
                _ when valueType == typeof(int) => (int)currentValue + 1,
                _ when valueType == typeof(double) => (double)currentValue + 1.5,
                _ when valueType == typeof(Guid) => Guid.NewGuid(),
                _ when valueType == typeof(string) => Guid.NewGuid().ToString(),
                _ when valueType == typeof(List<string>) => new List<string> { "first", "second" },
                _ when typeof(IElement).IsAssignableFrom(valueType) => CreateElement(valueType),
                { IsGenericType: true } when valueType.GetGenericTypeDefinition() == typeof(List<>) => CreateElementList(valueType),
                _ => throw new NotSupportedException($"No distinct value is defined for {propertyType}")
            };
        }

        private static IElement CreateElement(Type elementType)
        {
            return (IElement)Activator.CreateInstance(ConcreteElementTypes.First(elementType.IsAssignableFrom));
        }

        private static IList CreateElementList(Type listType)
        {
            var list = (IList)Activator.CreateInstance(listType);
            var elementType = listType.GetGenericArguments()[0];

            list.Add(CreateElement(elementType));
            list.Add(CreateElement(elementType));

            return list;
        }
    }
}
