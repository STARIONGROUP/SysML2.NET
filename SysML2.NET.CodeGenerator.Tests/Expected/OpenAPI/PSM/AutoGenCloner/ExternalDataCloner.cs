// ------------------------------------------------------------------------------------------------
// <copyright file="ExternalDataCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="ExternalDataCloner"/> is to create deep copies of <see cref="ExternalData"/> instances
    /// </summary>
    public static class ExternalDataCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="ExternalData"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="ExternalData"/> to clone.</param>
        /// <returns>The cloned <see cref="ExternalData"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static ExternalData Clone(this ExternalData source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new ExternalData
                {
                    Id = source.Id,
                    ResourceIdentifier = source.ResourceIdentifier
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
