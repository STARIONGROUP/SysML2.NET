// ------------------------------------------------------------------------------------------------
// <copyright file="EnumerableExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Extension methods for the <see cref="IEnumerable" /> interface
    /// </summary>
    internal static class EnumerableExtensions
    {
        /// <summary>
        /// Filters out all <see cref="IElement" /> where the type matches one of the requested
        /// </summary>
        /// <param name="collection">The collection to filters</param>
        /// <param name="elementTypes">A collection of <see cref="Type" /> that should be used for filtering</param>
        /// <returns>A collection of <see cref="IEnumerable{T}" /></returns>
        internal static IEnumerable<IElement> GetElementsOfType(this IEnumerable collection, params Type[] elementTypes)
        {
            return from object element in collection where elementTypes.Contains(element.GetType()) select element as IElement;
        }

        /// <summary>
        /// Removes the <c>null</c> entries of a derived collection, which a model with unresolved references produces
        /// </summary>
        /// <typeparam name="T">The type of the entries.</typeparam>
        /// <param name="values">The collection to filter, which may be <c>null</c>.</param>
        /// <returns><paramref name="values"/> itself when it contains no <c>null</c>, otherwise a new list without them; empty when <paramref name="values"/> is <c>null</c>.</returns>
        internal static List<T> ExcludeNull<T>(this List<T> values) where T : class
        {
            if (values == null)
            {
                return [];
            }

            return values.TrueForAll(IsNotNull) ? values : values.FindAll(IsNotNull);
        }

        /// <summary>
        /// Asserts that a value is not <c>null</c>
        /// </summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="value">The value to test.</param>
        /// <returns>True when <paramref name="value"/> is not <c>null</c>.</returns>
        private static bool IsNotNull<T>(T value) where T : class => value != null;
    }
}
