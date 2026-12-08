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
        /// <param name="storedIn">The stored relationship properties that hold the values read by the last step of the <paramref name="derivationPath"/></param>
        public DerivedRelationshipEnd(string propertyName, IReadOnlyList<string> derivationPath, IReadOnlyList<StoredReferenceProperty> storedIn)
        {
            this.PropertyName = propertyName;
            this.DerivationPath = derivationPath;
            this.StoredIn = storedIn;
        }

        /// <summary>
        /// Gets the metamodel name of the derived end property
        /// </summary>
        public string PropertyName { get; }

        /// <summary>
        /// Gets the metamodel names of the properties navigated, from the relationship, to reach the ends
        /// </summary>
        public IReadOnlyList<string> DerivationPath { get; }

        /// <summary>
        /// Gets the stored relationship properties, one per concrete relationship metaclass, that hold the values read by the last step of the <see cref="DerivationPath"/>
        /// </summary>
        public IReadOnlyList<StoredReferenceProperty> StoredIn { get; }
    }
}
