// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShape.cs" company="Starion Group S.A.">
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

    using SysML2.NET.CodeGenerator.Grammar;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    /// <summary>
    /// One image of the graphical notation, resolved to the metaclass whose elements it presents and the content it holds.
    /// </summary>
    public sealed class GraphicalShape
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalShape" /> class.
        /// </summary>
        /// <param name="imageName">The image file name without its extension, as the graphical BNF embeds it.</param>
        /// <param name="kind">The role the shape plays in a diagram.</param>
        /// <param name="clause">The SysML 2.0 clause that defines the shape.</param>
        /// <param name="metaclassName">The metaclass whose elements the shape presents.</param>
        /// <param name="composition">The text and nested productions the image holds, written as a graphical production body.</param>
        /// <param name="guards">The conditions that select the shape among those mapped to the same metaclass.</param>
        /// <param name="note">The reading chosen where the clause admits more than one, or the correction made to the image's text.</param>
        /// <param name="libraryFeatureName">The qualified name of the one standard-library feature the shape presents, if any.</param>
        /// <exception cref="ArgumentException">Thrown when the image name, clause or metaclass name is blank.</exception>
        public GraphicalShape(string imageName, GraphicalShapeKind kind, string clause, string metaclassName, string composition,
            IReadOnlyList<GraphicalShapeGuard> guards = null, string note = null, string libraryFeatureName = null)
        {
            if (string.IsNullOrWhiteSpace(imageName))
            {
                throw new ArgumentException("The image name is required.", nameof(imageName));
            }

            if (string.IsNullOrWhiteSpace(clause))
            {
                throw new ArgumentException("The clause is required so the shape can be audited.", nameof(clause));
            }

            if (string.IsNullOrWhiteSpace(metaclassName))
            {
                throw new ArgumentException("The metaclass name is required.", nameof(metaclassName));
            }

            this.ImageName = imageName;
            this.Kind = kind;
            this.Clause = clause;
            this.MetaclassName = metaclassName;
            this.Composition = composition ?? string.Empty;
            this.Guards = guards ?? [];
            this.Note = note;
            this.LibraryFeatureName = libraryFeatureName;
        }

        /// <summary>
        /// Gets the image file name without its extension, as the graphical BNF embeds it.
        /// </summary>
        public string ImageName { get; }

        /// <summary>
        /// Gets the role the shape plays in a diagram.
        /// </summary>
        public GraphicalShapeKind Kind { get; }

        /// <summary>
        /// Gets the SysML 2.0 clause that defines the shape.
        /// </summary>
        public string Clause { get; }

        /// <summary>
        /// Gets the metaclass whose elements the shape presents.
        /// </summary>
        public string MetaclassName { get; }

        /// <summary>
        /// Gets the text and nested productions the image holds, written as a graphical production body.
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
        /// Gets the qualified name of the one standard-library feature the shape presents, matched by identity or redefinition; <see langword="null" />
        /// when the shape presents any element its guards admit.
        /// </summary>
        public string LibraryFeatureName { get; }

        /// <summary>
        /// Reads <see cref="Composition" /> into a rule named after the image.
        /// </summary>
        /// <returns>The <see cref="GraphicalNotationRule" /> whose alternatives are the image's content.</returns>
        /// <exception cref="System.IO.InvalidDataException">Thrown when <see cref="Composition" /> is not valid graphical notation.</exception>
        public GraphicalNotationRule QueryComposition() => GrammarLoader.LoadGraphicalNotationRule(this.ImageName, this.Composition);
    }
}
