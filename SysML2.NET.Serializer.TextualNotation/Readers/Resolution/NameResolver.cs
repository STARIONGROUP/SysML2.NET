// -------------------------------------------------------------------------------------------------
// <copyright file="NameResolver.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Resolution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;

    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// Resolves the qualified names of synthesized models to the elements they identify and sets the
    /// properties that hold them, by the name resolution process of KerML §8.2.3.5.
    /// </summary>
    public class NameResolver
    {
        /// <summary>
        /// The memberships of the root namespaces available besides the models being resolved, or <c>null</c>.
        /// </summary>
        private readonly IGlobalNamespace globalNamespace;

        /// <summary>
        /// The provider of the implied specializations through which a type inherits members, or <c>null</c>.
        /// </summary>
        private readonly IImpliedRelationshipProvider impliedRelationshipProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="NameResolver" /> class.
        /// </summary>
        /// <param name="globalNamespace">The memberships of the root namespaces available besides the models being resolved, or <c>null</c>.</param>
        /// <param name="impliedRelationshipProvider">The provider of the implied specializations through which a type inherits members, or <c>null</c> to inherit through stated specializations only.</param>
        public NameResolver(IGlobalNamespace globalNamespace, IImpliedRelationshipProvider impliedRelationshipProvider)
        {
            this.globalNamespace = globalNamespace;
            this.impliedRelationshipProvider = impliedRelationshipProvider;
        }

        /// <summary>
        /// Resolves the qualified names of models that are available to each other, and reports each name that has no resolution.
        /// </summary>
        /// <param name="models">The synthesized models.</param>
        /// <param name="cancellationToken">The token that cancels the resolution, which leaves the models without some of their names.</param>
        /// <exception cref="ArgumentNullException"><paramref name="models" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The resolution is cancelled.</exception>
        public void Resolve(IReadOnlyCollection<SyntaxModel> models, CancellationToken cancellationToken = default)
        {
            if (models == null)
            {
                throw new ArgumentNullException(nameof(models));
            }

            new SyntaxModelResolution(models, this.globalNamespace, this.impliedRelationshipProvider, cancellationToken).Run();
        }
    }
}
