// ------------------------------------------------------------------------------------------------
// <copyright file="ElementCloneTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Core.DTO
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Root.Elements;

    [TestFixture]
    public class ElementCloneTestFixture
    {
        private static IEnumerable<Type> ConcreteElementTypes =>
            typeof(IElement).Assembly.GetTypes()
                .Where(type => type.IsClass && !type.IsAbstract && typeof(IElement).IsAssignableFrom(type))
                .OrderBy(type => type.Name);

        [Test]
        [TestCaseSource(nameof(ConcreteElementTypes))]
        public void VerifyClone(Type elementType)
        {
            var original = (IElement)Activator.CreateInstance(elementType);

            var storedProperties = elementType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.SetMethod != null)
                .ToList();

            foreach (var property in storedProperties)
            {
                property.SetValue(original, CreateDistinctValue(property.PropertyType, property.GetValue(original)));
            }

            var clone = original.Clone();

            Assert.That(clone, Is.TypeOf(elementType).And.Not.SameAs(original));

            using (Assert.EnterMultipleScope())
            {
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
                _ when valueType == typeof(List<Guid>) => new List<Guid> { Guid.NewGuid(), Guid.NewGuid() },
                _ when valueType == typeof(List<string>) => new List<string> { "first", "second" },
                _ => throw new NotSupportedException($"No distinct value is defined for {propertyType}")
            };
        }
    }
}
