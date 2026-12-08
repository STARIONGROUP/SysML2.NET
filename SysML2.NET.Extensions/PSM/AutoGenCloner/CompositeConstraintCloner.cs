// ------------------------------------------------------------------------------------------------
// <copyright file="CompositeConstraintCloner.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.PSM
{
    using System;
    using System.Linq;

    using SysML2.NET.PSM.DTO;

    /// <summary>
    /// The purpose of the <see cref="CompositeConstraintCloner"/> is to create deep copies of <see cref="CompositeConstraint"/> instances
    /// </summary>
    public static class CompositeConstraintCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="CompositeConstraint"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="CompositeConstraint"/> to clone.</param>
        /// <returns>The cloned <see cref="CompositeConstraint"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static CompositeConstraint Clone(this CompositeConstraint source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new CompositeConstraint
                {
                    Constraint = source.Constraint?.Select(item => CloneDispatcher.Clone(item)).ToList(),
                    Operator = source.Operator
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
