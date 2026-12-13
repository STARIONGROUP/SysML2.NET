// ------------------------------------------------------------------------------------------------
// <copyright file="ConfiguredServerTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Configured
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    [TestFixture]
    public class ConfiguredServerTestFixture
    {
        private const string UnreachableAddress = "http://127.0.0.1:1/api/rest";

        private Dictionary<string, string> variables;

        private ConfiguredServer server;

        [SetUp]
        public void SetUp()
        {
            this.variables = [];
            this.server = new ConfiguredServer(name => this.variables.GetValueOrDefault(name));
        }

        [Test]
        public void VerifyConfiguredServer()
        {
            Assert.That(() => new ConfiguredServer(null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new ConfiguredServer(), Throws.Nothing);
        }

        [Test]
        public async Task VerifyStartAsync()
        {
            await Assert.ThatAsync(() => this.server.StartAsync(CancellationToken.None), Throws.TypeOf<IgnoreException>().With.Message.Contains(ConfiguredServer.BaseAddressVariable));

            this.variables[ConfiguredServer.BaseAddressVariable] = "localhost";

            await Assert.ThatAsync(() => this.server.StartAsync(CancellationToken.None), Throws.TypeOf<FormatException>());

            this.variables[ConfiguredServer.BaseAddressVariable] = UnreachableAddress;
            this.variables[ConfiguredServer.SeedProjectVariable] = "not an identifier";

            await Assert.ThatAsync(() => this.server.StartAsync(CancellationToken.None), Throws.TypeOf<FormatException>().With.Message.Contains(ConfiguredServer.SeedProjectVariable));

            var seedProjectId = Guid.NewGuid();
            this.variables[ConfiguredServer.SeedProjectVariable] = seedProjectId.ToString();
            this.variables[ConfiguredServer.ConformanceVariable] = nameof(ConformancePoint.ProjectServiceRead);
            this.variables[ConfiguredServer.TokenVariable] = "token";

            await Assert.ThatAsync(() => this.server.StartAsync(CancellationToken.None), Throws.TypeOf<IgnoreException>().With.Message.Contains(UnreachableAddress));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.server.BaseAddress, Is.EqualTo(new Uri($"{UnreachableAddress}/")));
                Assert.That(this.server.SeedProjectId, Is.EqualTo(seedProjectId));
                Assert.That(this.server.Conformance.ClaimedPoints, Is.EquivalentTo([ConformancePoint.ProjectServiceRead]));
                Assert.That(this.server.Token, Is.EqualTo("token"));
            }
        }
    }
}
