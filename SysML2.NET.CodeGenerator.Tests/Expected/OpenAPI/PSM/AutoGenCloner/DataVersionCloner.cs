// ------------------------------------------------------------------------------------------------
// <copyright file="DataVersionCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="DataVersionCloner"/> is to create deep copies of <see cref="DataVersion"/> instances
    /// </summary>
    public static class DataVersionCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="DataVersion"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="DataVersion"/> to clone.</param>
        /// <returns>The cloned <see cref="DataVersion"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static DataVersion Clone(this DataVersion source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new DataVersion
                {
                    Id = source.Id,
                    Alias = source.Alias?.ToList(),
                    Description = source.Description,
                    Identity = source.Identity?.Clone(),
                    Name = source.Name,
                    Payload = CloneDispatcher.Clone(source.Payload)
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
