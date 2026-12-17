// ------------------------------------------------------------------------------------------------
// <copyright file="SeedModel.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using SysML2.NET.Core.DTO.Kernel.Packages;
    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Core.DTO.Root.Namespaces;
    using SysML2.NET.Core.DTO.Systems.Parts;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Dal;
    using SysML2.NET.Extensions;
    using SysML2.NET.PSM.DTO;

    using OwningMembershipPoco = SysML2.NET.Core.POCO.Root.Namespaces.OwningMembership;
    using PackagePoco = SysML2.NET.Core.POCO.Kernel.Packages.Package;
    using PartDefinitionPoco = SysML2.NET.Core.POCO.Systems.Parts.PartDefinition;

    /// <summary>
    /// The model the live tests read: a root package owning one part definition, as written in <c>Scenarios/Data/seed.sysml</c>
    /// </summary>
    public sealed class SeedModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SeedModel"/> class
        /// </summary>
        /// <param name="packageId">
        /// The identifier of the root <see cref="Package"/>
        /// </param>
        /// <param name="membershipId">
        /// The identifier of the <see cref="OwningMembership"/> between the package and the part definition
        /// </param>
        /// <param name="partDefinitionId">
        /// The identifier of the <see cref="PartDefinition"/>
        /// </param>
        private SeedModel(Guid packageId, Guid membershipId, Guid partDefinitionId)
        {
            this.PackageId = packageId;
            this.MembershipId = membershipId;
            this.PartDefinitionId = partDefinitionId;
        }

        /// <summary>
        /// Gets the seed model with the fixed identifiers the tests commit themselves
        /// </summary>
        public static SeedModel Default { get; } = new(
            Guid.Parse("8c1f4b2a-3d5e-4f60-9a7b-1c2d3e4f5a60"),
            Guid.Parse("8c1f4b2a-3d5e-4f60-9a7b-1c2d3e4f5a61"),
            Guid.Parse("8c1f4b2a-3d5e-4f60-9a7b-1c2d3e4f5a62"));

        /// <summary>
        /// Gets the declared name of the root <see cref="Package"/>
        /// </summary>
        public static string PackageName { get; } = "SysML2.NET seed";

        /// <summary>
        /// Gets the declared name of the <see cref="PartDefinition"/> in the seed commit
        /// </summary>
        public static string PartDefinitionName { get; } = "Vehicle";

        /// <summary>
        /// Gets the identifier of the <see cref="OwningMembership"/> between the package and the part definition
        /// </summary>
        public Guid MembershipId { get; }

        /// <summary>
        /// Gets the identifier of the root <see cref="Package"/>
        /// </summary>
        public Guid PackageId { get; }

        /// <summary>
        /// Gets the identifier of the <see cref="PartDefinition"/>
        /// </summary>
        public Guid PartDefinitionId { get; }

        /// <summary>
        /// Gets the identifiers of the three seed elements
        /// </summary>
        public IReadOnlyList<Guid> ElementIds => [this.PackageId, this.MembershipId, this.PartDefinitionId];

        /// <summary>
        /// Finds the seed model among the elements of a commit loaded by other means than the tests, by the declared names
        /// </summary>
        /// <param name="elements">
        /// The elements of the commit
        /// </param>
        /// <returns>
        /// The resolved <see cref="SeedModel"/>, or <c>null</c> when the elements hold no single package owning a single part definition by those names
        /// </returns>
        public static SeedModel Resolve(IEnumerable<IElement> elements)
        {
            var elementList = elements.ToList();
            var packages = elementList.OfType<Package>().Where(package => package.DeclaredName == PackageName).ToList();
            var partDefinitions = elementList.OfType<PartDefinition>().Where(partDefinition => partDefinition.DeclaredName == PartDefinitionName).ToList();

            if (packages.Count != 1 || partDefinitions.Count != 1)
            {
                return null;
            }

            var package = packages[0];
            var partDefinition = partDefinitions[0];

            var membership = elementList.OfType<OwningMembership>()
                .SingleOrDefault(candidate => candidate.Id == partDefinition.OwningRelationship && candidate.OwnedRelatedElement.Contains(partDefinition.Id));

            return membership != null && package.OwnedRelationship.Contains(membership.Id)
                ? new SeedModel(package.Id, membership.Id, partDefinition.Id)
                : null;
        }

        /// <summary>
        /// Creates the <see cref="CommitRequest"/> that adds the whole seed model, derived properties included
        /// </summary>
        /// <returns>
        /// The <see cref="CommitRequest"/> carrying one change per element
        /// </returns>
        public CommitRequest CreateCommitRequest()
        {
            var (package, membership, partDefinition) = this.CreateModel(PartDefinitionName);

            return CreateCommitRequest("Seed the default model", [package.ToDto(includeDerivedProperties: true), membership.ToDto(includeDerivedProperties: true), partDefinition.ToDto(includeDerivedProperties: true)]);
        }

        /// <summary>
        /// Creates the <see cref="CommitRequest"/> that renames the <see cref="PartDefinition"/>, derived properties included
        /// </summary>
        /// <param name="name">
        /// The new declared name
        /// </param>
        /// <returns>
        /// The <see cref="CommitRequest"/> carrying the one changed element
        /// </returns>
        public CommitRequest CreateRenameRequest(string name)
        {
            var (_, _, partDefinition) = this.CreateModel(name);

            return CreateCommitRequest(string.Create(CultureInfo.InvariantCulture, $"Rename the part definition to {name}"), [partDefinition.ToDto(includeDerivedProperties: true)]);
        }

        /// <summary>
        /// Wraps each element in a <see cref="DataVersionRequest"/> of one <see cref="CommitRequest"/>
        /// </summary>
        /// <param name="description">
        /// The description of the commit
        /// </param>
        /// <param name="elements">
        /// The elements to commit
        /// </param>
        /// <returns>
        /// The <see cref="CommitRequest"/>
        /// </returns>
        public static CommitRequest CreateCommitRequest(string description, IEnumerable<IElement> elements)
        {
            return new CommitRequest
            {
                Description = description,
                Change = [.. elements.Select(element => new DataVersionRequest { Identity = new DataIdentityRequest { Id = element.Id }, Payload = element })]
            };
        }

        /// <summary>
        /// Builds the seed model as POCOs, so that their derived properties can be computed
        /// </summary>
        /// <param name="partDefinitionName">
        /// The declared name of the part definition
        /// </param>
        /// <returns>
        /// The root package, its owning membership and the part definition
        /// </returns>
        private (PackagePoco Package, OwningMembershipPoco Membership, PartDefinitionPoco PartDefinition) CreateModel(string partDefinitionName)
        {
            var package = new PackagePoco { Id = this.PackageId, ElementId = this.PackageId.ToString(), DeclaredName = PackageName };
            var membership = new OwningMembershipPoco { Id = this.MembershipId, ElementId = this.MembershipId.ToString(), Visibility = VisibilityKind.Public };
            var partDefinition = new PartDefinitionPoco { Id = this.PartDefinitionId, ElementId = this.PartDefinitionId.ToString(), DeclaredName = partDefinitionName };

            package.AssignOwnership(membership, partDefinition);

            return (package, membership, partDefinition);
        }
    }
}
