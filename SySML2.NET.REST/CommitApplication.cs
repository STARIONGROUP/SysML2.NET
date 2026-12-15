// ------------------------------------------------------------------------------------------------
// <copyright file="CommitApplication.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST
{
    /// <summary>
    /// Describes the effect of a commit on the session's loaded model.
    /// </summary>
    public enum CommitApplication
    {
        /// <summary>
        /// The assembler and the loaded commit advanced together.
        /// </summary>
        Applied,

        /// <summary>
        /// The commit is already represented in the current sequence of applied commits.
        /// </summary>
        AlreadyApplied,

        /// <summary>
        /// The branch or parents do not match the loaded revision and the model has not changed.
        /// </summary>
        CatchUpRequired,

        /// <summary>
        /// The loaded revision changed during retrieval; retry against the current head.
        /// </summary>
        Stale
    }
}
