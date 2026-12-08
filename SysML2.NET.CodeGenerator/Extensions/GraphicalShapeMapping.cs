// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeMapping.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The curated facts about one image of the graphical notation that the grammar cannot supply; a value left unset is derived.
    /// </summary>
    public sealed class GraphicalShapeMapping
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalShapeMapping" /> class.
        /// </summary>
        /// <param name="imageName">The image file name without its extension, as the graphical BNF embeds it.</param>
        /// <param name="metaclassName">The metaclass whose elements the shape presents, or <see langword="null" /> to derive it.</param>
        /// <param name="composition">The text and nested productions the image holds, or <see langword="null" /> to derive it.</param>
        /// <param name="guards">The conditions that select the shape among those mapped to the same metaclass.</param>
        /// <param name="note">The reading chosen where the clause admits more than one, or the correction made to the image's text.</param>
        /// <param name="kind">The role the shape plays in a diagram, or <see langword="null" /> to derive it.</param>
        /// <param name="libraryFeatureName">The qualified name of the one standard-library feature the shape presents, if any.</param>
        /// <exception cref="ArgumentException">Thrown when the image name is blank.</exception>
        public GraphicalShapeMapping(string imageName, string metaclassName = null, string composition = null, IReadOnlyList<GraphicalShapeGuard> guards = null,
            string note = null, GraphicalShapeKind? kind = null, string libraryFeatureName = null)
        {
            if (string.IsNullOrWhiteSpace(imageName))
            {
                throw new ArgumentException("The image name is required.", nameof(imageName));
            }

            this.ImageName = imageName;
            this.MetaclassName = metaclassName;
            this.Composition = composition;
            this.Guards = guards ?? [];
            this.Note = note;
            this.Kind = kind;
            this.LibraryFeatureName = libraryFeatureName;
        }

        /// <summary>
        /// Gets the image file name without its extension, as the graphical BNF embeds it.
        /// </summary>
        public string ImageName { get; }

        /// <summary>
        /// Gets the metaclass whose elements the shape presents, or <see langword="null" /> when it is derived.
        /// </summary>
        public string MetaclassName { get; }

        /// <summary>
        /// Gets the text and nested productions the image holds, written as a graphical production body, or <see langword="null" /> when it is derived.
        /// </summary>
        public string Composition { get; }

        /// <summary>
        /// Gets the conditions, all of which must hold, that select the shape among those mapped to the same metaclass.
        /// </summary>
        public IReadOnlyList<GraphicalShapeGuard> Guards { get; }

        /// <summary>
        /// Gets the reading chosen where the clause admits more than one, or the correction made to the image's text.
        /// </summary>
        public string Note { get; }

        /// <summary>
        /// Gets the role the shape plays in a diagram, or <see langword="null" /> when it is derived.
        /// </summary>
        public GraphicalShapeKind? Kind { get; }

        /// <summary>
        /// Gets the qualified name of the one standard-library feature the shape presents, or <see langword="null" /> when it presents any element its guards admit.
        /// </summary>
        public string LibraryFeatureName { get; }
    }
}
