// ------------------------------------------------------------------------------------------------
// <copyright file="PsmApiClientOptions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST
{
    /// <summary>
    /// The settings that tune how a <see cref="PsmApiClient"/> exchanges payloads with the server
    /// </summary>
    public class PsmApiClientOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether request bodies carry the derived properties of the data they send
        /// </summary>
        public bool SerializeDerivedProperties { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether every request asks the server for the derived properties with the <c>Prefer: include-derived</c> header
        /// </summary>
        public bool RequestDerivedProperties { get; set; }
    }
}
