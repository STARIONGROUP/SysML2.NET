// ------------------------------------------------------------------------------------------------
// <copyright file="SchemaError.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Contract
{
    using System.Collections.Generic;

    /// <summary>
    /// One way in which a JSON value breaks an <see cref="OpenApiSchema"/>
    /// </summary>
    /// <param name="Location">
    /// The JSON pointer to the value that breaks the schema, empty for the checked value itself
    /// </param>
    /// <param name="Keyword">
    /// The schema keyword that the value breaks, e.g. <c>required</c>
    /// </param>
    /// <param name="Message">
    /// What was found
    /// </param>
    public sealed record SchemaError(string Location, string Keyword, string Message)
    {
        /// <summary>
        /// Gets the names of the properties that a <c>required</c> error misses
        /// </summary>
        public IReadOnlyList<string> MissingProperties { get; init; } = [];

        /// <summary>
        /// Returns the error as <c>location keyword: message</c>
        /// </summary>
        /// <returns>
        /// The text of the error
        /// </returns>
        public override string ToString() => $"{(this.Location.Length == 0 ? "/" : this.Location)} {this.Keyword}: {this.Message}";
    }
}
