// ------------------------------------------------------------------------------------------------
// <copyright file="DerivationGuardTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extensions
{
    using System;
    using System.Threading;

    using NUnit.Framework;

    using SysML2.NET.Extensions;

    [TestFixture]
    public class DerivationGuardTestFixture
    {
        [Test]
        public void VerifyEnter()
        {
            var subject = new object();
            var argument = new object();

            using (var activation = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), subject, argument, "first"))
            {
                using (var reentrantActivation = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), subject, argument, "first"))
                {
                    Assert.That(reentrantActivation.IsReentrant, Is.True);
                }

                using var activationAfterReentry = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), subject, argument, "first");
                using var otherArgument = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), subject, null, "first");
                using var otherDerivation = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), subject, argument, "second");

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(activation.IsReentrant, Is.False);
                    Assert.That(activationAfterReentry.IsReentrant, Is.True);
                    Assert.That(otherArgument.IsReentrant, Is.False);
                    Assert.That(otherDerivation.IsReentrant, Is.False);
                }
            }

            using var laterActivation = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), subject, argument, "first");
            using var redefinedDerivation = DerivationGuard.Enter(typeof(DerivationGuard), subject, argument, "first");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(laterActivation.IsReentrant, Is.False);
                Assert.That(redefinedDerivation.IsReentrant, Is.False);
            }
        }

        [Test]
        public void VerifyContinueOnNewStack()
        {
            var subject = new object();
            var callerThread = Thread.CurrentThread;

            using var scope = InheritanceScope.Begin();
            using var activation = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), subject, derivation: "derivation");
            var initialReentryCount = DerivationGuard.ReentryCount;

            var (thread, continuedScope, isReentrant) = DerivationGuard.ContinueOnNewStack(subject, static state =>
            {
                using var continuedActivation = DerivationGuard.Enter(typeof(DerivationGuardTestFixture), state, derivation: "derivation");

                return (Thread.CurrentThread, InheritanceScope.Current, continuedActivation.IsReentrant);
            });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(thread, Is.Not.SameAs(callerThread));
                Assert.That(continuedScope, Is.SameAs(scope));
                Assert.That(isReentrant, Is.True);
                Assert.That(DerivationGuard.ReentryCount, Is.EqualTo(initialReentryCount + 1));
            }

            Assert.That(() => DerivationGuard.ContinueOnNewStack<object, bool>(subject, static _ => throw new InvalidOperationException("failure")),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo("failure"));
        }
    }
}
