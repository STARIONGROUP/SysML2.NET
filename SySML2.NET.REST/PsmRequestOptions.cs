// ------------------------------------------------------------------------------------------------
// <copyright file="PsmRequestOptions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST
{
    /// <summary>
    /// The settings that tune how one request of a <see cref="PsmApiClient"/> exchanges derived properties with the server
    /// </summary>
    public class PsmRequestOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether the request body carries the derived properties of its data
        /// </summary>
        /// <remarks>
        /// The derived values are written as they stand on the sent DTOs, so a DTO converted without its derived properties sends them empty.
        /// </remarks>
        public bool SerializeDerivedProperties { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the request asks the server for the derived properties with the <c>Prefer: include-derived</c> header
        /// </summary>
        public bool RequestDerivedProperties { get; set; }
    }
}
