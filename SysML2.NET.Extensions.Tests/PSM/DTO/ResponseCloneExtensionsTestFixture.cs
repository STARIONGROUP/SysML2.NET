// ------------------------------------------------------------------------------------------------
// <copyright file="ResponseCloneExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Tests.PSM.DTO
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Extensions.PSM.DTO;
    using SysML2.NET.PSM.DTO;

    [TestFixture]
    public class ResponseCloneExtensionsTestFixture
    {
        private static IEnumerable<Type> ConcreteResponseTypes =>
            typeof(IResponse).Assembly.GetTypes()
                .Where(type => type.IsClass && !type.IsAbstract && typeof(IResponse).IsAssignableFrom(type))
                .OrderBy(type => type.Name);

        [Test]
        [TestCaseSource(nameof(ConcreteResponseTypes))]
        public void VerifyClone(Type responseType)
        {
            Assert.That(() => ((IResponse)null).Clone(), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new UnsupportedResponse().Clone(), Throws.TypeOf<NotSupportedException>());

            var original = (IResponse)Activator.CreateInstance(responseType);

            var clone = original.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone, Is.TypeOf(responseType).And.Not.SameAs(original));
                Assert.That(original.Original, Is.Null);
                Assert.That(clone.Original, Is.SameAs(original));
                Assert.That(clone.Clone().Original, Is.SameAs(original));
            }
        }

        private sealed class UnsupportedResponse : IResponse
        {
        }
    }
}
