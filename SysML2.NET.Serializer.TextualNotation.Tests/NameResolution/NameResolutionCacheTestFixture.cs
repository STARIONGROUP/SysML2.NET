// ------------------------------------------------------------------------------------------------
// <copyright file="NameResolutionCacheTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.NameResolution
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Dal;
    using SysML2.NET.Extensions;
    using SysML2.NET.Serializer.TextualNotation.NameResolution;

    using ElementDto = SysML2.NET.Core.DTO.Root.Elements.IElement;
    using OwningMembershipDto = SysML2.NET.Core.DTO.Root.Namespaces.OwningMembership;
    using PackageDto = SysML2.NET.Core.DTO.Kernel.Packages.Package;

    [TestFixture]
    public class NameResolutionCacheTestFixture
    {
        [TestCase(false)]
        [TestCase(true)]
        public void VerifyResolve(bool hasOwnershipCycle)
        {
            var (outer, inner) = CreateNestedPackages(hasOwnershipCycle);

            var root = new Namespace();
            var namespaceImport = new NamespaceImport { ImportedNamespace = inner };
            root.AssignOwnership(namespaceImport);

            var dependency = new Dependency();
            outer.AssignOwnership(dependency);

            var importPath = Task.Run(() => new NameResolutionCache(root, [outer]).Resolve(inner, namespaceImport));
            var localName = Task.Run(() => new NameResolutionCache(outer).Resolve(inner, dependency));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => QueryResult(importPath), Is.EqualTo("Outer::Inner"));
                Assert.That(() => QueryResult(localName), Is.EqualTo("Inner"));
                Assert.That(new NameResolutionCache(root).Resolve(null, namespaceImport), Is.Empty);
            }
        }

        private static (IPackage Outer, IPackage Inner) CreateNestedPackages(bool hasOwnershipCycle)
        {
            var outer = new PackageDto { Id = Guid.NewGuid(), DeclaredName = "Outer" };
            var inner = new PackageDto { Id = Guid.NewGuid(), DeclaredName = "Inner" };
            var dtos = new List<ElementDto> { outer, inner, Own(outer, inner) };

            if (hasOwnershipCycle)
            {
                dtos.Add(Own(inner, outer));
            }

            var assembler = new Assembler();
            assembler.Synchronize(dtos);

            return ((IPackage)assembler.Cache[outer.Id].Value, (IPackage)assembler.Cache[inner.Id].Value);
        }

        private static OwningMembershipDto Own(PackageDto owner, PackageDto member)
        {
            var membership = new OwningMembershipDto { Id = Guid.NewGuid(), OwningRelatedElement = owner.Id, OwnedRelatedElement = [member.Id] };
            owner.OwnedRelationship.Add(membership.Id);
            member.OwningRelationship = membership.Id;

            return membership;
        }

        private static string QueryResult(Task<string> resolution)
        {
            return resolution.Wait(TimeSpan.FromSeconds(10)) ? resolution.Result : throw new TimeoutException();
        }
    }
}
