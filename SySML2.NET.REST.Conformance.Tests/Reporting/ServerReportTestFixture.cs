// ------------------------------------------------------------------------------------------------
// <copyright file="ServerReportTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Reporting
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Servers;
    using SySML2.NET.REST.Conformance.Tests.Servers.Configured;

    [TestFixture]
    public class ServerReportTestFixture
    {
        private static readonly ServerDeviation Deviation = new()
        {
            Title = "known",
            Operations = "any",
            Expected = "a",
            Observed = "b",
            Specification = "c",
            Explains = _ => true
        };

        private static readonly ServerDeviation ReportedDeviation = new()
        {
            Title = "reported",
            Operations = "any",
            Expected = "a",
            Observed = "b",
            Specification = "c",
            UpstreamIssue = "https://example.org/issues/1",
            Explains = _ => true
        };

        [Test]
        public void VerifyToString()
        {
            var projectId = Guid.NewGuid();
            var server = new ConfiguredServer();

            var emptyReport = new ServerReport(server, projectId, [], [], [], [], []).ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(emptyReport, Does.StartWith($"## {server.Name} "));
                Assert.That(emptyReport, Does.Contain("### Unknown deviations, to be triaged: 0"));
                Assert.That(emptyReport, Does.Contain("### Known deviations observed: 0 of 0"));
                Assert.That(emptyReport, Does.Contain("### Known deviations not observed: 0"));
                Assert.That(emptyReport, Does.Contain("### Projects left on the server: 0"));
                Assert.That(emptyReport, Does.Contain("### Operations not covered: 0"));
                Assert.That(emptyReport, Does.Not.Contain("- ").And.Not.Contain("    "));
            }

            var remainingProjectId = Guid.NewGuid();
            var report = new ServerReport(server, projectId, [ReportedDeviation], ["ResponseConforms: GET /projects answered 200: x"], [Deviation], [remainingProjectId], ["GET /projects (no 2xx)"]).ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(report, Does.Contain($"Seed project: `{projectId}`"));
                Assert.That(report, Does.Contain("to be triaged: 1").And.Contain($"{Environment.NewLine}    ResponseConforms: GET /projects answered 200: x"));
                Assert.That(report, Does.Contain("observed: 1 of 0").And.Contain("- [reported](https://example.org/issues/1)"));
                Assert.That(report, Does.Contain("not observed: 1").And.Contain("- known (not reported upstream)"));
                Assert.That(report, Does.Contain($"- `{remainingProjectId}`"));
                Assert.That(report, Does.Contain("Operations not covered: 1").And.Contain("- `GET /projects (no 2xx)`"));
            }
        }

        [Test]
        public async Task VerifyWriteAsync()
        {
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var server = new ConfiguredServer();
                var path = Path.Combine(directory.FullName, $"conformance-{server.Name}.md");

                await new ServerReport(server, Guid.NewGuid(), [], [], [Deviation], [], []).WriteAsync(directory.FullName);

                Assert.That(await File.ReadAllTextAsync(path), Does.StartWith("## ").And.Contain("- known (not reported upstream)").And.Contain("Run: "));

                await new ServerReport(server, Guid.NewGuid(), [], [], [], [], []).WriteAsync(directory.FullName);

                Assert.That(await File.ReadAllTextAsync(path), Does.Not.Contain("- known"));

                await Assert.ThatAsync(() => new ServerReport(server, Guid.NewGuid(), [], [], [], [], []).WriteAsync(path), Throws.InstanceOf<IOException>());
            }
            finally
            {
                directory.Delete(true);
            }
        }
    }
}
