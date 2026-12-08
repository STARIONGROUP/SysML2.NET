// ------------------------------------------------------------------------------------------------
// <copyright file="DataIdentityRequestCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="DataIdentityRequestCloner"/> is to create deep copies of <see cref="DataIdentityRequest"/> instances
    /// </summary>
    public static class DataIdentityRequestCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="DataIdentityRequest"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="DataIdentityRequest"/> to clone.</param>
        /// <returns>The cloned <see cref="DataIdentityRequest"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static DataIdentityRequest Clone(this DataIdentityRequest source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new DataIdentityRequest
                {
                    Id = source.Id,
                    Alias = source.Alias?.ToList(),
                    Description = source.Description,
                    Name = source.Name
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
