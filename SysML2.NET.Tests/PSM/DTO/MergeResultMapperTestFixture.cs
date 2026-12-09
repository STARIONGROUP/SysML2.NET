// ------------------------------------------------------------------------------------------------
// <copyright file="MergeResultMapperTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.PSM.DTO
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Exceptions;
    using SysML2.NET.PIM.DTO;
    using SysML2.NET.PSM.DTO;

    using Commit = SysML2.NET.PSM.DTO.Commit;
    using DataIdentity = SysML2.NET.PSM.DTO.DataIdentity;

    [TestFixture]
    public class MergeResultMapperTestFixture
    {
        [Test]
        public void VerifyToPsm()
        {
            var mergeCommit = new PIM.DTO.Commit
            {
                Id = Guid.NewGuid(),
                Created = new DateTime(1976, 8, 20, 0, 0, 0, DateTimeKind.Utc),
                OwningProject = Guid.NewGuid(),
                PreviousCommits = [Guid.NewGuid()]
            };

            var firstIdentity = new PIM.DTO.DataIdentity { Id = Guid.NewGuid(), Name = "the first identity" };
            var secondIdentity = new PIM.DTO.DataIdentity { Id = Guid.NewGuid(), Name = "the second identity" };
            PIM.DTO.Commit[] commits = [mergeCommit];
            PIM.DTO.DataIdentity[] identities = [firstIdentity, secondIdentity];
            var mergeRecord = new PIM.DTO.MergeResult { MergeCommit = mergeCommit.Id };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(MergeResultMapper.ToPsm(null, commits, identities), Is.Null);
                Assert.That(() => MergeResultMapper.ToPsm(new MergeResult(), commits, identities), Throws.TypeOf<IncompleteModelException>());
                Assert.That(() => MergeResultMapper.ToPsm(mergeRecord, null, identities), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => MergeResultMapper.ToPsm(mergeRecord, commits, null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => MergeResultMapper.ToPsm(mergeRecord, [], identities), Throws.TypeOf<ArgumentException>());
                Assert.That(() => MergeResultMapper.ToPsm(new MergeResult { Conflict = [firstIdentity.Id] }, commits, [secondIdentity]), Throws.TypeOf<ArgumentException>());
                Assert.That(() => MergeResultMapper.ToPsm(new MergeResult { Conflict = [firstIdentity.Id] }, commits, [firstIdentity, firstIdentity]), Throws.TypeOf<ArgumentException>());
            }

            var merged = MergeResultMapper.ToPsm(mergeRecord, commits, identities);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(merged.Kind, Is.EqualTo(MergeOutcomeKind.Merged));
                Assert.That(merged.IsMerged, Is.True);
                Assert.That(merged.TryGetMergeCommit(out var commit), Is.True);
                Assert.That(merged.TryGetConflict(out var noConflict), Is.False);
                Assert.That(commit.Id, Is.EqualTo(mergeCommit.Id));
                Assert.That(commit.Created, Is.EqualTo(mergeCommit.Created));
                Assert.That(commit.OwningProject, Is.EqualTo(mergeCommit.OwningProject));
                Assert.That(commit.PreviousCommit, Is.EqualTo(mergeCommit.PreviousCommits));
                Assert.That(noConflict, Is.Empty);
            }

            var conflicted = MergeResultMapper.ToPsm(new PIM.DTO.MergeResult { Conflict = [firstIdentity.Id, secondIdentity.Id] }, commits, identities);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(conflicted.Kind, Is.EqualTo(MergeOutcomeKind.Conflicted));
                Assert.That(conflicted.IsMerged, Is.False);
                Assert.That(conflicted.TryGetMergeCommit(out var absentCommit), Is.False);
                Assert.That(absentCommit, Is.Null);
                Assert.That(conflicted.TryGetConflict(out var conflict), Is.True);
                Assert.That(conflict, Has.Count.EqualTo(2));
                Assert.That(conflict[0].Id, Is.EqualTo(firstIdentity.Id));
                Assert.That(conflict[0].Name, Is.EqualTo(firstIdentity.Name));
                Assert.That(conflict[1].Id, Is.EqualTo(secondIdentity.Id));
            }

            var both = MergeResultMapper.ToPsm(new PIM.DTO.MergeResult { MergeCommit = mergeCommit.Id, Conflict = [firstIdentity.Id] }, commits, identities);

            Assert.That(both.Kind, Is.EqualTo(MergeOutcomeKind.Conflicted));
        }

        [Test]
        public void VerifyToPim()
        {
            Assert.That(MergeResultMapper.ToPim(null), Is.Null);

            var mergeCommit = Guid.NewGuid();
            var merged = MergeResultMapper.ToPim(MergeOutcome.Merged(new Commit { Id = mergeCommit }));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(merged.MergeCommit, Is.EqualTo(mergeCommit));
                Assert.That(merged.Conflict, Has.Count.EqualTo(0));
            }

            var identity = Guid.NewGuid();
            var conflicted = MergeResultMapper.ToPim(MergeOutcome.Conflicted([new DataIdentity { Id = identity }]));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(conflicted.MergeCommit, Is.Null);
                Assert.That(conflicted.Conflict, Is.EqualTo([identity]));
            }
        }

        [Test]
        public void VerifyRoundTrip()
        {
            var mergeCommit = new PIM.DTO.Commit { Id = Guid.NewGuid() };
            PIM.DTO.Commit[] commits = [mergeCommit];
            PIM.DTO.DataIdentity[] identities = [new() { Id = Guid.NewGuid() }, new() { Id = Guid.NewGuid() }];
            var merged = new PIM.DTO.MergeResult { MergeCommit = mergeCommit.Id };
            var conflicted = new PIM.DTO.MergeResult { Conflict = [identities[0].Id, identities[1].Id] };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(MergeResultMapper.ToPim(MergeResultMapper.ToPsm(merged, commits, identities)).MergeCommit, Is.EqualTo(merged.MergeCommit));
                Assert.That(MergeResultMapper.ToPim(MergeResultMapper.ToPsm(merged, commits, identities)).Conflict, Has.Count.EqualTo(0));
                Assert.That(MergeResultMapper.ToPim(MergeResultMapper.ToPsm(conflicted, commits, identities)).Conflict, Is.EqualTo(conflicted.Conflict));
                Assert.That(MergeResultMapper.ToPim(MergeResultMapper.ToPsm(conflicted, commits, identities)).MergeCommit, Is.Null);
            }
        }
    }
}
