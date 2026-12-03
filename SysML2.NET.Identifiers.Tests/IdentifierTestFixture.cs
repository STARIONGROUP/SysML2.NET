// ------------------------------------------------------------------------------------------------
// <copyright file="IdentifierTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Identifiers.Tests
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.Versioning;

    using NUnit.Framework;

    [TestFixture]
    public class IdentifierTestFixture
    {
        private const string VariantDigits = "89ab";

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var targetFramework = typeof(Identifier).Assembly.GetCustomAttribute<TargetFrameworkAttribute>();

            Assert.That(targetFramework?.FrameworkName, Is.EqualTo(".NETStandard,Version=v2.1"));
        }

        [Test]
        public void VerifyNewId()
        {
            var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var identifier = Identifier.NewId();
            var after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var text = identifier.ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(text[14], Is.EqualTo('7'));
                Assert.That(VariantDigits, Does.Contain(text[19]));
                Assert.That(TimestampOf(identifier), Is.InRange(before, after));
                Assert.That(Identifier.NewId(), Is.Not.EqualTo(identifier));
            }
        }

        [Test]
        public void VerifyCreateVersion7()
        {
            var timestamp = DateTimeOffset.FromUnixTimeMilliseconds(0x0123_4567_89AB);
            var identifier = Identifier.CreateVersion7(timestamp);
            var text = identifier.ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(text, Does.StartWith("01234567-89ab-7"));
                Assert.That(VariantDigits, Does.Contain(text[19]));
                Assert.That(Identifier.CreateVersion7(timestamp), Is.Not.EqualTo(identifier));
            }

            var latest = Identifier.CreateVersion7(DateTimeOffset.MaxValue);

            Assert.That(latest.ToString(), Does.StartWith("e677d21f-dbff-7"));

            var later = Identifier.CreateVersion7(timestamp.AddMilliseconds(1));
            var earlier = Identifier.CreateVersion7(timestamp.AddMilliseconds(-1));

            Guid[] inCreationOrder = [earlier, identifier, later, latest];
            Guid[] shuffled = [latest, identifier, earlier, later];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(shuffled.Order(), Is.EqualTo(inCreationOrder));
                Assert.That(shuffled.Select(guid => guid.ToString()).Order(StringComparer.Ordinal), Is.EqualTo(inCreationOrder.Select(guid => guid.ToString())));
            }
        }

        private static long TimestampOf(Guid identifier)
        {
            return long.Parse(identifier.ToString("N")[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
    }
}
