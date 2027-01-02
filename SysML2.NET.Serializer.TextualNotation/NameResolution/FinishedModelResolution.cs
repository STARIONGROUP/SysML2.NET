// -------------------------------------------------------------------------------------------------
// <copyright file="FinishedModelResolution.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.NameResolution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;

    /// <summary>
    /// Resolves names in a model whose references all refer to an element, as a model that is written does, without changing it.
    /// </summary>
    internal sealed class FinishedModelResolution : QualifiedNameResolution
    {
        /// <summary>
        /// The finished model in which names are resolved.
        /// </summary>
        private readonly FinishedModel finishedModel;

        /// <summary>
        /// Initializes a new instance of the <see cref="FinishedModelResolution" /> class for all names of a finished model together.
        /// </summary>
        /// <param name="finishedModel">The finished model.</param>
        /// <param name="globalNamespace">The memberships of the other available root namespaces.</param>
        /// <param name="impliedRelationshipProvider">The provider of implied specializations.</param>
        /// <param name="cancellationToken">The token that cancels the resolution.</param>
        public FinishedModelResolution(FinishedModel finishedModel, IGlobalNamespace globalNamespace, IImpliedRelationshipProvider impliedRelationshipProvider, CancellationToken cancellationToken)
            : base(globalNamespace, impliedRelationshipProvider, false, cancellationToken)
        {
            this.finishedModel = finishedModel;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="FinishedModelResolution" /> class for the names of a finished model one by one.
        /// </summary>
        /// <param name="finishedModel">The finished model.</param>
        /// <param name="globalNamespace">The memberships of the other available root namespaces.</param>
        /// <param name="impliedRelationshipProvider">The provider of implied specializations.</param>
        /// <param name="root">The root namespace of the model.</param>
        /// <param name="cancellationToken">The token that cancels the resolution.</param>
        public FinishedModelResolution(FinishedModel finishedModel, IGlobalNamespace globalNamespace, IImpliedRelationshipProvider impliedRelationshipProvider, INamespace root, CancellationToken cancellationToken)
            : base(globalNamespace, impliedRelationshipProvider, true, cancellationToken)
        {
            this.finishedModel = finishedModel;
            this.AddRootMemberships([root]);
        }

        /// <summary>
        /// Finds the public member of a namespace that a name stands for.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="name">The simple name.</param>
        /// <returns>The member, or <c>null</c>.</returns>
        public IElement FindMember(INamespace scope, string name)
        {
            try
            {
                return this.Lookup(scope, name, Reach.Public) is { } membership ? this.QueryMemberElement(membership) : null;
            }
            catch (InsufficientExecutionStackException)
            {
                return null;
            }
        }

        /// <summary>
        /// Resolves all names of a finished model together.
        /// </summary>
        /// <param name="references">The references, in the order of the text.</param>
        /// <param name="root">The root namespace of the model.</param>
        public void Resolve(List<PendingReference> references, INamespace root)
        {
            this.ResolveReferences(references, [root]);
        }

        /// <summary>
        /// Resolves a name at the place of a reference, where every other reference refers to what the model holds.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <returns>The element, or <c>null</c> when the name has no resolution.</returns>
        public IElement Resolve(PendingReference reference)
        {
            var owner = reference.Owner;
            var hasOther = this.ReferencesByOwner.TryGetValue(owner, out var others);
            this.ReferencesByOwner[owner] = [reference];

            try
            {
                return this.ResolveAgain(reference, null);
            }
            finally
            {
                if (hasOther)
                {
                    this.ReferencesByOwner[owner] = others;
                }
                else
                {
                    this.ReferencesByOwner.Remove(owner);
                }
            }
        }

        /// <summary>
        /// Finds a type in the model and its libraries by a type of another copy of them.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The type, or the given one when the model and its libraries do not have it.</returns>
        protected override IType FindType(IType type)
        {
            return this.finishedModel.FindType(type);
        }

        /// <summary>
        /// Queries what a relationship refers to: the answer of the reference counts, and what the property holds only where
        /// there is no reference.
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <param name="held">The element its property holds.</param>
        /// <returns>The element, or <c>null</c>.</returns>
        protected override IElement QueryReferredElement(IElement owner, IElement held)
        {
            if (!this.ReferencesByOwner.TryGetValue(owner, out var ownerReferences))
            {
                return held;
            }

            return ownerReferences[^1] is { State: ReferenceState.Resolved } targetReference ? targetReference.Target : null;
        }

        /// <summary>
        /// Queries the names that relationships hold, which are those chosen for the text being written while names are chosen.
        /// </summary>
        /// <param name="owners">The relationships.</param>
        /// <returns>The names, in the order of the relationships.</returns>
        protected override List<QualifiedNameSyntax> QueryWrittenNames(IEnumerable<IElement> owners)
        {
            return this.IsChoosing
                ? owners.Select(this.finishedModel.QueryWrittenName).Where(writtenName => writtenName != null).ToList()
                : base.QueryWrittenNames(owners);
        }

        /// <summary>
        /// Queries whether a property can hold the element that a name is resolved to; the model is left as it is.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="target">The element, or <c>null</c>.</param>
        /// <returns><c>true</c> when it can.</returns>
        protected override bool TryAssign(PendingReference reference, string property, IElement target)
        {
            return CanHold(reference.Owner, target);
        }

        /// <summary>
        /// Queries whether the property of a relationship that other names depend on can hold an element.
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <param name="target">The element, or <c>null</c>.</param>
        /// <returns><c>true</c> when it can.</returns>
        private static bool CanHold(IElement owner, IElement target)
        {
            return target == null || owner switch
            {
                IConjugatedPortTyping => target is IConjugatedPortDefinition,
                ISubsetting or IFeatureChaining => target is IFeature,
                ISubclassification => target is IClassifier,
                ISpecialization or IConjugation => target is IType,
                INamespaceImport => target is INamespace,
                _ => true
            };
        }
    }
}
