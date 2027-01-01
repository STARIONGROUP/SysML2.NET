// ------------------------------------------------------------------------------------------------
// <copyright file="ImpliedLibrarySpecializationTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Writers
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Semantics.Extensions;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Tests.Wrapper;
    using SysML2.NET.Serializer.Xmi;

    /// <summary>
    /// Exercises the table-driven library Specializations (KerML §8.4.2 "Set C").
    /// </summary>
    /// <remarks>
    /// The textual-notation corpus is byte-identical with <c>EnableLibrarySpecializations</c> on and off,
    /// because none of these Specializations happens to shorten or lengthen a qualified name in those
    /// models. That makes the corpus blind to this half of the layer: it would stay green if the whole
    /// table silently produced nothing. This fixture is the discriminating check.
    /// </remarks>
    [TestFixture]
    public class ImpliedLibrarySpecializationTestFixture
    {
        private IReadOnlyCollection<INamespace> libraryNamespaces;

        private IReadOnlyList<IType> modelTypes;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            var loggerFactory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Error));

            var libraryRoot = Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources");

            var redirectingService = new LibraryRedirectingExternalReferenceService(
                libraryRoot,
                loggerFactory.CreateLogger<LibraryRedirectingExternalReferenceService>());

            this.libraryNamespaces = await new ModelLibraryLoader(loggerFactory, redirectingService).LoadAsync(libraryRoot);

            var filePath = Path.Combine(TestContext.CurrentContext.TestDirectory, "Validation", "01-Parts Tree", "1a-Parts Tree.sysmlx");
            var readResult = await new DeSerializer(loggerFactory, redirectingService).DeSerializeAsync(new Uri(filePath));

            var types = new List<IType>();
            CollectTypes(readResult.RootNamespace, types, new HashSet<IElement>());

            this.modelTypes = types;
        }

        [Test]
        public void VerifyLibrarySpecializationsAreComputed()
        {
            var withoutSetC = this.QueryImpliedGenerals(enableLibrarySpecializations: false);
            var withSetC = this.QueryImpliedGenerals(enableLibrarySpecializations: true);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.modelTypes, Is.Not.Empty, "the model must yield Types to evaluate");

                // Off, only the hand-coded rules contribute; on, the table adds the library Specializations.
                Assert.That(withSetC, Has.Count.GreaterThan(withoutSetC.Count),
                    "enabling library Specializations must add implied Specializations");

                // The canonical library Specializations every Parts model carries. If the table, the guards
                // or the library index regress, these disappear while the corpus stays green.
                Assert.That(withSetC, Does.Contain("Part"), "a PartDefinition subclassifies Parts::Part");
                Assert.That(withSetC, Does.Contain("parts"), "a PartUsage subsets Parts::parts");
                Assert.That(withSetC, Does.Contain("things"), "a Feature subsets Base::things");
            }
        }

        [Test]
        public void GetImpliedRelationships_WithFixedLibraries_GivesTheSameRelationships()
        {
            var libraryTypes = new List<IType>();
            var visited = new HashSet<IElement>();

            foreach (var libraryNamespace in this.libraryNamespaces)
            {
                CollectTypes(libraryNamespace, libraryTypes, visited);
            }

            var types = libraryTypes.Where((_, index) => index % 50 == 0).Concat(this.modelTypes).ToList();

            using var calculating = new ServiceCollection()
                .AddSysML2Semantics(options => options.EnableLibrarySpecializations = true)
                .AddLibraryTypeIndex(this.libraryNamespaces)
                .BuildServiceProvider();

            using var remembering = new ServiceCollection()
                .AddSysML2Semantics(options => options.EnableLibrarySpecializations = true)
                .AddFixedLibraries(new FixedLibraries(this.libraryNamespaces))
                .BuildServiceProvider();

            var expected = Describe(calculating, types);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(expected, Has.Some.Contains(nameof(Redefinition)));
                Assert.That(Describe(remembering, types), Is.EqualTo(expected));
                Assert.That(Describe(remembering, types), Is.EqualTo(expected));
            }
        }

        /// <summary>
        /// Describes the implied Relationships of Types as a provider that has computed nothing yet gives them.
        /// </summary>
        /// <param name="services">The container with the semantics.</param>
        /// <param name="types">The Types.</param>
        /// <returns>The position of each Type with the kind and the general Type of each implied Specialization.</returns>
        private static List<string> Describe(IServiceProvider services, List<IType> types)
        {
            var provider = services.GetRequiredService<IImpliedRelationshipProviderFactory>().Create();

            return [..types.SelectMany((type, index) => provider.GetImpliedRelationships(type)
                .OfType<ISpecialization>()
                .Select(specialization => $"{index} {specialization.GetType().Name} {DescribeGeneral(specialization.General)}"))];
        }

        /// <summary>
        /// Describes a general Type by its identifier, or by those of its chained Features when it is a Feature chain made for the implied Specialization.
        /// </summary>
        /// <param name="general">The general Type.</param>
        /// <returns>The identifiers.</returns>
        private static string DescribeGeneral(IType general)
        {
            return general is IFeature { OwningRelationship: null, chainingFeature: { Count: > 0 } chained }
                ? string.Join('.', chained.Select(feature => feature.Id))
                : general.Id.ToString();
        }

        /// <summary>
        /// Returns the names of the general Types of every implied Specialization in the model.
        /// </summary>
        /// <param name="enableLibrarySpecializations">Whether the table-driven Specializations are enabled.</param>
        /// <returns>The general names, with duplicates.</returns>
        private List<string> QueryImpliedGenerals(bool enableLibrarySpecializations)
        {
            var services = new ServiceCollection();
            services.AddSysML2Semantics(options => options.EnableLibrarySpecializations = enableLibrarySpecializations);
            services.AddSingleton<ILibraryTypeIndex>(OwnershipTreeLibraryTypeIndex.Build(this.libraryNamespaces));

            using var serviceProvider = services.BuildServiceProvider();
            var provider = serviceProvider.GetRequiredService<IImpliedRelationshipProvider>();

            return [..this.modelTypes
                .SelectMany(provider.GetImpliedSpecializations)
                .Select(specialization => specialization.General?.name ?? specialization.General?.DeclaredName)
                .Where(generalName => generalName != null)];
        }

        /// <summary>
        /// Collects every Type reachable from an Element through owned relationships.
        /// </summary>
        /// <param name="element">The Element to walk from.</param>
        /// <param name="types">The accumulator.</param>
        /// <param name="visited">The Elements already walked, guarding against cycles.</param>
        private static void CollectTypes(IElement element, List<IType> types, HashSet<IElement> visited)
        {
            if (element == null || !visited.Add(element))
            {
                return;
            }

            if (element is IType type)
            {
                types.Add(type);
            }

            foreach (var owned in element.OwnedRelationship.SelectMany(relationship => relationship.OwnedRelatedElement))
            {
                CollectTypes(owned, types, visited);
            }
        }
    }
}
