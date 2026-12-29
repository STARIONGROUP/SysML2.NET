// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxAssignment.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    /// <summary>
    /// One assignment of the grammar to a property of the element being synthesized (KerML 8.2.1, Table 3).
    /// </summary>
    public readonly struct SyntaxAssignment
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxAssignment" /> struct.
        /// </summary>
        /// <param name="property">The name of the abstract syntax property.</param>
        /// <param name="isAddition">Whether the value is added to a list property.</param>
        /// <param name="value">The assigned value.</param>
        /// <param name="tokenIndex">The index of the first token the value was parsed from.</param>
        public SyntaxAssignment(string property, bool isAddition, object value, int tokenIndex)
        {
            this.Property = property;
            this.IsAddition = isAddition;
            this.Value = value;
            this.TokenIndex = tokenIndex;
        }

        /// <summary>
        /// Gets the name of the abstract syntax property, as the grammar spells it.
        /// </summary>
        public string Property { get; }

        /// <summary>
        /// Gets a value indicating whether the grammar adds the value to a list property (<c>+=</c>).
        /// </summary>
        public bool IsAddition { get; }

        /// <summary>
        /// Gets the assigned value: a <see cref="SyntaxNode" />, a <see cref="QualifiedNameSyntax" />, a
        /// <see cref="SyntaxPropertyReference" />, a <see cref="string" /> or a <see cref="bool" />.
        /// </summary>
        public object Value { get; }

        /// <summary>
        /// Gets the index of the first token the value was parsed from.
        /// </summary>
        public int TokenIndex { get; }
    }
}
