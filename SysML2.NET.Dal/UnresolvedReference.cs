// ------------------------------------------------------------------------------------------------
// <copyright file="UnresolvedReference.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// A reference of an assembled POCO whose target element could not be found.
    /// </summary>
    public readonly struct UnresolvedReference : IEquatable<UnresolvedReference>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="UnresolvedReference"/> struct.
        /// </summary>
        /// <param name="referencing">The POCO that holds the reference</param>
        /// <param name="propertyName">The metamodel name of the referencing property</param>
        /// <param name="targetId">The identifier of the missing element</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="referencing"/> or <paramref name="propertyName"/> is null</exception>
        public UnresolvedReference(IElement referencing, string propertyName, Guid targetId)
        {
            this.Referencing = referencing ?? throw new ArgumentNullException(nameof(referencing));
            this.PropertyName = propertyName ?? throw new ArgumentNullException(nameof(propertyName));
            this.TargetId = targetId;
        }

        /// <summary>
        /// Gets the POCO that holds the reference.
        /// </summary>
        public IElement Referencing { get; }

        /// <summary>
        /// Gets the metamodel name of the referencing property.
        /// </summary>
        public string PropertyName { get; }

        /// <summary>
        /// Gets the identifier of the missing element.
        /// </summary>
        public Guid TargetId { get; }

        /// <summary>
        /// Determines whether two <see cref="UnresolvedReference"/>s name the same POCO, property and target.
        /// </summary>
        /// <param name="left">The first reference</param>
        /// <param name="right">The second reference</param>
        /// <returns><c>true</c> when both are equal</returns>
        public static bool operator ==(UnresolvedReference left, UnresolvedReference right) => left.Equals(right);

        /// <summary>
        /// Determines whether two <see cref="UnresolvedReference"/>s differ.
        /// </summary>
        /// <param name="left">The first reference</param>
        /// <param name="right">The second reference</param>
        /// <returns><c>true</c> when they differ</returns>
        public static bool operator !=(UnresolvedReference left, UnresolvedReference right) => !left.Equals(right);

        /// <summary>
        /// Determines whether <paramref name="other"/> names the same POCO, property and target.
        /// </summary>
        /// <param name="other">The reference to compare with</param>
        /// <returns><c>true</c> when both are equal</returns>
        public bool Equals(UnresolvedReference other) => ReferenceEquals(this.Referencing, other.Referencing)
                                                         && string.Equals(this.PropertyName, other.PropertyName, StringComparison.Ordinal)
                                                         && this.TargetId == other.TargetId;

        /// <summary>
        /// Determines whether <paramref name="obj"/> is an equal <see cref="UnresolvedReference"/>.
        /// </summary>
        /// <param name="obj">The object to compare with</param>
        /// <returns><c>true</c> when both are equal</returns>
        public override bool Equals(object obj) => obj is UnresolvedReference other && this.Equals(other);

        /// <summary>
        /// Computes the hash code from the POCO identity, the property name and the target identifier.
        /// </summary>
        /// <returns>The hash code</returns>
        public override int GetHashCode() => HashCode.Combine(this.Referencing, this.PropertyName, this.TargetId);
    }
}
