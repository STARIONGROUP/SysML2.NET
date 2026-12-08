// ------------------------------------------------------------------------------------------------
// <copyright file="BranchCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="BranchCloner"/> is to create deep copies of <see cref="Branch"/> instances
    /// </summary>
    public static class BranchCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="Branch"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="Branch"/> to clone.</param>
        /// <returns>The cloned <see cref="Branch"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static Branch Clone(this Branch source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new Branch
                {
                    Id = source.Id,
                    Alias = source.Alias?.ToList(),
                    Created = source.Created,
                    Deleted = source.Deleted,
                    Description = source.Description,
                    Head = source.Head,
                    Name = source.Name,
                    OwningProject = source.OwningProject,
                    ReferencedCommit = source.ReferencedCommit
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
