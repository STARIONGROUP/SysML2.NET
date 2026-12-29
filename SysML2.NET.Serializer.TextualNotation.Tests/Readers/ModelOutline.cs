// -------------------------------------------------------------------------------------------------
// <copyright file="ModelOutline.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Reflection;

    using SysML2.NET.Common;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Decorators;

    public static class ModelOutline
    {
        private static readonly string[] IdentityProperties = ["Id", "ElementId"];

        private static readonly Dictionary<Type, List<PropertyInfo>> StoredProperties = [];

        public static List<string> Write(IElement root)
        {
            return Write(root, Locate);
        }

        public static List<string> Write(IElement root, Func<IElement, string> locate)
        {
            var lines = new List<string>();
            var pending = new Stack<(IElement Element, int Depth)>();
            pending.Push((root, 0));

            while (pending.Count > 0)
            {
                var (element, depth) = pending.Pop();

                lines.Add($"{new string(' ', depth * 2)}{element.GetType().Name}{string.Concat(QueryValues(element, locate))}");

                var owned = element is IRelationship relationship
                    ? relationship.OwnedRelatedElement.Concat(element.OwnedRelationship).ToList()
                    : [..element.OwnedRelationship];

                for (var index = owned.Count - 1; index >= 0; index--)
                {
                    pending.Push((owned[index], depth + 1));
                }
            }

            return lines;
        }

        public static string Locate(IElement element)
        {
            var steps = new Stack<string>();

            while (true)
            {
                if (element is IRelationship { OwningRelationship: null, OwningRelatedElement: { } owningRelatedElement } relationship)
                {
                    steps.Push($"r{owningRelatedElement.OwnedRelationship.ToList().IndexOf(relationship)}");
                    element = owningRelatedElement;
                }
                else if (element.OwningRelationship is { } owningRelationship)
                {
                    steps.Push($"e{owningRelationship.OwnedRelatedElement.ToList().IndexOf(element)}");
                    element = owningRelationship;
                }
                else
                {
                    break;
                }
            }

            var rootName = element.OwnedRelationship
                .SelectMany(membership => membership.OwnedRelatedElement)
                .Select(member => member.DeclaredName)
                .FirstOrDefault(name => name != null);

            return $"{rootName}/{string.Join('/', steps)}";
        }

        private static IEnumerable<string> QueryValues(IElement element, Func<IElement, string> locate)
        {
            foreach (var property in QueryStoredProperties(element.GetType()))
            {
                var text = property.GetValue(element) switch
                {
                    null => null,
                    IElement target => locate(target),
                    string value => $"\"{value}\"",
                    bool value => value ? "true" : null,
                    IEnumerable values => string.Join(',', values.Cast<object>().Select(value => value is IElement target ? locate(target) : Convert.ToString(value, CultureInfo.InvariantCulture))),
                    var value => Convert.ToString(value, CultureInfo.InvariantCulture)
                };

                if (!string.IsNullOrEmpty(text))
                {
                    yield return $" {property.Name}={text}";
                }
            }
        }

        private static List<PropertyInfo> QueryStoredProperties(Type type)
        {
            lock (StoredProperties)
            {
                if (!StoredProperties.TryGetValue(type, out var properties))
                {
                    properties =
                    [
                        ..type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                            .Where(property => !IdentityProperties.Contains(property.Name)
                                && property.GetCustomAttribute<PropertyAttribute>() is { IsDerived: false, IsOwnerEnd: false, Aggregation: not AggregationKind.Composite })
                            .OrderBy(property => property.Name, StringComparer.Ordinal)
                    ];

                    StoredProperties[type] = properties;
                }

                return properties;
            }
        }
    }
}
