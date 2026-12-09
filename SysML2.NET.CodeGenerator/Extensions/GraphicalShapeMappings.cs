// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeMappings.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    using uml4net;
    using uml4net.Classification;
    using uml4net.CommonStructure;
    using uml4net.Extensions;
    using uml4net.SimpleClassifiers;
    using uml4net.StructuredClassifiers;

    /// <summary>
    /// The curated mappings of the images of the graphical BNF (<c>Resources/SysML-graphical-bnf.kgbnf</c>), read from
    /// <c>Resources/SysML-graphical-shape-mappings.json</c> and completed by what the grammars supply.
    /// </summary>
    /// <remarks>
    /// Shapes compete only as alternatives of one production and of one kind, and the first in <see cref="QueryShapesBySpecificity" /> order whose
    /// guards hold wins, a membership's before its member element's; compartments do not compete, as each lists every element its guards admit.
    /// </remarks>
    public sealed class GraphicalShapeMappings
    {
        /// <summary>
        /// The options that read the mappings file, rejecting any property a mapping does not declare and any mapping without an image.
        /// </summary>
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectRequiredConstructorParameters = true,
            Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
        };

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalShapeMappings" /> class.
        /// </summary>
        /// <param name="mappings">The curated mappings, one per image.</param>
        private GraphicalShapeMappings(IReadOnlyList<GraphicalShapeMapping> mappings)
        {
            this.Mappings = mappings;
        }

        /// <summary>
        /// Gets the curated mappings, in file order.
        /// </summary>
        public IReadOnlyList<GraphicalShapeMapping> Mappings { get; }

        /// <summary>
        /// Reads the curated mappings from a JSON file.
        /// </summary>
        /// <param name="fileUri">The path of the mappings file.</param>
        /// <returns>The loaded <see cref="GraphicalShapeMappings" />.</returns>
        /// <exception cref="FileNotFoundException">Thrown when <paramref name="fileUri" /> locates no file.</exception>
        /// <exception cref="JsonException">Thrown when the file is not an array of mappings, or a mapping holds an unknown property.</exception>
        /// <exception cref="FormatException">Thrown when a guard is not a guard condition.</exception>
        /// <exception cref="InvalidDataException">Thrown when an image is mapped more than once.</exception>
        public static GraphicalShapeMappings Load(string fileUri)
        {
            if (!File.Exists(fileUri))
            {
                throw new FileNotFoundException("File not found", fileUri);
            }

            var records = JsonSerializer.Deserialize<List<MappingRecord>>(File.ReadAllText(fileUri), SerializerOptions) ?? [];
            var duplicateImageNames = records.GroupBy(record => record.Image).Where(group => group.Count() > 1).Select(group => group.Key).ToList();

            if (duplicateImageNames.Count > 0)
            {
                throw new InvalidDataException($"'{fileUri}' maps these images more than once: {string.Join(", ", duplicateImageNames)}");
            }

            return new GraphicalShapeMappings(
            [
                ..records.Select(record => new GraphicalShapeMapping(record.Image, record.Metaclass, record.Composition,
                    record.Guards?.Select(GraphicalShapeGuard.Parse).ToList(), record.Note, record.Kind, record.LibraryFeature))
            ]);
        }

        /// <summary>
        /// Orders competing shapes: those presenting a library feature first, then most specific metaclass first, then in their given order.
        /// </summary>
        /// <param name="shapes">The shapes to order, the alternatives of one production.</param>
        /// <param name="cache">The cache of the loaded metamodel.</param>
        /// <returns>The ordered shapes, those whose metaclass does not resolve last.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static IReadOnlyList<GraphicalShape> QueryShapesBySpecificity(IEnumerable<GraphicalShape> shapes, IXmiElementCache cache)
        {
            ArgumentNullException.ThrowIfNull(shapes);
            ArgumentNullException.ThrowIfNull(cache);

            var metaclasses = QueryMetaclassesByName(cache);

            return
            [
                ..shapes.OrderByDescending(shape => shape.LibraryFeatureName != null)
                    .ThenByDescending(shape => metaclasses.TryGetValue(shape.MetaclassName, out var metaclass) ? metaclass.QueryAllGeneralClassifiers().Count : -1)
            ];
        }

        /// <summary>
        /// Returns the shapes that can never be selected, because an earlier alternative of the same production and kind, of the same or a more
        /// general metaclass, holds under a proper subset of their guards.
        /// </summary>
        /// <param name="specification">The loaded graphical notation.</param>
        /// <param name="shapes">The resolved shapes.</param>
        /// <param name="cache">The cache of the loaded metamodel.</param>
        /// <returns>Each shadowed shape's image, with the production and the image of the shape that pre-empts it.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static IReadOnlyList<(string ProductionName, string ShadowingImageName, string ShadowedImageName)> QueryShadowedShapes(
            GraphicalNotationSpecification specification, IEnumerable<GraphicalShape> shapes, IXmiElementCache cache)
        {
            ArgumentNullException.ThrowIfNull(specification);
            ArgumentNullException.ThrowIfNull(shapes);
            ArgumentNullException.ThrowIfNull(cache);

            var shapesByImage = shapes.ToDictionary(shape => shape.ImageName, StringComparer.Ordinal);
            var metaclasses = QueryMetaclassesByName(cache);

            return
            [
                ..specification.Rules.SelectMany(production =>
                {
                    var alternatives = QueryShapesBySpecificity(specification.QueryAlternativeImageNames(production).Distinct().Where(shapesByImage.ContainsKey)
                        .Select(imageName => shapesByImage[imageName]), cache);

                    return alternatives.SelectMany((shadowed, index) => alternatives.Take(index)
                        .Where(shadowing => IsShadowing(shadowing, shadowed, metaclasses))
                        .Select(shadowing => (production.RuleName, shadowing.ImageName, shadowed.ImageName)));
                })
            ];
        }

        /// <summary>
        /// Returns the references in the shapes' compositions that name no graphical production and no textual rule.
        /// </summary>
        /// <param name="shapes">The shapes to check.</param>
        /// <param name="specification">The loaded graphical notation.</param>
        /// <param name="textualRuleNames">The names of the textual notation rules.</param>
        /// <returns>The unresolved references, each with the image whose composition holds it.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="InvalidDataException">Thrown when a composition is not valid graphical notation.</exception>
        public static IReadOnlyList<(string ImageName, string ReferenceName)> QueryUnresolvedCompositionReferences(IEnumerable<GraphicalShape> shapes,
            GraphicalNotationSpecification specification, IReadOnlySet<string> textualRuleNames)
        {
            ArgumentNullException.ThrowIfNull(shapes);
            ArgumentNullException.ThrowIfNull(specification);

            return specification.QueryUnresolvedReferences(shapes.Select(shape => shape.QueryComposition()), textualRuleNames);
        }

        /// <summary>
        /// Returns the metaclass, guard property and guard value names of the shapes that resolve against nothing in the metamodel.
        /// </summary>
        /// <param name="shapes">The shapes to check.</param>
        /// <param name="cache">The cache of the loaded metamodel.</param>
        /// <returns>The unresolved names, each with the image whose shape holds it.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static IReadOnlyList<(string ImageName, string MetamodelName)> QueryUnresolvedMetamodelNames(IEnumerable<GraphicalShape> shapes, IXmiElementCache cache)
        {
            ArgumentNullException.ThrowIfNull(shapes);
            ArgumentNullException.ThrowIfNull(cache);

            var metaclasses = QueryMetaclassesByName(cache);

            return
            [
                ..shapes.SelectMany(shape => metaclasses.TryGetValue(shape.MetaclassName, out var metaclass)
                    ? shape.Guards.SelectMany(guard => guard.Conditions)
                        .Where(condition => !IsResolved(condition, metaclass, metaclasses))
                        .Select(condition => (shape.ImageName, MetamodelName: condition.ToString()))
                    : [(shape.ImageName, shape.MetaclassName)])
            ];
        }

        /// <summary>
        /// Returns the mappings whose image the graphical BNF no longer embeds.
        /// </summary>
        /// <param name="specification">The loaded graphical notation.</param>
        /// <returns>The orphaned mappings, which should be re-anchored or pruned.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="specification" /> is null.</exception>
        public IReadOnlyList<GraphicalShapeMapping> QueryOrphanedMappings(GraphicalNotationSpecification specification)
        {
            ArgumentNullException.ThrowIfNull(specification);

            var imageNames = specification.QueryImageNames().ToHashSet(StringComparer.Ordinal);
            return [..this.Mappings.Where(mapping => !imageNames.Contains(mapping.ImageName))];
        }

        /// <summary>
        /// Returns the curated values that the grammars already supply, which should be removed from the mappings file.
        /// </summary>
        /// <param name="specification">The loaded graphical notation.</param>
        /// <param name="textualRules">The rules of the textual notation.</param>
        /// <returns>Each redundant value's image and property name.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public IReadOnlyList<(string ImageName, string PropertyName)> QueryRedundantValues(GraphicalNotationSpecification specification,
            IEnumerable<TextualNotationRule> textualRules)
        {
            var derivation = new GraphicalShapeDerivation(specification, textualRules);

            return
            [
                ..this.Mappings.SelectMany(mapping => QueryRedundantPropertyNames(mapping, Derive(mapping, derivation))
                    .Select(propertyName => (mapping.ImageName, propertyName)))
            ];
        }

        /// <summary>
        /// Resolves every image the graphical BNF embeds into a shape, completing its mapping with what the grammars supply.
        /// </summary>
        /// <param name="specification">The loaded graphical notation.</param>
        /// <param name="textualRules">The rules of the textual notation.</param>
        /// <returns>The shapes, in grammar order, leaving out the images <see cref="QueryUnmappedImages" /> reports.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public IReadOnlyList<GraphicalShape> QueryShapes(GraphicalNotationSpecification specification, IEnumerable<TextualNotationRule> textualRules)
        {
            var derivation = new GraphicalShapeDerivation(specification, textualRules);
            var mappings = this.Mappings.ToDictionary(mapping => mapping.ImageName, StringComparer.Ordinal);

            return
            [
                ..specification.QueryImageNames()
                    .Where(mappings.ContainsKey)
                    .Select(imageName => (Mapping: mappings[imageName], Derived: Derive(mappings[imageName], derivation)))
                    .Where(resolution => (resolution.Mapping.MetaclassName ?? resolution.Derived.MetaclassName) != null)
                    .Select(resolution => new GraphicalShape(resolution.Mapping.ImageName, resolution.Mapping.Kind ?? resolution.Derived.Kind,
                        derivation.QueryClause(resolution.Mapping.ImageName), resolution.Mapping.MetaclassName ?? resolution.Derived.MetaclassName,
                        resolution.Mapping.Composition ?? resolution.Derived.Composition, resolution.Mapping.Guards, resolution.Mapping.Note,
                        resolution.Mapping.LibraryFeatureName))
            ];
        }

        /// <summary>
        /// Returns the images the graphical BNF embeds that no mapping covers, or whose metaclass is neither curated nor derivable.
        /// </summary>
        /// <param name="specification">The loaded graphical notation.</param>
        /// <param name="textualRules">The rules of the textual notation.</param>
        /// <returns>The unmapped image names, in grammar order.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public IReadOnlyList<string> QueryUnmappedImages(GraphicalNotationSpecification specification, IEnumerable<TextualNotationRule> textualRules)
        {
            var mappedImageNames = this.QueryShapes(specification, textualRules).Select(shape => shape.ImageName).ToHashSet(StringComparer.Ordinal);

            return [..specification.QueryImageNames().Where(imageName => !mappedImageNames.Contains(imageName))];
        }

        /// <summary>
        /// Derives what the grammars supply for a mapping: its kind, and the metaclass and composition its effective kind implies.
        /// </summary>
        /// <param name="mapping">The curated mapping.</param>
        /// <param name="derivation">The derivation over the loaded grammars.</param>
        /// <returns>The derived values, each <see langword="null" /> when the grammars do not supply it.</returns>
        private static (GraphicalShapeKind Kind, string MetaclassName, string Composition) Derive(GraphicalShapeMapping mapping, GraphicalShapeDerivation derivation)
        {
            var curatedComposition = GrammarLoader.LoadGraphicalNotationRule(mapping.ImageName, mapping.Composition);
            var derivedKind = derivation.DeriveKind(mapping.ImageName, curatedComposition);
            var kind = mapping.Kind ?? derivedKind;
            var derivedComposition = GraphicalShapeDerivation.DeriveComposition(mapping.ImageName, kind);

            var metaclassName = kind == GraphicalShapeKind.Node
                ? derivation.DeriveMetaclassName(GrammarLoader.LoadGraphicalNotationRule(mapping.ImageName, mapping.Composition ?? derivedComposition))
                : null;

            return (derivedKind, metaclassName, derivedComposition);
        }

        /// <summary>
        /// Asserts whether a condition's property path navigates single-valued properties of the metamodel from a metaclass, and whether its test
        /// and operand fit the multiplicity and type of the last property.
        /// </summary>
        /// <param name="condition">The condition to resolve.</param>
        /// <param name="metaclass">The metaclass the path starts from.</param>
        /// <param name="metaclasses">The metaclasses of the metamodel, by name.</param>
        /// <returns><see langword="true" /> when the condition can both hold and fail on some element of the metaclass.</returns>
        private static bool IsResolved(GraphicalShapeCondition condition, IClass metaclass, Dictionary<string, IClass> metaclasses)
        {
            IType type = metaclass;
            IProperty property = null;

            foreach (var propertyName in condition.QueryPropertyNames())
            {
                if (property?.QueryIsEnumerable() == true)
                {
                    return false;
                }

                property = (type as IClass)?.QueryAllProperties().FirstOrDefault(candidate => candidate.Name == propertyName);

                if (property == null)
                {
                    return false;
                }

                type = property.Type;
            }

            return property != null && condition.Kind switch
            {
                GraphicalShapeConditionKind.IsEmpty or GraphicalShapeConditionKind.IsNotEmpty => property.Lower == 0,
                GraphicalShapeConditionKind.HasAtMost => property.QueryIsEnumerable()
                                                         && int.TryParse(condition.Value, NumberStyles.None, CultureInfo.InvariantCulture, out _),
                _ when property.QueryIsEnumerable() => false,
                GraphicalShapeConditionKind.IsKindOf or GraphicalShapeConditionKind.IsNotKindOf => metaclasses.ContainsKey(condition.Value),
                _ => type switch
                {
                    IEnumeration enumeration => enumeration.OwnedLiteral.Any(literal => literal.Name == condition.Value),
                    IPrimitiveType { Name: "Boolean" } => condition.Value is "true" or "false",
                    _ => false
                }
            };
        }

        /// <summary>
        /// Asserts whether one shape pre-empts another: the same kind, other than a compartment, no library feature, the same or a more general
        /// metaclass, and a proper subset of its guards.
        /// </summary>
        /// <param name="shadowing">The shape tried first.</param>
        /// <param name="shadowed">The shape tried later.</param>
        /// <param name="metaclasses">The metaclasses of the metamodel, by name.</param>
        /// <returns><see langword="true" /> when <paramref name="shadowed" /> can never be selected after <paramref name="shadowing" />.</returns>
        private static bool IsShadowing(GraphicalShape shadowing, GraphicalShape shadowed, Dictionary<string, IClass> metaclasses)
        {
            if (shadowing.Kind != shadowed.Kind || shadowing.Kind == GraphicalShapeKind.Compartment || shadowing.LibraryFeatureName != null
                || !metaclasses.TryGetValue(shadowing.MetaclassName, out var general)
                || !metaclasses.TryGetValue(shadowed.MetaclassName, out var specific))
            {
                return false;
            }

            var shadowingConditions = shadowing.Guards.Select(guard => guard.ToString()).ToHashSet(StringComparer.Ordinal);

            return (specific == general || specific.QueryAllGeneralClassifiers().Contains(general))
                   && shadowingConditions.IsProperSubsetOf(shadowed.Guards.Select(guard => guard.ToString()));
        }

        /// <summary>
        /// Returns the mappings-file names of the curated values of a mapping that equal what the grammars supply.
        /// </summary>
        /// <param name="mapping">The curated mapping.</param>
        /// <param name="derived">The values derived for the mapping.</param>
        /// <returns>The redundant property names.</returns>
        private static IEnumerable<string> QueryRedundantPropertyNames(GraphicalShapeMapping mapping,
            (GraphicalShapeKind Kind, string MetaclassName, string Composition) derived)
        {
            if (mapping.Kind == derived.Kind)
            {
                yield return JsonNamingPolicy.CamelCase.ConvertName(nameof(MappingRecord.Kind));
            }

            if (mapping.MetaclassName != null && mapping.MetaclassName == derived.MetaclassName)
            {
                yield return JsonNamingPolicy.CamelCase.ConvertName(nameof(MappingRecord.Metaclass));
            }

            if (mapping.Composition != null && mapping.Composition == derived.Composition)
            {
                yield return JsonNamingPolicy.CamelCase.ConvertName(nameof(MappingRecord.Composition));
            }
        }

        /// <summary>
        /// Indexes the metaclasses of the loaded metamodel by name.
        /// </summary>
        /// <param name="cache">The cache of the loaded metamodel.</param>
        /// <returns>The metaclasses, by name.</returns>
        private static Dictionary<string, IClass> QueryMetaclassesByName(IXmiElementCache cache)
            => cache.Values.OfType<IClass>().GroupBy(metaclass => metaclass.Name).ToDictionary(group => group.Key, group => group.First());

        /// <summary>
        /// One entry of the mappings file.
        /// </summary>
        private sealed class MappingRecord
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="MappingRecord" /> class.
            /// </summary>
            /// <param name="image">The image file name without its extension.</param>
            /// <param name="metaclass">The metaclass whose elements the shape presents, when the grammars do not supply it.</param>
            /// <param name="composition">The text and nested productions the image holds, when the grammars do not supply them.</param>
            /// <param name="guards">The guards, each written as one condition or several joined by <c>or</c>.</param>
            /// <param name="note">The reading chosen where the clause admits more than one, or the correction made to the image's text.</param>
            /// <param name="kind">The role the shape plays in a diagram, when the grammars do not supply it.</param>
            /// <param name="libraryFeature">The qualified name of the one standard-library feature the shape presents, if any.</param>
             [JsonConstructor]
            public MappingRecord(string image, string metaclass = null, string composition = null, List<string> guards = null, string note = null,
                GraphicalShapeKind? kind = null, string libraryFeature = null)
            {
                this.Image = image;
                this.Metaclass = metaclass;
                this.Composition = composition;
                this.Guards = guards;
                this.Note = note;
                this.Kind = kind;
                this.LibraryFeature = libraryFeature;
            }

            /// <summary>
            /// Gets the image file name without its extension.
            /// </summary>
            public string Image { get; }

            /// <summary>
            /// Gets the metaclass whose elements the shape presents, when the grammars do not supply it.
            /// </summary>
            public string Metaclass { get; }

            /// <summary>
            /// Gets the text and nested productions the image holds, when the grammars do not supply them.
            /// </summary>
            public string Composition { get; }

            /// <summary>
            /// Gets the guards, each written as one condition or several joined by <c>or</c>, such as <c>isReference = true</c>.
            /// </summary>
            public List<string> Guards { get; }

            /// <summary>
            /// Gets the reading chosen where the clause admits more than one, or the correction made to the image's text.
            /// </summary>
            public string Note { get; }

            /// <summary>
            /// Gets the role the shape plays in a diagram, when the grammars do not supply it.
            /// </summary>
            public GraphicalShapeKind? Kind { get; }

            /// <summary>
            /// Gets the qualified name of the one standard-library feature the shape presents, if any.
            /// </summary>
            public string LibraryFeature { get; }
        }
    }
}
