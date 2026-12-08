// ------------------------------------------------------------------------------------------------
// <copyright file="QueryCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="QueryCloner"/> is to create deep copies of <see cref="Query"/> instances
    /// </summary>
    public static class QueryCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="Query"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="Query"/> to clone.</param>
        /// <returns>The cloned <see cref="Query"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static Query Clone(this Query source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new Query
                {
                    Id = source.Id,
                    Alias = source.Alias?.ToList(),
                    Description = source.Description,
                    Name = source.Name,
                    OwningProject = source.OwningProject,
                    Select = source.Select?.ToList(),
                    Where = CloneDispatcher.Clone(source.Where)
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
