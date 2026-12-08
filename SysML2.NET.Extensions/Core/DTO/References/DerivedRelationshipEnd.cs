// ------------------------------------------------------------------------------------------------
// <copyright file="DerivedRelationshipEnd.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Core.DTO.References
{
    using System.Collections.Generic;

    /// <summary>
    /// A relationship end that no property of the relationship stores, reached from the relationship through other elements
    /// </summary>
    public sealed class DerivedRelationshipEnd
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DerivedRelationshipEnd"/> class
        /// </summary>
        /// <param name="propertyName">The metamodel name of the derived end property</param>
        /// <param name="derivationPath">The metamodel names of the properties navigated, from the relationship, to reach the ends</param>
        public DerivedRelationshipEnd(string propertyName, IReadOnlyList<string> derivationPath)
        {
            this.PropertyName = propertyName;
            this.DerivationPath = derivationPath;
        }

        /// <summary>
        /// Gets the metamodel name of the derived end property
        /// </summary>
        public string PropertyName { get; }

        /// <summary>
        /// Gets the metamodel names of the properties navigated, from the relationship, to reach the ends
        /// </summary>
        public IReadOnlyList<string> DerivationPath { get; }
    }
}
