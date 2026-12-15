// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalImageElement.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Grammar.Model
{
    /// <summary>
    /// Marks the position of a graphical shape or line that the production gives as an embedded image, whose content is not read
    /// </summary>
    public class GraphicalImageElement : GraphicalRuleElement
    {
        /// <summary>
        /// Gets or sets the file name of the image without its extension, which identifies the shape
        /// </summary>
        public string ImageName { get; set; }
    }
}
