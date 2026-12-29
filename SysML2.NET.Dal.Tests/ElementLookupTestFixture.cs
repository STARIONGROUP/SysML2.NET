// ------------------------------------------------------------------------------------------------
// <copyright file="ElementLookupTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal.Tests
{
    using System;
    using System.Collections.Concurrent;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Dal;

    [TestFixture]
    public class ElementLookupTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var cache = new ConcurrentDictionary<Guid, Lazy<IElement>>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new ElementLookup(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new ElementLookup(cache, new UsedElementStore(), null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(new ElementLookup(cache).UnresolvedReferences, Has.Count.EqualTo(0));
            }
        }

        [Test]
        public void VerifyTryGetElement()
        {
            var cache = new ConcurrentDictionary<Guid, Lazy<IElement>>();
            var store = new UsedElementStore();
            var firstCommitId = Guid.NewGuid();
            var secondCommitId = Guid.NewGuid();
            var cacheOnlyLookup = new ElementLookup(cache);
            var lookup = new ElementLookup(cache, store, [firstCommitId, secondCommitId]);
            var loaded = new Package { Id = Guid.NewGuid() };
            var used = new Package { Id = Guid.NewGuid() };
            var newerUsed = new Package { Id = used.Id };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(lookup.TryGetElement(loaded.Id, out var missing), Is.False);
                Assert.That(missing, Is.Null);
            }

            cache[loaded.Id] = new Lazy<IElement>(() => loaded);
            store.Add(secondCommitId, newerUsed);
            store.Add(Guid.NewGuid(), new Package { Id = Guid.NewGuid() });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(lookup.TryGetElement(loaded.Id, out var fromCache), Is.True);
                Assert.That(fromCache, Is.SameAs(loaded));
                Assert.That(lookup.ResolvedUsedElements, Has.Count.EqualTo(0));
                Assert.That(lookup.TryGetElement(used.Id, out var fromSecondCommit), Is.True);
                Assert.That(lookup.TryGetElement(used.Id, out _), Is.True);
                Assert.That(lookup.ResolvedUsedElements, Is.EquivalentTo([(secondCommitId, used.Id)]));
                Assert.That(fromSecondCommit, Is.SameAs(newerUsed));
                Assert.That(cacheOnlyLookup.TryGetElement(used.Id, out _), Is.False);
            }

            store.Add(firstCommitId, used);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(lookup.TryGetElement(used.Id, out var fromFirstCommit), Is.True);
                Assert.That(fromFirstCommit, Is.SameAs(used));
            }
        }

        [Test]
        public void VerifyReportUnresolved()
        {
            var lookup = new ElementLookup(new ConcurrentDictionary<Guid, Lazy<IElement>>());
            var referencing = new Package { Id = Guid.NewGuid() };
            var targetId = Guid.NewGuid();

            Assert.That(() => lookup.ReportUnresolved(null, "type", targetId), Throws.TypeOf<ArgumentNullException>());

            lookup.ReportUnresolved(referencing, "type", targetId);
            lookup.ReportUnresolved(referencing, "type", targetId);
            lookup.ReportUnresolved(referencing, "general", targetId);

            Assert.That(lookup.UnresolvedReferences, Is.EqualTo([
                new UnresolvedReference(referencing, "type", targetId),
                new UnresolvedReference(referencing, "general", targetId)
            ]));
        }
    }
}
