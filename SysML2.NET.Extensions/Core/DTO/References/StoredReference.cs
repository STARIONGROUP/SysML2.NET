// ------------------------------------------------------------------------------------------------
// <copyright file="StoredReference.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Core.DTO.References
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A reference held by a non-derived, non-composite property of a DTO to another element, owner pointers excluded
    /// </summary>
    public sealed class StoredReference
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="StoredReference"/> class
        /// </summary>
        /// <param name="propertyName">The metamodel name of the property that holds the reference</param>
        /// <param name="target">The identifier of the referenced element</param>
        /// <param name="isRelationshipEnd">Whether the property redefines or subsets <c>Relationship::relatedElement</c></param>
        public StoredReference(string propertyName, Guid target, bool isRelationshipEnd)
        {
            this.PropertyName = propertyName;
            this.Target = target;
            this.IsRelationshipEnd = isRelationshipEnd;
        }

        /// <summary>
        /// Gets the metamodel name of the property that holds the reference
        /// </summary>
        public string PropertyName { get; }

        /// <summary>
        /// Gets the identifier of the referenced element
        /// </summary>
        public Guid Target { get; }

        /// <summary>
        /// Gets a value indicating whether the property redefines or subsets <c>Relationship::relatedElement</c>, so that deleting the target deletes the relationship
        /// </summary>
        public bool IsRelationshipEnd { get; }

        /// <summary>
        /// Creates the <see cref="StoredReference"/> held by a single-valued property, none when the value is unset
        /// </summary>
        /// <param name="propertyName">The metamodel name of the property</param>
        /// <param name="target">The value of the property</param>
        /// <param name="isRelationshipEnd">Whether the property is a relationship end</param>
        /// <returns>The <see cref="StoredReference"/>, or none when <paramref name="target"/> is <see cref="Guid.Empty"/></returns>
        internal static IEnumerable<StoredReference> From(string propertyName, Guid target, bool isRelationshipEnd)
        {
            return target == Guid.Empty ? [] : [new StoredReference(propertyName, target, isRelationshipEnd)];
        }

        /// <summary>
        /// Creates the <see cref="StoredReference"/> held by an optional single-valued property, none when the value is unset
        /// </summary>
        /// <param name="propertyName">The metamodel name of the property</param>
        /// <param name="target">The value of the property</param>
        /// <param name="isRelationshipEnd">Whether the property is a relationship end</param>
        /// <returns>The <see cref="StoredReference"/>, or none when <paramref name="target"/> is <c>null</c> or <see cref="Guid.Empty"/></returns>
        internal static IEnumerable<StoredReference> From(string propertyName, Guid? target, bool isRelationshipEnd)
        {
            return From(propertyName, target.GetValueOrDefault(), isRelationshipEnd);
        }

        /// <summary>
        /// Creates the <see cref="StoredReference"/>s held by a multi-valued property, in list order
        /// </summary>
        /// <param name="propertyName">The metamodel name of the property</param>
        /// <param name="targets">The values of the property</param>
        /// <param name="isRelationshipEnd">Whether the property is a relationship end</param>
        /// <returns>One <see cref="StoredReference"/> per value</returns>
        internal static IEnumerable<StoredReference> From(string propertyName, IEnumerable<Guid> targets, bool isRelationshipEnd)
        {
            return targets.SelectMany(target => From(propertyName, target, isRelationshipEnd));
        }
    }
}
