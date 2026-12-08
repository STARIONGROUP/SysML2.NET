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
    using System.Linq;

    using HandlebarsDotNet;

    using Microsoft.OpenApi;

    using SysML2.NET.CodeGenerator.Extensions;

    /// <summary>
    /// A handlebars block helper that supports the generation of the data transfer object cloners
    /// </summary>
    public static class ClonerHelper
    {
        /// <summary>
        /// Registers the <see cref="ClonerHelper"/>
        /// </summary>
        /// <param name="handlebars">
        /// The <see cref="IHandlebars"/> context with which the helper needs to be registered
        /// </param>
        /// <param name="queryIsCloneable">
        /// A function that returns whether a cloner is generated for the schema with the specified name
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

            handlebars.RegisterHelper("Cloner.WriteInstanceName", (writer, _, arguments) =>
                writer.WriteSafeString(HandleBarArguments.QueryInstanceName(arguments.QuerySchemaName(0))));

            handlebars.RegisterHelper("Property.WriteName", (writer, _, arguments) =>
                writer.WriteSafeString(OpenApiSchemaExtensions.QueryPropertyName(arguments.QuerySchemaName(0))));

            handlebars.RegisterHelper("Property.QueryIsCollection", (_, arguments) =>
                arguments.QueryPropertySchema().QueryIsCollection());

            handlebars.RegisterHelper("Property.QueryIsPolymorphic", (_, arguments) =>
                arguments.QueryPropertySchema().QueryIsPolymorphicReference());

            handlebars.RegisterHelper("Property.QueryIsCloneable", (_, arguments) =>
            {
                var propertySchema = arguments.QueryPropertySchema();

                return propertySchema.QueryIsCompositeReference() && queryIsCloneable(propertySchema.QueryTerminalReferenceName());
            });
        }
    }
}
