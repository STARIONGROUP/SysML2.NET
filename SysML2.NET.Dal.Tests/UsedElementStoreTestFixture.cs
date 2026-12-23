// ------------------------------------------------------------------------------------------------
// <copyright file="UsedElementStoreTestFixture.cs" company="Starion Group S.A.">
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
    public class UsedElementStoreTestFixture
    {
        private UsedElementStore store;
        private Guid usedCommitId;
        private Guid owner;
        private Package element;

        [SetUp]
        public void SetUp()
        {
            this.store = new UsedElementStore();
            this.usedCommitId = Guid.NewGuid();
            this.owner = Guid.NewGuid();
            this.element = new Package { Id = Guid.NewGuid() };
        }

        [Test]
        public void VerifyConstructor()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new UsedElementStore(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
                Assert.That(this.store.Capacity, Is.Null);
                Assert.That(new UsedElementStore(0).Capacity, Is.EqualTo(0));
            }
        }

        [Test]
        public void VerifyAdd()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => this.store.Add(Guid.Empty, this.element), Throws.TypeOf<ArgumentException>());
                Assert.That(() => this.store.Add(this.usedCommitId, null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(this.store.Count, Is.EqualTo(0));
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.Add(this.usedCommitId, this.element), Is.True);
                Assert.That(this.store.Add(this.usedCommitId, new Package { Id = this.element.Id }), Is.False);
                Assert.That(this.store.Add(Guid.NewGuid(), new Package { Id = this.element.Id }), Is.True);
                Assert.That(this.store.Count, Is.EqualTo(2));
            }

            this.store.TryGetElement(this.usedCommitId, this.element.Id, out var stored);

            Assert.That(stored, Is.SameAs(this.element));
        }

        [Test]
        public void VerifyClear()
        {
            this.store.Clear();

            Assert.That(this.store.Count, Is.EqualTo(0));

            this.store.Add(this.usedCommitId, this.element);
            this.store.Pin(this.owner, this.usedCommitId, [this.element.Id]);

            this.store.Clear();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.Count, Is.EqualTo(0));
                Assert.That(this.store.IsPinned(this.usedCommitId, this.element.Id), Is.False);
            }
        }

        [Test]
        public void VerifyIsPinned()
        {
            Assert.That(this.store.IsPinned(this.usedCommitId, this.element.Id), Is.False);

            this.store.Pin(this.owner, this.usedCommitId, [this.element.Id]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.IsPinned(this.usedCommitId, this.element.Id), Is.True);
                Assert.That(this.store.IsPinned(Guid.NewGuid(), this.element.Id), Is.False);
            }
        }

        [Test]
        public void VerifyPin()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => this.store.Pin(Guid.Empty, this.usedCommitId, []), Throws.TypeOf<ArgumentException>());
                Assert.That(() => this.store.Pin(this.owner, Guid.Empty, []), Throws.TypeOf<ArgumentException>());
                Assert.That(() => this.store.Pin(this.owner, this.usedCommitId, null), Throws.TypeOf<ArgumentNullException>());
            }

            var other = new Package { Id = Guid.NewGuid() };
            var otherOwner = Guid.NewGuid();
            this.store.Add(this.usedCommitId, this.element);
            this.store.Add(this.usedCommitId, other);

            this.store.Pin(this.owner, this.usedCommitId, [this.element.Id]);
            this.store.Pin(this.owner, this.usedCommitId, [other.Id]);
            this.store.Pin(otherOwner, this.usedCommitId, [this.element.Id]);
            this.store.Release(this.owner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.IsPinned(this.usedCommitId, this.element.Id), Is.True);
                Assert.That(this.store.IsPinned(this.usedCommitId, other.Id), Is.False);
            }
        }

        [Test]
        public void VerifyQueryUnpinned()
        {
            Assert.That(this.store.QueryUnpinned(), Has.Count.EqualTo(0));

            var other = new Package { Id = Guid.NewGuid() };
            this.store.Add(this.usedCommitId, this.element);
            this.store.Add(this.usedCommitId, other);
            this.store.Pin(this.owner, this.usedCommitId, [this.element.Id, Guid.NewGuid()]);

            Assert.That(this.store.QueryUnpinned(), Is.EquivalentTo([(this.usedCommitId, other.Id)]));

            this.store.Release(this.owner);

            Assert.That(this.store.QueryUnpinned(), Is.EqualTo([(this.usedCommitId, this.element.Id), (this.usedCommitId, other.Id)]));

            var third = new Package { Id = Guid.NewGuid() };
            this.store.Add(this.usedCommitId, third);
            this.store.Add(this.usedCommitId, new Package { Id = this.element.Id });

            Assert.That(this.store.QueryUnpinned(), Is.EqualTo([(this.usedCommitId, other.Id), (this.usedCommitId, third.Id), (this.usedCommitId, this.element.Id)]));

            this.store.TryGetElement(this.usedCommitId, other.Id, out _);
            this.store.TryGetElement(this.usedCommitId, Guid.NewGuid(), out _);

            Assert.That(this.store.QueryUnpinned(), Is.EqualTo([(this.usedCommitId, third.Id), (this.usedCommitId, this.element.Id), (this.usedCommitId, other.Id)]));
        }

        [Test]
        public void VerifyRelease()
        {
            Assert.That(this.store.Release(this.owner), Is.False);

            this.store.Add(this.usedCommitId, this.element);
            this.store.Pin(this.owner, this.usedCommitId, [this.element.Id]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.Release(this.owner), Is.True);
                Assert.That(this.store.IsPinned(this.usedCommitId, this.element.Id), Is.False);
                Assert.That(this.store.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void VerifyTrim()
        {
            var second = new Package { Id = Guid.NewGuid() };
            var third = new Package { Id = Guid.NewGuid() };
            this.store.Add(this.usedCommitId, this.element);
            this.store.Add(this.usedCommitId, second);

            Assert.That(this.store.Trim(), Has.Count.EqualTo(0));

            this.store = new UsedElementStore(1);
            var otherOwner = Guid.NewGuid();
            this.store.Add(this.usedCommitId, this.element);
            this.store.Add(this.usedCommitId, second);
            this.store.Add(this.usedCommitId, third);
            this.store.Pin(this.owner, this.usedCommitId, [this.element.Id]);
            this.store.Pin(otherOwner, this.usedCommitId, [this.element.Id]);
            this.store.TryGetElement(this.usedCommitId, second.Id, out _);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.Trim(), Is.EqualTo([(this.usedCommitId, third.Id), (this.usedCommitId, second.Id)]));
                Assert.That(this.store.Count, Is.EqualTo(1));
                Assert.That(this.store.TryGetElement(this.usedCommitId, this.element.Id, out _), Is.True);
                Assert.That(this.store.Trim(), Has.Count.EqualTo(0));
            }

            var fourth = new Package { Id = Guid.NewGuid() };
            this.store.Add(this.usedCommitId, fourth);
            this.store.Release(this.owner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.Trim(), Is.EqualTo([(this.usedCommitId, fourth.Id)]));
                Assert.That(this.store.IsPinned(this.usedCommitId, this.element.Id), Is.True);
            }

            var fifth = new Package { Id = Guid.NewGuid() };
            this.store.Add(this.usedCommitId, fifth);
            this.store.Release(otherOwner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.Trim(), Is.EqualTo([(this.usedCommitId, this.element.Id)]));
                Assert.That(this.store.TryGetElement(this.usedCommitId, fifth.Id, out _), Is.True);
                Assert.That(this.store.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void VerifyTryGetElement()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.TryGetElement(this.usedCommitId, this.element.Id, out var missing), Is.False);
                Assert.That(missing, Is.Null);
            }

            this.store.Add(this.usedCommitId, this.element);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.store.TryGetElement(this.usedCommitId, this.element.Id, out var stored), Is.True);
                Assert.That(stored, Is.SameAs(this.element));
                Assert.That(this.store.TryGetElement(Guid.NewGuid(), this.element.Id, out _), Is.False);
            }
        }
    }
}
