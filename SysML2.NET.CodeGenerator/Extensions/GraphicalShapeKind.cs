// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeKind.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    /// <summary>
    /// The role a shape of the graphical notation plays in a diagram.
    /// </summary>
    public enum GraphicalShapeKind
    {
        /// <summary>
        /// A self-standing shape that presents one element.
        /// </summary>
        Node,

        /// <summary>
        /// A line between shapes that presents one element, usually a relationship.
        /// </summary>
        Edge,

        /// <summary>
        /// A line drawn besides an edge, joining it to another presentation of the same element or to the element's definition.
        /// </summary>
        Elaboration,

        /// <summary>
        /// A titled region of a node whose rows or nested view list every element of the metaclass its guards admit.
        /// </summary>
        Compartment,

        /// <summary>
        /// A small shape on the boundary of a node that presents one of its features.
        /// </summary>
        BoundaryFeature,

        /// <summary>
        /// A mark drawn on another shape that presents a property of an element, or the element itself in reduced form.
        /// </summary>
        Adornment
    }
}
