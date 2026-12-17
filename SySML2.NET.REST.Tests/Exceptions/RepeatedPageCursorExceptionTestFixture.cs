// ------------------------------------------------------------------------------------------------
// <copyright file="RepeatedPageCursorExceptionTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Tests.Exceptions
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.REST.Exceptions;

    [TestFixture]
    public class RepeatedPageCursorExceptionTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var exception = new RepeatedPageCursorException();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(exception, Is.InstanceOf<InvalidOperationException>());
                Assert.That(exception.InnerException, Is.Null);
            }

            exception = new RepeatedPageCursorException("the message");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(exception.Message, Is.EqualTo("the message"));
                Assert.That(exception.InnerException, Is.Null);
            }

            var innerException = new InvalidOperationException();

            exception = new RepeatedPageCursorException("the message", innerException);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(exception.Message, Is.EqualTo("the message"));
                Assert.That(exception.InnerException, Is.SameAs(innerException));
            }
        }
    }
}
