// ------------------------------------------------------------------------------------------------
// <copyright file="IImpliedRelationshipProviderFactory.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Implied
{
    /// <summary>
    /// Creates a provider of implied Relationships for each reading or writing of a model.
    /// </summary>
    /// <remarks>
    /// A provider keeps what it computed for the Elements of a model, which can change between two readings or writings.
    /// </remarks>
    public interface IImpliedRelationshipProviderFactory
    {
        /// <summary>
        /// Creates a provider that has not computed anything for the Elements of a model yet.
        /// </summary>
        /// <returns>The provider.</returns>
        IImpliedRelationshipProvider Create();
    }
}
