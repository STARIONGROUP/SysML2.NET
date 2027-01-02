// -------------------------------------------------------------------------------------------------
// <copyright file="SubmissionResult.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Workspace
{
    using System.Collections.Generic;

    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// The outcome of submitting a text to a <see cref="TextualNotationWorkspace" />.
    /// </summary>
    public class SubmissionResult
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SubmissionResult" /> class.
        /// </summary>
        /// <param name="isAccepted">Whether the document took the submitted text.</param>
        /// <param name="model">The model read from the submitted text.</param>
        public SubmissionResult(bool isAccepted, SyntaxModel model)
        {
            this.IsAccepted = isAccepted;
            this.Model = model;
        }

        /// <summary>
        /// Gets a value indicating whether the document took the submitted text and its model.
        /// </summary>
        public bool IsAccepted { get; }

        /// <summary>
        /// Gets the model read from the submitted text: the model of the document when accepted, otherwise the model of the statements that conform to the grammar.
        /// </summary>
        public SyntaxModel Model { get; }

        /// <summary>
        /// Gets the diagnostics of the submitted text; those of the other documents are on their own models.
        /// </summary>
        public IReadOnlyList<TextualNotationDiagnostic> Diagnostics => this.Model.Diagnostics;
    }
}
