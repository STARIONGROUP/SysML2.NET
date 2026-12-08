// ------------------------------------------------------------------------------------------------
// <copyright file="DataDifferenceCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="DataDifferenceCloner"/> is to create deep copies of <see cref="DataDifference"/> instances
    /// </summary>
    public static class DataDifferenceCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="DataDifference"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="DataDifference"/> to clone.</param>
        /// <returns>The cloned <see cref="DataDifference"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static DataDifference Clone(this DataDifference source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new DataDifference
                {
                    BaseData = source.BaseData?.Clone(),
                    CompareData = source.CompareData?.Clone()
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
