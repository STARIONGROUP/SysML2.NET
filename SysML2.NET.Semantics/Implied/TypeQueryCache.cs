// ------------------------------------------------------------------------------------------------
// <copyright file="TypeQueryCache.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Systems.Requirements;

    /// <summary>
    /// Keeps the answers to the questions about Types that do not change, as <see cref="ImpliedSpecializationCache" /> keeps
    /// their implied Specializations.
    /// </summary>
    public sealed class TypeQueryCache
    {
        /// <summary>
        /// The supertypes of the Types asked for.
        /// </summary>
        private readonly ConcurrentDictionary<IType, IReadOnlyList<IType>> allSupertypes = [];

        /// <summary>
        /// The end Features of the Types asked for.
        /// </summary>
        private readonly ConcurrentDictionary<IType, IReadOnlyList<IFeature>> endFeatures = [];

        /// <summary>
        /// The objectives of the Types asked for.
        /// </summary>
        private readonly ConcurrentDictionary<IType, IRequirementUsage> objectiveRequirements = [];

        /// <summary>
        /// The parameters of the Types asked for.
        /// </summary>
        private readonly ConcurrentDictionary<IType, IReadOnlyList<IFeature>> parameters = [];

        /// <summary>
        /// The result parameters of the Types asked for.
        /// </summary>
        private readonly ConcurrentDictionary<IType, IFeature> results = [];

        /// <summary>
        /// Asserts whether the answers about a Type are kept.
        /// </summary>
        private readonly Func<IType, bool> isKept;

        /// <summary>
        /// Initializes a new instance of the <see cref="TypeQueryCache" /> class.
        /// </summary>
        /// <param name="isKept">Asserts whether the answers about a Type are kept.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="isKept" /> is null.</exception>
        public TypeQueryCache(Func<IType, bool> isKept)
        {
            this.isKept = isKept ?? throw new ArgumentNullException(nameof(isKept));
        }

        /// <summary>
        /// Creates a service that answers from what is kept and keeps what another service answers.
        /// </summary>
        /// <param name="typeQueries">The other service.</param>
        /// <returns>The service.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="typeQueries" /> is null.</exception>
        public ITypeQueries Over(ITypeQueries typeQueries)
        {
            return typeQueries == null
                ? throw new ArgumentNullException(nameof(typeQueries))
                : new CachingTypeQueries(this, typeQueries);
        }

        /// <summary>
        /// Answers a question about a Type from what is kept, or asks it and keeps the answer where the Type allows that.
        /// </summary>
        /// <typeparam name="TAnswer">The type of the answer.</typeparam>
        /// <param name="answers">The answers kept for the question.</param>
        /// <param name="type">The Type.</param>
        /// <param name="ask">Asks the question.</param>
        /// <returns>The answer.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        private TAnswer Answer<TAnswer>(ConcurrentDictionary<IType, TAnswer> answers, IType type, Func<IType, TAnswer> ask)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (answers.TryGetValue(type, out var known))
            {
                return known;
            }

            var answer = ask(type);

            return this.isKept(type) ? answers.GetOrAdd(type, answer) : answer;
        }

        /// <summary>
        /// A service that answers the questions about a Type from what is kept.
        /// </summary>
        private sealed class CachingTypeQueries : ITypeQueries
        {
            /// <summary>
            /// What is kept.
            /// </summary>
            private readonly TypeQueryCache cache;

            /// <summary>
            /// The service asked for what is not kept.
            /// </summary>
            private readonly ITypeQueries typeQueries;

            /// <summary>
            /// Initializes a new instance of the <see cref="CachingTypeQueries" /> class.
            /// </summary>
            /// <param name="cache">What is kept.</param>
            /// <param name="typeQueries">The service asked for what is not kept.</param>
            public CachingTypeQueries(TypeQueryCache cache, ITypeQueries typeQueries)
            {
                this.cache = cache;
                this.typeQueries = typeQueries;
            }

            /// <summary>
            /// Queries every Type that a Type specializes, directly or not.
            /// </summary>
            /// <param name="type">The Type.</param>
            /// <returns>The Types, the Type itself included.</returns>
            public IReadOnlyList<IType> QueryAllSupertypes(IType type)
            {
                return this.cache.Answer(this.cache.allSupertypes, type, this.typeQueries.QueryAllSupertypes);
            }

            /// <summary>
            /// Queries the end Features of a Type, owned or inherited.
            /// </summary>
            /// <param name="type">The Type.</param>
            /// <returns>The end Features, in order.</returns>
            public IReadOnlyList<IFeature> QueryEndFeatures(IType type)
            {
                return this.cache.Answer(this.cache.endFeatures, type, this.typeQueries.QueryEndFeatures);
            }

            /// <summary>
            /// Queries the objective of a case, which a Feature other than a case definition has through its feature target.
            /// </summary>
            /// <param name="type">The Type.</param>
            /// <returns>The objective, or <c>null</c> when the Type is not a case or has none.</returns>
            public IRequirementUsage QueryObjectiveRequirement(IType type)
            {
                return this.cache.Answer(this.cache.objectiveRequirements, type, this.typeQueries.QueryObjectiveRequirement);
            }

            /// <summary>
            /// Queries the parameters of a Type, owned or inherited, without the return parameter.
            /// </summary>
            /// <param name="type">The Type.</param>
            /// <returns>The parameters, owned ones first and inherited ones after.</returns>
            public IReadOnlyList<IFeature> QueryParameters(IType type)
            {
                return this.cache.Answer(this.cache.parameters, type, this.typeQueries.QueryParameters);
            }

            /// <summary>
            /// Queries the result parameter of a Function or an Expression.
            /// </summary>
            /// <param name="type">The Type.</param>
            /// <returns>The result parameter, or <c>null</c> when the Type is neither or has none.</returns>
            public IFeature QueryResult(IType type)
            {
                return this.cache.Answer(this.cache.results, type, this.typeQueries.QueryResult);
            }
        }
    }
}
