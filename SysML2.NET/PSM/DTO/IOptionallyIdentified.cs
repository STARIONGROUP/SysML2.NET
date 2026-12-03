// ------------------------------------------------------------------------------------------------
// <copyright file="IOptionallyIdentified.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.PSM.DTO
{
    using System;

    /// <summary>
    /// Implemented by the data transfer objects whose schema declares an identifier without requiring it
    /// </summary>
    public interface IOptionallyIdentified
    {
        /// <summary>
        /// Gets or sets the unique identifier, <c>null</c> when the payload carries none
        /// </summary>
        Guid? Id { get; set; }
    }
}
