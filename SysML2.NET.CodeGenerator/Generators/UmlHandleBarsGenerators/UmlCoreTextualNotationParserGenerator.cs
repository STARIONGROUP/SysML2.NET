// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreTextualNotationParserGenerator.cs" company="Starion Group S.A.">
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
    using SysML2.NET.CodeGenerator.Grammar.Model;
    using SysML2.NET.CodeGenerator.Grammar.Parsing;

    using uml4net.Extensions;
    using uml4net.StructuredClassifiers;
    using uml4net.xmi.Readers;

    /// <summary>
    /// A UML Handlebars generator that produces the parsers of the KerML and SysML textual notation
    /// from their KEBNF grammars.
    /// </summary>
    public class UmlCoreTextualNotationParserGenerator : UmlHandleBarsGenerator
    {
        /// <summary>
        /// The name of the template that emits a parser class.
        /// </summary>
        private const string ParserTemplateName = "core-textual-notation-parser-template";

        /// <summary>
        /// Not supported, since the generator needs the grammars.
        /// </summary>
        /// <param name="xmiReaderResult">The UML model.</param>
        /// <param name="outputDirectory">The directory the files are written to.</param>
        /// <returns>Nothing, since the method always throws.</returns>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        public override Task GenerateAsync(XmiReaderResult xmiReaderResult, DirectoryInfo outputDirectory)
        {
            throw new NotSupportedException("The generator needs TextualNotationSpecification access");
        }

        /// <summary>
        /// Generates the <c>KerMLParser</c> and <c>SysMLParser</c> classes.
        /// </summary>
        /// <param name="xmiReaderResult">The UML model, which names the metaclasses the grammars synthesize.</param>
        /// <param name="kermlSpecification">The KerML grammar.</param>
        /// <param name="sysmlSpecification">The SysML grammar, completed with the KerML rules it does not state itself.</param>
        /// <param name="outputDirectory">The directory the files are written to.</param>
        /// <returns>An awaitable <see cref="Task" />.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public async Task GenerateAsync(XmiReaderResult xmiReaderResult, TextualNotationSpecification kermlSpecification, TextualNotationSpecification sysmlSpecification, DirectoryInfo outputDirectory)
        {
            ArgumentNullException.ThrowIfNull(xmiReaderResult);
            ArgumentNullException.ThrowIfNull(kermlSpecification);
            ArgumentNullException.ThrowIfNull(sysmlSpecification);
            ArgumentNullException.ThrowIfNull(outputDirectory);

            var metaclassNames = xmiReaderResult.QueryContainedAndImported("SysML")
                .SelectMany(package => package.PackagedElement.OfType<IClass>())
                .Select(@class => @class.Name)
                .ToHashSet();

            (string Language, TextualNotationSpecification Specification)[] grammars = [("KerML", kermlSpecification), ("SysML", sysmlSpecification)];

            foreach (var (language, specification) in grammars)
            {
                var emitter = ParserEmitter.Emit(specification, metaclassNames);
                var payload = new { Language = language, emitter.TokenSets, emitter.Methods };
                var generatedCode = this.CodeCleanup(this.Templates[ParserTemplateName](payload));

                await WriteAsync(generatedCode, outputDirectory, $"{language}Parser.cs");
            }
        }

        /// <summary>
        /// Registers the custom helpers.
        /// </summary>
        protected override void RegisterHelpers()
        {
        }

        /// <summary>
        /// Registers the code templates.
        /// </summary>
        protected override void RegisterTemplates()
        {
            this.RegisterTemplate(ParserTemplateName);
        }
    }
}
