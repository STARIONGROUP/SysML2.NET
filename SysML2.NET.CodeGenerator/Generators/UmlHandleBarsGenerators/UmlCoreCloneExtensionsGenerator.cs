// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreCloneExtensionsGenerator.cs" company="Starion Group S.A.">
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
    using uml4net.HandleBars;
    using uml4net.StructuredClassifiers;
    using uml4net.xmi.Readers;

    /// <summary>
    /// A UML Handlebars based generator of the clone extension methods of every concrete metaclass
    /// </summary>
    public abstract class UmlCoreCloneExtensionsGenerator : UmlHandleBarsGenerator
    {
        /// <summary>
        /// Gets the name of the template that generates the clone extension class of one metaclass
        /// </summary>
        protected abstract string ClassTemplateName { get; }

        /// <summary>
        /// Gets the name of the template that generates the <c>IElement</c> clone extension class
        /// </summary>
        protected abstract string ElementTemplateName { get; }

        /// <summary>
        /// Generates the clone extension methods of every concrete metaclass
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
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="xmiReaderResult"/> or <paramref name="outputDirectory"/> is null
        /// </exception>
        public override Task GenerateAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(xmiReaderResult);
            ArgumentNullException.ThrowIfNull(outputDirectory);

            return this.GenerateInternalAsync(xmiReaderResult, outputDirectory);
        }

        /// <summary>
        /// Register the custom helpers
        /// </summary>
        protected override void RegisterHelpers()
        {
            this.Handlebars.RegisterStringHelper();
            this.Handlebars.RegisterClassHelper();
            this.Handlebars.RegisterPropertyHelper();
            this.Handlebars.RegisterNamedElementHelper();

            HandleBarHelpers.ClassHelper.RegisterClassHelper(this.Handlebars);
            HandleBarHelpers.NamedElementHelper.RegisterNamedElementHelper(this.Handlebars);
            HandleBarHelpers.PropertyHelper.RegisterPropertyHelper(this.Handlebars);
        }

        /// <summary>
        /// Register the code templates
        /// </summary>
        protected override void RegisterTemplates()
        {
            this.RegisterTemplate(this.ClassTemplateName);
            this.RegisterTemplate(this.ElementTemplateName);
        }

        /// <summary>
        /// Generates one clone extension class per concrete metaclass and the <c>IElement</c> clone extension class dispatching to them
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
        private async Task GenerateInternalAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            var classTemplate = this.Templates[this.ClassTemplateName];
            var elementTemplate = this.Templates[this.ElementTemplateName];

            var classes = xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(x => x.PackagedElement.OfType<IClass>())
                .Where(x => !x.IsAbstract)
                .OrderBy(x => x.Name)
                .ToList();

            foreach (var @class in classes)
            {
                var generatedClassCode = this.CodeCleanup(classTemplate(@class));

                await WriteAsync(generatedClassCode, outputDirectory, $"{@class.Name.CapitalizeFirstLetter()}CloneExtensions.cs");
            }

            var generatedElementCode = this.CodeCleanup(elementTemplate(classes));

            await WriteAsync(generatedElementCode, outputDirectory, "ElementCloneExtensions.cs");
        }
    }
}
