// ------------------------------------------------------------------------------------------------
// <copyright file="ITestServer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A server that the scenarios run against, with everything that is specific to it
    /// </summary>
    public interface ITestServer : IAsyncDisposable
    {
        /// <summary>
        /// Gets the name of the server
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Gets the version of the server that the <see cref="Deviations"/> were found in
        /// </summary>
        string Version { get; }

        /// <summary>
        /// Gets the base address of the API, available once <see cref="StartAsync"/> completed
        /// </summary>
        Uri BaseAddress { get; }

        /// <summary>
        /// Gets the bearer token that the server requires, or <c>null</c> when it requires none
        /// </summary>
        string Token { get; }

        /// <summary>
        /// Gets the identifier of a project that already holds the seed model, or <c>null</c> when the scenarios commit it
        /// </summary>
        Guid? SeedProjectId { get; }

        /// <summary>
        /// Gets the conformance points that the server claims
        /// </summary>
        ServerConformance Conformance { get; }

        /// <summary>
        /// Gets the known ways in which the server deviates from the specification
        /// </summary>
        IReadOnlyList<ServerDeviation> Deviations { get; }

        /// <summary>
        /// Makes the server available, or ignores the fixture when its environment is missing
        /// </summary>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the start
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        Task StartAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Imports textual notation into a new project by the means of the server itself
        /// </summary>
        /// <param name="projectName">
        /// The name of the project
        /// </param>
        /// <param name="paths">
        /// The paths of the <c>.sysml</c> files, each one after the files it depends on
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the import
        /// </param>
        /// <returns>
        /// The identifier of the project, or <c>null</c> when the scenarios commit the model instead
        /// </returns>
        Task<Guid?> ImportAsync(string projectName, IReadOnlyList<string> paths, CancellationToken cancellationToken);
    }
}
