// ------------------------------------------------------------------------------------------------
// <copyright file="CommitCloneExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Tests.PSM.DTO
{
    using System;

    using NUnit.Framework;

    using SysML2.NET.Extensions.PSM.DTO;
    using SysML2.NET.PSM.DTO;

    [TestFixture]
    public class CommitCloneExtensionsTestFixture
    {
        [Test]
        public void VerifyClone()
        {
            Assert.That(() => ((Commit)null).Clone(), Throws.TypeOf<ArgumentNullException>());

            var commit = new Commit { Alias = null, PreviousCommit = null };

            var clone = commit.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Alias, Is.Null);
                Assert.That(clone.PreviousCommit, Is.Null);
            }

            var previousCommit = Guid.NewGuid();

            commit.Id = Guid.NewGuid();
            commit.Created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            commit.OwningProject = Guid.NewGuid();
            commit.PreviousCommit = [previousCommit];

            clone = commit.Clone();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Id, Is.EqualTo(commit.Id));
                Assert.That(clone.Created, Is.EqualTo(commit.Created));
                Assert.That(clone.OwningProject, Is.EqualTo(commit.OwningProject));
                Assert.That(clone.PreviousCommit, Is.Not.SameAs(commit.PreviousCommit));
                Assert.That(clone.PreviousCommit, Is.EqualTo([previousCommit]));
                Assert.That(commit.Original, Is.Null);
                Assert.That(clone.Original, Is.SameAs(commit));
                Assert.That(clone.Clone().Original, Is.SameAs(commit));
            }

            clone.PreviousCommit.Add(Guid.NewGuid());

            Assert.That(commit.PreviousCommit, Has.Count.EqualTo(1));
        }
    }
}
