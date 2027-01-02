// -------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreTextualNotationElementFactoryGenerator.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using SysML2.NET.CodeGenerator.Extensions;

    using uml4net.Classification;
    using uml4net.Extensions;
    using uml4net.SimpleClassifiers;
    using uml4net.StructuredClassifiers;
    using uml4net.xmi.Readers;

    /// <summary>
    /// Generates the factory that the textual notation reader creates model elements with and sets their
    /// properties through, one statically typed branch per metaclass and per stored property.
    /// </summary>
    public class UmlCoreTextualNotationElementFactoryGenerator : UmlHandleBarsGenerator
    {
        /// <summary>
        /// The name of the template of the factory.
        /// </summary>
        private const string TemplateName = "core-textual-notation-element-factory-template";

        /// <summary>
        /// The properties that hold ownership, which the reader sets through the ownership operations.
        /// </summary>
        private static readonly HashSet<string> OwnershipPropertyNames = ["ownedRelationship", "ownedRelatedElement", "owningRelationship", "owningRelatedElement"];

        /// <summary>
        /// Generates the factory.
        /// </summary>
        /// <param name="xmiReaderResult">The UML model of the abstract syntax.</param>
        /// <param name="outputDirectory">The directory the file is written to.</param>
        /// <returns>A task that completes when the file is written.</returns>
        public override Task GenerateAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            return this.GenerateElementFactoryAsync(xmiReaderResult, outputDirectory);
        }

        /// <summary>
        /// Generates the factory and returns its source code.
        /// </summary>
        /// <param name="xmiReaderResult">The UML model of the abstract syntax.</param>
        /// <param name="outputDirectory">The directory the file is written to.</param>
        /// <returns>The generated source code.</returns>
        public async Task<string> GenerateElementFactoryAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(xmiReaderResult);
            ArgumentNullException.ThrowIfNull(outputDirectory);

            var classes = xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(package => package.PackagedElement.OfType<IClass>())
                .OrderBy(@class => @class.Name, StringComparer.Ordinal)
                .ToList();

            var metaclasses = classes
                .Where(@class => !@class.IsAbstract)
                .Select(@class => new { @class.Name, TypeName = @class.QueryFullyQualifiedTypeName(targetInterface: false) });

            var properties = classes
                .SelectMany(@class => @class.OwnedAttribute
                    .Where(property => !property.IsDerived && !property.IsDerivedUnion && !OwnershipPropertyNames.Contains(property.Name))
                    .Select(property => (Class: @class, Property: property)))
                .GroupBy(owned => owned.Property.Name, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new
                {
                    Name = group.Key,
                    MethodName = $"Assign{group.Key.CapitalizeFirstLetter()}",
                    Setters = group
                        .OrderByDescending(owned => owned.Class.QueryAllGeneralClassifiers().Count)
                        .ThenBy(owned => owned.Class.Name, StringComparer.Ordinal)
                        .Select(owned => EmitSetter(owned.Class, owned.Property))
                        .ToList()
                });

            var classifications = classes
                .SelectMany(@class => @class.OwnedAttribute
                    .Where(property => !OwnershipPropertyNames.Contains(property.Name))
                    .Select(property => (Class: @class, Property: property)))
                .GroupBy(owned => owned.Property.Name, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new
                {
                    Name = group.Key,
                    MethodName = $"Classify{group.Key.CapitalizeFirstLetter()}",
                    Arms = group
                        .GroupBy(owned => owned.Class)
                        .Select(owners => owners.First())
                        .OrderByDescending(owned => owned.Class.QueryAllGeneralClassifiers().Count)
                        .ThenBy(owned => owned.Class.Name, StringComparer.Ordinal)
                        .Select(owned => $"{owned.Class.QueryFullyQualifiedTypeName()} => SyntaxPropertyKind.{QueryKind(owned.Property)},")
                        .ToList()
                });

            var generatedCode = this.CodeCleanup(this.Templates[TemplateName](new { Metaclasses = metaclasses, Properties = properties, Classifications = classifications }));

            await WriteAsync(generatedCode, outputDirectory, "SyntaxElementFactory.cs");

            return generatedCode;
        }

        /// <summary>
        /// Registers the Handlebars helpers the template needs.
        /// </summary>
        protected override void RegisterHelpers()
        {
        }

        /// <summary>
        /// Registers the template of the factory.
        /// </summary>
        protected override void RegisterTemplates()
        {
            this.RegisterTemplate(TemplateName);
        }

        /// <summary>
        /// Queries how the reader treats a value that the notation gives for a property.
        /// </summary>
        /// <param name="property">The property.</param>
        /// <returns>The name of the kind.</returns>
        private static string QueryKind(IProperty property)
        {
            if (!property.IsDerived && !property.IsDerivedUnion)
            {
                return "Stored";
            }

            return property.QueryRedefinedAndSubsettedClosure().Any(general => general.Name == "ownedRelatedElement") ? "OwnedRelatedElement" : "Derived";
        }

        /// <summary>
        /// Emits the statement that sets a property of an element of a metaclass when the value suits it.
        /// </summary>
        /// <param name="class">The metaclass that declares the property.</param>
        /// <param name="property">The property.</param>
        /// <returns>The statement.</returns>
        private static string EmitSetter(IClass @class, IProperty property)
        {
            var owner = $"{@class.Name.LowerCaseFirstLetter()}Owner";
            var value = $"{@class.Name.LowerCaseFirstLetter()}Value";
            var member = $"{owner}.{property.Name.CapitalizeFirstLetter()}";
            var isCollection = property.QueryIsEnumerable();

            if (property.Type is IClass reference && !isCollection)
            {
                var typeName = reference.QueryFullyQualifiedTypeName();

                return $"if (element is {@class.QueryFullyQualifiedTypeName()} {owner} && value is null or {typeName}) {{ {member} = value as {typeName}; return ReferenceEquals({member}, value); }}";
            }

            var condition = property.Type switch
            {
                IEnumeration enumeration => $"value is string {value}Text && !char.IsDigit({value}Text, 0) && Enum.TryParse<{enumeration.QueryFullyQualifiedTypeName()}>({value}Text, true, out var {value})",
                IClass type => $"value is {type.QueryFullyQualifiedTypeName()} {value}",
                { Name: "Boolean" } => $"value is bool {value}",
                { Name: "Integer" } => $"value is int {value}",
                { Name: "Real" } => $"value is double {value}",
                _ => $"value is string {value}"
            };

            var assignment = isCollection ? $"{member}.Add({value});" : $"{member} = {value};";

            return $"if (element is {@class.QueryFullyQualifiedTypeName()} {owner} && {condition}) {{ {assignment} return true; }}";
        }
    }
}
