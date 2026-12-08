// ------------------------------------------------------------------------------------------------
// <copyright file="DtoReferenceHelper.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.HandleBarHelpers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using HandlebarsDotNet;

    using SysML2.NET.CodeGenerator.Extensions;

    using uml4net.Extensions;
    using uml4net.StructuredClassifiers;

    /// <summary>
    /// A handlebars helper that writes the extension methods exposing and removing the references of a DTO to other elements
    /// </summary>
    public static class DtoReferenceHelper
    {
        /// <summary>
        /// The name of the parameter that holds the DTO in the generated extension methods
        /// </summary>
        private const string ElementVariable = "element";

        /// <summary>
        /// The name of the variable that holds the copy in the generated <c>WithoutReferencesTo</c> methods
        /// </summary>
        private const string CopyVariable = "copy";

        /// <param name="handlebars">The <see cref="IHandlebars"/> context with which the helper needs to be registered</param>
        extension(IHandlebars handlebars)
        {
            /// <summary>
            /// Registers the <see cref="DtoReferenceHelper"/>
            /// </summary>
            public void RegisterDtoReferenceHelper()
            {
                ArgumentNullException.ThrowIfNull(handlebars);

                handlebars.RegisterHelper("DtoReference.IsRelationship", (_, arguments) => QueryClassArgument("DtoReference.IsRelationship", arguments).QueryIsRelationship());

                handlebars.RegisterHelper("DtoReference.WriteOwner", (writer, _, arguments) =>
                    writer.WriteSafeString(QueryOwnerExpression(QueryClassArgument("DtoReference.WriteOwner", arguments), ElementVariable)));

                handlebars.RegisterHelper("DtoReference.WriteStoredReferences", (writer, _, arguments) =>
                    writer.WriteSafeString(QueryStoredReferencesExpression(QueryClassArgument("DtoReference.WriteStoredReferences", arguments), ElementVariable)));

                handlebars.RegisterHelper("DtoReference.WriteDerivedRelationshipEnds", (writer, _, arguments) =>
                    writer.WriteSafeString(QueryDerivedRelationshipEndsExpression(QueryClassArgument("DtoReference.WriteDerivedRelationshipEnds", arguments))));

                handlebars.RegisterHelper("DtoReference.WriteReferenceRemovals", (writer, _, arguments) =>
                {
                    var @class = QueryClassArgument("DtoReference.WriteReferenceRemovals", arguments);

                    foreach (var statement in QueryReferenceRemovalStatements(@class, CopyVariable))
                    {
                        writer.WriteSafeString(statement + Environment.NewLine);
                    }
                });
            }
        }

        /// <summary>
        /// Queries the expression that reads the identifier of the owner of an instance of the <paramref name="class"/>
        /// </summary>
        /// <param name="class">The <see cref="IClass"/> being generated</param>
        /// <param name="variable">The name of the variable that holds the instance</param>
        /// <returns>The owner properties joined by the null-coalescing operator, relationship owner first</returns>
        internal static string QueryOwnerExpression(IClass @class, string variable)
        {
            var ownerProperties = @class.QueryOwnerProperties();

            return ownerProperties.Count == 0
                ? "null"
                : string.Join(" ?? ", ownerProperties.Select(property => $"{variable}.{property.QueryPropertyNameBasedOnUmlProperties()}"));
        }

        /// <summary>
        /// Queries the collection expression of the stored references of an instance of the <paramref name="class"/>
        /// </summary>
        /// <param name="class">The <see cref="IClass"/> being generated</param>
        /// <param name="variable">The name of the variable that holds the instance</param>
        /// <returns>The collection expression, one spread per stored reference property</returns>
        internal static string QueryStoredReferencesExpression(IClass @class, string variable)
        {
            var spreads = @class.QueryStoredReferenceProperties()
                .Select(property => $".. StoredReference.From(\"{property.Name}\", {variable}.{property.QueryPropertyNameBasedOnUmlProperties()}, {(property.QueryIsRelationshipEnd() ? "true" : "false")})");

            return QueryCollectionExpression(spreads);
        }

        /// <summary>
        /// Queries the collection expression of the derived relationship ends of the <paramref name="class"/>
        /// </summary>
        /// <param name="class">The <see cref="IClass"/> being generated</param>
        /// <returns>The collection expression, one element per derived end with its derivation path and the stored properties its last step reads</returns>
        internal static string QueryDerivedRelationshipEndsExpression(IClass @class)
        {
            var ends = @class.QueryDerivedRelationshipEnds().Select(end =>
            {
                var path = end.QueryDerivationPath(@class);
                var steps = string.Join(", ", path.Select(step => $"\"{step.Name}\""));

                var storingProperties = string.Join(", ", path[^1].QueryStoringRelationshipProperties()
                    .Select(storing => $"new StoredReferenceProperty(\"{storing.Metaclass.Name}\", \"{storing.Property.Name}\")"));

                return $"new DerivedRelationshipEnd(\"{end.Name}\", [{steps}], [{storingProperties}])";
            });

            return QueryCollectionExpression(ends);
        }

        /// <summary>
        /// Queries the statements that remove the given identifiers from every element-valued property of a copy of an instance of the <paramref name="class"/>
        /// </summary>
        /// <param name="class">The <see cref="IClass"/> being generated</param>
        /// <param name="variable">The name of the variable that holds the copy</param>
        /// <returns>One statement per element-valued property, ordered by name</returns>
        internal static IEnumerable<string> QueryReferenceRemovalStatements(IClass @class, string variable)
        {
            return @class.QueryReferenceProperties().Select(property =>
            {
                var member = $"{variable}.{property.QueryPropertyNameBasedOnUmlProperties()}";

                if (property.QueryIsEnumerable())
                {
                    return $"{member}.RemoveAll(identifiers.Contains);";
                }

                return property.QueryIsNullableAndNotString()
                    ? $"{member} = {member}.HasValue && identifiers.Contains({member}.Value) ? null : {member};"
                    : $"{member} = identifiers.Contains({member}) ? Guid.Empty : {member};";
            });
        }

        /// <summary>
        /// Queries a collection expression made of the given elements, laid out as the operand of a <c>return</c> statement
        /// </summary>
        /// <param name="elements">The C# elements of the collection expression</param>
        /// <returns>The collection expression, <c>[]</c> when there is no element</returns>
        private static string QueryCollectionExpression(IEnumerable<string> elements)
        {
            const string bracketIndentation = "                ";
            const string elementIndentation = "                    ";

            var lines = elements.Select(element => elementIndentation + element).ToList();

            return lines.Count == 0
                ? "[]"
                : $"{Environment.NewLine}{bracketIndentation}[{Environment.NewLine}{string.Join($",{Environment.NewLine}", lines)}{Environment.NewLine}{bracketIndentation}]";
        }

        /// <summary>
        /// Queries the single <see cref="IClass"/> argument of a helper
        /// </summary>
        /// <param name="helperName">The name of the helper, for error reporting</param>
        /// <param name="arguments">The helper arguments</param>
        /// <returns>The <see cref="IClass"/></returns>
        /// <exception cref="HandlebarsException">When the helper is not given exactly one <see cref="IClass"/></exception>
        private static IClass QueryClassArgument(string helperName, Arguments arguments)
        {
            return arguments.Length == 1 && arguments[0] is IClass @class
                ? @class
                : throw new HandlebarsException($"{{{{#{helperName}}}}} helper must have exactly one IClass argument");
        }
    }
}
