// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeMappingsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Tests.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;

    using Microsoft.Extensions.Logging.Abstractions;

    using NUnit.Framework;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    using uml4net;
    using uml4net.xmi;

    [TestFixture]
    public class GraphicalShapeMappingsTestFixture
    {
        private string dataModelFolder;

        private GraphicalNotationSpecification specification;

        private List<TextualNotationRule> textualRules;

        private HashSet<string> textualRuleNames;

        private IXmiElementCache cache;

        private GraphicalShapeMappings mappings;

        private IReadOnlyList<GraphicalShape> shapes;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            this.dataModelFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "datamodel");

            this.specification = GrammarLoader.LoadGraphicalNotationSpecification(Path.Combine(this.dataModelFolder, "SysML-graphical-bnf.kgbnf"));

            this.textualRules =
            [
                ..GrammarLoader.LoadTextualNotationSpecification(Path.Combine(this.dataModelFolder, "KerML-textual-bnf.kebnf")).Rules
                    .Concat(GrammarLoader.LoadTextualNotationSpecification(Path.Combine(this.dataModelFolder, "SysML-textual-bnf.kebnf")).Rules)
            ];

            this.textualRuleNames = [..this.textualRules.Select(rule => rule.RuleName)];

            var reader = XmiReaderBuilder.Create()
                .UsingSettings(settings =>
                {
                    settings.PathMaps = new Dictionary<string, string>
                    {
                        ["pathmap://UML_LIBRARIES/UMLPrimitiveTypes.library.uml"] = Path.Combine(this.dataModelFolder, "PrimitiveTypes.xmi")
                    };

                    settings.LocalReferenceBasePath = this.dataModelFolder;
                })
                .WithLogger(NullLoggerFactory.Instance)
                .Build();

            this.cache = reader.Read(Path.Combine(this.dataModelFolder, "SysML_only_xmi.uml")).Packages[0].Cache;

            this.mappings = GraphicalShapeMappings.Load(Path.Combine(this.dataModelFolder, "SysML-graphical-shape-mappings.json"));
            this.shapes = this.mappings.QueryShapes(this.specification, this.textualRules);
        }

        [Test]
        public void VerifyLoad()
        {
            Assert.That(() => GraphicalShapeMappings.Load(Path.Combine(this.dataModelFolder, "no-such-file.json")), Throws.TypeOf<FileNotFoundException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => LoadMappings("""[{ "image": "part", "metaclas": "PartUsage" }]"""), Throws.InstanceOf<JsonException>());
                Assert.That(() => LoadMappings("""[{ "image": "part", "kind": "Shape" }]"""), Throws.InstanceOf<JsonException>());
                Assert.That(() => LoadMappings("""[{ "image": "part", "guards": ["isReference == true"] }]"""), Throws.TypeOf<FormatException>());
                Assert.That(() => LoadMappings("""[{ "image": "part" }, { "image": "part" }]"""), Throws.TypeOf<InvalidDataException>());
            }

            var mapping = LoadMappings("""
                [{ "image": "port-l-1", "kind": "BoundaryFeature", "metaclass": "PortUsage", "guards": ["isReference = false"], "libraryFeature": "Ports::ports" }]
                """).Mappings[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.mappings.Mappings, Has.Count.EqualTo(this.specification.QueryImageNames().Count));
                Assert.That(mapping.ImageName, Is.EqualTo("port-l-1"));
                Assert.That(mapping.Kind, Is.EqualTo(GraphicalShapeKind.BoundaryFeature));
                Assert.That(mapping.MetaclassName, Is.EqualTo("PortUsage"));
                Assert.That(mapping.Composition, Is.Null);
                Assert.That(mapping.Guards.Select(guard => guard.ToString()), Is.EqualTo(["isReference = false"]));
                Assert.That(mapping.LibraryFeatureName, Is.EqualTo("Ports::ports"));
            }
        }

        [Test]
        public void VerifyQueryShapes()
        {
            Assert.That(() => this.mappings.QueryShapes(null, this.textualRules), Throws.TypeOf<ArgumentNullException>());

            var shapesByImage = this.shapes.ToDictionary(shape => shape.ImageName);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.shapes.Select(shape => shape.ImageName), Is.EqualTo(this.specification.QueryImageNames()));

                Assert.That(shapesByImage["part-ref"].Kind, Is.EqualTo(GraphicalShapeKind.Node));
                Assert.That(shapesByImage["part-ref"].Clause, Is.EqualTo("8.2.3.11"));
                Assert.That(shapesByImage["part-ref"].MetaclassName, Is.EqualTo("PartUsage"));
                Assert.That(shapesByImage["event-occurrence-def"].MetaclassName, Is.EqualTo("OccurrenceDefinition"));

                Assert.That(shapesByImage["parts-compartment"].Kind, Is.EqualTo(GraphicalShapeKind.Compartment));
                Assert.That(shapesByImage["parts-compartment"].Composition, Is.EqualTo("'parts'"));
                Assert.That(shapesByImage["iteration"].Composition, Is.EqualTo("'for iterator'"));

                Assert.That(shapesByImage["subsetting"].Kind, Is.EqualTo(GraphicalShapeKind.Edge));
                Assert.That(shapesByImage["port-l-1"].Kind, Is.EqualTo(GraphicalShapeKind.BoundaryFeature));
                Assert.That(shapesByImage["fork-node"].Composition, Is.Empty);
            }

            Assert.That(LoadMappings("""[{ "image": "subsetting" }]""").QueryShapes(this.specification, this.textualRules), Is.Empty);
        }

        [Test]
        public void VerifyQueryShapesBySpecificity()
        {
            Assert.That(() => GraphicalShapeMappings.QueryShapesBySpecificity(this.shapes, null), Throws.TypeOf<ArgumentNullException>());

            var imageNames = GraphicalShapeMappings.QueryShapesBySpecificity(this.shapes, this.cache).Select(shape => shape.ImageName).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(imageNames, Is.EquivalentTo(this.shapes.Select(shape => shape.ImageName)));
                Assert.That(imageNames[..2], Is.EquivalentTo(["start-node", "done-node"]));
                Assert.That(imageNames.IndexOf("metadata-feature-annotation-node"), Is.LessThan(imageNames.IndexOf("item")));
                Assert.That(imageNames.IndexOf("part"), Is.LessThan(imageNames.IndexOf("item")));
                Assert.That(imageNames.IndexOf("part"), Is.LessThan(imageNames.IndexOf("part-ref")));
                Assert.That(imageNames.IndexOf("general-compartment"), Is.GreaterThan(imageNames.IndexOf("features-compartment")));
            }
        }

        [Test]
        public void VerifyQueryShadowedShapes()
        {
            Assert.That(() => GraphicalShapeMappings.QueryShadowedShapes(this.specification, this.shapes, null), Throws.TypeOf<ArgumentNullException>());

            var shadowed = GraphicalShapeMappings.QueryShadowedShapes(this.specification, this.shapes, this.cache);

            var descriptions = shadowed.Select(shape => $"{shape.ProductionName}: {shape.ShadowingImageName} > {shape.ShadowedImageName}");

            Assert.That(shadowed, Is.Empty, $"Shapes an earlier alternative always pre-empts: {string.Join(", ", descriptions)}");

            var choice = new GraphicalNotationSpecification();

            choice.Rules.AddRange(
            [
                GrammarLoader.LoadGraphicalNotationRule("choice", "general | specific | other-kind | unrelated | library"),
                GrammarLoader.LoadGraphicalNotationRule("general", "<img src=\"images/general.svg\">"),
                GrammarLoader.LoadGraphicalNotationRule("specific", "<img src=\"images/specific.svg\">"),
                GrammarLoader.LoadGraphicalNotationRule("other-kind", "<img src=\"images/other-kind.svg\">"),
                GrammarLoader.LoadGraphicalNotationRule("unrelated", "<img src=\"images/unrelated.svg\">"),
                GrammarLoader.LoadGraphicalNotationRule("library", "<img src=\"images/library.svg\">"),
                GrammarLoader.LoadGraphicalNotationRule("compartment", "<img src=\"images/all-parts.svg\"> | <img src=\"images/reference-parts.svg\">")
            ]);

            GraphicalShape[] alternatives =
            [
                new("general", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty),
                new("specific", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("isReference = true")]),
                new("other-kind", GraphicalShapeKind.Edge, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("isReference = true")]),
                new("unrelated", GraphicalShapeKind.Node, "8.2.3.10", "ItemUsage", string.Empty, [GraphicalShapeGuard.Parse("isReference = true")]),
                new("library", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, libraryFeatureName: "Parts::parts"),
                new("all-parts", GraphicalShapeKind.Compartment, "8.2.3.11", "PartUsage", "'parts'"),
                new("reference-parts", GraphicalShapeKind.Compartment, "8.2.3.11", "PartUsage", "'parts'", [GraphicalShapeGuard.Parse("isReference = true")])
            ];

            Assert.That(GraphicalShapeMappings.QueryShadowedShapes(choice, alternatives, this.cache), Is.EqualTo([("choice", "general", "specific")]));
        }

        [Test]
        public void VerifyQueryOrphanedMappings()
        {
            Assert.That(() => this.mappings.QueryOrphanedMappings(null), Throws.TypeOf<ArgumentNullException>());

            var orphaned = this.mappings.QueryOrphanedMappings(this.specification);

            Assert.That(orphaned, Is.Empty, $"Mapped images the grammar no longer embeds: {string.Join(", ", orphaned.Select(mapping => mapping.ImageName))}");

            var defective = LoadMappings("""[{ "image": "part" }, { "image": "no-such-image", "metaclass": "PartUsage" }]""");

            Assert.That(defective.QueryOrphanedMappings(this.specification).Select(mapping => mapping.ImageName), Is.EqualTo(["no-such-image"]));
        }

        [Test]
        public void VerifyQueryRedundantValues()
        {
            Assert.That(() => this.mappings.QueryRedundantValues(null, this.textualRules), Throws.TypeOf<ArgumentNullException>());

            var redundant = this.mappings.QueryRedundantValues(this.specification, this.textualRules);

            Assert.That(redundant, Is.Empty, $"Curated values the grammars supply: {string.Join(", ", redundant.Select(value => $"{value.ImageName}.{value.PropertyName}"))}");

            var defective = LoadMappings("""
                [
                  { "image": "part", "kind": "Node", "metaclass": "PartUsage", "composition": "part-name-compartment" },
                  { "image": "parts-compartment", "metaclass": "PartUsage", "composition": "'parts'" },
                  { "image": "fork-node", "metaclass": "ForkNode", "composition": "" },
                  { "image": "event-occurrence-def", "metaclass": "OccurrenceDefinition", "composition": "event-occurrence-def-name-compartment" }
                ]
                """);

            Assert.That(defective.QueryRedundantValues(this.specification, this.textualRules), Is.EquivalentTo(
            [
                ("part", "kind"),
                ("part", "metaclass"),
                ("parts-compartment", "composition"),
                ("fork-node", "composition")
            ]));
        }

        [Test]
        public void VerifyQueryUnmappedImages()
        {
            Assert.That(() => this.mappings.QueryUnmappedImages(null, this.textualRules), Throws.TypeOf<ArgumentNullException>());

            var unmapped = this.mappings.QueryUnmappedImages(this.specification, this.textualRules);

            Assert.That(unmapped, Is.Empty, $"Images without a mapping or a metaclass: {string.Join(", ", unmapped)}");

            var partial = LoadMappings("""[{ "image": "part", "composition": "part-name-compartment" }, { "image": "subsetting" }]""");
            var partiallyUnmapped = partial.QueryUnmappedImages(this.specification, this.textualRules);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(partiallyUnmapped, Has.Count.EqualTo(this.specification.QueryImageNames().Count - 1));
                Assert.That(partiallyUnmapped, Does.Contain("subsetting"));
                Assert.That(partiallyUnmapped, Does.Not.Contain("part"));
            }
        }

        [Test]
        public void VerifyQueryUnresolvedCompositionReferences()
        {
            Assert.That(() => GraphicalShapeMappings.QueryUnresolvedCompositionReferences(this.shapes, null, this.textualRuleNames),
                Throws.TypeOf<ArgumentNullException>());

            var unresolved = GraphicalShapeMappings.QueryUnresolvedCompositionReferences(this.shapes, this.specification, this.textualRuleNames);

            Assert.That(unresolved, Is.Empty,
                $"Unresolved composition references: {string.Join(", ", unresolved.Select(reference => $"{reference.ImageName} -> {reference.ReferenceName}"))}");

            GraphicalShape[] defective =
            [
                new("defective", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", "part-name-compartment no-such-production NoSuchRule &no-such-end"),
                new("malformed", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", "part-name-compartment )")
            ];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(GraphicalShapeMappings.QueryUnresolvedCompositionReferences([defective[0]], this.specification, this.textualRuleNames),
                    Is.EquivalentTo([("defective", "no-such-production"), ("defective", "NoSuchRule"), ("defective", "no-such-end")]));

                Assert.That(() => GraphicalShapeMappings.QueryUnresolvedCompositionReferences([defective[1]], this.specification, this.textualRuleNames),
                    Throws.TypeOf<InvalidDataException>());
            }
        }

        [Test]
        public void VerifyQueryUnresolvedMetamodelNames()
        {
            Assert.That(() => GraphicalShapeMappings.QueryUnresolvedMetamodelNames(this.shapes, null), Throws.TypeOf<ArgumentNullException>());

            var unresolved = GraphicalShapeMappings.QueryUnresolvedMetamodelNames(this.shapes, this.cache);

            Assert.That(unresolved, Is.Empty, $"Unresolved metamodel names: {string.Join(", ", unresolved.Select(name => $"{name.ImageName} -> {name.MetamodelName}"))}");

            GraphicalShape[] defective =
            [
                new("resolved", GraphicalShapeKind.Edge, "8.2.3.6", "FeatureMembership", string.Empty,
                [
                    GraphicalShapeGuard.Parse("ownedMemberFeature.isComposite = true"), GraphicalShapeGuard.Parse("visibility = private"),
                    GraphicalShapeGuard.Parse("ownedRelatedElement has at most 1"), GraphicalShapeGuard.Parse("owningMembership is kind of ParameterMembership")
                ]),
                new("no-metaclass", GraphicalShapeKind.Node, "8.2.3.11", "NoSuchMetaclass", string.Empty),
                new("no-property", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("noSuchProperty is empty")]),
                new("no-literal", GraphicalShapeKind.Node, "8.2.3.12", "PortUsage", string.Empty, [GraphicalShapeGuard.Parse("direction = sideways")]),
                new("not-boolean", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("isReference <> yes")]),
                new("not-comparable", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("declaredName = true")]),
                new("no-kind", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("owningMembership is not kind of NoSuchMetaclass")]),
                new("not-a-count", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("nestedPort has at most many")]),
                new("multi-valued-path", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("ownedFeature.isComposite = true")]),
                new("never-empty", GraphicalShapeKind.Edge, "8.2.3.5", "Membership", string.Empty, [GraphicalShapeGuard.Parse("memberElement is empty")]),
                new("single-count", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("owningMembership has at most 1")]),
                new("multi-valued-kind", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty, [GraphicalShapeGuard.Parse("ownedRelationship is kind of Membership")]),
                new("one-disjunct", GraphicalShapeKind.Node, "8.2.3.11", "PartUsage", string.Empty,
                    [GraphicalShapeGuard.Parse("isReference = false or owningType is kind of NoSuchMetaclass or owningType is empty")])
            ];

            Assert.That(GraphicalShapeMappings.QueryUnresolvedMetamodelNames(defective, this.cache), Is.EquivalentTo(
            [
                ("no-metaclass", "NoSuchMetaclass"),
                ("no-property", "noSuchProperty is empty"),
                ("no-literal", "direction = sideways"),
                ("not-boolean", "isReference <> yes"),
                ("not-comparable", "declaredName = true"),
                ("no-kind", "owningMembership is not kind of NoSuchMetaclass"),
                ("not-a-count", "nestedPort has at most many"),
                ("multi-valued-path", "ownedFeature.isComposite = true"),
                ("never-empty", "memberElement is empty"),
                ("single-count", "owningMembership has at most 1"),
                ("multi-valued-kind", "ownedRelationship is kind of Membership"),
                ("one-disjunct", "owningType is kind of NoSuchMetaclass")
            ]));
        }

        private static GraphicalShapeMappings LoadMappings(string json)
        {
            var filePath = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"{TestContext.CurrentContext.Test.Name}-{Guid.NewGuid():N}.json");
            File.WriteAllText(filePath, json);

            try
            {
                return GraphicalShapeMappings.Load(filePath);
            }
            finally
            {
                File.Delete(filePath);
            }
        }
    }
}
