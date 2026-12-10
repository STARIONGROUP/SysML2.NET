// ------------------------------------------------------------------------------------------------
// <copyright file="ClonerHelper.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.OpenApiHandleBarHelpers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using HandlebarsDotNet;

    using Microsoft.OpenApi;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.Generators.OpenApiHandleBarsGenerators;

    /// <summary>
    /// A handlebars block helper that supports the generation of the data transfer object clone extensions
    /// </summary>
    public static class ClonerHelper
    {
        /// <summary>
        /// The name of the variable that holds the data transfer object being cloned
        /// </summary>
        private const string SourceName = "dto";

        /// <summary>
        /// The indentation of a property initializer in the clone extensions template, which the code formatter leaves unchanged inside a lambda
        /// </summary>
        private const int PropertyInitializerIndentation = 20;

        /// <summary>
        /// The names of the union alternatives that stand for a SysML v2 element, cloned by the Core DTO clone extensions
        /// </summary>
        private static readonly HashSet<string> ElementSchemaNames = new(["Element", "ElementRequest"], StringComparer.Ordinal);

        /// <summary>
        /// Registers the <see cref="ClonerHelper"/>
        /// </summary>
        /// <param name="handlebars">
        /// The <see cref="IHandlebars"/> context with which the helper needs to be registered
        /// </param>
        /// <param name="queryIsCloneable">
        /// A function that returns whether a clone extension is generated for the schema with the specified name
        /// </param>
        public static void RegisterClonerHelper(this IHandlebars handlebars, Func<string, bool> queryIsCloneable)
        {
            ArgumentNullException.ThrowIfNull(handlebars);
            ArgumentNullException.ThrowIfNull(queryIsCloneable);

            handlebars.RegisterHelper("Cloner.QueryPropertyNames", (_, arguments) =>
            {
                if (arguments.Length != 1)
                {
                    throw new HandlebarsException("{{#Cloner.QueryPropertyNames}} helper must have exactly one argument");
                }

                var schema = arguments[0] as IOpenApiSchema ?? throw new ArgumentException("supposed to be IOpenApiSchema");

                return schema.Properties is null
                    ? []
                    : schema.Properties.Keys
                        .Where(propertyName => propertyName != OpenApiSchemaExtensions.TypeDiscriminatorPropertyName)
                        .OrderBy(propertyName => propertyName, StringComparer.Ordinal)
                        .ToList();
            });

            handlebars.RegisterHelper("Cloner.HasUnionProperty", (_, arguments) =>
            {
                if (arguments.Length != 1)
                {
                    throw new HandlebarsException("{{#Cloner.HasUnionProperty}} helper must have exactly one argument");
                }

                var schema = arguments[0] as IOpenApiSchema ?? throw new ArgumentException("supposed to be IOpenApiSchema");

                return schema.Properties is not null && schema.Properties.Values.Any(propertySchema => propertySchema.QueryIsPolymorphicReference());
            });

            handlebars.RegisterHelper("Cloner.WriteInstanceName",(writer, _, arguments) =>
                writer.WriteSafeString(HandleBarArguments.QueryInstanceName(arguments.QuerySchemaName(0))));

            handlebars.RegisterHelper("Cloner.WriteFamilyInterfaceName", (writer, _, arguments) =>
                writer.WriteSafeString(OpenApiDtoGenerator.QueryFamilyInterfaceName(arguments.QuerySchemaName(0))));

            handlebars.RegisterHelper("Property.WriteName", (writer, _, arguments) =>
                writer.WriteSafeString(OpenApiSchemaExtensions.QueryPropertyName(arguments.QuerySchemaName(0))));

            handlebars.RegisterHelper("Property.WriteCloneExpression", (writer, _, arguments) =>
            {
                var propertySchema = arguments.QueryPropertySchema();
                var source = $"{SourceName}.{OpenApiSchemaExtensions.QueryPropertyName(arguments.QuerySchemaName(0))}";

                writer.WriteSafeString(propertySchema.QueryIsCollection()
                    ? QueryCollectionCloneExpression(propertySchema, source, queryIsCloneable)
                    : QueryValueCloneExpression(propertySchema, source, queryIsCloneable));
            });
        }

        /// <summary>
        /// Queries the expression that clones a collection property into a new collection
        /// </summary>
        /// <param name="propertySchema">The schema of the property.</param>
        /// <param name="source">The expression that reads the property.</param>
        /// <param name="queryIsCloneable">A function that returns whether a clone extension is generated for a schema.</param>
        /// <returns>The clone expression.</returns>
        private static string QueryCollectionCloneExpression(IOpenApiSchema propertySchema, string source, Func<string, bool> queryIsCloneable)
        {
            return propertySchema.QueryIsPolymorphicReference() || IsCloneableComposite(propertySchema, queryIsCloneable)
                ? $"{source}?.Select(item => {QueryValueCloneExpression(propertySchema, "item", queryIsCloneable)}).ToList()"
                : $"{source}?.ToList()";
        }

        /// <summary>
        /// Queries the expression that clones a single-valued property
        /// </summary>
        /// <param name="propertySchema">The schema of the property.</param>
        /// <param name="source">The expression that reads the value.</param>
        /// <param name="queryIsCloneable">A function that returns whether a clone extension is generated for a schema.</param>
        /// <returns>The clone expression; the value itself when the schema holds no inline data transfer object.</returns>
        private static string QueryValueCloneExpression(IOpenApiSchema propertySchema, string source, Func<string, bool> queryIsCloneable)
        {
            if (propertySchema.QueryIsPolymorphicReference())
            {
                return QueryUnionCloneExpression(propertySchema.QueryTerminalReference(), source, queryIsCloneable);
            }

            return IsCloneableComposite(propertySchema, queryIsCloneable) ? $"{source}?.Clone()" : source;
        }

        /// <summary>
        /// Queries the switch expression that clones a value whose declared type is a union, through the clone of its runtime family
        /// </summary>
        /// <param name="union">The reference to the union schema.</param>
        /// <param name="source">The expression that reads the value.</param>
        /// <param name="queryIsCloneable">A function that returns whether a clone extension is generated for a schema.</param>
        /// <returns>The clone expression, throwing <see cref="NotSupportedException"/> for a runtime type with no generated clone.</returns>
        /// <exception cref="InvalidOperationException">An alternative of the union is neither an element nor a cloneable schema of the union's family.</exception>
        private static string QueryUnionCloneExpression(OpenApiSchemaReference union, string source, Func<string, bool> queryIsCloneable)
        {
            var unionName = union.Reference.Id;
            var interfaceName = OpenApiDtoGenerator.QueryUnionInterfaceName(unionName);
            var familyInterfaceName = OpenApiDtoGenerator.QueryFamilyInterfaceName(unionName);
            var familyInstanceName = HandleBarArguments.QueryInstanceName(familyInterfaceName[1..]);
            var alternativeNames = union.QueryUnionAlternativeNames();

            var uncloneableAlternativeName = alternativeNames.FirstOrDefault(alternativeName => !ElementSchemaNames.Contains(alternativeName)
                && !(queryIsCloneable(alternativeName) && OpenApiDtoGenerator.QueryFamilyInterfaceName(alternativeName) == familyInterfaceName));

            if (uncloneableAlternativeName is not null)
            {
                throw new InvalidOperationException($"The alternative {uncloneableAlternativeName} of the union {unionName} is neither an element nor a cloneable {familyInterfaceName} schema");
            }

            List<string> arms = ["null => null"];

            if (alternativeNames.Any(ElementSchemaNames.Contains))
            {
                arms.Add("SysML2.NET.Core.DTO.Root.Elements.IElement element => element.Clone()");
            }

            arms.Add($"{familyInterfaceName} {familyInstanceName} => ({interfaceName}){familyInstanceName}.Clone()");
            arms.Add($"_ => throw new NotSupportedException($\"No clone generated for {interfaceName} type '{{{source}.GetType().FullName}}'.\")");

            var braceIndentation = new string(' ', PropertyInitializerIndentation);
            var armIndentation = new string(' ', PropertyInitializerIndentation + 4);

            return $"{source} switch{Environment.NewLine}{braceIndentation}{{{Environment.NewLine}"
                   + string.Join($",{Environment.NewLine}", arms.Select(arm => armIndentation + arm))
                   + $"{Environment.NewLine}{braceIndentation}}}";
        }

        /// <summary>
        /// Queries whether the schema holds an inline data transfer object that a clone extension is generated for
        /// </summary>
        /// <param name="propertySchema">The schema of the property.</param>
        /// <param name="queryIsCloneable">A function that returns whether a clone extension is generated for a schema.</param>
        /// <returns>True when the value is cloned by its own clone extension.</returns>
        private static bool IsCloneableComposite(IOpenApiSchema propertySchema, Func<string, bool> queryIsCloneable)
        {
            return propertySchema.QueryIsCompositeReference() && queryIsCloneable(propertySchema.QueryTerminalReferenceName());
        }
    }
}
