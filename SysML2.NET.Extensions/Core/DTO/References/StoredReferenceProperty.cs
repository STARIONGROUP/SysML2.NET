// ------------------------------------------------------------------------------------------------
// <copyright file="StoredReferenceProperty.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.Core.DTO.References
{
    /// <summary>
    /// A stored property of a concrete relationship metaclass, as reported by <see cref="StoredReference.PropertyName"/> for DTOs of that metaclass
    /// </summary>
    public sealed class StoredReferenceProperty
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="StoredReferenceProperty"/> class
        /// </summary>
        /// <param name="metaclass">The name of the concrete relationship metaclass</param>
        /// <param name="propertyName">The metamodel name of the stored property</param>
        public StoredReferenceProperty(string metaclass, string propertyName)
        {
            this.Metaclass = metaclass;
            this.PropertyName = propertyName;
        }

        /// <summary>
        /// Gets the name of the concrete relationship metaclass
        /// </summary>
        public string Metaclass { get; }

        /// <summary>
        /// Gets the metamodel name of the stored property
        /// </summary>
        public string PropertyName { get; }
    }
}
