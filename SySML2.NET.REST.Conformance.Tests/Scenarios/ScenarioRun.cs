// ------------------------------------------------------------------------------------------------
// <copyright file="ScenarioRun.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System.Threading.Tasks;

    using NUnit.Framework;

    /// <summary>
    /// Stops the servers once every scenario ran
    /// </summary>
    [SetUpFixture]
    public class ScenarioRun
    {
        [OneTimeTearDown]
        public Task OneTimeTearDown() => ServerUnderTest.StopAllAsync();
    }
}
