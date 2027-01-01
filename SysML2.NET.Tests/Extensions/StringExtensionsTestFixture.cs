// ------------------------------------------------------------------------------------------------
// <copyright file="StringExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extensions
{
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Extensions;

    [TestFixture]
    public class StringExtensionsTestFixture
    {
        [Test]
        public void VerifyQueryHasBasicNameForm()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That("part_1".QueryHasBasicNameForm(), Is.True);
                Assert.That("_x".QueryHasBasicNameForm(), Is.True);
                Assert.That("if".QueryHasBasicNameForm(), Is.True);
                Assert.That("azAZ_09".QueryHasBasicNameForm(), Is.True);
                Assert.That("1a".QueryHasBasicNameForm(), Is.False);
                Assert.That("a b".QueryHasBasicNameForm(), Is.False);
                Assert.That("part_1\n".QueryHasBasicNameForm(), Is.False);
                Assert.That("é".QueryHasBasicNameForm(), Is.False);
                Assert.That(string.Empty.QueryHasBasicNameForm(), Is.False);
                Assert.That("/:@[`{".Where(character => $"a{character}".QueryHasBasicNameForm()), Is.Empty);
                Assert.That(() => ((string)null).QueryHasBasicNameForm(), Throws.ArgumentNullException);
            }
        }

        [Test]
        public void VerifyQueryIsValidBasicName()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That("part_1".QueryIsValidBasicName(), Is.True);
                Assert.That("if".QueryIsValidBasicName(), Is.False);
                Assert.That("a b".QueryIsValidBasicName(), Is.False);
            }
        }
    }
}
