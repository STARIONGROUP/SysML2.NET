// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCoreDtoCloneExtensionsGenerator.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators
{
    /// <summary>
    /// A UML Handlebars based generator of the DTO clone extension methods
    /// </summary>
    public class UmlCoreDtoCloneExtensionsGenerator : UmlCoreCloneExtensionsGenerator
    {
        /// <inheritdoc />
        protected override string ClassTemplateName => "core-dto-clone-extensions-class-uml-template";

        /// <inheritdoc />
        protected override string ElementTemplateName => "core-dto-element-clone-extensions-uml-template";
    }
}
