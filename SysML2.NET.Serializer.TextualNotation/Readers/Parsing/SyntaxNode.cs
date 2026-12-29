// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxNode.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// An abstract syntax element as the grammar synthesizes it: its metaclass and the property
    /// assignments made while parsing it, in the order of the text.
    /// </summary>
    public class SyntaxNode
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxNode" /> class.
        /// </summary>
        /// <param name="metaclass">The metaclass stated by the rule that synthesizes the element, or <c>null</c>.</param>
        /// <param name="startToken">The index of the first token of the element.</param>
        public SyntaxNode(string metaclass, int startToken)
        {
            this.Metaclass = metaclass;
            this.StartToken = startToken;
            this.EndToken = startToken;
        }

        /// <summary>
        /// Gets or sets the name of the most specific metaclass stated by the rules that parsed the element.
        /// </summary>
        public string Metaclass { get; set; }

        /// <summary>
        /// Gets the index of the first token of the element.
        /// </summary>
        public int StartToken { get; private set; }

        /// <summary>
        /// Gets or sets the index of the first token after the element.
        /// </summary>
        public int EndToken { get; set; }

        /// <summary>
        /// Gets the assignments made to the element, in the order of the text.
        /// </summary>
        public List<SyntaxAssignment> Assignments { get; } = [];

        /// <summary>
        /// Queries the values assigned to a property, in the order of the text.
        /// </summary>
        /// <param name="property">The name of the property.</param>
        /// <returns>The values.</returns>
        public IEnumerable<object> QueryValues(string property)
        {
            return this.Assignments.Where(assignment => assignment.Property == property).Select(assignment => assignment.Value);
        }

        /// <summary>
        /// Queries the elements assigned to the properties of this element, in the order of the text.
        /// </summary>
        /// <returns>The child elements.</returns>
        public IEnumerable<SyntaxNode> QueryChildren() => this.Assignments.Select(assignment => assignment.Value).OfType<SyntaxNode>();

        /// <summary>
        /// Takes over the metaclass, end and assignments of another element, and its start when that is earlier.
        /// </summary>
        /// <param name="other">The element to take over.</param>
        public void Adopt(SyntaxNode other)
        {
            this.Metaclass = other.Metaclass;
            this.StartToken = Math.Min(this.StartToken, other.StartToken);
            this.EndToken = other.EndToken;
            this.Assignments.Clear();
            this.Assignments.AddRange(other.Assignments);
        }

        /// <summary>
        /// Copies this element and every element assigned to its properties.
        /// </summary>
        /// <returns>The copy.</returns>
        public SyntaxNode Clone()
        {
            var clone = new SyntaxNode(this.Metaclass, this.StartToken) { EndToken = this.EndToken };
            var pending = new Stack<(SyntaxNode Original, SyntaxNode Copy)>();

            pending.Push((this, clone));

            while (pending.Count > 0)
            {
                var (original, copy) = pending.Pop();

                foreach (var assignment in original.Assignments)
                {
                    if (assignment.Value is not SyntaxNode child)
                    {
                        copy.Assignments.Add(assignment);
                        continue;
                    }

                    var childCopy = new SyntaxNode(child.Metaclass, child.StartToken) { EndToken = child.EndToken };

                    copy.Assignments.Add(new SyntaxAssignment(assignment.Property, assignment.IsAddition, childCopy, assignment.TokenIndex));
                    pending.Push((child, childCopy));
                }
            }

            return clone;
        }
    }
}
