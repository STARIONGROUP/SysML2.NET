// ------------------------------------------------------------------------------------------------
// <copyright file="ITypeQueries.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Implied
{
    using System.Collections.Generic;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Systems.Requirements;

    /// <summary>
    /// Answers the questions that the semantic constraints ask about the general Types of a Type.
    /// </summary>
    public interface ITypeQueries
    {
        /// <summary>
        /// Queries every Type that a Type specializes, directly or not.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The Types, the Type itself included.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        IReadOnlyList<IType> QueryAllSupertypes(IType type);

        /// <summary>
        /// Queries the end Features of a Type, owned or inherited.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The end Features, in order.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        IReadOnlyList<IFeature> QueryEndFeatures(IType type);

        /// <summary>
        /// Queries the objective of a case, which a Feature other than a case definition has through its feature target.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The objective, or <c>null</c> when the Type is not a case or has none.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        IRequirementUsage QueryObjectiveRequirement(IType type);

        /// <summary>
        /// Queries the parameters of a Type, owned or inherited, without the return parameter.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The parameters, owned ones first and inherited ones after.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        IReadOnlyList<IFeature> QueryParameters(IType type);

        /// <summary>
        /// Queries the result parameter of a Function or an Expression.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The result parameter, or <c>null</c> when the Type is neither or has none.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        IFeature QueryResult(IType type);
    }
}
