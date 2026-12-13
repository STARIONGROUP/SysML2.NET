// ------------------------------------------------------------------------------------------------
// <copyright file="Expectation.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    /// <summary>
    /// What a scenario expects from a server
    /// </summary>
    public enum Expectation
    {
        /// <summary>
        /// The response conforms to the OpenAPI document
        /// </summary>
        ResponseConforms,

        /// <summary>
        /// A request for an unknown resource is answered 404 Not Found
        /// </summary>
        UnknownResourceIsNotFound,

        /// <summary>
        /// A request that cannot be carried out is answered with a client error
        /// </summary>
        InvalidRequestIsRejected,

        /// <summary>
        /// A valid request succeeds
        /// </summary>
        ValidRequestSucceeds,

        /// <summary>
        /// The answer holds the expected content
        /// </summary>
        ContentIsCorrect
    }
}
