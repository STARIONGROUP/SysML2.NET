// -------------------------------------------------------------------------------------------------
// <copyright file="ReferenceState.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.NameResolution
{
    /// <summary>
    /// The states of the resolution of one qualified name.
    /// </summary>
    internal enum ReferenceState
    {
        /// <summary>
        /// Resolution has not started.
        /// </summary>
        Pending,

        /// <summary>
        /// Resolution is under way, so the name cannot be relied on yet.
        /// </summary>
        InProgress,

        /// <summary>
        /// Resolution is put off to the next round, because it leaned on a name that had no answer yet.
        /// </summary>
        Deferred,

        /// <summary>
        /// The property holds the identified element.
        /// </summary>
        Resolved,

        /// <summary>
        /// The name has no resolution.
        /// </summary>
        Failed
    }
}
