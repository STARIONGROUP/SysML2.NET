// ------------------------------------------------------------------------------------------------
// <copyright file="AssemblerTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal.Tests
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using Microsoft.Extensions.Logging;

    using Moq;

    using NUnit.Framework;

	using SysML2.NET.Dal;

	/// <summary>
	/// Suite of tests for the <see cref="Assembler"/> class
	/// </summary>
	[TestFixture]
	public class AssemblerTestFixture
	{
		private Assembler assembler;

        private Lazy<Core.POCO.Root.Elements.IElement> lazyPoco;

        [SetUp]
		public void Setup()
		{
			this.assembler = new Assembler();
		}

        [Test]
        public void VerifySynchronize()
        {
            Assert.That(() => this.assembler.Synchronize((IEnumerable<Core.DTO.Root.Elements.IElement>)null), Throws.TypeOf<ArgumentNullException>());

            Assert.That(() => this.assembler.Synchronize(Array.Empty<Core.DTO.Root.Elements.IElement>()), Throws.Nothing);

            Assert.That(this.assembler.Cache, Has.Count.EqualTo(0));

            var dtos = new List<Core.DTO.Root.Elements.IElement>();

            var packageDto = new SysML2.NET.Core.DTO.Kernel.Packages.Package
            {
                Id = Guid.Parse("86082bb1-ac56-4080-9b04-2804be48cacb"),
                DeclaredName = "a package",
                ElementId = "86082bb1-ac56-4080-9b04-2804be48cacb",
            };

            var featureDto = new SysML2.NET.Core.DTO.Core.Features.Feature
            {
                Id = Guid.Parse("e1e89f3a-5863-4f7a-b9c5-5779d73630dd"),
                DeclaredName = "some feature",
                DeclaredShortName = "sf",
                ElementId = "e1e89f3a-5863-4f7a-b9c5-5779d73630dd"
            };

            var membershipDto = new Core.DTO.Root.Namespaces.Membership
            {
                Id = Guid.Parse("215054ad-eb1d-45f6-8537-d43a3470e73c"),
                OwnedRelatedElement = new List<Guid> { packageDto.Id },
                OwningRelatedElement =  featureDto.Id ,
            };
            
            dtos.Add(packageDto);
            dtos.Add(featureDto);
            dtos.Add(membershipDto);

            this.assembler.Synchronize(dtos);

            Core.POCO.Core.Features.Feature featurePoco = null;
            Core.POCO.Root.Namespaces.Membership membershipPoco = null;

            if (this.assembler.Cache.TryGetValue(featureDto.Id, out this.lazyPoco))
            {
                featurePoco = (Core.POCO.Core.Features.Feature)this.lazyPoco.Value;
            }

            Assert.That(featurePoco.Id, Is.EqualTo(featureDto.Id));
            Assert.That(featurePoco.DeclaredName, Is.EqualTo(featureDto.DeclaredName));
            Assert.That(featurePoco.DeclaredShortName, Is.EqualTo(featureDto.DeclaredShortName));

            if (this.assembler.Cache.TryGetValue(membershipDto.Id, out this.lazyPoco))
            {
                membershipPoco = (Core.POCO.Root.Namespaces.Membership)this.lazyPoco.Value;
            }

            Assert.That(membershipPoco.OwningRelatedElement, Is.EqualTo(featurePoco));
            
            Core.POCO.Root.Elements.IRelationship relation = membershipPoco;

            Assert.That(membershipPoco.MemberElement, Is.Null);
            
            relation.Target = [featurePoco, membershipPoco];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(membershipPoco.MemberElement, Is.EqualTo(featurePoco));
                Assert.That(relation.Target, Is.EquivalentTo([featurePoco]));
            }
            
            dtos.Clear();
            
            featureDto.DeclaredName = "some updated feature";

            dtos.Add(featureDto);

            this.assembler.Synchronize(dtos);
            
            if (this.assembler.Cache.TryGetValue(featureDto.Id, out this.lazyPoco))
            {
                featurePoco = (Core.POCO.Core.Features.Feature)this.lazyPoco.Value;
            }
            
            Assert.That(featurePoco.DeclaredName, Is.EqualTo("some updated feature"));
        }

        [Test]
        public void Synchronize_WithDuplicateIdentifiers_KeepsTheFirstDto()
        {
            var identifier = Guid.Parse("4a2e6c2e-3d6b-4a1f-9a6f-7f0d1a2b3c4d");

            var packageDto = new Core.DTO.Kernel.Packages.Package
            {
                Id = identifier,
                DeclaredName = "the first package",
                ElementId = identifier.ToString()
            };

            var duplicateDto = new Core.DTO.Kernel.Packages.Package
            {
                Id = identifier,
                DeclaredName = "the duplicate package",
                ElementId = identifier.ToString()
            };

            Assert.That(() => this.assembler.Synchronize([packageDto, duplicateDto]), Throws.Nothing);

            Core.POCO.Kernel.Packages.Package packagePoco = null;

            if (this.assembler.Cache.TryGetValue(identifier, out this.lazyPoco))
            {
                packagePoco = (Core.POCO.Kernel.Packages.Package)this.lazyPoco.Value;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(1));
                Assert.That(packagePoco.DeclaredName, Is.EqualTo("the first package"));
            }
        }

        [Test]
        public void Synchronize_WithMissingOrEmptyVersions_ValidatesTheInput()
        {
            Assert.That(() => this.assembler.Synchronize((IEnumerable<PIM.DTO.DataVersion>)null), Throws.TypeOf<ArgumentNullException>());
            this.assembler.Synchronize(Array.Empty<PIM.DTO.DataVersion>());
            Assert.That(this.assembler.Cache, Is.Empty);
        }

        [Test]
        public void Synchronize_WithVersionedPayloads_UpdatesAndDeletesElements()
        {
            var id = Guid.NewGuid();
            var version = new PIM.DTO.DataVersion { Identity = new PIM.DTO.DataIdentity { Id = id } };
            version.Payload = new Core.DTO.Kernel.Packages.Package { Id = id, ElementId = id.ToString(), DeclaredName = "initial" };
            this.assembler.Synchronize([version]);
            var original = (Core.POCO.Kernel.Packages.Package)this.assembler.Cache[id].Value;
            Assert.That(original.DeclaredName, Is.EqualTo("initial"));

            version.Payload = new Core.DTO.Kernel.Packages.Package { Id = id, ElementId = id.ToString(), DeclaredName = "updated" };
            this.assembler.Synchronize([version]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache[id].Value, Is.SameAs(original));
                Assert.That(original.DeclaredName, Is.EqualTo("updated"));
            }

            version.Payload = null;
            this.assembler.Synchronize([version]);
            Assert.That(this.assembler.Cache, Is.Empty);
        }

        [Test]
        public void Synchronize_WithInvalidVersions_RejectsTheBatchBeforeMutation()
        {
            var id = Guid.NewGuid();
            var identity = new PIM.DTO.DataIdentity { Id = id };
            var valid = new PIM.DTO.DataVersion
            {
                Identity = identity,
                Payload = new Core.DTO.Kernel.Packages.Package { Id = id, ElementId = id.ToString() }
            };
            PIM.DTO.DataVersion[] invalidVersions =
            [
                null,
                new(),
                new() { Identity = new PIM.DTO.DataIdentity() },
                new() { Identity = new PIM.DTO.DataIdentity { Id = Guid.NewGuid() }, Payload = valid.Payload },
                new() { Identity = identity }
            ];

            foreach (var invalid in invalidVersions)
            {
                Assert.That(() => this.assembler.Synchronize([valid, invalid]), Throws.TypeOf<ArgumentException>());
                Assert.That(this.assembler.Cache, Is.Empty);
            }

            var unsupportedId = Guid.NewGuid();
            var unsupported = new PIM.DTO.DataVersion
            {
                Identity = new PIM.DTO.DataIdentity { Id = unsupportedId },
                Payload = new PIM.DTO.ExternalData { Id = unsupportedId }
            };
            Assert.That(() => this.assembler.Synchronize([valid, unsupported]), Throws.TypeOf<NotSupportedException>());
            Assert.That(this.assembler.Cache, Is.Empty);
        }

        [Test]
        public void Synchronize_WithFailureAfterValidation_DistinguishesInterruptedAssemblyFromRejection()
        {
            var id = Guid.NewGuid();
            var failure = new NotSupportedException("Cannot materialize the cached element.");
            this.assembler.Cache[id] = new Lazy<Core.POCO.Root.Elements.IElement>(() => throw failure);
            var deletion = new PIM.DTO.DataVersion { Identity = new PIM.DTO.DataIdentity { Id = id } };

            Assert.That(() => this.assembler.Synchronize([deletion]), Throws.TypeOf<InvalidOperationException>().With.InnerException.SameAs(failure));
            Assert.That(this.assembler.Cache.ContainsKey(id), Is.False);
        }

        [Test]
        public void Synchronize_WithDetachedAndDeletedElements_RemovesOnlyTheDeletedOnes()
        {
            var ownerId = Guid.Parse("1b7c1f14-9a2e-4c8d-8f3b-2c6e0d5a4b91");
            var membershipId = Guid.Parse("2c8d2f25-8b3f-4d9e-9a4c-3d7f1e6b5c02");
            var packageId = Guid.Parse("3d9e3f36-7c4a-4eaf-8b5d-4e802f7c6d13");

            var ownerDto = new Core.DTO.Kernel.Packages.Package
            {
                Id = ownerId,
                DeclaredName = "the owner",
                ElementId = ownerId.ToString(),
                OwnedRelationship = [membershipId]
            };

            var membershipDto = new Core.DTO.Root.Namespaces.OwningMembership
            {
                Id = membershipId,
                OwnedRelatedElement = [packageId],
                OwningRelatedElement = ownerId
            };

            var packageDto = new Core.DTO.Kernel.Packages.Package
            {
                Id = packageId,
                DeclaredName = "the owned package",
                ElementId = packageId.ToString(),
                OwningRelationship = membershipId
            };

            this.assembler.Synchronize([ownerDto, membershipDto, packageDto]);

            Core.POCO.Kernel.Packages.Package ownerPoco = null;

            if (this.assembler.Cache.TryGetValue(ownerId, out this.lazyPoco))
            {
                ownerPoco = (Core.POCO.Kernel.Packages.Package)this.lazyPoco.Value;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(3));
                Assert.That(ownerPoco.OwnedRelationship, Has.Count.EqualTo(1));
            }

            var membershipPoco = (Core.POCO.Root.Namespaces.OwningMembership)this.assembler.Cache[membershipId].Value;
            var packagePoco = this.assembler.Cache[packageId].Value;

            Assert.That(() => this.assembler.Synchronize([], null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => this.assembler.Synchronize([ownerDto], [ownerId]), Throws.TypeOf<ArgumentException>());

            ownerDto.OwnedRelationship = [];
            membershipDto.OwningRelatedElement = null;

            this.assembler.Synchronize([ownerDto, membershipDto]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ownerPoco.OwnedRelationship, Has.Count.EqualTo(0));
                Assert.That(membershipPoco.OwningRelatedElement, Is.Null);
                Assert.That(this.assembler.Cache[membershipId].Value, Is.SameAs(membershipPoco));
                Assert.That(membershipPoco.OwnedRelatedElement, Is.EqualTo([packagePoco]));
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(3));
            }

            packageDto.OwningRelationship = null;

            this.assembler.Synchronize([packageDto], [membershipId]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Cache.ContainsKey(membershipId), Is.False);
                Assert.That(packagePoco.OwningRelationship, Is.Null);
                Assert.That(this.assembler.Cache[packageId].Value, Is.SameAs(packagePoco));
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(2));
            }

            Assert.That(() => this.assembler.Synchronize([], [membershipId]), Throws.Nothing);

            this.assembler.Synchronize([], [ownerId, packageId]);

            Assert.That(this.assembler.Cache, Has.Count.EqualTo(0));
        }

        [Test]
        public void Synchronize_WithDeletedOwnedElement_DetachesItFromItsSurvivingOwner()
        {
            var ownerDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var membershipDto = new Core.DTO.Root.Namespaces.OwningMembership { Id = Guid.NewGuid(), OwningRelatedElement = ownerDto.Id };
            var memberDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid(), OwningRelationship = membershipDto.Id };
            membershipDto.OwnedRelatedElement = [memberDto.Id];
            ownerDto.OwnedRelationship = [membershipDto.Id];

            this.assembler.Synchronize([ownerDto, membershipDto, memberDto]);

            var ownerPoco = this.assembler.Cache[ownerDto.Id].Value;
            var membershipPoco = (Core.POCO.Root.Namespaces.OwningMembership)this.assembler.Cache[membershipDto.Id].Value;

            this.assembler.Synchronize([], [memberDto.Id]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(membershipPoco.OwnedRelatedElement, Has.Count.EqualTo(0));
                Assert.That(ownerPoco.OwnedRelationship, Is.EqualTo([membershipPoco]));
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(2));
            }

            this.assembler.Synchronize([], [membershipDto.Id]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ownerPoco.OwnedRelationship, Has.Count.EqualTo(0));
                Assert.That(this.assembler.Cache.ContainsKey(ownerDto.Id), Is.True);
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void Synchronize_WithReorderedAndMovedOwnedRelationships_KeepsThePocoInstances()
        {
            var firstOwnerDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var secondOwnerDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var membershipDtos = new List<Core.DTO.Root.Namespaces.OwningMembership>();
            var memberDtos = new List<Core.DTO.Kernel.Packages.Package>();

            for (var memberIndex = 0; memberIndex < 3; memberIndex++)
            {
                var membershipDto = new Core.DTO.Root.Namespaces.OwningMembership { Id = Guid.NewGuid(), OwningRelatedElement = firstOwnerDto.Id };
                var memberDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid(), OwningRelationship = membershipDto.Id };
                membershipDto.OwnedRelatedElement = [memberDto.Id];
                membershipDtos.Add(membershipDto);
                memberDtos.Add(memberDto);
            }

            firstOwnerDto.OwnedRelationship = [..membershipDtos.Select(membershipDto => membershipDto.Id)];

            this.assembler.Synchronize([firstOwnerDto, secondOwnerDto, ..membershipDtos, ..memberDtos]);

            var firstOwner = (Core.POCO.Kernel.Packages.Package)this.assembler.Cache[firstOwnerDto.Id].Value;
            var secondOwner = (Core.POCO.Kernel.Packages.Package)this.assembler.Cache[secondOwnerDto.Id].Value;
            var memberships = membershipDtos.Select(membershipDto => this.assembler.Cache[membershipDto.Id].Value).ToList();
            var secondMember = this.assembler.Cache[memberDtos[1].Id].Value;

            Assert.That(firstOwner.OwnedRelationship, Is.EqualTo(memberships));

            firstOwnerDto.OwnedRelationship = [membershipDtos[2].Id, membershipDtos[0].Id, membershipDtos[1].Id];

            this.assembler.Synchronize([firstOwnerDto]);

            Assert.That(firstOwner.OwnedRelationship, Is.EqualTo([memberships[2], memberships[0], memberships[1]]));

            firstOwnerDto.OwnedRelationship = [membershipDtos[2].Id, membershipDtos[0].Id];
            secondOwnerDto.OwnedRelationship = [membershipDtos[1].Id];
            membershipDtos[1].OwningRelatedElement = secondOwnerDto.Id;

            this.assembler.Synchronize([firstOwnerDto, secondOwnerDto, membershipDtos[1]]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstOwner.OwnedRelationship, Is.EqualTo([memberships[2], memberships[0]]));
                Assert.That(secondOwner.OwnedRelationship, Is.EqualTo([memberships[1]]));
                Assert.That(this.assembler.Cache[membershipDtos[1].Id].Value, Is.SameAs(memberships[1]));
                Assert.That(this.assembler.Cache[memberDtos[1].Id].Value, Is.SameAs(secondMember));
                Assert.That(secondOwner.ownedMember, Is.EqualTo([secondMember]));
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(8));
            }

            membershipDtos[0].OwningRelatedElement = secondOwnerDto.Id;

            this.assembler.Synchronize([membershipDtos[0]]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstOwner.OwnedRelationship, Is.EqualTo([memberships[2]]));
                Assert.That(secondOwner.OwnedRelationship, Is.EqualTo([memberships[1], memberships[0]]));
            }

            secondOwnerDto.OwnedRelationship = [membershipDtos[0].Id];

            this.assembler.Synchronize([secondOwnerDto]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(secondOwner.OwnedRelationship, Is.EqualTo([memberships[0]]));
                Assert.That(((Core.POCO.Root.Elements.IRelationship)memberships[1]).OwningRelatedElement, Is.Null);
                Assert.That(this.assembler.Cache[membershipDtos[1].Id].Value, Is.SameAs(memberships[1]));
                Assert.That(this.assembler.Cache[memberDtos[1].Id].Value, Is.SameAs(secondMember));
                Assert.That(this.assembler.Cache, Has.Count.EqualTo(8));
            }
        }

        [Test]
        public void Synchronize_WithGrowingDtoSequence_DoesNotRescanTheSequencePerElement()
        {
            var smallModel = new EnumerationCountingElements(64);
            var largeModel = new EnumerationCountingElements(1024);

            var smallAssembler = new Assembler();
            var largeAssembler = new Assembler();

            smallAssembler.Synchronize(smallModel);
            largeAssembler.Synchronize(largeModel);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(smallAssembler.Cache, Has.Count.EqualTo(smallModel.Count));
                Assert.That(largeAssembler.Cache, Has.Count.EqualTo(largeModel.Count));
                Assert.That(smallModel.EnumerationCount, Is.LessThanOrEqualTo(4));
                Assert.That(largeModel.EnumerationCount, Is.EqualTo(smallModel.EnumerationCount));
            }
        }

        [Test]
        public void Synchronize_WithMissingTargets_ReportsThemInDtoOrder()
        {
            var firstClientDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var secondClientDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var firstMissingId = Guid.NewGuid();
            var secondMissingId = Guid.NewGuid();
            var dependencyDto = new Core.DTO.Root.Dependencies.Dependency
            {
                Id = Guid.NewGuid(),
                Client = [firstClientDto.Id, firstMissingId, secondClientDto.Id, secondMissingId]
            };

            this.assembler.Synchronize([firstClientDto, secondClientDto]);

            Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));

            this.assembler.Synchronize([dependencyDto]);

            var dependency = (Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[dependencyDto.Id].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([
                    new UnresolvedReference(dependency, "client", firstMissingId),
                    new UnresolvedReference(dependency, "client", secondMissingId)
                ]));
                Assert.That(dependency.Client, Is.EqualTo([this.assembler.Cache[firstClientDto.Id].Value, this.assembler.Cache[secondClientDto.Id].Value]));
                Assert.That(dependency.ToDto().Client, Is.EqualTo([firstClientDto.Id, secondClientDto.Id]));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
            }
        }

        [Test]
        public void Synchronize_WithUpdatedOrDeletedElements_RemovesStaleUnresolvedReferences()
        {
            var clientDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var missingId = Guid.NewGuid();
            var updatedDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Client = [missingId] };
            var deletedDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Client = [missingId] };

            this.assembler.Synchronize([clientDto, updatedDto, deletedDto]);

            Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(2));

            updatedDto.Client = [clientDto.Id];

            this.assembler.Synchronize([updatedDto]);

            var deleted = this.assembler.Cache[deletedDto.Id].Value;

            Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(deleted, "client", missingId)]));

            this.assembler.Synchronize([], [deletedDto.Id]);

            Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
        }

        [Test]
        public void Synchronize_WithLaterTargets_RelinksEveryWaitingPocoInDtoOrder()
        {
            var firstClientDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var secondClientDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var lateTargetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var neverArrivingId = Guid.NewGuid();
            var partialDto = new Core.DTO.Root.Dependencies.Dependency
            {
                Id = Guid.NewGuid(),
                Client = [firstClientDto.Id, lateTargetDto.Id, secondClientDto.Id],
                Supplier = [neverArrivingId]
            };
            var completedDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [lateTargetDto.Id] };

            this.assembler.Synchronize([firstClientDto, secondClientDto, partialDto, completedDto]);

            var partial = (Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[partialDto.Id].Value;
            var completed = (Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[completedDto.Id].Value;
            var firstClient = this.assembler.Cache[firstClientDto.Id].Value;
            var secondClient = this.assembler.Cache[secondClientDto.Id].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(partial.Client, Is.EqualTo([firstClient, secondClient]));
                Assert.That(completed.Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(3));
            }

            this.assembler.Synchronize([lateTargetDto]);

            var lateTarget = this.assembler.Cache[lateTargetDto.Id].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(partial.Client, Is.EqualTo([firstClient, lateTarget, secondClient]));
                Assert.That(completed.Supplier, Is.EqualTo([lateTarget]));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(partial, "supplier", neverArrivingId)]));
            }
        }

        [Test]
        public void VerifySynchronizeUsed()
        {
            var usedCommitId = Guid.NewGuid();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => this.assembler.SynchronizeUsed(Guid.Empty, []), Throws.TypeOf<ArgumentException>());
                Assert.That(() => this.assembler.SynchronizeUsed(usedCommitId, null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(this.assembler.SynchronizeUsed(usedCommitId, []), Has.Count.EqualTo(0));
            }

            var massValueDto = new Core.DTO.Kernel.DataTypes.DataType { Id = Guid.NewGuid(), DeclaredName = "MassValue" };
            var lengthValueDto = new Core.DTO.Kernel.DataTypes.DataType { Id = Guid.NewGuid(), DeclaredName = "LengthValue" };
            var usedSupertypeId = Guid.NewGuid();
            var usedDependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [usedSupertypeId] };
            var massFeatureDto = new Core.DTO.Core.Features.Feature { Id = Guid.NewGuid() };
            var weightFeatureDto = new Core.DTO.Core.Features.Feature { Id = Guid.NewGuid() };
            var massTypingDto = new Core.DTO.Core.Features.FeatureTyping { Id = Guid.NewGuid(), Type = massValueDto.Id, TypedFeature = massFeatureDto.Id };
            var weightTypingDto = new Core.DTO.Core.Features.FeatureTyping { Id = Guid.NewGuid(), Type = massValueDto.Id, TypedFeature = weightFeatureDto.Id };
            var lengthTypingDto = new Core.DTO.Core.Features.FeatureTyping { Id = Guid.NewGuid(), Type = lengthValueDto.Id, TypedFeature = massFeatureDto.Id };

            this.assembler.SetUsedCommits([usedCommitId]);
            this.assembler.Synchronize([massFeatureDto, weightFeatureDto, massTypingDto, weightTypingDto, lengthTypingDto]);

            var massTyping = (Core.POCO.Core.Features.FeatureTyping)this.assembler.Cache[massTypingDto.Id].Value;
            var weightTyping = (Core.POCO.Core.Features.FeatureTyping)this.assembler.Cache[weightTypingDto.Id].Value;
            var lengthTyping = (Core.POCO.Core.Features.FeatureTyping)this.assembler.Cache[lengthTypingDto.Id].Value;

            Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(3));

            var relinked = this.assembler.SynchronizeUsed(usedCommitId, [massValueDto, usedDependencyDto]);

            this.assembler.UsedElements.TryGetElement(usedCommitId, massValueDto.Id, out var massValue);
            this.assembler.UsedElements.TryGetElement(usedCommitId, usedDependencyDto.Id, out var usedDependency);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(relinked, Is.EquivalentTo([massTyping, weightTyping]));
                Assert.That(massTyping.Type, Is.SameAs(massValue));
                Assert.That(weightTyping.Type, Is.SameAs(massValue));
                Assert.That(lengthTyping.Type, Is.Null);
                Assert.That(massValue.DeclaredName, Is.EqualTo("MassValue"));
                Assert.That(this.assembler.Cache.ContainsKey(massValueDto.Id), Is.False);
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(lengthTyping, "type", lengthValueDto.Id)]));
                Assert.That(((Core.POCO.Root.Dependencies.Dependency)usedDependency).Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
            }

            var duplicateDto = new Core.DTO.Kernel.DataTypes.DataType { Id = massValueDto.Id, DeclaredName = "ignored" };

            relinked = this.assembler.SynchronizeUsed(usedCommitId, [duplicateDto]);

            this.assembler.UsedElements.TryGetElement(usedCommitId, massValueDto.Id, out var keptMassValue);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(relinked, Has.Count.EqualTo(0));
                Assert.That(keptMassValue, Is.SameAs(massValue));
                Assert.That(keptMassValue.DeclaredName, Is.EqualTo("MassValue"));
            }

            relinked = this.assembler.SynchronizeUsed(usedCommitId, [lengthValueDto, new Core.DTO.Kernel.Packages.Package { Id = usedSupertypeId }]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(relinked, Is.EqualTo([lengthTyping]));
                Assert.That(((Core.POCO.Root.Dependencies.Dependency)usedDependency).Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
            }
        }

        [Test]
        public void VerifyResolveUsedReferences()
        {
            var usedCommitId = Guid.NewGuid();
            var kernelCommitId = Guid.NewGuid();
            var otherCommitId = Guid.NewGuid();
            var storedTargetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var kernelTargetId = Guid.NewGuid();
            var usedDependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [storedTargetDto.Id, kernelTargetId] };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => this.assembler.ResolveUsedReferences(Guid.Empty, [], []), Throws.TypeOf<ArgumentException>());
                Assert.That(() => this.assembler.ResolveUsedReferences(usedCommitId, null, []), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => this.assembler.ResolveUsedReferences(usedCommitId, [], null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(this.assembler.ResolveUsedReferences(usedCommitId, [usedDependencyDto.Id], []), Has.Count.EqualTo(0));
            }

            this.assembler.SynchronizeUsed(usedCommitId, [storedTargetDto, usedDependencyDto]);
            this.assembler.SynchronizeUsed(otherCommitId, [new Core.DTO.Kernel.Packages.Package { Id = kernelTargetId }]);
            this.assembler.SetUsedCommits([otherCommitId]);

            this.assembler.UsedElements.TryGetElement(usedCommitId, usedDependencyDto.Id, out var usedElement);
            this.assembler.UsedElements.TryGetElement(usedCommitId, storedTargetDto.Id, out var storedTarget);
            var usedDependency = (Core.POCO.Root.Dependencies.Dependency)usedElement;

            Assert.That(usedDependency.Supplier, Has.Count.EqualTo(0));

            var resolved = this.assembler.ResolveUsedReferences(usedCommitId, [usedDependencyDto.Id, usedDependencyDto.Id], [kernelCommitId]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resolved, Is.EqualTo([usedDependency]));
                Assert.That(usedDependency.Supplier, Is.EqualTo([storedTarget]));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Is.EqualTo([new UnresolvedReference(usedDependency, "supplier", kernelTargetId)]));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
            }

            var relinked = this.assembler.SynchronizeUsed(kernelCommitId, [new Core.DTO.Kernel.Packages.Package { Id = kernelTargetId, DeclaredName = "kernel" }]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(relinked, Is.EqualTo([usedDependency]));
                Assert.That(usedDependency.Supplier, Has.Count.EqualTo(2));
                Assert.That(usedDependency.Supplier[1].DeclaredName, Is.EqualTo("kernel"));
                Assert.That(this.assembler.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
            }

            this.assembler.SetUsedCommits([]);
            this.assembler.SynchronizeUsed(usedCommitId, [usedDependencyDto]);
            this.assembler.Synchronize([new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() }]);

            Assert.That(usedDependency.Supplier, Has.Count.EqualTo(2));
        }

        [Test]
        public void VerifyPinReferencedUsedElements()
        {
            var usedCommitId = Guid.NewGuid();
            var firstOwner = Guid.NewGuid();
            var secondOwner = Guid.NewGuid();
            var referencedDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var unreferencedDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };

            Assert.That(() => this.assembler.PinReferencedUsedElements(Guid.Empty), Throws.TypeOf<ArgumentException>());

            this.assembler.SynchronizeUsed(usedCommitId, [referencedDto, unreferencedDto]);
            this.assembler.SetUsedCommits([usedCommitId]);
            this.assembler.Synchronize([new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [referencedDto.Id] }]);
            this.assembler.PinReferencedUsedElements(firstOwner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, referencedDto.Id), Is.True);
                Assert.That(this.assembler.UsedElements.QueryUnpinned(), Is.EqualTo([(usedCommitId, unreferencedDto.Id)]));
            }

            this.assembler.PinReferencedUsedElements(secondOwner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.ReleaseUsedElements(firstOwner), Is.True);
                Assert.That(this.assembler.ReleaseUsedElements(firstOwner), Is.False);
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, referencedDto.Id), Is.True);
                Assert.That(this.assembler.ReleaseUsedElements(secondOwner), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, referencedDto.Id), Is.False);
            }

            var kernelCommitId = Guid.NewGuid();
            var kernelTargetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var resolvedTargetDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [kernelTargetDto.Id] };
            var referencedDependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [resolvedTargetDto.Id] };
            var unreferencedTargetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var unreferencedDependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [unreferencedTargetDto.Id] };

            this.assembler.SynchronizeUsed(usedCommitId, [resolvedTargetDto, referencedDependencyDto, unreferencedTargetDto, unreferencedDependencyDto]);
            this.assembler.SynchronizeUsed(kernelCommitId, [kernelTargetDto]);
            this.assembler.Synchronize([new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [referencedDependencyDto.Id] }]);
            this.assembler.PinReferencedUsedElements(firstOwner);

            Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, resolvedTargetDto.Id), Is.False);

            this.assembler.ResolveUsedReferences(usedCommitId, [referencedDependencyDto.Id, unreferencedDependencyDto.Id], []);
            this.assembler.ResolveUsedReferences(usedCommitId, [resolvedTargetDto.Id], [kernelCommitId]);
            this.assembler.PinReferencedUsedElements(secondOwner);
            this.assembler.ReleaseUsedElements(firstOwner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, referencedDependencyDto.Id), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, resolvedTargetDto.Id), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(kernelCommitId, kernelTargetDto.Id), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, unreferencedDependencyDto.Id), Is.False);
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, unreferencedTargetDto.Id), Is.False);
            }
        }

        [Test]
        public void VerifyConstructor()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new Assembler(null, -1), Throws.TypeOf<ArgumentOutOfRangeException>());
                Assert.That(this.assembler.UsedElements.Capacity, Is.Null);
                Assert.That(new Assembler(null, 2).UsedElements.Capacity, Is.EqualTo(2));
            }
        }

        [Test]
        public void VerifyDeferUsedElementEviction()
        {
            var logger = new Mock<ILogger>();
            logger.Setup(log => log.IsEnabled(LogLevel.Warning)).Returns(true);
            var loggerFactory = new Mock<ILoggerFactory>();
            loggerFactory.Setup(factory => factory.CreateLogger(It.IsAny<string>())).Returns(logger.Object);
            var bounded = new Assembler(loggerFactory.Object, 1);
            var usedCommitId = Guid.NewGuid();
            var owner = Guid.NewGuid();
            var firstDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var secondDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var thirdDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };

            var deferral = bounded.DeferUsedElementEviction();
            var nestedDeferral = bounded.DeferUsedElementEviction();
            bounded.SynchronizeUsed(usedCommitId, [firstDto, secondDto, thirdDto]);
            nestedDeferral.Dispose();

            Assert.That(bounded.UsedElements.Count, Is.EqualTo(3));

            bounded.PinUsedElements(owner, usedCommitId, [firstDto.Id, secondDto.Id]);
            deferral.Dispose();
            deferral.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(bounded.UsedElements.Count, Is.EqualTo(2));
                Assert.That(bounded.UsedElements.TryGetElement(usedCommitId, thirdDto.Id, out _), Is.False);
                Assert.That(bounded.TryGetUsedElementDto(usedCommitId, thirdDto.Id, out _), Is.False);
                Assert.That(bounded.UsedElements.IsPinned(usedCommitId, firstDto.Id), Is.True);
                Assert.That(bounded.UsedElements.IsPinned(usedCommitId, secondDto.Id), Is.True);
            }

            logger.Verify(log => log.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception>(), It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);

            var unprotectedDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            bounded.SynchronizeUsed(usedCommitId, [unprotectedDto]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(bounded.UsedElements.TryGetElement(usedCommitId, unprotectedDto.Id, out _), Is.False);
                Assert.That(bounded.UsedElements.Count, Is.EqualTo(2));
            }

            bounded.ReleaseUsedElements(owner);

            Assert.That(bounded.UsedElements.Count, Is.EqualTo(1));
        }

        [Test]
        public void VerifyPinUsedElements()
        {
            var usedCommitId = Guid.NewGuid();
            var kernelCommitId = Guid.NewGuid();
            var owner = Guid.NewGuid();
            var otherOwner = Guid.NewGuid();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => this.assembler.PinUsedElements(Guid.Empty, usedCommitId, []), Throws.TypeOf<ArgumentException>());
                Assert.That(() => this.assembler.PinUsedElements(owner, Guid.Empty, []), Throws.TypeOf<ArgumentException>());
                Assert.That(() => this.assembler.PinUsedElements(owner, usedCommitId, null), Throws.TypeOf<ArgumentNullException>());
            }

            var targetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var dependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [targetDto.Id] };
            var unrelatedDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            this.assembler.SynchronizeUsed(usedCommitId, [dependencyDto, unrelatedDto]);
            this.assembler.SynchronizeUsed(kernelCommitId, [targetDto]);

            this.assembler.PinUsedElements(owner, usedCommitId, [dependencyDto.Id]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, dependencyDto.Id), Is.True);
                Assert.That(this.assembler.UsedElements.IsPinned(kernelCommitId, targetDto.Id), Is.False);
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, unrelatedDto.Id), Is.False);
            }

            this.assembler.ResolveUsedReferences(usedCommitId, [dependencyDto.Id], [kernelCommitId]);
            this.assembler.PinUsedElements(otherOwner, usedCommitId, [dependencyDto.Id]);

            Assert.That(this.assembler.UsedElements.IsPinned(kernelCommitId, targetDto.Id), Is.True);

            this.assembler.ReleaseUsedElements(otherOwner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.IsPinned(kernelCommitId, targetDto.Id), Is.False);
                Assert.That(this.assembler.UsedElements.IsPinned(usedCommitId, dependencyDto.Id), Is.True);
            }
        }

        [Test]
        public void VerifyTryGetUsedElementDto()
        {
            var usedCommitId = Guid.NewGuid();
            var dto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.TryGetUsedElementDto(usedCommitId, dto.Id, out var missing), Is.False);
                Assert.That(missing, Is.Null);
            }

            this.assembler.SynchronizeUsed(usedCommitId, [dto]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.TryGetUsedElementDto(usedCommitId, dto.Id, out var stored), Is.True);
                Assert.That(stored, Is.SameAs(dto));
                Assert.That(this.assembler.TryGetUsedElementDto(Guid.NewGuid(), dto.Id, out _), Is.False);
            }
        }

        [Test]
        public void SynchronizeUsed_AboveTheCapacity_EvictsTheLeastRecentlyUsedAndUnlinksWhatReferencedIt()
        {
            var bounded = new Assembler(null, 2);
            var usedCommitId = Guid.NewGuid();
            var targetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var usedDependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [targetDto.Id] };
            var loadedDependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [targetDto.Id] };

            bounded.SynchronizeUsed(usedCommitId, [targetDto, usedDependencyDto]);
            bounded.ResolveUsedReferences(usedCommitId, [usedDependencyDto.Id], []);
            bounded.SetUsedCommits([usedCommitId]);
            bounded.Synchronize([loadedDependencyDto]);
            bounded.UsedElements.TryGetElement(usedCommitId, usedDependencyDto.Id, out var usedElement);

            var usedDependency = (Core.POCO.Root.Dependencies.Dependency)usedElement;
            var loadedDependency = (Core.POCO.Root.Dependencies.Dependency)bounded.Cache[loadedDependencyDto.Id].Value;

            Assert.That(usedDependency.Supplier, Has.Count.EqualTo(1));

            bounded.SynchronizeUsed(usedCommitId, [new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() }]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(bounded.UsedElements.TryGetElement(usedCommitId, targetDto.Id, out _), Is.False);
                Assert.That(usedDependency.Supplier, Has.Count.EqualTo(0));
                Assert.That(loadedDependency.Supplier, Has.Count.EqualTo(0));
                Assert.That(bounded.QueryUnresolvedUsedReferences(), Is.EqualTo([new UnresolvedReference(usedDependency, "supplier", targetDto.Id)]));
                Assert.That(bounded.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(loadedDependency, "supplier", targetDto.Id)]));
                Assert.That(bounded.QueryReferencedUsedElements(), Has.Count.EqualTo(0));
            }

            bounded.SynchronizeUsed(usedCommitId, [new Core.DTO.Kernel.Packages.Package { Id = targetDto.Id }]);
            bounded.UsedElements.TryGetElement(usedCommitId, targetDto.Id, out var refetchedTarget);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(usedDependency.Supplier, Is.EqualTo([refetchedTarget]));
                Assert.That(loadedDependency.Supplier, Is.EqualTo([refetchedTarget]));
                Assert.That(bounded.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
                Assert.That(bounded.QueryUnresolvedUsedReferences(), Has.Count.EqualTo(0));
                Assert.That(bounded.UsedElements.Count, Is.EqualTo(2));
            }
        }

        [Test]
        public void VerifyClearUsedElements()
        {
            var usedCommitId = Guid.NewGuid();
            var targetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var dependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Supplier = [targetDto.Id] };

            this.assembler.ClearUsedElements();

            Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(0));

            this.assembler.SynchronizeUsed(usedCommitId, [targetDto]);
            this.assembler.SetUsedCommits([usedCommitId]);
            this.assembler.Synchronize([dependencyDto]);

            var dependency = (Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[dependencyDto.Id].Value;

            Assert.That(dependency.Supplier, Has.Count.EqualTo(1));

            this.assembler.ClearUsedElements();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedElements.Count, Is.EqualTo(0));
                Assert.That(this.assembler.UsedCommitIds, Has.Count.EqualTo(0));
                Assert.That(dependency.Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryReferencedUsedElements(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(dependency, "supplier", targetDto.Id)]));
            }
        }

        [Test]
        public void VerifySetUsedCommits()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => this.assembler.SetUsedCommits(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => this.assembler.SetUsedCommits([Guid.Empty]), Throws.TypeOf<ArgumentException>());
                Assert.That(this.assembler.UsedCommitIds, Has.Count.EqualTo(0));
            }

            var olderCommitId = Guid.NewGuid();
            var newerCommitId = Guid.NewGuid();
            var unrelatedCommitId = Guid.NewGuid();
            var sharedId = Guid.NewGuid();
            var unrelatedOnlyId = Guid.NewGuid();

            this.assembler.SynchronizeUsed(olderCommitId, [new Core.DTO.Kernel.Packages.Package { Id = sharedId, DeclaredName = "older" }]);
            this.assembler.SynchronizeUsed(newerCommitId, [new Core.DTO.Kernel.Packages.Package { Id = sharedId, DeclaredName = "newer" }]);
            this.assembler.SynchronizeUsed(unrelatedCommitId, [new Core.DTO.Kernel.Packages.Package { Id = unrelatedOnlyId }]);

            var localTargetDto = new Core.DTO.Kernel.Packages.Package { Id = Guid.NewGuid() };
            var localOnlyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Client = [localTargetDto.Id] };
            var dependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Client = [localTargetDto.Id, sharedId], Supplier = [unrelatedOnlyId] };

            Assert.That(this.assembler.SetUsedCommits([newerCommitId, newerCommitId]), Has.Count.EqualTo(0));

            this.assembler.Synchronize([localTargetDto, localOnlyDto, dependencyDto]);

            var dependency = (Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[dependencyDto.Id].Value;
            var localTarget = this.assembler.Cache[localTargetDto.Id].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.UsedCommitIds, Is.EqualTo([newerCommitId]));
                Assert.That(dependency.Client[0], Is.SameAs(localTarget));
                Assert.That(dependency.Client[1].DeclaredName, Is.EqualTo("newer"));
                Assert.That(dependency.Supplier, Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(dependency, "supplier", unrelatedOnlyId)]));
                Assert.That(this.assembler.QueryReferencedUsedElements(), Is.EquivalentTo([(newerCommitId, sharedId)]));
                Assert.That(this.assembler.SetUsedCommits([newerCommitId]), Has.Count.EqualTo(0));
            }

            var rebound = this.assembler.SetUsedCommits([olderCommitId]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rebound, Is.EqualTo([dependency]));
                Assert.That(dependency.Client, Has.Count.EqualTo(2));
                Assert.That(dependency.Client[0], Is.SameAs(localTarget));
                Assert.That(dependency.Client[1].DeclaredName, Is.EqualTo("older"));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([new UnresolvedReference(dependency, "supplier", unrelatedOnlyId)]));
                Assert.That(this.assembler.QueryReferencedUsedElements(), Is.EquivalentTo([(olderCommitId, sharedId)]));
            }

            rebound = this.assembler.SetUsedCommits([]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rebound, Is.EqualTo([dependency]));
                Assert.That(dependency.Client, Is.EqualTo([localTarget]));
                Assert.That(this.assembler.QueryReferencedUsedElements(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Is.EqualTo([
                    new UnresolvedReference(dependency, "client", sharedId),
                    new UnresolvedReference(dependency, "supplier", unrelatedOnlyId)
                ]));
            }

            rebound = this.assembler.SetUsedCommits([unrelatedCommitId, newerCommitId]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rebound, Is.EqualTo([dependency]));
                Assert.That(dependency.Client[1].DeclaredName, Is.EqualTo("newer"));
                Assert.That(dependency.Supplier[0].Id, Is.EqualTo(unrelatedOnlyId));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
            }

            this.assembler.SetUsedCommits([olderCommitId, newerCommitId]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Client[1].DeclaredName, Is.EqualTo("older"));
                Assert.That(dependency.Supplier, Has.Count.EqualTo(0));
            }

            rebound = this.assembler.SetUsedCommits([olderCommitId, newerCommitId, unrelatedCommitId]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rebound, Is.EqualTo([dependency]));
                Assert.That(dependency.Client[1].DeclaredName, Is.EqualTo("older"));
                Assert.That(dependency.Supplier[0].Id, Is.EqualTo(unrelatedOnlyId));
            }

            this.assembler.SetUsedCommits([newerCommitId, olderCommitId, unrelatedCommitId]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Client[1].DeclaredName, Is.EqualTo("newer"));
                Assert.That(this.assembler.QueryReferencedUsedElements(), Is.EquivalentTo([(newerCommitId, sharedId), (unrelatedCommitId, unrelatedOnlyId)]));
            }

            this.assembler.Synchronize([], [dependencyDto.Id]);

            Assert.That(this.assembler.SetUsedCommits([olderCommitId]), Has.Count.EqualTo(0));
        }

        [Test]
        public void VerifyRelink()
        {
            Assert.That(this.assembler.Relink(), Has.Count.EqualTo(0));

            var targetId = Guid.NewGuid();
            var dependencyDto = new Core.DTO.Root.Dependencies.Dependency { Id = Guid.NewGuid(), Client = [targetId] };

            this.assembler.Synchronize([dependencyDto]);

            var dependency = (Core.POCO.Root.Dependencies.Dependency)this.assembler.Cache[dependencyDto.Id].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.assembler.Relink(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(1));
            }

            var target = new Core.POCO.Kernel.Packages.Package { Id = targetId };
            this.assembler.Cache[targetId] = new Lazy<Core.POCO.Root.Elements.IElement>(() => target);

            var relinked = this.assembler.Relink();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(relinked, Is.EqualTo([dependency]));
                Assert.That(dependency.Client, Is.EqualTo([target]));
                Assert.That(this.assembler.QueryUnresolvedReferences(), Has.Count.EqualTo(0));
                Assert.That(this.assembler.Relink(), Has.Count.EqualTo(0));
            }
        }

        private sealed class EnumerationCountingElements : IReadOnlyList<Core.DTO.Root.Elements.IElement>
        {
            private readonly List<Core.DTO.Root.Elements.IElement> elements;

            public EnumerationCountingElements(int size)
            {
                this.elements = Enumerable.Range(0, size)
                    .Select(index => (Core.DTO.Root.Elements.IElement)new Core.DTO.Kernel.Packages.Package
                    {
                        Id = Guid.NewGuid(),
                        DeclaredName = $"package {index.ToString(CultureInfo.InvariantCulture)}",
                        ElementId = index.ToString(CultureInfo.InvariantCulture)
                    })
                    .ToList();
            }

            public int EnumerationCount { get; private set; }

            public int Count => this.elements.Count;

            public Core.DTO.Root.Elements.IElement this[int index] => this.elements[index];

            public IEnumerator<Core.DTO.Root.Elements.IElement> GetEnumerator()
            {
                this.EnumerationCount++;

                return this.elements.GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
        }
    }
}
