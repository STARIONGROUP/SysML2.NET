// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationWriterOptions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Writers
{
    using SysML2.NET.Serializer.TextualNotation.Readers;

    /// <summary>
    /// The choices of a <see cref="TextualNotationWriter" /> where the notation has more than one form for a model.
    /// </summary>
    public class TextualNotationWriterOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether an operand gets parentheses where the precedence of the operators groups it
        /// otherwise or is easily misread; without them a text can read back as another expression. Defaults to <c>true</c>.
        /// </summary>
        public bool EmitOperatorParentheses { get; set; } = true;

        /// <summary>
        /// Gets or sets the language whose productions and reserved keywords the model is written by. Defaults to
        /// <see cref="TextualNotationLanguage.SysML" />.
        /// </summary>
        public TextualNotationLanguage Language { get; set; } = TextualNotationLanguage.SysML;

        /// <summary>
        /// Gets or sets the notation for a transition whose recorded source is the element written just before it. Defaults to
        /// <see cref="Writers.TransitionSourceNotation.PreferShorthand" />.
        /// </summary>
        public TransitionSourceNotation TransitionSourceNotation { get; set; } = TransitionSourceNotation.PreferShorthand;
    }
}
