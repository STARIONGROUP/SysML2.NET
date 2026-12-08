// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectUsageCloner.cs" company="Starion Group S.A.">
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
    /// The purpose of the <see cref="ProjectUsageCloner"/> is to create deep copies of <see cref="ProjectUsage"/> instances
    /// </summary>
    public static class ProjectUsageCloner
    {
        /// <summary>
        /// Creates a deep copy of the <see cref="ProjectUsage"/>, with new collections and cloned nested data transfer objects
        /// </summary>
        /// <param name="source">The <see cref="ProjectUsage"/> to clone.</param>
        /// <returns>The cloned <see cref="ProjectUsage"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
        public static ProjectUsage Clone(this ProjectUsage source)
        {
            return source == null
                ? throw new ArgumentNullException(nameof(source))
                : new ProjectUsage
                {
                    Id = source.Id,
                    UsedCommit = source.UsedCommit,
                    UsedProject = source.UsedProject
                };
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
