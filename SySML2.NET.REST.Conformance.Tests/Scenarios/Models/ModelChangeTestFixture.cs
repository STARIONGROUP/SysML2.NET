// ------------------------------------------------------------------------------------------------
// <copyright file="ModelChangeTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Common;
    using SysML2.NET.Core.DTO.Kernel.Packages;

    [TestFixture]
    public class ModelChangeTestFixture
    {
        private Package kept;

        private Package original;

        private Package updated;

        private Package deleted;

        private Package created;

        [SetUp]
        public void SetUp()
        {
            this.kept = new Package { Id = Guid.NewGuid(), DeclaredName = "Kept" };
            this.original = new Package { Id = Guid.NewGuid(), DeclaredName = "Original" };
            this.updated = new Package { Id = this.original.Id, DeclaredName = "Updated" };
            this.deleted = new Package { Id = Guid.NewGuid(), DeclaredName = "Deleted" };
            this.created = new Package { Id = Guid.NewGuid(), DeclaredName = "Created" };
        }

        [Test]
        public void VerifyModelChange()
        {
            Assert.That(() => new ModelChange("x", null, []), Throws.ArgumentNullException);
            Assert.That(() => new ModelChange("x", [], null), Throws.ArgumentNullException);

            var change = new ModelChange("change", [this.kept, this.original, this.deleted], [this.kept, this.updated, this.created]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(change.Description, Is.EqualTo("change"));
                Assert.That(change.Changed, Is.EqualTo((Package[])[this.updated, this.created]));
                Assert.That(change.DeletedIds, Is.EqualTo((Guid[])[this.deleted.Id]));
                Assert.That(change.SentIds, Is.EquivalentTo((Guid[])[this.updated.Id, this.created.Id, this.deleted.Id]));
                Assert.That(change.ConsequenceIds, Is.Empty);
            }

            var partial = new ModelChange("change", change.Previous, change.Model, [this.deleted.Id, this.kept.Id]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(partial.SentIds, Is.EqualTo((Guid[])[this.deleted.Id]), "an element that does not differ is not sent");
                Assert.That(partial.SentElements, Is.Empty);
                Assert.That(partial.SentDeletedIds, Is.EqualTo((Guid[])[this.deleted.Id]));
                Assert.That(partial.ConsequenceIds, Is.EquivalentTo((Guid[])[this.updated.Id, this.created.Id]));
            }
        }

        [Test]
        public void VerifyDescribe()
        {
            var change = new ModelChange("change", [this.kept, this.original, this.deleted], [this.kept, this.updated, this.created]);

            Assert.That(change.Describe(), Is.EqualTo((string[])[$"UPDATED {this.updated.Id}", $"CREATED {this.created.Id}", $"DELETED {this.deleted.Id}"]));
            Assert.That(new ModelChange("none", [this.kept], [this.kept]).Describe(), Is.Empty);
            Assert.That(ModelChange.Describe(this.kept.Id, false, false), Is.EqualTo($"NEITHER {this.kept.Id}"));
        }

        [Test]
        public void VerifyToCommitRequest()
        {
            var request = new ModelChange("change", [this.original, this.deleted], [this.updated]).ToCommitRequest();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(request.Description, Is.EqualTo("change"));
                Assert.That(request.Change.Select(version => version.Identity.Id), Is.EqualTo((Guid[])[this.updated.Id, this.deleted.Id]));
                Assert.That(request.Change.Select(version => version.Payload), Is.EqualTo((IDataRequest[])[this.updated, null]));
            }

            var partial = new ModelChange("change", [this.original, this.deleted], [this.updated], [this.deleted.Id]).ToCommitRequest();

            Assert.That(partial.Change.Select(version => version.Identity.Id), Is.EqualTo((Guid[])[this.deleted.Id]));
        }
    }
}
