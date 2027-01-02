// ------------------------------------------------------------------------------------------------
// <copyright file="ImpliedSpecializationCache.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Implied
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Keeps the implied Specializations of Types that do not change, across the providers of several readings or writings.
    /// </summary>
    /// <remarks>
    /// The cache and the providers it gives can be used from several threads when the providers they ask can.
    /// </remarks>
    public sealed class ImpliedSpecializationCache
    {
        /// <summary>
        /// The implied Specializations computed so far.
        /// </summary>
        private readonly ConcurrentDictionary<IType, IReadOnlyList<ISpecialization>> specializations = [];

        /// <summary>
        /// Asserts whether the implied Specializations of a Type are kept, or <c>null</c> to keep those of every Type.
        /// </summary>
        private readonly Func<IType, bool> isKept;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImpliedSpecializationCache" /> class.
        /// </summary>
        /// <param name="isKept">Asserts whether the implied Specializations of a Type are kept, or <c>null</c> to keep those of every Type.</param>
        public ImpliedSpecializationCache(Func<IType, bool> isKept = null)
        {
            this.isKept = isKept;
        }

        /// <summary>
        /// Drops what is kept for Elements that change or are not used any more.
        /// </summary>
        /// <param name="elements">The Elements.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="elements" /> is null.</exception>
        public void Forget(IEnumerable<IElement> elements)
        {
            if (elements == null)
            {
                throw new ArgumentNullException(nameof(elements));
            }

            foreach (var type in elements.OfType<IType>())
            {
                this.specializations.TryRemove(type, out _);
            }
        }

        /// <summary>
        /// Creates a provider that answers from what is kept and keeps what another provider computes.
        /// </summary>
        /// <param name="provider">The provider of one reading or writing.</param>
        /// <returns>The provider.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="provider" /> is null.</exception>
        public IImpliedRelationshipProvider Over(IImpliedRelationshipProvider provider)
        {
            return provider == null
                ? throw new ArgumentNullException(nameof(provider))
                : new CachingProvider(this, provider);
        }

        /// <summary>
        /// A provider that answers the implied Specializations of a Type from what is kept.
        /// </summary>
        private sealed class CachingProvider : IImpliedRelationshipProvider
        {
            /// <summary>
            /// What is kept.
            /// </summary>
            private readonly ImpliedSpecializationCache cache;

            /// <summary>
            /// The provider of one reading or writing.
            /// </summary>
            private readonly IImpliedRelationshipProvider provider;

            /// <summary>
            /// Initializes a new instance of the <see cref="CachingProvider" /> class.
            /// </summary>
            /// <param name="cache">What is kept.</param>
            /// <param name="provider">The provider of one reading or writing.</param>
            public CachingProvider(ImpliedSpecializationCache cache, IImpliedRelationshipProvider provider)
            {
                this.cache = cache;
                this.provider = provider;
            }

            /// <summary>
            /// Gets the names of the semantic constraints the provider cannot yet compute.
            /// </summary>
            public IReadOnlyList<string> NotCoveredConstraints => this.provider.NotCoveredConstraints;

            /// <summary>
            /// Returns the implied Redefinitions required of the supplied Feature.
            /// </summary>
            /// <param name="feature">The Feature to compute implied Redefinitions for.</param>
            /// <returns>The detached implied Redefinitions; empty when none are required.</returns>
            public IReadOnlyList<IRedefinition> GetImpliedRedefinitions(IFeature feature)
            {
                return this.provider.GetImpliedRedefinitions(feature);
            }

            /// <summary>
            /// Returns the implied Relationships required of the supplied Element.
            /// </summary>
            /// <param name="element">The Element to compute implied Relationships for.</param>
            /// <returns>The detached implied Relationships; empty when none are required.</returns>
            public IReadOnlyList<IRelationship> GetImpliedRelationships(IElement element)
            {
                return this.provider.GetImpliedRelationships(element);
            }

            /// <summary>
            /// Returns the implied Specializations required of the supplied Type, from what is kept when they are there.
            /// </summary>
            /// <param name="type">The Type to compute implied Specializations for.</param>
            /// <returns>The detached implied Specializations; empty when none are required.</returns>
            /// <exception cref="ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
            public IReadOnlyList<ISpecialization> GetImpliedSpecializations(IType type)
            {
                if (type == null)
                {
                    throw new ArgumentNullException(nameof(type));
                }

                if (this.cache.specializations.TryGetValue(type, out var known))
                {
                    return known;
                }

                var computed = this.provider.GetImpliedSpecializations(type);

                return this.cache.isKept?.Invoke(type) == false ? computed : this.cache.specializations.GetOrAdd(type, computed);
            }

            /// <summary>
            /// Asserts whether the named semantic constraint is computed by the provider.
            /// </summary>
            /// <param name="constraintName">The constraint name, for example checkPortUsageSpecialization.</param>
            /// <returns>True when the constraint is computed, false when it is listed as not covered.</returns>
            public bool IsConstraintCovered(string constraintName)
            {
                return this.provider.IsConstraintCovered(constraintName);
            }
        }
    }
}
