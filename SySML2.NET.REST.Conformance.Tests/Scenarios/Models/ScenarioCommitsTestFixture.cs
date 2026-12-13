// ------------------------------------------------------------------------------------------------
// <copyright file="ScenarioCommitsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System.Linq;

    using NUnit.Framework;

    [TestFixture]
    public class ScenarioCommitsTestFixture
    {
        [Test]
        public void VerifyBuild()
        {
            var commits = ScenarioCommits.Build();
            var again = ScenarioCommits.Build();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(commits.Select(commit => commit.Name), Is.Unique);
                Assert.That(commits.Select(commit => commit.Elements), Has.None.Empty);
                Assert.That(commits[0].Name, Is.EqualTo("root"));
                Assert.That(commits[^1].Name, Is.EqualTo("library"));
                Assert.That(again.SelectMany(commit => commit.Elements).Select(element => element.Id), Is.EqualTo(commits.SelectMany(commit => commit.Elements).Select(element => element.Id)), "the commits are the same on every build");
            }
        }
    }
}
