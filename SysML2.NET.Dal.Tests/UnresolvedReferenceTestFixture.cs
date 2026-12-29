// ------------------------------------------------------------------------------------------------
// <copyright file="UnresolvedReferenceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal.Tests
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Dal;

    [TestFixture]
    public class UnresolvedReferenceTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var referencing = new Package { Id = Guid.NewGuid() };
            var targetId = Guid.NewGuid();

            Assert.That(() => new UnresolvedReference(null, "type", targetId), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new UnresolvedReference(referencing, null, targetId), Throws.TypeOf<ArgumentNullException>());

            var reference = new UnresolvedReference(referencing, "type", targetId);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(reference.Referencing, Is.SameAs(referencing));
                Assert.That(reference.PropertyName, Is.EqualTo("type"));
                Assert.That(reference.TargetId, Is.EqualTo(targetId));
            }
        }

        [Test]
        public void VerifyEquals()
        {
            var referencing = new Package { Id = Guid.NewGuid() };
            var sameIdentifier = new Package { Id = referencing.Id };
            var targetId = Guid.NewGuid();
            var reference = new UnresolvedReference(referencing, "type", targetId);
            var equal = new UnresolvedReference(referencing, "type", targetId);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(reference.Equals(equal), Is.True);
                Assert.That(reference == equal, Is.True);
                Assert.That(reference != equal, Is.False);
                Assert.That(reference.Equals((object)equal), Is.True);
                Assert.That(reference.GetHashCode(), Is.EqualTo(equal.GetHashCode()));
                Assert.That(reference.Equals(new UnresolvedReference(sameIdentifier, "type", targetId)), Is.False);
                Assert.That(reference.Equals(new UnresolvedReference(referencing, "general", targetId)), Is.False);
                Assert.That(reference.Equals(new UnresolvedReference(referencing, "type", Guid.NewGuid())), Is.False);
                Assert.That(reference != new UnresolvedReference(referencing, "general", targetId), Is.True);
                Assert.That(reference.Equals((object)null), Is.False);
                Assert.That(reference.Equals(default), Is.False);
            }
        }
    }
}
