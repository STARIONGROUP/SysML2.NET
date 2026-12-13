// ------------------------------------------------------------------------------------------------
// <copyright file="TestServersTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System;
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Servers.Configured;

    [TestFixture]
    public class TestServersTestFixture
    {
        [Test]
        public void VerifyNames()
        {
            Assert.That(TestServers.Names, Is.Unique.And.None.Empty);

            var assembly = typeof(TestServers).Assembly;
            var sources = assembly.GetManifestResourceNames().Where(name => name.EndsWith(".cs", StringComparison.Ordinal)).ToList();

            Assert.That(sources, Has.Some.StartsWith("Contract").And.Some.StartsWith("Reporting").And.Some.StartsWith("Scenarios"));

            var serverNames = TestServers.All.Where(server => server is not ConfiguredServer).Select(server => server.Name).ToList();

            var naming = sources.Where(source =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(source));
                var text = reader.ReadToEnd();

                return serverNames.Exists(serverName => text.Contains(serverName, StringComparison.OrdinalIgnoreCase));
            });

            Assert.That(naming, Is.Empty, "Only Servers/ may name a server");
        }
    }
}
