// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxModelReference.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Resolution
{
    using SysML2.NET.Serializer.TextualNotation.NameResolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// A qualified name of a model read from a text, with the state of its resolution.
    /// </summary>
    internal sealed class SyntaxModelReference : PendingReference
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxModelReference" /> class.
        /// </summary>
        /// <param name="model">The model the reference belongs to.</param>
        /// <param name="reference">The reference.</param>
        public SyntaxModelReference(SyntaxModel model, SyntaxReference reference)
            : base(reference.Owner, reference.Property, reference.Name)
        {
            this.Model = model;
        }

        /// <summary>
        /// Gets the model the reference belongs to.
        /// </summary>
        public SyntaxModel Model { get; }
    }
}
