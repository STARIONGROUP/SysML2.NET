// ------------------------------------------------------------------------------------------------
// <copyright file="TransitionSourceNotation.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Writers
{
    /// <summary>
    /// The notations for a transition whose recorded source is the element written just before it, which
    /// SysML §7.17.5 and §7.18.3 both allow without ranking them.
    /// </summary>
    public enum TransitionSourceNotation
    {
        /// <summary>
        /// The source is left out (<c>accept S then T;</c>, <c>if g then t;</c>), so the text reads back without a recorded source.
        /// </summary>
        PreferShorthand,

        /// <summary>
        /// The source is written (<c>transition s accept S then T;</c>, <c>first a if g then t;</c>) wherever the grammar has a notation for it.
        /// </summary>
        AsRecorded
    }
}
