// ------------------------------------------------------------------------------------------------
// <copyright file="TagRequestCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="TagRequestCloner"/> is to create deep copies of <see cref="TagRequest"/> instances
    /// </summary>
    public static class TagRequestCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="TagRequest"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="TagRequest"/> to clone.</param>
        /// <returns>The cloned <see cref="TagRequest"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static TagRequest Clone(this TagRequest source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new TagRequest
                {
                    Alias = source.Alias?.ToList(),
                    Description = source.Description,
                    Name = source.Name,
                    TaggedCommit = source.TaggedCommit
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
