// ------------------------------------------------------------------------------------------------
// <copyright file="ImpliedRelationshipProviderFactoryTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Tests.Implied
{
    using System;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Extensions;
    using SysML2.NET.Semantics.Extensions;
    using SysML2.NET.Semantics.Implied;

    [TestFixture]
    public class ImpliedRelationshipProviderFactoryTestFixture
    {
        [Test]
        public void VerifyCreate()
        {
            var part = new PartDefinition { DeclaredName = "Part" };
            var libraryType = new PartDefinition { DeclaredName = "Library" };
            var package = new Package { DeclaredName = "Parts" };
            package.AssignOwnership(new OwningMembership(), part);
            package.AssignOwnership(new OwningMembership(), libraryType);

            var library = new Namespace();
            library.AssignOwnership(new OwningMembership(), package);

            var modelType = new PartDefinition { DeclaredName = "Model" };

            var fixedLibraries = new FixedLibraries([library]);

            using var session = CreateSession(fixedLibraries);
            using var otherSession = CreateSession(fixedLibraries);
            using var sessionWithoutLibrarySpecializations = CreateSession(fixedLibraries, false);
            var factory = session.GetRequiredService<IImpliedRelationshipProviderFactory>();
            var first = factory.Create();
            var second = factory.Create();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new ImpliedRelationshipProviderFactory(null), Throws.TypeOf<ArgumentNullException>());
                Assert.That(second, Is.Not.SameAs(first));

                Assert.That(first.GetImpliedSpecializations(modelType), Has.Count.EqualTo(1));
                Assert.That(first.GetImpliedSpecializations(modelType)[0].General, Is.SameAs(part));
                Assert.That(first.GetImpliedSpecializations(modelType), Is.SameAs(first.GetImpliedSpecializations(modelType)));
                Assert.That(second.GetImpliedSpecializations(modelType), Is.Not.SameAs(first.GetImpliedSpecializations(modelType)));

                Assert.That(first.GetImpliedSpecializations(libraryType), Has.Count.EqualTo(1));
                Assert.That(second.GetImpliedSpecializations(libraryType), Is.SameAs(first.GetImpliedSpecializations(libraryType)));
                Assert.That(sessionWithoutLibrarySpecializations.GetRequiredService<IImpliedRelationshipProviderFactory>().Create().GetImpliedSpecializations(libraryType), Is.Empty);
                Assert.That(otherSession.GetRequiredService<IImpliedRelationshipProviderFactory>().Create().GetImpliedSpecializations(libraryType), Is.Not.SameAs(first.GetImpliedSpecializations(libraryType)));
            }
        }

        private static ServiceProvider CreateSession(FixedLibraries fixedLibraries, bool enableLibrarySpecializations = true)
        {
            return new ServiceCollection()
                .AddSysML2Semantics(options => options.EnableLibrarySpecializations = enableLibrarySpecializations)
                .AddFixedLibraries(fixedLibraries)
                .BuildServiceProvider();
        }
    }
}
