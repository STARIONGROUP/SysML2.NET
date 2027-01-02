// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxReference.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Synthesis
{
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    /// <summary>
    /// A property of an element that the notation gives as a qualified name, to be resolved to an element.
    /// </summary>
    public class SyntaxReference
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxReference" /> class.
        /// </summary>
        /// <param name="owner">The element that holds the property.</param>
        /// <param name="property">The name of the property in the abstract syntax.</param>
        /// <param name="name">The qualified name.</param>
        public SyntaxReference(IElement owner, string property, QualifiedNameSyntax name)
        {
            this.Owner = owner;
            this.Property = property;
            this.Name = name;
        }

        /// <summary>
        /// Gets the element that holds the property.
        /// </summary>
        public IElement Owner { get; }

        /// <summary>
        /// Gets the name of the property in the abstract syntax.
        /// </summary>
        public string Property { get; }

        /// <summary>
        /// Gets the qualified name.
        /// </summary>
        public QualifiedNameSyntax Name { get; }
    }
}
