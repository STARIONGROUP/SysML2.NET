// ------------------------------------------------------------------------------------------------
// <copyright file="FeatureResultRedefinitionRule.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Implements checkFeatureResultRedefinition: the result parameter of a Function or Expression redefines
    /// the result of each Function or Expression it specializes.
    /// </summary>
    /// <remarks>
    /// OCL: <c>owningType &lt;&gt; null and (owningType.oclIsKindOf(Function) and self =
    /// owningType.oclAsType(Function).result or owningType.oclIsKindOf(Expression) and self =
    /// owningType.oclAsType(Expression).result) implies owningType.ownedSpecialization.general-&gt;
    /// select(oclIsKindOf(Function) or oclIsKindOf(Expression))-&gt;forAll(supertype |
    /// redefines(… supertype's result …))</c>.
    /// <para>The Feature must BE its owner's result, not merely be owned by a Function — which is why the
    /// identity comparison against <c>result</c> is what gates the rule.</para>
    /// </remarks>
    public class FeatureResultRedefinitionRule : IImpliedRelationshipRule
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
        /// Initializes a new instance of the <see cref="FeatureResultRedefinitionRule" /> class.
        /// </summary>
        /// <param name="factory">The factory creating the detached Redefinitions.</param>
        /// <param name="typeQueries">Answers the questions about the general Types, or <c>null</c> to answer them from the model each time.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="factory" /> is null.</exception>
        public FeatureResultRedefinitionRule(IImpliedRelationshipFactory factory, ITypeQueries typeQueries = null)
        {
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            this.typeQueries = typeQueries ?? new TypeQueries();
        }

        /// <summary>
        /// Gets the name of the semantic constraint this rule implements.
        /// </summary>
        public string ConstraintName => "checkFeatureResultRedefinition";

        /// <summary>
        /// Computes the Redefinitions a result parameter requires towards the results of its owning Type's
        /// Function or Expression supertypes.
        /// </summary>
        /// <param name="element">The Element under evaluation.</param>
        /// <returns>One Redefinition per Function or Expression supertype that has a result; empty otherwise.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="element" /> is null.</exception>
        public IReadOnlyList<IRelationship> Apply(IElement element)
        {
            if (element == null)
            {
                throw new ArgumentNullException(nameof(element));
            }

            if (element is not IFeature { owningType: not null } feature || !ReferenceEquals(this.typeQueries.QueryResult(feature.owningType), feature))
            {
                return [];
            }

            return
            [
                ..feature.owningType.ownedSpecialization
                    .Select(specialization => specialization.General)
                    .Where(supertype => supertype != null)
                    .Select(this.typeQueries.QueryResult)
                    .Where(supertypeResult => supertypeResult != null)
                    .Select(supertypeResult => this.factory.CreateImpliedRedefinition(feature, supertypeResult))
            ];
        }
    }
}
