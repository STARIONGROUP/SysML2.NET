// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreMetaclassCatalogGenerator.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using SysML2.NET.CodeGenerator.Extensions;

    using uml4net.Extensions;
    using uml4net.StructuredClassifiers;
    using uml4net.xmi.Readers;

    /// <summary>
    /// A UML Handlebars based generator of the <c>MetaclassCatalog</c> that maps every metaclass to the names of its concrete kinds
    /// </summary>
    public class UmlCoreMetaclassCatalogGenerator : UmlHandleBarsGenerator
    {
        /// <summary>
        /// The name of the catalogue template
        /// </summary>
        private const string TemplateName = "core-metaclass-catalog-uml-template";

        /// <summary>
        /// Generates the <c>MetaclassCatalog</c>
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
        public override Task GenerateAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            return this.GenerateMetaclassCatalogAsync(xmiReaderResult, outputDirectory);
        }

        /// <summary>
        /// Generates the <c>MetaclassCatalog</c> and returns the generated code
        /// </summary>
        /// <param name="xmiReaderResult">
        /// the <see cref="XmiReaderResult" /> that contains the UML model to generate from
        /// </param>
        /// <param name="outputDirectory">
        /// The target <see cref="DirectoryInfo" />
        /// </param>
        /// <returns>
        /// an awaitable task that returns the generated code
        /// </returns>
        public async Task<string> GenerateMetaclassCatalogAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            var classes = xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(package => package.PackagedElement.OfType<IClass>())
                .OrderBy(@class => @class.Name, StringComparer.Ordinal)
                .ToList();

            var concreteClasses = classes.Where(@class => !@class.IsAbstract).ToList();

            var metaclasses = classes.Select(@class => new
            {
                @class.Name,
                ConcreteKinds = concreteClasses
                    .Where(concreteClass => concreteClass == @class || concreteClass.QueryAllGeneralClassifiers().Contains(@class))
                    .Select(concreteClass => concreteClass.Name)
                    .ToList()
            });

            var generatedCode = this.CodeCleanup(this.Templates[TemplateName](metaclasses));

            await WriteAsync(generatedCode, outputDirectory, "MetaclassCatalog.cs");

            return generatedCode;
        }

        /// <summary>
        /// Register the custom helpers
        /// </summary>
        protected override void RegisterHelpers()
        {
        }

        /// <summary>
        /// Register the code templates
        /// </summary>
        protected override void RegisterTemplates()
        {
            this.RegisterTemplate(TemplateName);
        }
    }
}
