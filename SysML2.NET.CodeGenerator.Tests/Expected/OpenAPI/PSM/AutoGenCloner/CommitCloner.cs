// ------------------------------------------------------------------------------------------------
// <copyright file="CommitCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="CommitCloner"/> is to create deep copies of <see cref="Commit"/> instances
    /// </summary>
    public static class CommitCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="Commit"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="Commit"/> to clone.</param>
        /// <returns>The cloned <see cref="Commit"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static Commit Clone(this Commit source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new Commit
                {
                    Id = source.Id,
                    Alias = source.Alias?.ToList(),
                    Created = source.Created,
                    Description = source.Description,
                    Name = source.Name,
                    OwningProject = source.OwningProject,
                    PreviousCommit = source.PreviousCommit?.ToList()
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
