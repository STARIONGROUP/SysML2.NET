// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxPropertyReference.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    /// <summary>
    /// The value of a non-parsing assignment that refers to another property of the element being
    /// synthesized, or to that element itself.
    /// </summary>
    public class SyntaxPropertyReference
    {
        /// <summary>
        /// The property name the grammar uses for the element being synthesized.
        /// </summary>
        public const string This = "this";

        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxPropertyReference" /> class.
        /// </summary>
        /// <param name="property">The name of the property referred to, or <see cref="This" />.</param>
        public SyntaxPropertyReference(string property)
        {
            this.Property = property;
        }

        /// <summary>
        /// Gets the name of the property referred to, or <see cref="This" />.
        /// </summary>
        public string Property { get; }
    }
}
