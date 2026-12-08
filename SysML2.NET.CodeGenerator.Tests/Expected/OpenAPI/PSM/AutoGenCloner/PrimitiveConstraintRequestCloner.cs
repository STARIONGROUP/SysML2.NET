// ------------------------------------------------------------------------------------------------
// <copyright file="PrimitiveConstraintRequestCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="PrimitiveConstraintRequestCloner"/> is to create deep copies of <see cref="PrimitiveConstraintRequest"/> instances
    /// </summary>
    public static class PrimitiveConstraintRequestCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="PrimitiveConstraintRequest"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="PrimitiveConstraintRequest"/> to clone.</param>
        /// <returns>The cloned <see cref="PrimitiveConstraintRequest"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static PrimitiveConstraintRequest Clone(this PrimitiveConstraintRequest source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new PrimitiveConstraintRequest
                {
                    Inverse = source.Inverse,
                    Operator = source.Operator,
                    Property = source.Property,
                    Value = source.Value?.ToList()
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
