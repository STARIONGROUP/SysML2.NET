// ------------------------------------------------------------------------------------------------
// <copyright file="ExternalDataRequestCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="ExternalDataRequestCloner"/> is to create deep copies of <see cref="ExternalDataRequest"/> instances
    /// </summary>
    public static class ExternalDataRequestCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="ExternalDataRequest"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="ExternalDataRequest"/> to clone.</param>
        /// <returns>The cloned <see cref="ExternalDataRequest"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static ExternalDataRequest Clone(this ExternalDataRequest source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new ExternalDataRequest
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
