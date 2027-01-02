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
        public void VerifyCreateVersion5()
        {
            var dnsNamespace = new Guid("6ba7b810-9dad-11d1-80b4-00c04fd430c8");
            var package = Identifier.CreateVersion5(Identifier.UrlNamespace, "https://www.omg.org/spec/KerML/Base");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(Identifier.CreateVersion5(dnsNamespace, "python.org"), Is.EqualTo(new Guid("886313e1-3b8a-5372-9b90-0c9aee199e5d")));
                Assert.That(package, Is.EqualTo(new Guid("cdd5d1e3-fe4b-52bd-8a01-51a53f22ba47")));
                Assert.That(Identifier.CreateVersion5(package, "Base::Anything"), Is.EqualTo(new Guid("d5b4e7df-e644-5f2f-b95e-cf6f1f6c076d")));
                Assert.That(Identifier.CreateVersion5(package, "Base::Anything"), Is.Not.EqualTo(Identifier.CreateVersion5(package, "Base::anything")));
                Assert.That(Identifier.CreateVersion5(package, string.Empty).ToString()[14], Is.EqualTo('5'));
                Assert.That(VariantDigits, Does.Contain(Identifier.CreateVersion5(package, string.Empty).ToString()[19]));
                Assert.That(() => Identifier.CreateVersion5(package, null), Throws.TypeOf<ArgumentNullException>());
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
