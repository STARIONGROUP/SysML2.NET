// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxPropertyKind.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Synthesis
{
    /// <summary>
    /// The kinds of property a production can assign, by what the assigned value means for the model.
    /// </summary>
    public enum SyntaxPropertyKind
    {
        /// <summary>
        /// The metaclass of the element has no property of that name.
        /// </summary>
        Undefined,

        /// <summary>
        /// The property holds its value.
        /// </summary>
        Stored,

        /// <summary>
        /// The property is derived from the elements the relationship owns, so the value becomes one of them.
        /// </summary>
        OwnedRelatedElement,

        /// <summary>
        /// The property is derived from other properties, so the value is not held by it.
        /// </summary>
        Derived
    }
}
