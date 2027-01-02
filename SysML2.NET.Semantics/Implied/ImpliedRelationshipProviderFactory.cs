// ------------------------------------------------------------------------------------------------
// <copyright file="ImpliedRelationshipProviderFactory.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Implied
{
    using System;

    using Microsoft.Extensions.DependencyInjection;

    /// <summary>
    /// Creates a provider of implied Relationships, with the rules that ask it, from a scope of its own in the container.
    /// </summary>
    public class ImpliedRelationshipProviderFactory : IImpliedRelationshipProviderFactory
    {
        /// <summary>
        /// Creates the scopes of the container.
        /// </summary>
        private readonly IServiceScopeFactory scopeFactory;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImpliedRelationshipProviderFactory" /> class.
        /// </summary>
        /// <param name="scopeFactory">Creates the scopes of the container.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="scopeFactory" /> is null.</exception>
        public ImpliedRelationshipProviderFactory(IServiceScopeFactory scopeFactory)
        {
            this.scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        }

        /// <summary>
        /// Creates a provider that has not computed anything for the Elements of a model yet.
        /// </summary>
        /// <returns>The provider.</returns>
        /// <remarks>
        /// The scope is not disposed, since the provider and its rules are used after this call and hold nothing to release.
        /// </remarks>
        public IImpliedRelationshipProvider Create() => this.scopeFactory.CreateScope().ServiceProvider.GetRequiredService<IImpliedRelationshipProvider>();
    }
}
