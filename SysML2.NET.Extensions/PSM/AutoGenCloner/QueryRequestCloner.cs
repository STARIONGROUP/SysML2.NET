// ------------------------------------------------------------------------------------------------
// <copyright file="QueryRequestCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="QueryRequestCloner"/> is to create deep copies of <see cref="QueryRequest"/> instances
    /// </summary>
    public static class QueryRequestCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="QueryRequest"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="QueryRequest"/> to clone.</param>
        /// <returns>The cloned <see cref="QueryRequest"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static QueryRequest Clone(this QueryRequest source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new QueryRequest
                {
                    Alias = source.Alias?.ToList(),
                    Description = source.Description,
                    Name = source.Name,
                    Select = source.Select?.ToList(),
                    Where = CloneDispatcher.Clone(source.Where)
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
