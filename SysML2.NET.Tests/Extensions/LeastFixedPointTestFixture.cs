// ------------------------------------------------------------------------------------------------
// <copyright file="LeastFixedPointTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extensions
{
    using System.Collections.Generic;

    using NUnit.Framework;

    using SysML2.NET.Extensions;

    [TestFixture]
    public class LeastFixedPointTestFixture
    {
        [Test]
        public void VerifyHolds()
        {
            var alternatives = new Dictionary<string, IReadOnlyCollection<string>[]>
            {
                ["true"] = [[]],
                ["false"] = [],
                ["all"] = [["true", "true"]],
                ["notAll"] = [["true", "false"]],
                ["any"] = [["false"], ["all"]],
                ["circular"] = [["circularCounterpart"]],
                ["circularCounterpart"] = [["circular"]],
                ["circularWithExit"] = [["circularWithExit"], ["any"]]
            };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(Holds("true"), Is.True);
                Assert.That(Holds("false"), Is.False);
                Assert.That(Holds("all"), Is.True);
                Assert.That(Holds("notAll"), Is.False);
                Assert.That(Holds("any"), Is.True);
                Assert.That(Holds("circular"), Is.False);
                Assert.That(Holds("circularWithExit"), Is.True);
            }

            bool Holds(string node) => LeastFixedPoint.Holds(node, key => alternatives[key]);
        }
    }
}
