// ------------------------------------------------------------------------------------------------
// <copyright file="UmlCorePocoCloneExtensionsGenerator.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Generators.UmlHandleBarsGenerators
{
    /// <summary>
    /// A UML Handlebars based generator of the POCO clone extension methods
    /// </summary>
    public class UmlCorePocoCloneExtensionsGenerator : UmlCoreCloneExtensionsGenerator
    {
        /// <inheritdoc />
        protected override string ClassTemplateName => "core-poco-clone-extensions-class-uml-template";

        /// <inheritdoc />
        protected override string ElementTemplateName => "core-poco-element-clone-extensions-uml-template";
    }
}
