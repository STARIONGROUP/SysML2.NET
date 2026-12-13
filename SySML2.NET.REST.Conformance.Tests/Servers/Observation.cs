// ------------------------------------------------------------------------------------------------
// <copyright file="Observation.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using SySML2.NET.REST.Conformance.Tests.Contract;

    /// <summary>
    /// One expectation that a server did not meet
    /// </summary>
    /// <param name="Expectation">
    /// The expectation
    /// </param>
    /// <param name="Call">
    /// The call that showed it
    /// </param>
    /// <param name="Detail">
    /// What was observed
    /// </param>
    /// <param name="Violation">
    /// The contract violation of the response, <c>null</c> for another expectation than <see cref="Expectation.ResponseConforms"/>
    /// </param>
    public sealed record Observation(Expectation Expectation, EndpointCall Call, string Detail, ContractViolation Violation = null)
    {
        /// <summary>
        /// Gets the addressed operation as <c>METHOD /path/template</c>, or the request line when the document declares none
        /// </summary>
        public string Operation => this.Call.Operation?.ToString() ?? this.Call.RequestLine;

        /// <summary>
        /// Returns the observation for a report
        /// </summary>
        /// <returns>
        /// The operation, the status and the detail
        /// </returns>
        public override string ToString() => $"{this.Operation} answered {(int)this.Call.StatusCode}: {this.Detail}";
    }
}
