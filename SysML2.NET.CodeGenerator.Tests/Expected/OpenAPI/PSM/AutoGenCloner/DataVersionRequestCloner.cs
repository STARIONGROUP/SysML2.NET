// ------------------------------------------------------------------------------------------------
// <copyright file="DataVersionRequestCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="DataVersionRequestCloner"/> is to create deep copies of <see cref="DataVersionRequest"/> instances
    /// </summary>
    public static class DataVersionRequestCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="DataVersionRequest"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="DataVersionRequest"/> to clone.</param>
        /// <returns>The cloned <see cref="DataVersionRequest"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static DataVersionRequest Clone(this DataVersionRequest source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new DataVersionRequest
                {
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
