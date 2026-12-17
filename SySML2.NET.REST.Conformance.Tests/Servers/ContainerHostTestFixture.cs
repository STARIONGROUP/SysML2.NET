// ------------------------------------------------------------------------------------------------
// <copyright file="ContainerHostTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;
    using NUnit.Framework.Internal;

    [TestFixture]
    public class ContainerHostTestFixture
    {
        [Test]
        public async Task VerifyStartAsync()
        {
            await using var host = new ContainerHost();

            await Assert.ThatAsync(() => host.StartAsync("database", null, CancellationToken.None), Throws.TypeOf<ArgumentNullException>());
            await Assert.ThatAsync(host.CollectLogsAsync, Is.Empty);
        }

        [Test]
        public async Task VerifyCreateNetworkAsync()
        {
            var dockerHost = Environment.GetEnvironmentVariable("DOCKER_HOST");
            var continuousIntegration = Environment.GetEnvironmentVariable("CI");

            try
            {
                Environment.SetEnvironmentVariable("DOCKER_HOST", "tcp://127.0.0.1:1");

                Environment.SetEnvironmentVariable("CI", null);
                Assert.That(await CreateNetworkAsync(), Is.TypeOf<IgnoreException>());

                Environment.SetEnvironmentVariable("CI", "true");
                Assert.That(await CreateNetworkAsync(), Is.TypeOf<AssertionException>().And.Message.StartsWith("Docker is not available"));
            }
            finally
            {
                Environment.SetEnvironmentVariable("DOCKER_HOST", dockerHost);
                Environment.SetEnvironmentVariable("CI", continuousIntegration);
            }
        }

        private static async Task<Exception> CreateNetworkAsync()
        {
            using (new TestExecutionContext.IsolatedContext())
            {
                await using var host = new ContainerHost();
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));

                try
                {
                    await host.CreateNetworkAsync(cancellation.Token);
                }
                catch (ResultStateException exception)
                {
                    return exception;
                }

                return null;
            }
        }
    }
}
