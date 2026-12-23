// ------------------------------------------------------------------------------------------------
// <copyright file="ElementLookupExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Extension methods that resolve the identifiers held by a DTO through an <see cref="IElementLookup"/>.
    /// </summary>
    public static class ElementLookupExtensions
    {
        /// <summary>
        /// Resolves <paramref name="identifier"/> to a POCO of type <typeparamref name="T"/>, reporting it when the lookup does not hold it.
        /// </summary>
        /// <typeparam name="T">The expected POCO type</typeparam>
        /// <param name="lookup">The lookup that resolves identifiers to POCOs</param>
        /// <param name="referencing">The POCO that holds the reference</param>
        /// <param name="propertyName">The metamodel name of the referencing property</param>
        /// <param name="identifier">The identifier to resolve; <see cref="Guid.Empty"/> means no reference</param>
        /// <returns>The POCO, or <c>null</c> when there is no reference or it is unresolved</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="lookup"/> is null</exception>
        /// <exception cref="InvalidOperationException">Thrown when the resolved POCO is not a <typeparamref name="T"/></exception>
        public static T Resolve<T>(this IElementLookup lookup, IElement referencing, string propertyName, Guid identifier) where T : class, IElement
        {
#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(lookup);
#else
            if (lookup == null)
            {
                throw new ArgumentNullException(nameof(lookup));
            }
#endif

            if (identifier == Guid.Empty)
            {
                return null;
            }

            if (!lookup.TryGetElement(identifier, out var element))
            {
                lookup.ReportUnresolved(referencing, propertyName, identifier);
                return null;
            }

            return element as T
                   ?? throw new InvalidOperationException($"The element with identifier {identifier} is a {element.GetType().Name}, expected a {typeof(T).Name}");
        }

        /// <summary>
        /// Resolves an optional <paramref name="identifier"/> to a POCO of type <typeparamref name="T"/>, reporting it when the lookup does not hold it.
        /// </summary>
        /// <typeparam name="T">The expected POCO type</typeparam>
        /// <param name="lookup">The lookup that resolves identifiers to POCOs</param>
        /// <param name="referencing">The POCO that holds the reference</param>
        /// <param name="propertyName">The metamodel name of the referencing property</param>
        /// <param name="identifier">The identifier to resolve, or <c>null</c> for no reference</param>
        /// <returns>The POCO, or <c>null</c> when there is no reference or it is unresolved</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="lookup"/> is null</exception>
        /// <exception cref="InvalidOperationException">Thrown when the resolved POCO is not a <typeparamref name="T"/></exception>
        public static T Resolve<T>(this IElementLookup lookup, IElement referencing, string propertyName, Guid? identifier) where T : class, IElement
        {
            return identifier.HasValue ? lookup.Resolve<T>(referencing, propertyName, identifier.Value) : null;
        }

        /// <summary>
        /// Resolves <paramref name="identifiers"/> in order to POCOs of type <typeparamref name="T"/>, reporting and skipping those the lookup does not hold.
        /// </summary>
        /// <typeparam name="T">The expected POCO type</typeparam>
        /// <param name="lookup">The lookup that resolves identifiers to POCOs</param>
        /// <param name="referencing">The POCO that holds the references</param>
        /// <param name="propertyName">The metamodel name of the referencing property</param>
        /// <param name="identifiers">The identifiers to resolve</param>
        /// <returns>The resolved POCOs</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="lookup"/> or <paramref name="identifiers"/> is null</exception>
        /// <exception cref="InvalidOperationException">Thrown when a resolved POCO is not a <typeparamref name="T"/></exception>
        public static List<T> ResolveAll<T>(this IElementLookup lookup, IElement referencing, string propertyName, IEnumerable<Guid> identifiers) where T : class, IElement
        {
#if NET6_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(lookup);
            ArgumentNullException.ThrowIfNull(identifiers);
#else
            if (lookup == null)
            {
                throw new ArgumentNullException(nameof(lookup));
            }

            if (identifiers == null)
            {
                throw new ArgumentNullException(nameof(identifiers));
            }
#endif

            return identifiers.Select(identifier => lookup.Resolve<T>(referencing, propertyName, identifier)).Where(resolved => resolved != null).ToList();
        }
    }
}
