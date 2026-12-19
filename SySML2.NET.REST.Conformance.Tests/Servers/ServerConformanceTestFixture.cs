// ------------------------------------------------------------------------------------------------
// <copyright file="ServerConformanceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    using System;

    using NUnit.Framework;

    [TestFixture]
    public class ServerConformanceTestFixture
    {
        private static readonly ConformancePoint[] ReadOnlyServerPoints = [ConformancePoint.ProjectServiceRead, ConformancePoint.ElementNavigationService, ConformancePoint.ProjectDataVersioningServiceRead];

        [Test]
        public void VerifyParse()
        {
            Assert.That(ServerConformance.Parse(null).ClaimedPoints, Is.EquivalentTo(Enum.GetValues<ConformancePoint>()));
            Assert.That(ServerConformance.Parse(" ").ClaimedPoints, Is.EquivalentTo(Enum.GetValues<ConformancePoint>()));
            Assert.That(() => ServerConformance.Parse("ProjectServiceRead, CommitService"), Throws.TypeOf<FormatException>().With.Message.Contains("CommitService"));

            Assert.That(ServerConformance.Parse("projectserviceread, ElementNavigationService,ProjectDataVersioningServiceRead").ClaimedPoints, Is.EquivalentTo(ReadOnlyServerPoints));

            var conformance = ServerConformance.Parse("ProjectService,QueryService,ProjectDataVersioningService,ProjectUsageService");

            Assert.That(conformance.ClaimedPoints, Is.EquivalentTo([
                ConformancePoint.ProjectService, ConformancePoint.ProjectServiceRead,
                ConformancePoint.QueryService, ConformancePoint.QueryServiceRead,
                ConformancePoint.ProjectDataVersioningService, ConformancePoint.ProjectDataVersioningServiceRead,
                ConformancePoint.ProjectUsageService, ConformancePoint.ProjectUsageServiceRead]));
        }

        [Test]
        public void VerifyQueryUnclaimed()
        {
            var conformance = ServerConformance.Parse(string.Join(',', ReadOnlyServerPoints));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(conformance.QueryUnclaimed([]), Is.Empty);
                Assert.That(conformance.QueryUnclaimed(ReadOnlyServerPoints), Is.Empty);
                Assert.That(conformance.QueryUnclaimed([ConformancePoint.ProjectServiceRead, ConformancePoint.ProjectService, ConformancePoint.Meta]), Is.EqualTo([ConformancePoint.ProjectService, ConformancePoint.Meta]));
            }
        }
    }
}
