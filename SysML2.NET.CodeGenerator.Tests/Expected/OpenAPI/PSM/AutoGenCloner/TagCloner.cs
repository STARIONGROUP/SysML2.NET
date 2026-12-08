// ------------------------------------------------------------------------------------------------
// <copyright file="TagCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="TagCloner"/> is to create deep copies of <see cref="Tag"/> instances
    /// </summary>
    public static class TagCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="Tag"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="Tag"/> to clone.</param>
        /// <returns>The cloned <see cref="Tag"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static Tag Clone(this Tag source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new Tag
                {
                    Id = source.Id,
                    Alias = source.Alias?.ToList(),
                    Created = source.Created,
                    Deleted = source.Deleted,
                    Description = source.Description,
                    Name = source.Name,
                    OwningProject = source.OwningProject,
                    ReferencedCommit = source.ReferencedCommit,
                    TaggedCommit = source.TaggedCommit
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
