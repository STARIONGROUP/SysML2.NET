// ------------------------------------------------------------------------------------------------
// <copyright file="ISessionLifecycle.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using SysML2.NET.PSM;
    using SysML2.NET.PSM.DTO;

    /// <summary>
    /// Definition of the <see cref="ISessionLifecycle"/> that opens and closes the connection of a session to a server of the Systems Modeling API and Services
    /// </summary>
    public interface ISessionLifecycle
    {
        /// <summary>
        /// Closes the connection to the server and drops the element model it read
        /// </summary>
        void Close();

        /// <summary>
        /// Opens a connection to the server, replacing any open connection, and reads the first page of its projects
        /// </summary>
        /// <param name="baseAddress">
        /// The absolute base address of the server
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the operation
        /// </param>
        /// <returns>
        /// The first page of the projects of the server
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="baseAddress"/> is <c>null</c>
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="baseAddress"/> is not absolute
        /// </exception>
        Task<PagedResult<Project>> Open(Uri baseAddress, CancellationToken cancellationToken);

        /// <summary>
        /// Opens a connection to the server with the specified client options, replacing any open connection, and reads the first page of its projects
        /// </summary>
        /// <param name="baseAddress">
        /// The absolute base address of the server
        /// </param>
        /// <param name="clientOptions">
        /// The <see cref="PsmApiClientOptions"/> of the connection, or <c>null</c> to use the defaults
        /// </param>
        /// <param name="cancellationToken">
        /// The <see cref="CancellationToken"/> that cancels the operation
        /// </param>
        /// <returns>
        /// The first page of the projects of the server
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="baseAddress"/> is <c>null</c>
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="baseAddress"/> is not absolute
        /// </exception>
        Task<PagedResult<Project>> Open(Uri baseAddress, PsmApiClientOptions clientOptions, CancellationToken cancellationToken);
    }
}
