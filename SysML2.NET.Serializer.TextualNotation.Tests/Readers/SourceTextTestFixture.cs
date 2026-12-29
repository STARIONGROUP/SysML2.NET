// ------------------------------------------------------------------------------------------------
// <copyright file="SourceTextTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;

    [TestFixture]
    public class SourceTextTestFixture
    {
        [Test]
        public void VerifyQueryLineAndColumn()
        {
            Assert.That(() => new SourceText(null), Throws.TypeOf<ArgumentNullException>());

            var empty = new SourceText(string.Empty);

            Assert.That(empty.QueryLineAndColumn(0), Is.EqualTo((1, 1)));

            var source = new SourceText("ab\ncd\r\nef\rgh");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(source.Text, Is.EqualTo("ab\ncd\r\nef\rgh"));
                Assert.That(source.QueryLineAndColumn(0), Is.EqualTo((1, 1)));
                Assert.That(source.QueryLineAndColumn(1), Is.EqualTo((1, 2)));
                Assert.That(source.QueryLineAndColumn(3), Is.EqualTo((2, 1)));
                Assert.That(source.QueryLineAndColumn(7), Is.EqualTo((3, 1)));
                Assert.That(source.QueryLineAndColumn(11), Is.EqualTo((4, 2)));
                Assert.That(source.QueryLineAndColumn(12), Is.EqualTo((4, 3)));
            }
        }
    }
}
