// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectRequestCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="ProjectRequestCloner"/> is to create deep copies of <see cref="ProjectRequest"/> instances
    /// </summary>
    public static class ProjectRequestCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="ProjectRequest"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="ProjectRequest"/> to clone.</param>
        /// <returns>The cloned <see cref="ProjectRequest"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static ProjectRequest Clone(this ProjectRequest source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new ProjectRequest
                {
                    Alias = source.Alias?.ToList(),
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
