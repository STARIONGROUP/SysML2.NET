// ------------------------------------------------------------------------------------------------
// <copyright file="ExternalRelationshipCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="ExternalRelationshipCloner"/> is to create deep copies of <see cref="ExternalRelationship"/> instances
    /// </summary>
    public static class ExternalRelationshipCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="ExternalRelationship"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="ExternalRelationship"/> to clone.</param>
        /// <returns>The cloned <see cref="ExternalRelationship"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static ExternalRelationship Clone(this ExternalRelationship source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new ExternalRelationship
                {
                    Id = source.Id,
                    ElementEnd = source.ElementEnd,
                    ExternalDataEnd = source.ExternalDataEnd,
                    Language = source.Language,
                    Specification = source.Specification
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
