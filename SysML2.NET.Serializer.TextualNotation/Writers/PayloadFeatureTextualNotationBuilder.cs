// ------------------------------------------------------------------------------------------------
// <copyright file="PayloadFeatureTextualNotationBuilder.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Writers
{
    /// <summary>
    /// Hand-coded part of the <see cref="PayloadFeatureTextualNotationBuilder" />
    /// </summary>
    public static partial class PayloadFeatureTextualNotationBuilder
    {
        /// <summary>
        /// Builds the Textual Notation string for the KerML rule PayloadFeature, which is written as the SysML rule of that name.
        /// </summary>
        /// <param name="poco">The <see cref="SysML2.NET.Core.POCO.Kernel.Interactions.IPayloadFeature" /> from which the rule should be build</param>
        /// <param name="writerContext">The <see cref="TextualNotationWriterContext" /> providing the serialization context for the current <paramref name="poco"/></param>
        /// <param name="stringBuilder">The <see cref="IndentedStringBuilder" /> that contains the entire textual notation</param>
        private static void BuildPayloadFeatureHandCoded(SysML2.NET.Core.POCO.Kernel.Interactions.IPayloadFeature poco, TextualNotationWriterContext writerContext, IndentedStringBuilder stringBuilder)
        {
            FeatureTextualNotationBuilder.BuildPayloadFeatureHandCoded(poco, writerContext, stringBuilder);
        }
    }
}
