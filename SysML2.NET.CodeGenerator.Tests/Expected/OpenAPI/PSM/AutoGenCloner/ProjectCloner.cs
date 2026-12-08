// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="ProjectCloner"/> is to create deep copies of <see cref="Project"/> instances
    /// </summary>
    public static class ProjectCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="Project"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="Project"/> to clone.</param>
        /// <returns>The cloned <see cref="Project"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static Project Clone(this Project source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new Project
                {
                    Id = source.Id,
                    Alias = source.Alias?.ToList(),
                    Created = source.Created,
                    DefaultBranch = source.DefaultBranch,
                    Description = source.Description,
                    Name = source.Name
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
