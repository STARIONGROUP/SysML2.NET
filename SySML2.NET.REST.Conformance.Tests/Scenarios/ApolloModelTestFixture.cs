// ------------------------------------------------------------------------------------------------
// <copyright file="ApolloModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    using SysML2.NET.Core.DTO.Kernel.Packages;
    using SysML2.NET.Core.DTO.Systems.Parts;

    [TestFixture]
    public partial class ApolloModelTestFixture
    {
        [GeneratedRegex(@"^\s*(?:abstract |individual )*(?:part|item|action|state|port|attribute|requirement|interface|connection|enum) def\s+(?:<[^>]+>\s*)?(?:'([^']+)'|(\w+))", RegexOptions.Multiline)]
        private static partial Regex Definition { get; }

        [Test]
        public void VerifyPaths()
        {
            Assert.That(ApolloModel.Paths, Has.Count.EqualTo(ApolloModel.PackageNames.Count).And.All.Matches<string>(File.Exists));
            Assert.That(ApolloModel.Paths.Select(File.ReadAllText), Has.All.Contains("AIRBUS").And.All.Contains("Mozilla Public"));

            var folder = Path.GetDirectoryName(ApolloModel.Paths[0]);

            Assert.That(File.ReadAllText(Path.Combine(folder, "LICENSE.md")), Does.Contain("Mozilla Public License Version 2.0"));
            Assert.That(File.ReadAllText(Path.Combine(folder, "README.md")), Does.Contain("MPL-2.0"));
        }

        [Test]
        public void VerifyElements()
        {
            Assert.That(ApolloModel.Elements, Has.Count.EqualTo(3551));
            Assert.That(ApolloModel.Elements.Select(element => element.Id), Is.Unique);
            Assert.That(ApolloModel.Elements.OfType<IPackage>().Select(package => package.DeclaredName), Is.SupersetOf(ApolloModel.PackageNames));

            var definitions = ApolloModel.Paths.Select(File.ReadAllText).SelectMany(text => Definition.Matches(text)).Select(match => match.Groups[1].Value + match.Groups[2].Value).ToList();

            Assert.That(definitions, Has.Count.GreaterThan(100));
            Assert.That(definitions.Except(ApolloModel.Elements.Select(element => element.DeclaredName)), Is.Empty);
        }

        [Test]
        public void VerifyUnderivedProperties()
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(ApolloModel.Paths[0]), "elements.json")));

            var empty = document.RootElement.EnumerateArray()
                .SelectMany(element => element.EnumerateObject())
                .Where(property => property.Value.ValueKind == JsonValueKind.Null)
                .Select(property => property.Name)
                .ToHashSet();

            Assert.That(ApolloModel.UnderivedProperties, Is.SubsetOf(empty));
        }

        [Test]
        public void VerifyDescribe()
        {
            Assert.That(() => ApolloModel.Describe(null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(ApolloModel.Describe(new PartDefinition { DeclaredName = "Rocket", OwnedRelationship = [Guid.NewGuid()] }), Is.EqualTo("PartDefinition 'Rocket' with 1 owned relationships"));
        }

        [Test]
        public void VerifyQueryDescriptionDifferences()
        {
            Assert.That(ApolloModel.QueryDescriptionDifferences(ApolloModel.Elements), Is.Empty);

            Assert.That(ApolloModel.QueryDescriptionDifferences(ApolloModel.Elements.Skip(1)), Has.Count.EqualTo(1).And.All.StartsWith("expected 1, got 0: LibraryPackage"));
            Assert.That(ApolloModel.QueryDescriptionDifferences([.. ApolloModel.Elements, new PartDefinition { DeclaredName = "Rocket" }]), Is.EqualTo(["expected 0, got 1: PartDefinition 'Rocket' with 0 owned relationships"]));
        }

        [Test]
        public void VerifyIsInherent()
        {
            Assert.That(ApolloModel.IsInherent(CreateViolation("required", "result", "instantiatedType")), Is.True);

            Assert.That(ApolloModel.IsInherent(null), Is.False);
            Assert.That(ApolloModel.IsInherent(CreateViolation("required")), Is.False);
            Assert.That(ApolloModel.IsInherent(CreateViolation("required", "result", "owner")), Is.False);
            Assert.That(ApolloModel.IsInherent(CreateViolation("type", "result")), Is.False);
        }

        private static ContractViolation CreateViolation(string keyword, params string[] missingProperties)
        {
            return new ContractViolation(ContractViolationKind.SchemaMismatch, "x") { Error = new SchemaError("/0", keyword, "x") { MissingProperties = missingProperties } };
        }
    }
}
