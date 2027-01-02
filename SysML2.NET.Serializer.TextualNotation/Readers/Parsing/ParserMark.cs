// ------------------------------------------------------------------------------------------------
// <copyright file="ParserMark.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    /// <summary>
    /// The state of a parser and of the element being synthesized at one point, to return to when
    /// what follows does not match.
    /// </summary>
    public readonly struct ParserMark
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ParserMark" /> struct.
        /// </summary>
        /// <param name="position">The index of the next token to read.</param>
        /// <param name="assignmentCount">The number of assignments made to the element.</param>
        /// <param name="metaclass">The metaclass of the element.</param>
        public ParserMark(int position, int assignmentCount, string metaclass)
        {
            this.Position = position;
            this.AssignmentCount = assignmentCount;
            this.Metaclass = metaclass;
        }

        /// <summary>
        /// Gets the index of the next token to read.
        /// </summary>
        public int Position { get; }

        /// <summary>
        /// Gets the number of assignments made to the element.
        /// </summary>
        public int AssignmentCount { get; }

        /// <summary>
        /// Gets the metaclass of the element.
        /// </summary>
        public string Metaclass { get; }
    }
}
