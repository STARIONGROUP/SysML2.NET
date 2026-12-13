// ------------------------------------------------------------------------------------------------
// <copyright file="ApolloProject.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;

    /// <summary>
    /// A project of a server that holds the <see cref="ApolloModel"/>
    /// </summary>
    /// <param name="ProjectId">
    /// The identifier of the project
    /// </param>
    /// <param name="CommitId">
    /// The identifier of the commit that holds the model
    /// </param>
    /// <param name="IsImported">
    /// Whether the server imported the textual notation, and so assigned identifiers of its own
    /// </param>
    public sealed record ApolloProject(Guid ProjectId, Guid CommitId, bool IsImported);
}
