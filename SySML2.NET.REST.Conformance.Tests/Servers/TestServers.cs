// ------------------------------------------------------------------------------------------------
// <copyright file="TestServers.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System.Collections.Generic;
    using System.Linq;

    using SySML2.NET.REST.Conformance.Tests.Servers.Configured;
    using SySML2.NET.REST.Conformance.Tests.Servers.Fabric;
    using SySML2.NET.REST.Conformance.Tests.Servers.Flexo;
    using SySML2.NET.REST.Conformance.Tests.Servers.SysON;

    /// <summary>
    /// The servers that every scenario runs against
    /// </summary>
    public static class TestServers
    {
        /// <summary>
        /// Gets the servers
        /// </summary>
        public static IReadOnlyList<ITestServer> All { get; } = [new FlexoServer(), new SysONServer(), new FabricServer(), new ConfiguredServer()];

        /// <summary>
        /// Gets the names of the servers, the arguments of the scenario fixtures
        /// </summary>
        public static IEnumerable<string> Names => All.Select(server => server.Name);
    }
}
