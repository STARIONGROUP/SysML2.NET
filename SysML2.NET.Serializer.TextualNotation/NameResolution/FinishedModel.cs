// -------------------------------------------------------------------------------------------------
// <copyright file="FinishedModel.cs" company="Starion Group S.A.">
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

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;

    /// <summary>
    /// A model whose references all refer to an element, in which a name is resolved at the place of a reference just as it
    /// is when the text is read.
    /// </summary>
    internal sealed class FinishedModel
    {
        /// <summary>
        /// The resolution of names in the model.
        /// </summary>
        private readonly FinishedModelResolution resolution;

        /// <summary>
        /// The root namespace of the model.
        /// </summary>
        private readonly INamespace root;

        /// <summary>
        /// The memberships of the other available root namespaces.
        /// </summary>
        private readonly IGlobalNamespace globalNamespace;

        /// <summary>
        /// The provider of the implied specializations.
        /// </summary>
        private readonly IImpliedRelationshipProvider impliedRelationshipProvider;

        /// <summary>
        /// The function that gives the name written for a relationship.
        /// </summary>
        private readonly Func<IElement, QualifiedNameSyntax> queryWrittenName;

        /// <summary>
        /// The function that finds a type in the model and its libraries by a type of another copy of them.
        /// </summary>
        private readonly Func<IType, IType> findType;

        /// <summary>
        /// The token that cancels the resolution.
        /// </summary>
        private readonly CancellationToken cancellationToken;

        /// <summary>
        /// Initializes a new instance of the <see cref="FinishedModel" /> class.
        /// </summary>
        /// <param name="root">The root namespace of the model.</param>
        /// <param name="globalNamespace">The memberships of the other available root namespaces.</param>
        /// <param name="impliedRelationshipProvider">The provider of the implied specializations through which a type inherits members.</param>
        /// <param name="queryWrittenName">Gives the name written for a relationship, or <c>null</c> while there is none.</param>
        /// <param name="findType">Finds a type in the model and its libraries by a type of another copy of them, or gives that type.</param>
        /// <param name="cancellationToken">The token that cancels the resolution.</param>
        public FinishedModel(INamespace root, IGlobalNamespace globalNamespace, IImpliedRelationshipProvider impliedRelationshipProvider, Func<IElement, QualifiedNameSyntax> queryWrittenName, Func<IType, IType> findType, CancellationToken cancellationToken)
        {
            this.root = root;
            this.globalNamespace = globalNamespace;
            this.impliedRelationshipProvider = impliedRelationshipProvider;
            this.queryWrittenName = queryWrittenName;
            this.findType = findType;
            this.cancellationToken = cancellationToken;
            this.resolution = new FinishedModelResolution(this, globalNamespace, impliedRelationshipProvider, root, cancellationToken);
        }

        /// <summary>
        /// Resolves a name at the place of a reference, without what the reference itself brings in.
        /// </summary>
        /// <param name="owner">The relationship that holds the name.</param>
        /// <param name="name">The name.</param>
        /// <param name="isReadStrictly">Whether only what every reading of the specification finds counts (<see cref="PendingReference.IsReadStrictly" />).</param>
        /// <returns>The element, a membership for a membership import, or <c>null</c> when the name has no resolution.</returns>
        public IElement Resolve(IElement owner, QualifiedNameSyntax name, bool isReadStrictly = false)
        {
            var reference = CreateReference(owner, name);
            reference.IsReadStrictly = isReadStrictly;

            return QueryNamedElement(owner, this.resolution.Resolve(reference));
        }

        /// <summary>
        /// Resolves the names written for the relationships of the model together, just as when the text is read.
        /// </summary>
        /// <param name="writtenNames">The relationships with the names written for them, in the order of the text.</param>
        /// <returns>What each name is resolved to, <c>null</c> when it has no resolution.</returns>
        public IReadOnlyList<IElement> ResolveTogether(IEnumerable<(IElement Owner, QualifiedNameSyntax Name)> writtenNames)
        {
            var references = writtenNames.Select(written => CreateReference(written.Owner, written.Name)).ToList();

            new FinishedModelResolution(this, this.globalNamespace, this.impliedRelationshipProvider, this.cancellationToken).Resolve(references, this.root);

            return references.Select(reference => QueryNamedElement(reference.Owner, reference.Target)).ToList();
        }

        /// <summary>
        /// Forgets what is derived from the names written for the relationships, after one of those names has changed.
        /// </summary>
        public void ForgetDerivedResults()
        {
            this.resolution.ForgetDerivedResults();
        }

        /// <summary>
        /// Finds the public member of a namespace that a name stands for.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="name">The simple name.</param>
        /// <returns>The member, or <c>null</c>.</returns>
        public IElement FindMember(INamespace scope, string name)
        {
            return this.resolution.FindMember(scope, name);
        }

        /// <summary>
        /// Queries the names a feature without any takes from the feature it redefines by its position.
        /// </summary>
        /// <param name="feature">The feature.</param>
        /// <returns>The name and the short name, each of which may be <c>null</c>.</returns>
        public (string Name, string ShortName) QueryImpliedNames(IFeature feature)
        {
            return this.resolution.TryQueryImpliedNames(feature);
        }

        /// <summary>
        /// Queries every type that a type specializes, directly or not, by a stated or an implied specialization.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The types, without the type itself.</returns>
        public IEnumerable<IType> QueryAllGeneralTypes(IType type)
        {
            return this.resolution.QueryAllGeneralTypes(type).Where(general => !ReferenceEquals(general, type));
        }

        /// <summary>
        /// Queries the name written for a relationship.
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <returns>The name, or <c>null</c> while there is none.</returns>
        public QualifiedNameSyntax QueryWrittenName(IElement owner)
        {
            return this.queryWrittenName(owner);
        }

        /// <summary>
        /// Finds a type in the model and its libraries by a type of another copy of them.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The type, or the given one when the model and its libraries do not have it.</returns>
        public IType FindType(IType type)
        {
            return this.findType(type);
        }

        /// <summary>
        /// Creates the reference by which a relationship of the model is resolved.
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <param name="name">The name.</param>
        /// <returns>The reference.</returns>
        private static PendingReference CreateReference(IElement owner, QualifiedNameSyntax name)
        {
            var property = owner switch
            {
                IRedefinition => QualifiedNameResolution.RedefinedFeature,
                IMembershipImport => QualifiedNameResolution.ImportedMembership,
                _ => string.Empty
            };

            var writtenName = owner is IConjugatedPortTyping ? new QualifiedNameSyntax(name.Segments, name.IsGlobal, true, null, 0, 0) : name;

            return new PendingReference(owner, property, writtenName);
        }

        /// <summary>
        /// Queries the element that a name stands for, which is the port definition where a conjugated one is referred to.
        /// </summary>
        /// <param name="owner">The relationship that holds the name.</param>
        /// <param name="target">The element that the relationship refers to by the name, or <c>null</c>.</param>
        /// <returns>The element, or <c>null</c>.</returns>
        private static IElement QueryNamedElement(IElement owner, IElement target)
        {
            return owner is IConjugatedPortTyping ? (target as IConjugatedPortDefinition)?.originalPortDefinition : target;
        }
    }
}
