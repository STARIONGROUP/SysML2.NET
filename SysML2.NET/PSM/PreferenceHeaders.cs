// ------------------------------------------------------------------------------------------------
// <copyright file="PreferenceHeaders.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.PSM
{
    /// <summary>
    /// The RFC 7240 header names and preference tokens shared by every client and server of the REST/HTTP platform specific model
    /// </summary>
    public static class PreferenceHeaders
    {
        /// <summary>
        /// The name of the request header that states the preferences of the client (RFC 7240, Section 2)
        /// </summary>
        public const string Prefer = "Prefer";

        /// <summary>
        /// The name of the response header that lists the preferences the server honoured (RFC 7240, Section 3)
        /// </summary>
        public const string PreferenceApplied = "Preference-Applied";

        /// <summary>
        /// The preference asking the server to include the derived properties of the data in its responses
        /// </summary>
        public const string IncludeDerived = "include-derived";
    }
}
