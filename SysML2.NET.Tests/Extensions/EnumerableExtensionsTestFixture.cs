// ------------------------------------------------------------------------------------------------
// <copyright file="EnumerableExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    public class EnumerableExtensionsTestFixture
    {
        [Test]
        public void VerifyExcludeNull()
        {
            Assert.That(((List<string>)null).ExcludeNull(), Is.Empty);

            List<string> withoutNull = ["first", "second"];

            Assert.That(withoutNull.ExcludeNull(), Is.SameAs(withoutNull));

            List<string> withNull = [null, "first", null, "second"];
            var result = withNull.ExcludeNull();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.EqualTo(withoutNull));
                Assert.That(withNull, Has.Count.EqualTo(4));
            }
        }
    }
}
