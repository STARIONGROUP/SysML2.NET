// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreDtoReferenceExtensionsGenerator.cs" company="Starion Group S.A.">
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
    using SysML2.NET.CodeGenerator.HandleBarHelpers;

    using uml4net.Extensions;
    using uml4net.HandleBars;
    using uml4net.StructuredClassifiers;
    using uml4net.xmi.Readers;

    /// <summary>
    /// A UML Handlebars based generator of the DTO extension methods that expose and remove references to other elements
    /// </summary>
    public class UmlCoreDtoReferenceExtensionsGenerator : UmlHandleBarsGenerator
    {
        /// <summary>
        /// The name of the per-class template
        /// </summary>
        private const string ClassTemplateName = "core-dto-reference-extensions-uml-template";

        /// <summary>
        /// The name of the facade template
        /// </summary>
        private const string FacadeTemplateName = "core-dto-reference-extensions-facade-uml-template";

        /// <summary>
        /// Generates the reference extension methods of every concrete DTO and the facade that dispatches to them
        /// </summary>
        /// <param name="xmiReaderResult">
        /// the <see cref="XmiReaderResult" /> that contains the UML model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo" />
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task" />
        /// </returns>
        public override async Task GenerateAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(xmiReaderResult);
            ArgumentNullException.ThrowIfNull(outputDirectory);

            var classes = QueryConcreteClasses(xmiReaderResult);

            foreach (var @class in classes)
            {
                await this.GenerateAsync(this.Templates[ClassTemplateName](@class), outputDirectory, $"{@class.Name.CapitalizeFirstLetter()}ReferenceExtensions.cs");
            }

            await this.GenerateAsync(this.Templates[FacadeTemplateName](classes), outputDirectory, "ElementReferenceExtensions.cs");
        }

        /// <summary>
        /// Register the custom helpers
        /// </summary>
        protected override void RegisterHelpers()
        {
            uml4net.HandleBars.NamedElementHelper.RegisterNamedElementHelper(this.Handlebars);
            HandleBarHelpers.NamedElementHelper.RegisterNamedElementHelper(this.Handlebars);
            this.Handlebars.RegisterDtoReferenceHelper();
        }

        /// <summary>
        /// Register the code templates
        /// </summary>
        protected override void RegisterTemplates()
        {
            this.RegisterTemplate(ClassTemplateName);
            this.RegisterTemplate(FacadeTemplateName);
        }

        /// <summary>
        /// Queries the concrete classes of the SysML model, ordered by name
        /// </summary>
        /// <param name="xmiReaderResult">
        /// the <see cref="XmiReaderResult" /> that contains the UML model
        /// </param>
        /// <returns>
        /// The concrete <see cref="IClass" />es
        /// </returns>
        private static List<IClass> QueryConcreteClasses(XmiReaderResult xmiReaderResult)
        {
            return xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(package => package.PackagedElement.OfType<IClass>())
                .Where(@class => !@class.IsAbstract)
                .OrderBy(@class => @class.Name)
                .ToList();
        }

        /// <summary>
        /// Cleans up the generated code and writes it to disk
        /// </summary>
        /// <param name="generatedCode">
        /// The generated code
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo" />
        /// </param>
        /// <param name="fileName">
        /// The name of the file to write
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task" />
        /// </returns>
        private Task GenerateAsync(string generatedCode, DirectoryInfo outputDirectory, string fileName)
        {
            return WriteAsync(this.CodeCleanup(generatedCode), outputDirectory, fileName);
        }
    }
}
