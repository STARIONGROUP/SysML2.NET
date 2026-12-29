// ------------------------------------------------------------------------------------------------
// <copyright file="ElementLookupExtensionsTestFixture.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Dal;

    [TestFixture]
    public class ElementLookupExtensionsTestFixture
    {
        private ConcurrentDictionary<Guid, Lazy<IElement>> cache;
        private ElementLookup lookup;
        private Package referencing;
        private Package package;

        [SetUp]
        public void SetUp()
        {
            this.cache = new ConcurrentDictionary<Guid, Lazy<IElement>>();
            this.lookup = new ElementLookup(this.cache);
            this.referencing = new Package { Id = Guid.NewGuid() };
            this.package = new Package { Id = Guid.NewGuid() };
            this.cache[this.package.Id] = new Lazy<IElement>(() => this.package);
        }

        [Test]
        public void VerifyResolve()
        {
            var missingId = Guid.NewGuid();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => ((IElementLookup)null).Resolve<IElement>(this.referencing, "member", this.package.Id), Throws.TypeOf<ArgumentNullException>());
                Assert.That(this.lookup.Resolve<IElement>(this.referencing, "member", Guid.Empty), Is.Null);
                Assert.That(this.lookup.Resolve<IElement>(this.referencing, "member", (Guid?)null), Is.Null);
                Assert.That(this.lookup.UnresolvedReferences, Has.Count.EqualTo(0));
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.lookup.Resolve<INamespace>(this.referencing, "member", this.package.Id), Is.SameAs(this.package));
                Assert.That(this.lookup.Resolve<IElement>(this.referencing, "member", (Guid?)this.package.Id), Is.SameAs(this.package));
                Assert.That(this.lookup.Resolve<IElement>(this.referencing, "member", missingId), Is.Null);
                Assert.That(this.lookup.UnresolvedReferences, Is.EqualTo([new UnresolvedReference(this.referencing, "member", missingId)]));
                Assert.That(() => this.lookup.Resolve<IType>(this.referencing, "type", this.package.Id), Throws.TypeOf<InvalidOperationException>());
            }
        }

        [Test]
        public void VerifyResolveAll()
        {
            var missingId = Guid.NewGuid();
            var otherPackage = new Package { Id = Guid.NewGuid() };
            this.cache[otherPackage.Id] = new Lazy<IElement>(() => otherPackage);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => ((IElementLookup)null).ResolveAll<IElement>(this.referencing, "member", []), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => this.lookup.ResolveAll<IElement>(this.referencing, "member", null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(this.lookup.ResolveAll<IElement>(this.referencing, "member", []), Has.Count.EqualTo(0));
            }

            var resolved = this.lookup.ResolveAll<INamespace>(this.referencing, "member", [otherPackage.Id, missingId, this.package.Id]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resolved, Is.EqualTo([otherPackage, this.package]));
                Assert.That(this.lookup.UnresolvedReferences, Is.EqualTo([new UnresolvedReference(this.referencing, "member", missingId)]));
                Assert.That(() => this.lookup.ResolveAll<IType>(this.referencing, "general", [this.package.Id]), Throws.TypeOf<InvalidOperationException>());
            }
        }
    }
}
