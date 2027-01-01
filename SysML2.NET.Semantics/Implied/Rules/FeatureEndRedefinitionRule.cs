// ------------------------------------------------------------------------------------------------
// <copyright file="FeatureEndRedefinitionRule.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Implied.Rules
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Implements checkFeatureEndRedefinition: the nth end Feature of a Type redefines the nth end Feature
    /// of each of its supertypes.
    /// </summary>
    /// <remarks>
    /// OCL: <c>isEnd and owningType &lt;&gt; null implies let i : Integer =
    /// owningType.ownedEndFeature-&gt;indexOf(self) in owningType.ownedSpecialization.general-&gt;forAll(
    /// supertype | supertype.endFeature-&gt;size() &gt;= i implies
    /// redefines(supertype.endFeature-&gt;at(i)))</c>.
    /// <para>The correspondence is POSITIONAL, not by name: end 1 redefines end 1. OCL collections are
    /// 1-based, so <c>indexOf</c> and <c>at(i)</c> are translated against a 0-based list accordingly, and a
    /// supertype with fewer ends than the position contributes nothing.</para>
    /// </remarks>
    public class FeatureEndRedefinitionRule : IImpliedRelationshipRule
    {
        /// <summary>
        /// The factory creating the detached Redefinitions.
        /// </summary>
        private readonly IImpliedRelationshipFactory factory;

        /// <summary>
        /// Answers the questions about the general Types.
        /// </summary>
        private readonly ITypeQueries typeQueries;

        /// <summary>
        /// Initializes a new instance of the <see cref="FeatureEndRedefinitionRule" /> class.
        /// </summary>
        /// <param name="factory">The factory creating the detached Redefinitions.</param>
        /// <param name="typeQueries">Answers the questions about the general Types, or <c>null</c> to answer them from the model each time.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="factory" /> is null.</exception>
        public FeatureEndRedefinitionRule(IImpliedRelationshipFactory factory, ITypeQueries typeQueries = null)
        {
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            this.typeQueries = typeQueries ?? new TypeQueries();
        }

        /// <summary>
        /// Gets the name of the semantic constraint this rule implements.
        /// </summary>
        public string ConstraintName => "checkFeatureEndRedefinition";

        /// <summary>
        /// Computes the Redefinitions an end Feature requires towards the corresponding ends of its owning
        /// Type's supertypes.
        /// </summary>
        /// <param name="element">The Element under evaluation.</param>
        /// <returns>One Redefinition per supertype that has an end at the same position; empty otherwise.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="element" /> is null.</exception>
        public IReadOnlyList<IRelationship> Apply(IElement element)
        {
            if (element == null)
            {
                throw new ArgumentNullException(nameof(element));
            }

            if (element is not IFeature { IsEnd: true, owningType: not null } endFeature)
            {
                return [];
            }

            var position = endFeature.owningType.ownedEndFeature.IndexOf(endFeature);

            if (position < 0)
            {
                return [];
            }

            return
            [
                ..endFeature.owningType.ownedSpecialization
                    .Select(specialization => specialization.General)
                    .Where(supertype => supertype != null)
                    .Select(this.typeQueries.QueryEndFeatures)
                    .Where(supertypeEnds => supertypeEnds.Count > position)
                    .Select(supertypeEnds => this.factory.CreateImpliedRedefinition(endFeature, supertypeEnds[position]))
            ];
        }
    }
}
