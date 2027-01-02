// ------------------------------------------------------------------------------------------------
// <copyright file="TypeQueries.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Implied
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Systems.Cases;
    using SysML2.NET.Core.POCO.Systems.Requirements;

    /// <summary>
    /// Answers the questions that the semantic constraints ask about a Type from the model as it is at that moment.
    /// </summary>
    public class TypeQueries : ITypeQueries
    {
        /// <summary>
        /// Queries every Type that a Type specializes, directly or not.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The Types, the Type itself included.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        public IReadOnlyList<IType> QueryAllSupertypes(IType type)
        {
            return type == null
                ? throw new ArgumentNullException(nameof(type))
                : type.AllSupertypes();
        }

        /// <summary>
        /// Queries the end Features of a Type, owned or inherited.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The end Features, in order.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        public IReadOnlyList<IFeature> QueryEndFeatures(IType type)
        {
            return type == null
                ? throw new ArgumentNullException(nameof(type))
                : type.endFeature;
        }

        /// <summary>
        /// Queries the objective of a case, which a Feature other than a case definition has through its feature target.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The objective, or <c>null</c> when the Type is not a case or has none.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        public IRequirementUsage QueryObjectiveRequirement(IType type)
        {
            return type switch
            {
                null => throw new ArgumentNullException(nameof(type)),
                ICaseDefinition caseDefinition => caseDefinition.objectiveRequirement,
                IFeature { featureTarget: ICaseUsage caseUsage } => caseUsage.objectiveRequirement,
                _ => null
            };
        }

        /// <summary>
        /// Queries the parameters of a Type, owned or inherited, without the return parameter.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The parameters, owned ones first and inherited ones after.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        public IReadOnlyList<IFeature> QueryParameters(IType type)
        {
            var parameters = type switch
            {
                null => throw new ArgumentNullException(nameof(type)),
                IBehavior behavior => behavior.parameter,
                IStep step => step.parameter,
                _ => type.directedFeature
            };

            return [..parameters.Where(parameter => parameter.owningFeatureMembership is not IReturnParameterMembership)];
        }

        /// <summary>
        /// Queries the result parameter of a Function or an Expression.
        /// </summary>
        /// <param name="type">The Type.</param>
        /// <returns>The result parameter, or <c>null</c> when the Type is neither or has none.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="type" /> is null.</exception>
        public IFeature QueryResult(IType type)
        {
            return type switch
            {
                null => throw new ArgumentNullException(nameof(type)),
                IFunction function => function.result,
                IExpression expression => expression.result,
                _ => null
            };
        }
    }
}
