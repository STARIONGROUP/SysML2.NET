// ------------------------------------------------------------------------------------------------
// <copyright file="ContainmentBatchTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Collections
{
    using System.Threading;

    using Moq;

    using NUnit.Framework;

    using SysML2.NET.Collections;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;

    [TestFixture]
    public class ContainmentBatchTestFixture
    {
        [Test]
        public void VerifyBegin()
        {
            var owner = new Package();
            var first = new OwningMembership();
            var second = new OwningMembership();
            var ownedRelationships = ((IContainedElement)owner).OwnedRelationship;
            ownedRelationships.Add(first);
            ownedRelationships.Add(second);

            var outerBatch = ContainmentBatch.Begin();
            var nestedBatch = ContainmentBatch.Begin();

            ownedRelationships.Remove(first);
            nestedBatch.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(nestedBatch, Is.Not.SameAs(outerBatch));
                Assert.That(ownedRelationships.HasPendingRemovals, Is.True);
                Assert.That(first.OwningRelatedElement, Is.Null);
            }

            outerBatch.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ownedRelationships.HasPendingRemovals, Is.False);
                Assert.That(owner.OwnedRelationship, Is.EqualTo([second]));
                Assert.That(outerBatch.Dispose, Throws.Nothing);
            }

            var pendingOnOtherThread = true;

            using (ContainmentBatch.Begin())
            {
                var otherThread = new Thread(() =>
                {
                    ownedRelationships.Remove(second);
                    pendingOnOtherThread = ownedRelationships.HasPendingRemovals;
                });

                otherThread.Start();
                otherThread.Join();
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pendingOnOtherThread, Is.False);
                Assert.That(owner.OwnedRelationship, Has.Count.EqualTo(0));
            }
        }

        [Test]
        public void VerifyDefer()
        {
            var list = new Mock<ICompactable>();

            Assert.That(ContainmentBatch.Defer(list.Object), Is.False);

            bool deferred;

            using (ContainmentBatch.Begin())
            {
                deferred = ContainmentBatch.Defer(list.Object);
                ContainmentBatch.Defer(list.Object);
                list.Verify(compactable => compactable.Compact(), Times.Never);
            }

            Assert.That(deferred, Is.True);
            list.Verify(compactable => compactable.Compact(), Times.Once);
        }
    }
}
