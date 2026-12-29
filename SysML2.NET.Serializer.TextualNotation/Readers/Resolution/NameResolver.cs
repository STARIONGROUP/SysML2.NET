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
    using System.Linq;
    using System.Runtime.CompilerServices;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Connectors;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Interactions;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Actions;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// Resolves the qualified names of synthesized models to the elements they identify and sets the
    /// properties that hold them, by the name resolution process of KerML §8.2.3.5.
    /// </summary>
    public class NameResolver
    {
        /// <summary>
        /// The property of a membership import, which holds the resolved membership itself (KerML §8.2.3.5.1).
        /// </summary>
        private const string ImportedMembership = "importedMembership";

        /// <summary>
        /// The property of a redefinition that is resolved in the general types of the owning type (KerML §8.2.3.5.1).
        /// </summary>
        private const string RedefinedFeature = "redefinedFeature";

        /// <summary>
        /// The property through which the KerML notation gives the redefined feature of a redefinition (KerML §8.2.4.3.4).
        /// </summary>
        private const string General = "general";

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
        /// <exception cref="ArgumentNullException"><paramref name="models" /> is <c>null</c>.</exception>
        public void Resolve(IReadOnlyCollection<SyntaxModel> models)
        {
            if (models == null)
            {
                throw new ArgumentNullException(nameof(models));
            }

            new Resolution(models, this.globalNamespace, this.impliedRelationshipProvider).Run();
        }

        /// <summary>
        /// The memberships a lookup takes into account.
        /// </summary>
        private enum Reach
        {
            /// <summary>
            /// Every membership, as local resolution does.
            /// </summary>
            All,

            /// <summary>
            /// The memberships that are not private, as inheritance does.
            /// </summary>
            NonPrivate,

            /// <summary>
            /// The public memberships, as visible resolution does.
            /// </summary>
            Public
        }

        /// <summary>
        /// The results that a round of resolution accepts although they leaned on a name or lookup that had no answer yet.
        /// </summary>
        private enum Tolerance
        {
            /// <summary>
            /// None, so that each name waits for the names it depends on.
            /// </summary>
            Settled,

            /// <summary>
            /// The names that resolve, which lets names that depend on each other settle one after the other.
            /// </summary>
            Found,

            /// <summary>
            /// All, so that every remaining name is resolved or reported.
            /// </summary>
            Final
        }

        /// <summary>
        /// The states of the resolution of one qualified name.
        /// </summary>
        private enum ReferenceState
        {
            /// <summary>
            /// Resolution has not started.
            /// </summary>
            Pending,

            /// <summary>
            /// Resolution is under way, so the name cannot be relied on yet.
            /// </summary>
            InProgress,

            /// <summary>
            /// Resolution is put off to the next round, because it leaned on a name that had no answer yet.
            /// </summary>
            Deferred,

            /// <summary>
            /// The property holds the identified element.
            /// </summary>
            Resolved,

            /// <summary>
            /// The name has no resolution.
            /// </summary>
            Failed
        }

        /// <summary>
        /// A qualified name with the state of its resolution.
        /// </summary>
        private sealed class PendingReference
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="PendingReference" /> class.
            /// </summary>
            /// <param name="model">The model the reference belongs to.</param>
            /// <param name="reference">The reference.</param>
            public PendingReference(SyntaxModel model, SyntaxReference reference)
            {
                this.Model = model;
                this.Reference = reference;
            }

            /// <summary>
            /// Gets the model the reference belongs to.
            /// </summary>
            public SyntaxModel Model { get; }

            /// <summary>
            /// Gets the reference.
            /// </summary>
            public SyntaxReference Reference { get; }

            /// <summary>
            /// Gets or sets the state of the resolution.
            /// </summary>
            public ReferenceState State { get; set; }
        }

        /// <summary>
        /// One run of the resolution over a set of models.
        /// </summary>
        private sealed class Resolution
        {
            /// <summary>
            /// The models being resolved.
            /// </summary>
            private readonly IReadOnlyCollection<SyntaxModel> models;

            /// <summary>
            /// The memberships of the other available root namespaces, or <c>null</c>.
            /// </summary>
            private readonly IGlobalNamespace globalNamespace;

            /// <summary>
            /// The provider of implied specializations, or <c>null</c>.
            /// </summary>
            private readonly IImpliedRelationshipProvider impliedRelationshipProvider;

            /// <summary>
            /// The references by the relationship that holds them.
            /// </summary>
            private readonly Dictionary<IElement, List<PendingReference>> referencesByOwner = [];

            /// <summary>
            /// The owned memberships of a namespace by name and short name.
            /// </summary>
            private readonly Dictionary<INamespace, Dictionary<string, IMembership>> ownedNames = [];

            /// <summary>
            /// The owned memberships of a namespace whose member has no declared name and may derive one.
            /// </summary>
            private readonly Dictionary<INamespace, List<IOwningMembership>> unnamedMembers = [];

            /// <summary>
            /// The general types of a type, once every name they are given by is settled.
            /// </summary>
            private readonly Dictionary<IType, List<IType>> generalTypes = [];

            /// <summary>
            /// The features that the owned features of a type redefine, once every name they are given by is settled.
            /// </summary>
            private readonly Dictionary<IType, HashSet<IFeature>> redefinedFeatures = [];

            /// <summary>
            /// The features that the features a type inherits redefine, once every name they are given by is settled.
            /// </summary>
            private readonly Dictionary<IType, HashSet<IFeature>> inheritedRedefinedFeatures = [];

            /// <summary>
            /// The features each feature redefines without the notation saying so, once the names they depend on are settled.
            /// </summary>
            private readonly Dictionary<IFeature, List<IFeature>> impliedRedefinedFeatures = [];

            /// <summary>
            /// The features whose implied redefinitions are being derived, which guards against specialization cycles.
            /// </summary>
            private readonly HashSet<IFeature> activeImpliedRedefinitions = [];

            /// <summary>
            /// The results of completed lookups.
            /// </summary>
            private readonly Dictionary<(INamespace Namespace, string Name, Reach Reach), IMembership> lookups = [];

            /// <summary>
            /// The lookups under way, which a lookup must not enter again.
            /// </summary>
            private readonly HashSet<(INamespace Namespace, string Name, Reach Reach)> activeLookups = [];

            /// <summary>
            /// The results of the lookups that the outermost lookup under way already made and could not complete, which it does
            /// not make again (KerML §8.2.3.5.1: a namespace already visited is not processed again).
            /// </summary>
            private readonly Dictionary<(INamespace Namespace, string Name, Reach Reach, bool IncludesRedefinedFeatures), IMembership> visitedLookups = [];

            /// <summary>
            /// The number of lookups under way, one inside the other.
            /// </summary>
            private int lookupDepth;

            /// <summary>
            /// The public memberships of the root namespaces of the models by name.
            /// </summary>
            private readonly Dictionary<string, IMembership> rootMemberships = new(StringComparer.Ordinal);

            /// <summary>
            /// The number of times a lookup could not use a name whose resolution is under way or a lookup already under way.
            /// </summary>
            private int deferrals;

            /// <summary>
            /// Whether a lookup keeps the inherited features that a type redefines, which no completed lookup does.
            /// </summary>
            private bool includesRedefinedFeatures;

            /// <summary>
            /// The results that are accepted although they leaned on a name or lookup that had no answer yet.
            /// </summary>
            private Tolerance tolerance;

            /// <summary>
            /// Initializes a new instance of the <see cref="Resolution" /> class.
            /// </summary>
            /// <param name="models">The models being resolved.</param>
            /// <param name="globalNamespace">The memberships of the other available root namespaces, or <c>null</c>.</param>
            /// <param name="impliedRelationshipProvider">The provider of implied specializations, or <c>null</c>.</param>
            public Resolution(IReadOnlyCollection<SyntaxModel> models, IGlobalNamespace globalNamespace, IImpliedRelationshipProvider impliedRelationshipProvider)
            {
                this.models = models;
                this.globalNamespace = globalNamespace;
                this.impliedRelationshipProvider = impliedRelationshipProvider;
            }

            /// <summary>
            /// Resolves every reference of the models.
            /// </summary>
            public void Run()
            {
                var references = this.models
                    .SelectMany(model => model.References.Select(reference => new PendingReference(model, reference)))
                    .ToList();

                foreach (var reference in references)
                {
                    if (!this.referencesByOwner.TryGetValue(reference.Reference.Owner, out var ownerReferences))
                    {
                        ownerReferences = [];
                        this.referencesByOwner[reference.Reference.Owner] = ownerReferences;
                    }

                    ownerReferences.Add(reference);
                }

                var visibleRootMemberships = this.models
                    .Where(model => model.Root != null)
                    .SelectMany(model => this.QueryOwnedNames(model.Root))
                    .Where(named => named.Value.Visibility == VisibilityKind.Public);

                foreach (var named in visibleRootMemberships)
                {
                    this.rootMemberships.TryAdd(named.Key, named.Value);
                }

                var pending = references;

                foreach (var tolerance in new[] { Tolerance.Settled, Tolerance.Found, Tolerance.Final })
                {
                    this.tolerance = tolerance;
                    var pendingBefore = int.MaxValue;

                    while (pending.Count != 0 && pending.Count < pendingBefore)
                    {
                        pendingBefore = pending.Count;
                        pending = this.ResolveAll(pending);
                    }
                }

                foreach (var model in this.models)
                {
                    this.RecordImpliedNames(model);
                    AssignFlowFeatureDirections(model);
                }
            }

            /// <summary>
            /// Gives the feature of each flow end the direction that the feature it redefines has relative to the flow end
            /// (KerML §8.2.5.9.2, note 1; SysML §8.2.2.16, note 1), which the notation does not state.
            /// </summary>
            /// <param name="model">The model, with its names resolved.</param>
            private static void AssignFlowFeatureDirections(SyntaxModel model)
            {
                var flowFeatures = model.Elements
                    .OfType<IFlowEnd>()
                    .SelectMany(flowEnd => flowEnd.OwnedRelationship
                        .OfType<IFeatureMembership>()
                        .SelectMany(featureMembership => featureMembership.OwnedRelatedElement.OfType<IFeature>())
                        .Where(flowFeature => flowFeature.Direction == null)
                        .Select(flowFeature => (FlowEnd: flowEnd, Feature: flowFeature)));

                foreach (var (flowEnd, flowFeature) in flowFeatures)
                {
                    var redefinedFeature = flowFeature.OwnedRelationship.OfType<IRedefinition>().FirstOrDefault()?.RedefinedFeature;

                    if (redefinedFeature != null)
                    {
                        flowFeature.Direction = flowEnd.DirectionOf(redefinedFeature);
                    }
                }
            }

            /// <summary>
            /// Records, beside a model, the name each feature without one takes from the feature it redefines by position.
            /// </summary>
            /// <param name="model">The model.</param>
            private void RecordImpliedNames(SyntaxModel model)
            {
                model.ImpliedNames.Clear();

                var unnamedFeatures = model.Elements
                    .OfType<IFeature>()
                    .Where(feature => feature.DeclaredName == null
                        && (feature.IsEnd || feature.OwningRelationship is IReturnParameterMembership)
                        && feature.OwnedRelationship.OfType<IRedefinition>().FirstOrDefault() == null);

                foreach (var feature in unnamedFeatures)
                {
                    if (this.QueryImpliedName(feature, [feature]) is { } impliedName)
                    {
                        model.ImpliedNames[feature] = impliedName;
                    }
                }
            }

            /// <summary>
            /// Resolves each of a list of references.
            /// </summary>
            /// <param name="references">The references.</param>
            /// <returns>The references that are left pending.</returns>
            private List<PendingReference> ResolveAll(List<PendingReference> references)
            {
                foreach (var reference in references)
                {
                    try
                    {
                        this.Ensure(reference);
                    }
                    catch (InsufficientExecutionStackException)
                    {
                        reference.State = ReferenceState.Failed;
                        Report(reference, $"The name '{reference.Reference.Name}' depends on a chain of names that is too long to resolve.");
                    }
                }

                var deferred = references.Where(reference => reference.State == ReferenceState.Deferred).ToList();

                foreach (var reference in deferred)
                {
                    reference.State = ReferenceState.Pending;
                }

                return deferred;
            }

            /// <summary>
            /// Reports an error at the tokens of a qualified name.
            /// </summary>
            /// <param name="reference">The reference.</param>
            /// <param name="message">The message.</param>
            private static void Report(PendingReference reference, string message)
            {
                var tree = reference.Model.Tree;
                var name = reference.Reference.Name;
                var start = tree.Tokens[name.StartToken].Start;
                var end = name.EndToken > name.StartToken ? tree.Tokens[name.EndToken - 1].End : start;

                reference.Model.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, message, tree.Source, start, end - start));
            }

            /// <summary>
            /// Queries the element or relationship that owns an element.
            /// </summary>
            /// <param name="element">The element.</param>
            /// <returns>The owner, or <c>null</c> for a root namespace.</returns>
            private static IElement QueryOwner(IElement element)
            {
                return (IElement)element.OwningRelationship ?? (element as IRelationship)?.OwningRelatedElement;
            }

            /// <summary>
            /// Queries the nearest namespace that contains an element.
            /// </summary>
            /// <param name="element">The element.</param>
            /// <returns>The namespace, or <c>null</c> when the element is in none.</returns>
            private static INamespace QueryContainingNamespace(IElement element)
            {
                for (var owner = QueryOwner(element); owner != null; owner = QueryOwner(owner))
                {
                    if (owner is INamespace containingNamespace)
                    {
                        return containingNamespace;
                    }
                }

                return null;
            }

            /// <summary>
            /// Queries the type that owns a feature through a feature membership.
            /// </summary>
            /// <param name="feature">The feature.</param>
            /// <returns>The owning type, or <c>null</c>.</returns>
            private static IType QueryOwningType(IFeature feature)
            {
                return (feature.OwningRelationship as IFeatureMembership)?.OwningRelatedElement as IType;
            }

            /// <summary>
            /// Queries whether a lookup with a given reach takes a membership or import of a given visibility into account.
            /// </summary>
            /// <param name="visibility">The visibility.</param>
            /// <param name="reach">The reach.</param>
            /// <returns><c>true</c> when it is taken into account.</returns>
            private static bool IsReachable(VisibilityKind visibility, Reach reach)
            {
                return reach switch
                {
                    Reach.Public => visibility == VisibilityKind.Public,
                    Reach.NonPrivate => visibility != VisibilityKind.Private,
                    _ => true
                };
            }

            /// <summary>
            /// Queries the non-invocation namespace of an expression (KerML §8.2.3.5.2).
            /// </summary>
            /// <param name="expression">The expression.</param>
            /// <returns>The nearest containing namespace that takes no part in an invocation.</returns>
            private static INamespace QueryNonInvocationNamespace(INamespace expression)
            {
                var candidate = QueryContainingNamespace(expression);

                while (candidate != null && IsInvocationPart(candidate))
                {
                    candidate = QueryContainingNamespace(candidate);
                }

                return candidate;
            }

            /// <summary>
            /// Queries whether a namespace is one of those the non-invocation namespace excludes (KerML §8.2.3.5.2).
            /// </summary>
            /// <param name="candidate">The namespace.</param>
            /// <returns><c>true</c> when it is excluded.</returns>
            private static bool IsInvocationPart(INamespace candidate)
            {
                if (candidate is IFeatureReferenceExpression or IInstantiationExpression)
                {
                    return true;
                }

                if (candidate is not IFeature feature)
                {
                    return false;
                }

                return QueryOwningType(feature) switch
                {
                    IInstantiationExpression => true,
                    IFeature { OwningRelationship: IReturnParameterMembership { OwningRelatedElement: IConstructorExpression } } => true,
                    _ => false
                };
            }

            /// <summary>
            /// Resolves a reference, unless it is resolved or being resolved.
            /// </summary>
            /// <param name="reference">The reference.</param>
            /// <returns><c>true</c> when the reference is settled, <c>false</c> when its resolution is under way or waits for one that is.</returns>
            private bool Ensure(PendingReference reference)
            {
                switch (reference.State)
                {
                    case ReferenceState.InProgress or ReferenceState.Deferred:
                        this.deferrals++;
                        return false;
                    case ReferenceState.Resolved or ReferenceState.Failed:
                        return true;
                }

                reference.State = ReferenceState.InProgress;
                var includedRedefinedFeatures = this.includesRedefinedFeatures;
                this.includesRedefinedFeatures = false;

                try
                {
                    RuntimeHelpers.EnsureSufficientExecutionStack();

                    var deferralsBefore = this.deferrals;
                    var target = this.QueryTarget(reference, this.ResolveName(reference));
                    var name = reference.Reference.Name;

                    var isAccepted = this.deferrals == deferralsBefore || this.tolerance switch
                    {
                        Tolerance.Settled => false,
                        Tolerance.Found => target != null,
                        _ => true
                    };

                    if (!isAccepted)
                    {
                        reference.State = ReferenceState.Deferred;
                        return false;
                    }

                    if (target == null)
                    {
                        reference.State = ReferenceState.Failed;
                        Report(reference, $"The name '{name}' cannot be resolved.");
                    }
                    else if (SyntaxElementFactory.TryAssign(reference.Reference.Owner, reference.Reference.Property, target))
                    {
                        reference.State = ReferenceState.Resolved;
                    }
                    else
                    {
                        reference.State = ReferenceState.Failed;
                        Report(reference, $"'{name}' names an element of {target.GetType().Name}, which the property '{reference.Reference.Property}' of {reference.Reference.Owner.GetType().Name} cannot refer to.");
                    }
                }
                finally
                {
                    this.includesRedefinedFeatures = includedRedefinedFeatures;

                    if (reference.State == ReferenceState.InProgress)
                    {
                        reference.State = ReferenceState.Pending;
                    }
                }

                return true;
            }

            /// <summary>
            /// Resolves the references that a relationship holds.
            /// </summary>
            /// <param name="owner">The relationship.</param>
            /// <returns><c>true</c> when all are settled.</returns>
            private bool EnsureOwned(IElement owner)
            {
                if (!this.referencesByOwner.TryGetValue(owner, out var ownerReferences))
                {
                    return true;
                }

                var isSettled = true;

                foreach (var reference in ownerReferences)
                {
                    isSettled &= this.Ensure(reference);
                }

                return isSettled;
            }

            /// <summary>
            /// Queries the element a property is set to once its name is resolved to a membership (KerML §8.2.3.5.1).
            /// </summary>
            /// <param name="reference">The reference.</param>
            /// <param name="membership">The membership the name identifies, or <c>null</c>.</param>
            /// <returns>The element, or <c>null</c> when there is none.</returns>
            private IElement QueryTarget(PendingReference reference, IMembership membership)
            {
                if (membership == null || reference.Reference.Property == ImportedMembership)
                {
                    return membership;
                }

                var element = this.QueryMemberElement(membership);

                if (!reference.Reference.Name.IsConjugated)
                {
                    return element;
                }

                return (element as IPortDefinition)?.OwnedRelationship
                    .OfType<IOwningMembership>()
                    .SelectMany(owningMembership => owningMembership.OwnedRelatedElement.OfType<IConjugatedPortDefinition>())
                    .FirstOrDefault();
            }

            /// <summary>
            /// Queries the member element of a membership, resolving the name that gives it when needed.
            /// </summary>
            /// <param name="membership">The membership.</param>
            /// <returns>The member element, or <c>null</c>.</returns>
            private IElement QueryMemberElement(IMembership membership)
            {
                if (membership is IOwningMembership)
                {
                    return membership.OwnedRelatedElement.FirstOrDefault();
                }

                this.EnsureOwned(membership);

                return membership.MemberElement;
            }

            /// <summary>
            /// Resolves the qualified name of a reference to a membership (KerML §8.2.3.5.1).
            /// </summary>
            /// <param name="reference">The reference.</param>
            /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
            private IMembership ResolveName(PendingReference reference)
            {
                var name = reference.Reference.Name;
                var context = reference.Reference.Owner;

                while (context is IFeatureChaining { OwningRelatedElement: IFeature { OwningRelationship: { } chainOwner } chained } firstChaining
                       && ReferenceEquals(chained.OwnedRelationship.OfType<IFeatureChaining>().FirstOrDefault(), firstChaining))
                {
                    context = chainOwner;
                }

                if (reference.Reference.Property is RedefinedFeature or General
                    && context is IRedefinition { OwningRelatedElement: IFeature owningFeature }
                    && QueryOwningType(owningFeature) is { } owningType)
                {
                    return this.ResolveRedefinedFeature(name, owningType);
                }

                switch (context)
                {
                    case IMembership { OwningRelatedElement: IFeatureChainExpression chainExpression }:
                        return this.ResolveChainedFeature(name, chainExpression, QueryArguments(chainExpression).FirstOrDefault());
                    case IMembership { OwningRelatedElement: IAssignmentActionUsage assignment } referent when IsAssignmentReferent(assignment, referent) && QueryAssignmentTarget(assignment) is { } target:
                        return this.ResolveChainedFeature(name, assignment, target);
                }

                return this.ResolveBasic(name, this.QueryLocalNamespace(context));
            }

            /// <summary>
            /// Asserts that a membership identifies the referent of an assignment action usage, which the notation places
            /// directly after the target parameter.
            /// </summary>
            /// <param name="assignment">The assignment action usage.</param>
            /// <param name="membership">The membership.</param>
            /// <returns><c>true</c> when the membership is the referent membership.</returns>
            private static bool IsAssignmentReferent(IAssignmentActionUsage assignment, IMembership membership)
            {
                var referent = assignment.OwnedRelationship
                    .SkipWhile(relationship => relationship is not IParameterMembership)
                    .Skip(1)
                    .FirstOrDefault();

                return ReferenceEquals(referent, membership);
            }

            /// <summary>
            /// Queries the expression that evaluates to the target of an assignment action usage, which the notation binds to its first parameter.
            /// </summary>
            /// <param name="assignment">The assignment action usage.</param>
            /// <returns>The expression, or <c>null</c> when the target is the occurrence that owns the assignment (SysML §7.17.9).</returns>
            private static IExpression QueryAssignmentTarget(IAssignmentActionUsage assignment)
            {
                return assignment.OwnedRelationship
                    .OfType<IParameterMembership>()
                    .SelectMany(parameterMembership => parameterMembership.OwnedRelatedElement.OfType<IFeature>())
                    .FirstOrDefault()?
                    .OwnedRelationship
                    .OfType<IFeatureValue>()
                    .SelectMany(featureValue => featureValue.OwnedRelatedElement.OfType<IExpression>())
                    .FirstOrDefault();
            }

            /// <summary>
            /// Resolves the name after the dot of a feature chain expression relative to the result parameter of its argument
            /// (KerML §8.2.3.5.2): among the members that parameter inherits from the feature the argument refers to, which it
            /// specializes (KerML checkFeatureReferenceExpressionResultSpecialization), then outward from the argument. The
            /// referent of an assignment is resolved the same way relative to its target expression (SysML §7.17.9).
            /// </summary>
            /// <param name="name">The qualified name.</param>
            /// <param name="owner">The feature chain expression or assignment action usage.</param>
            /// <param name="argument">The expression before the dot, or <c>null</c>.</param>
            /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
            private IMembership ResolveChainedFeature(QualifiedNameSyntax name, INamespace owner, IExpression argument)
            {
                if (argument == null || name.IsGlobal)
                {
                    return this.ResolveBasic(name, QueryContainingNamespace(owner));
                }

                var resultParameter = argument.OwnedRelationship
                    .OfType<IReturnParameterMembership>()
                    .SelectMany(resultMembership => resultMembership.OwnedRelatedElement.OfType<IFeature>())
                    .FirstOrDefault();

                var membership = this.QueryResultSources(argument)
                        .Select(source => this.Lookup(source, name.Segments[0], Reach.NonPrivate))
                        .FirstOrDefault(found => found != null)
                    ?? this.ResolveFull(name.Segments[0], (INamespace)resultParameter ?? argument);

                return this.ResolveQualified(name, membership);
            }

            /// <summary>
            /// Resolves the name of a redefined feature relative to the general types of the owning type (KerML §8.2.3.5.1). The
            /// Kernel Model Libraries (KerML Clause 9) redefine features that this rule does not reach, so a name it leaves without
            /// resolution is looked for among the features that the general types redefine, then from the namespace of the owning type.
            /// </summary>
            /// <param name="name">The qualified name.</param>
            /// <param name="owningType">The type that owns the redefining feature.</param>
            /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
            private IMembership ResolveRedefinedFeature(QualifiedNameSyntax name, IType owningType)
            {
                var deferralsBefore = this.deferrals;
                var generals = this.QueryGeneralTypes(owningType);

                var membership = generals
                    .Select(generalType => this.ResolveBasic(name, generalType))
                    .FirstOrDefault(resolved => resolved != null);

                if (membership != null || (this.deferrals != deferralsBefore && this.tolerance != Tolerance.Final))
                {
                    return membership;
                }

                this.includesRedefinedFeatures = true;

                try
                {
                    membership = generals
                        .Select(generalType => this.ResolveBasic(name, generalType))
                        .FirstOrDefault(resolved => resolved != null);
                }
                finally
                {
                    this.includesRedefinedFeatures = false;
                }

                return membership ?? this.ResolveBasic(name, QueryContainingNamespace(owningType));
            }

            /// <summary>
            /// Carries out the basic name resolution process relative to a local namespace (KerML §8.2.3.5.1).
            /// </summary>
            /// <param name="name">The qualified name.</param>
            /// <param name="localNamespace">The local namespace, or <c>null</c> to start at the global namespace.</param>
            /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
            private IMembership ResolveBasic(QualifiedNameSyntax name, INamespace localNamespace)
            {
                var membership = name.IsGlobal || localNamespace == null
                    ? this.ResolveGlobal(name.Segments[0])
                    : this.ResolveFull(name.Segments[0], localNamespace);

                return this.ResolveQualified(name, membership);
            }

            /// <summary>
            /// Resolves the segments of a qualified name after the first by visible resolution, each in the namespace the one before names (KerML §8.2.3.5.1).
            /// </summary>
            /// <param name="name">The qualified name.</param>
            /// <param name="membership">The resolution of the first segment, or <c>null</c>.</param>
            /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
            private IMembership ResolveQualified(QualifiedNameSyntax name, IMembership membership)
            {
                for (var index = 1; index < name.Segments.Count && membership != null; index++)
                {
                    membership = this.QueryMemberElement(membership) is INamespace qualification
                        ? this.Lookup(qualification, name.Segments[index], Reach.Public)
                        : null;
                }

                return membership;
            }

            /// <summary>
            /// Carries out the full resolution of a simple name: in a namespace, then in those that contain it, then globally (KerML §8.2.3.5.4).
            /// </summary>
            /// <param name="name">The simple name.</param>
            /// <param name="localNamespace">The namespace to start at.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership ResolveFull(string name, INamespace localNamespace)
            {
                for (var current = localNamespace; current != null; current = QueryContainingNamespace(current))
                {
                    if (this.Lookup(current, name, Reach.All) is { } membership)
                    {
                        return membership;
                    }
                }

                return this.ResolveGlobal(name);
            }

            /// <summary>
            /// Resolves a simple name in the global namespace (KerML §8.2.3.5.4).
            /// </summary>
            /// <param name="name">The simple name.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership ResolveGlobal(string name)
            {
                return this.rootMemberships.TryGetValue(name, out var membership) ? membership : this.globalNamespace?.Resolve(name);
            }

            /// <summary>
            /// Queries the local namespace for the names of a context relationship (KerML §8.2.3.5.2).
            /// </summary>
            /// <param name="context">The element that holds the name, a relationship.</param>
            /// <returns>The local namespace, or <c>null</c> when there is none.</returns>
            private INamespace QueryLocalNamespace(IElement context)
            {
                switch (context)
                {
                    case IImport import:
                        return import.OwningRelatedElement as INamespace ?? QueryContainingNamespace(import);
                    case IMembership membership:
                        return membership.OwningRelatedElement switch
                        {
                            IFeatureReferenceExpression referenceExpression => QueryNonInvocationNamespace(referenceExpression),
                            IInstantiationExpression instantiation when membership is not IFeatureMembership => QueryNonInvocationNamespace(instantiation),
                            INamespace owningNamespace => owningNamespace,
                            _ => QueryContainingNamespace(membership)
                        };
                    case IReferenceSubsetting { OwningRelatedElement: IFeature { IsEnd: true } end } when QueryOwningType(end) is IConnector connector:
                        return QueryContainingNamespace(connector);
                    case IFeatureChaining { OwningRelatedElement: IFeature chained } chaining:
                        var chainings = chained.OwnedRelationship.OfType<IFeatureChaining>().ToList();
                        var position = chainings.IndexOf(chaining);

                        if (position > 0)
                        {
                            this.EnsureOwned(chainings[position - 1]);
                            return chainings[position - 1].ChainingFeature;
                        }

                        return chained.OwningRelationship != null ? this.QueryLocalNamespace(chained.OwningRelationship) : QueryContainingNamespace(chained);
                    case IRelationship relationship:
                        return QueryContainingNamespace(relationship.OwningRelatedElement ?? relationship);
                    default:
                        return QueryContainingNamespace(context);
                }
            }

            /// <summary>
            /// Queries the features that the result parameter of an expression specializes without the notation saying so: the
            /// referent of a feature reference or chain (KerML checkFeatureReferenceExpressionResultSpecialization,
            /// checkFeatureChainExpressionResultSpecialization) and, for an index or select expression, what the result of its
            /// first argument specializes (KerML checkIndexExpressionResultSpecialization, checkSelectExpressionResultSpecialization).
            /// </summary>
            /// <param name="expression">The expression.</param>
            /// <returns>The features, none when the result of the expression is given by its own result parameter only.</returns>
            private List<INamespace> QueryResultSources(IExpression expression)
            {
                var sources = new List<INamespace>();

                for (var current = expression; current != null;)
                {
                    switch (current)
                    {
                        case IFeatureReferenceExpression or IFeatureChainExpression:
                            if (this.QueryReferent(current) is { } referent)
                            {
                                sources.Add(referent);
                            }

                            return sources;
                        case IIndexExpression or ISelectExpression:
                            current = QueryArguments(current).FirstOrDefault();
                            break;
                        default:
                            sources.AddRange(QueryOwnedPositionalFeatures(current, false).Take(1));
                            return sources;
                    }
                }

                return sources;
            }

            /// <summary>
            /// Queries the argument expressions of an expression in the order of the text.
            /// </summary>
            /// <param name="expression">The expression.</param>
            /// <returns>The values of its owned parameters.</returns>
            private static IEnumerable<IExpression> QueryArguments(IExpression expression)
            {
                return expression.OwnedRelationship
                    .OfType<IFeatureMembership>()
                    .SelectMany(parameterMembership => parameterMembership.OwnedRelatedElement.OfType<IFeature>())
                    .SelectMany(parameter => parameter.OwnedRelationship.OfType<IFeatureValue>())
                    .SelectMany(featureValue => featureValue.OwnedRelatedElement.OfType<IExpression>());
            }

            /// <summary>
            /// Queries the feature that an expression referring to a feature, or chaining to one, results in.
            /// </summary>
            /// <param name="expression">The feature reference expression or feature chain expression.</param>
            /// <returns>The feature, or <c>null</c> when its name has no resolution.</returns>
            private INamespace QueryReferent(IExpression expression)
            {
                var referentMembership = expression.OwnedRelationship
                    .OfType<IMembership>()
                    .LastOrDefault(membership => membership is not IFeatureMembership);

                var referent = referentMembership == null ? null : this.QueryMemberElement(referentMembership) as IFeature;
                var lastChaining = referent?.OwnedRelationship.OfType<IFeatureChaining>().LastOrDefault();

                if (lastChaining == null)
                {
                    return referent;
                }

                this.EnsureOwned(lastChaining);

                return lastChaining.ChainingFeature;
            }

            /// <summary>
            /// Looks a simple name up among the memberships of a namespace: owned, inherited, then imported (KerML §8.2.3.5.3).
            /// </summary>
            /// <param name="scope">The namespace.</param>
            /// <param name="name">The simple name.</param>
            /// <param name="reach">The memberships taken into account.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership Lookup(INamespace scope, string name, Reach reach)
            {
                var key = (scope, name, reach);
                var visitKey = (scope, name, reach, this.includesRedefinedFeatures);

                if (this.includesRedefinedFeatures)
                {
                    this.deferrals++;
                }
                else if (this.lookups.TryGetValue(key, out var known))
                {
                    return known;
                }

                if (this.visitedLookups.TryGetValue(visitKey, out var visited))
                {
                    this.deferrals++;
                    return visited;
                }

                if (!this.activeLookups.Add(key))
                {
                    this.deferrals++;
                    return null;
                }

                var deferralsBefore = this.deferrals;
                IMembership membership;
                this.lookupDepth++;

                try
                {
                    RuntimeHelpers.EnsureSufficientExecutionStack();

                    membership = this.LookupOwned(scope, name, reach) ?? this.LookupInherited(scope, name, reach) ?? this.LookupImported(scope, name, reach);
                }
                finally
                {
                    this.activeLookups.Remove(key);
                    this.lookupDepth--;
                }

                if (this.deferrals == deferralsBefore && !this.includesRedefinedFeatures)
                {
                    this.lookups[key] = membership;
                }
                else if (this.lookupDepth != 0)
                {
                    this.visitedLookups[visitKey] = membership;
                }

                if (this.lookupDepth == 0)
                {
                    this.visitedLookups.Clear();
                }

                return membership;
            }

            /// <summary>
            /// Looks a simple name up among the owned memberships of a namespace.
            /// </summary>
            /// <param name="scope">The namespace.</param>
            /// <param name="name">The simple name.</param>
            /// <param name="reach">The memberships taken into account.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership LookupOwned(INamespace scope, string name, Reach reach)
            {
                var names = this.QueryOwnedNames(scope);

                if (!names.TryGetValue(name, out var membership) && this.unnamedMembers[scope].Count != 0)
                {
                    this.NameUnnamedMembers(scope, names);
                    names.TryGetValue(name, out membership);
                }

                return membership != null && IsReachable(membership.Visibility, reach) ? membership : null;
            }

            /// <summary>
            /// Queries the owned memberships of a namespace by the declared names of their members.
            /// </summary>
            /// <param name="scope">The namespace.</param>
            /// <returns>The memberships by name and short name; of two with one name, the first.</returns>
            private Dictionary<string, IMembership> QueryOwnedNames(INamespace scope)
            {
                if (this.ownedNames.TryGetValue(scope, out var names))
                {
                    return names;
                }

                names = new Dictionary<string, IMembership>(StringComparer.Ordinal);
                var unnamed = new List<IOwningMembership>();

                foreach (var membership in scope.OwnedRelationship.OfType<IMembership>())
                {
                    var member = membership is IOwningMembership ? membership.OwnedRelatedElement.FirstOrDefault() : null;
                    var name = member == null ? membership.MemberName : member.DeclaredName;
                    var shortName = member == null ? membership.MemberShortName : member.DeclaredShortName;

                    if (name != null)
                    {
                        names.TryAdd(name, membership);
                    }

                    if (shortName != null)
                    {
                        names.TryAdd(shortName, membership);
                    }

                    if (name == null && shortName == null && membership is IOwningMembership owningMembership && member is IFeature or IConjugatedPortDefinition)
                    {
                        unnamed.Add(owningMembership);
                    }
                }

                this.ownedNames[scope] = names;
                this.unnamedMembers[scope] = unnamed;

                return names;
            }

            /// <summary>
            /// Adds the members without a declared name under the name they derive, once the names that give it are settled.
            /// </summary>
            /// <param name="scope">The namespace.</param>
            /// <param name="names">The owned memberships of the namespace by name.</param>
            private void NameUnnamedMembers(INamespace scope, Dictionary<string, IMembership> names)
            {
                var unnamed = this.unnamedMembers[scope];
                var unsettled = new List<IOwningMembership>();

                foreach (var membership in unnamed)
                {
                    var member = membership.OwnedRelatedElement[0];
                    var isSettled = true;
                    var deferralsBefore = this.deferrals;

                    foreach (var specialization in member.OwnedRelationship.OfType<ISpecialization>().Where(specialization => specialization is IRedefinition or IReferenceSubsetting))
                    {
                        isSettled &= this.EnsureOwned(specialization);

                        var chainings = specialization.OwnedRelatedElement
                            .OfType<IFeature>()
                            .SelectMany(chain => chain.OwnedRelationship.OfType<IFeatureChaining>());

                        foreach (var chaining in chainings)
                        {
                            isSettled &= this.EnsureOwned(chaining);
                        }
                    }

                    if (!isSettled || this.deferrals != deferralsBefore)
                    {
                        unsettled.Add(membership);
                        continue;
                    }

                    var effectiveName = member.name
                        ?? (member is IFeature unnamedFeature && !member.OwnedRelationship.OfType<IRedefinition>().Any() ? this.QueryImpliedName(unnamedFeature, [unnamedFeature]) : null);

                    if (this.deferrals != deferralsBefore)
                    {
                        unsettled.Add(membership);
                        continue;
                    }

                    if (effectiveName != null)
                    {
                        names.TryAdd(effectiveName, membership);
                    }

                    if (member.shortName is { } effectiveShortName)
                    {
                        names.TryAdd(effectiveShortName, membership);
                    }
                }

                this.unnamedMembers[scope] = unsettled;
            }

            /// <summary>
            /// Looks a simple name up among the memberships a type inherits, with the redefined features removed
            /// as the operation Type::removeRedefinedFeatures of the KerML abstract syntax does.
            /// </summary>
            /// <param name="scope">The namespace.</param>
            /// <param name="name">The simple name.</param>
            /// <param name="reach">The memberships taken into account.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership LookupInherited(INamespace scope, string name, Reach reach)
            {
                if (scope is not IType type)
                {
                    return null;
                }

                var inheritedReach = reach == Reach.Public ? Reach.Public : Reach.NonPrivate;

                var candidates = this.QueryGeneralTypes(type)
                    .Select(generalType => this.Lookup(generalType, name, inheritedReach))
                    .Where(membership => membership != null)
                    .Distinct()
                    .Select(membership => (Membership: membership, Redefined: this.QueryAllRedefinedFeatures(this.QueryMemberElement(membership))))
                    .ToList();

                if (candidates.Count == 0)
                {
                    return null;
                }

                if (!this.includesRedefinedFeatures)
                {
                    var redefinedByOwnedFeatures = this.QueryRedefinedFeatures(type);
                    var redefinedByInheritedFeatures = this.QueryInheritedRedefinedFeatures(type);

                    candidates.RemoveAll(candidate => candidate.Redefined.Count != 0
                        && (candidate.Redefined.Any(redefinedByOwnedFeatures.Contains) || redefinedByInheritedFeatures.Contains(candidate.Redefined[0])));
                }

                return candidates
                    .Where(candidate => candidate.Redefined.Count == 0 || !candidates.Any(other => other.Redefined.Skip(1).Contains(candidate.Redefined[0])))
                    .Select(candidate => candidate.Membership)
                    .FirstOrDefault();
            }

            /// <summary>
            /// Queries the features that a feature a type inherits redefines, which the type does not inherit
            /// (Type::removeRedefinedFeatures, first condition).
            /// </summary>
            /// <param name="type">The type.</param>
            /// <returns>The features redefined by the non-private owned features of the types the type specializes, directly or not.</returns>
            private HashSet<IFeature> QueryInheritedRedefinedFeatures(IType type)
            {
                if (this.inheritedRedefinedFeatures.TryGetValue(type, out var known))
                {
                    return known;
                }

                var redefined = new HashSet<IFeature>();
                var deferralsBefore = this.deferrals;
                var visited = new HashSet<IType> { type };
                var pending = new Stack<IType>(this.QueryGeneralTypes(type));

                while (pending.Count > 0)
                {
                    var general = pending.Pop();

                    if (!visited.Add(general))
                    {
                        continue;
                    }

                    if (this.inheritedRedefinedFeatures.TryGetValue(general, out var knownOfGeneral))
                    {
                        redefined.UnionWith(knownOfGeneral);
                    }
                    else
                    {
                        foreach (var ancestor in this.QueryGeneralTypes(general))
                        {
                            pending.Push(ancestor);
                        }
                    }

                    var inheritableFeatures = general.OwnedRelationship
                        .OfType<IFeatureMembership>()
                        .Where(featureMembership => featureMembership.Visibility != VisibilityKind.Private)
                        .SelectMany(featureMembership => featureMembership.OwnedRelatedElement.OfType<IFeature>());

                    foreach (var feature in inheritableFeatures)
                    {
                        redefined.UnionWith(this.QueryAllRedefinedFeatures(feature).Skip(1));
                    }
                }

                if (this.deferrals == deferralsBefore)
                {
                    this.inheritedRedefinedFeatures[type] = redefined;
                }

                return redefined;
            }

            /// <summary>
            /// Queries a feature together with the features it redefines, directly or through another redefinition.
            /// </summary>
            /// <param name="element">The element.</param>
            /// <returns>The feature first, then the features it redefines; empty when the element is not a feature.</returns>
            private List<IFeature> QueryAllRedefinedFeatures(IElement element)
            {
                var redefined = new List<IFeature>();

                if (element is not IFeature feature)
                {
                    return redefined;
                }

                redefined.Add(feature);

                for (var index = 0; index < redefined.Count; index++)
                {
                    redefined.AddRange(this.QueryDirectlyRedefinedFeatures(redefined[index]).Where(redefinedFeature => !redefined.Contains(redefinedFeature)).ToList());
                }

                return redefined;
            }

            /// <summary>
            /// Queries the features a feature redefines directly: those of its owned redefinitions, or without any those it
            /// redefines without the notation saying so.
            /// </summary>
            /// <param name="feature">The feature.</param>
            /// <returns>The redefined features, without duplicates.</returns>
            private List<IFeature> QueryDirectlyRedefinedFeatures(IFeature feature)
            {
                var redefinitions = feature.OwnedRelationship.OfType<IRedefinition>().ToList();

                if (redefinitions.Count == 0)
                {
                    return this.QueryImpliedRedefinedFeatures(feature);
                }

                foreach (var redefinition in redefinitions)
                {
                    this.EnsureOwned(redefinition);
                }

                return [..redefinitions.Select(redefinition => redefinition.RedefinedFeature).Where(redefinedFeature => redefinedFeature != null).Distinct()];
            }

            /// <summary>
            /// Queries the types a type inherits from: the general types of its owned specializations, the original type of its
            /// conjugation, the last feature of its chain, then the general types of its implied specializations.
            /// </summary>
            /// <param name="type">The type.</param>
            /// <returns>The general types.</returns>
            private List<IType> QueryGeneralTypes(IType type)
            {
                if (this.generalTypes.TryGetValue(type, out var known))
                {
                    return known;
                }

                var generals = new List<IType>();
                var isSettled = true;
                var deferralsBefore = this.deferrals;

                foreach (var relationship in type.OwnedRelationship)
                {
                    switch (relationship)
                    {
                        case ISpecialization specialization:
                            isSettled &= this.EnsureOwned(specialization);
                            generals.Add(specialization.General);
                            break;
                        case IConjugation conjugation:
                            isSettled &= this.EnsureOwned(conjugation);
                            generals.Add(conjugation.OriginalType);
                            break;
                    }
                }

                if (type.OwnedRelationship.OfType<IFeatureChaining>().LastOrDefault() is { } lastChaining)
                {
                    isSettled &= this.EnsureOwned(lastChaining);
                    generals.Add(lastChaining.ChainingFeature);
                }

                if (this.QueryInstantiatedType(type) is { } instantiatedType)
                {
                    generals.Add(instantiatedType);
                }

                if (type is IFeature ownedFeature && !type.OwnedRelationship.OfType<IRedefinition>().Any())
                {
                    generals.AddRange(this.QueryImpliedRedefinedFeatures(ownedFeature));
                }

                if (this.impliedRelationshipProvider != null)
                {
                    generals.AddRange(this.impliedRelationshipProvider.GetImpliedSpecializations(type).Select(specialization => specialization.General));
                }

                generals = [..generals.Where(general => general != null && !ReferenceEquals(general, type)).Distinct()];

                if (isSettled && this.deferrals == deferralsBefore)
                {
                    this.generalTypes[type] = generals;
                }

                return generals;
            }

            /// <summary>
            /// Queries the features that a feature redefines without the notation saying so: an end feature the end at the same
            /// position of each general type of its owning type (KerML checkFeatureEndRedefinition), and a result parameter the
            /// result parameter of each (KerML checkFeatureResultRedefinition).
            /// </summary>
            /// <param name="feature">The feature.</param>
            /// <returns>The redefined features.</returns>
            private List<IFeature> QueryImpliedRedefinedFeatures(IFeature feature)
            {
                if (QueryOwningType(feature) is not { } owningType || !(feature.IsEnd || feature.OwningRelationship is IReturnParameterMembership))
                {
                    return [];
                }

                if (this.impliedRedefinedFeatures.TryGetValue(feature, out var known))
                {
                    return known;
                }

                if (!this.activeImpliedRedefinitions.Add(feature))
                {
                    this.deferrals++;
                    return [];
                }

                var deferralsBefore = this.deferrals;
                var position = feature.IsEnd ? QueryOwnedPositionalFeatures(owningType, true).IndexOf(feature) : 0;
                var isSettled = true;
                var redefined = new List<IFeature>();

                try
                {
                    var generals = this.QueryGeneralTypes(owningType);
                    isSettled = this.generalTypes.ContainsKey(owningType);

                    foreach (var general in generals)
                    {
                        var candidates = this.QueryPositionalFeatures(general, feature.IsEnd, [owningType], ref isSettled);

                        if (position < candidates.Count && !ReferenceEquals(candidates[position], feature) && !redefined.Contains(candidates[position]))
                        {
                            redefined.Add(candidates[position]);
                        }
                    }
                }
                finally
                {
                    this.activeImpliedRedefinitions.Remove(feature);
                }

                if (isSettled && this.deferrals == deferralsBefore)
                {
                    this.impliedRedefinedFeatures[feature] = redefined;
                }

                return redefined;
            }

            /// <summary>
            /// Queries the end features of a type, or its result parameters, by position: the owned ones, then those of its
            /// general types that no owned one redefines (KerML checkFeatureEndRedefinition positions against Type::endFeature).
            /// </summary>
            /// <param name="type">The type.</param>
            /// <param name="isEnd">Whether the end features are asked for.</param>
            /// <param name="visited">The types already walked.</param>
            /// <param name="isSettled">Cleared when the general types of a walked type are not final.</param>
            /// <returns>The features.</returns>
            private List<IFeature> QueryPositionalFeatures(IType type, bool isEnd, HashSet<IType> visited, ref bool isSettled)
            {
                var owned = QueryOwnedPositionalFeatures(type, isEnd);

                if (!visited.Add(type))
                {
                    return owned;
                }

                var generals = this.QueryGeneralTypes(type);
                isSettled &= this.generalTypes.ContainsKey(type);

                var redefinedByOwned = new HashSet<IFeature>();

                foreach (var redefinition in owned.SelectMany(ownedFeature => ownedFeature.OwnedRelationship.OfType<IRedefinition>()))
                {
                    isSettled &= this.EnsureOwned(redefinition);

                    if (redefinition.RedefinedFeature is { } redefinedFeature)
                    {
                        redefinedByOwned.Add(redefinedFeature);
                    }
                }

                var features = new List<IFeature>(owned);

                foreach (var general in generals)
                {
                    var inherited = this.QueryPositionalFeatures(general, isEnd, visited, ref isSettled);

                    for (var position = 0; position < inherited.Count; position++)
                    {
                        var isRedefinedByPosition = position < owned.Count && owned[position].OwnedRelationship.OfType<IRedefinition>().FirstOrDefault() == null;

                        if (!isRedefinedByPosition && !redefinedByOwned.Contains(inherited[position]) && !features.Contains(inherited[position]))
                        {
                            features.Add(inherited[position]);
                        }
                    }
                }

                return features;
            }

            /// <summary>
            /// Queries the owned end features of a type, or its owned result parameters, in the order of the text.
            /// </summary>
            /// <param name="type">The type.</param>
            /// <param name="isEnd">Whether the end features are asked for.</param>
            /// <returns>The features.</returns>
            private static List<IFeature> QueryOwnedPositionalFeatures(IType type, bool isEnd)
            {
                return
                [
                    ..type.OwnedRelationship
                        .OfType<IFeatureMembership>()
                        .Where(featureMembership => isEnd || featureMembership is IReturnParameterMembership)
                        .SelectMany(featureMembership => featureMembership.OwnedRelatedElement.OfType<IFeature>())
                        .Where(feature => feature.IsEnd == isEnd)
                ];
            }

            /// <summary>
            /// Queries the name a feature without one takes from the feature it redefines without the notation saying so.
            /// </summary>
            /// <param name="feature">The feature.</param>
            /// <param name="visited">The features already asked.</param>
            /// <returns>The name, or <c>null</c>.</returns>
            private string QueryImpliedName(IFeature feature, HashSet<IFeature> visited)
            {
                foreach (var redefined in this.QueryImpliedRedefinedFeatures(feature).Where(visited.Add))
                {
                    if (redefined.DeclaredName is { } declaredName)
                    {
                        return declaredName;
                    }

                    var redefinitions = redefined.OwnedRelationship.OfType<IRedefinition>().ToList();

                    if (redefinitions.Count == 0)
                    {
                        if (this.QueryImpliedName(redefined, visited) is { } impliedName)
                        {
                            return impliedName;
                        }

                        continue;
                    }

                    var isSettled = true;

                    foreach (var redefinition in redefinitions)
                    {
                        isSettled &= this.EnsureOwned(redefinition);
                    }

                    if (isSettled && redefined.name is { } name)
                    {
                        return name;
                    }
                }

                return null;
            }

            /// <summary>
            /// Queries the instantiated type whose features the arguments of an invocation expression redefine, which the result
            /// of a constructor expression specializes (KerML checkConstructorExpressionResultSpecialization).
            /// </summary>
            /// <param name="type">The type.</param>
            /// <returns>The instantiated type, or <c>null</c> when the type is neither or the name of the type has no resolution.</returns>
            private IType QueryInstantiatedType(IType type)
            {
                var instantiation = type switch
                {
                    IInvocationExpression invocation => invocation,
                    IFeature { OwningRelationship: IReturnParameterMembership { OwningRelatedElement: IConstructorExpression constructor } } => constructor,
                    _ => (IInstantiationExpression)null
                };

                var typeMembership = instantiation?.OwnedRelationship
                    .OfType<IMembership>()
                    .FirstOrDefault(membership => membership is not IFeatureMembership);

                return typeMembership == null ? null : this.QueryMemberElement(typeMembership) as IType;
            }

            /// <summary>
            /// Queries the features that the owned features of a type redefine directly.
            /// </summary>
            /// <param name="type">The type.</param>
            /// <returns>The redefined features.</returns>
            private HashSet<IFeature> QueryRedefinedFeatures(IType type)
            {
                if (this.redefinedFeatures.TryGetValue(type, out var known))
                {
                    return known;
                }

                var deferralsBefore = this.deferrals;

                var redefined = type.OwnedRelationship
                    .OfType<IFeatureMembership>()
                    .SelectMany(featureMembership => featureMembership.OwnedRelatedElement.OfType<IFeature>())
                    .SelectMany(this.QueryDirectlyRedefinedFeatures)
                    .ToHashSet();

                if (this.deferrals == deferralsBefore)
                {
                    this.redefinedFeatures[type] = redefined;
                }

                return redefined;
            }

            /// <summary>
            /// Looks a simple name up among the memberships that the imports of a namespace bring in.
            /// </summary>
            /// <param name="scope">The namespace.</param>
            /// <param name="name">The simple name.</param>
            /// <param name="reach">The imports taken into account, by their visibility.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership LookupImported(INamespace scope, string name, Reach reach)
            {
                foreach (var import in scope.OwnedRelationship.OfType<IImport>().Where(import => IsReachable(import.Visibility, reach)))
                {
                    if (!this.EnsureOwned(import))
                    {
                        continue;
                    }

                    var membership = import switch
                    {
                        IMembershipImport { ImportedMembership: { } imported } membershipImport => this.LookupImportedMembership(membershipImport, imported, name),
                        INamespaceImport { ImportedNamespace: { } imported } namespaceImport => this.LookupImportedNamespace(imported, name, namespaceImport.IsImportAll ? Reach.All : Reach.Public, namespaceImport.IsRecursive, []),
                        _ => null
                    };

                    if (membership != null)
                    {
                        return membership;
                    }
                }

                return null;
            }

            /// <summary>
            /// Looks a simple name up in what a membership import brings in: the membership, and for a recursive import the memberships of its member namespace.
            /// </summary>
            /// <param name="import">The import.</param>
            /// <param name="imported">The imported membership.</param>
            /// <param name="name">The simple name.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership LookupImportedMembership(IMembershipImport import, IMembership imported, string name)
            {
                var member = this.QueryMemberElement(imported);
                var isOwned = imported is IOwningMembership;

                if ((isOwned ? member?.name : imported.MemberName) == name || (isOwned ? member?.shortName : imported.MemberShortName) == name)
                {
                    return imported;
                }

                return import.IsRecursive && member is INamespace memberNamespace
                    ? this.LookupImportedNamespace(memberNamespace, name, import.IsImportAll ? Reach.All : Reach.Public, true, [])
                    : null;
            }

            /// <summary>
            /// Looks a simple name up among the memberships of an imported namespace and, for a recursive import, of its member namespaces.
            /// </summary>
            /// <param name="imported">The imported namespace.</param>
            /// <param name="name">The simple name.</param>
            /// <param name="reach">The memberships taken into account.</param>
            /// <param name="isRecursive">Whether the member namespaces are imported as well.</param>
            /// <param name="visited">The namespaces already looked in.</param>
            /// <returns>The membership, or <c>null</c>.</returns>
            private IMembership LookupImportedNamespace(INamespace imported, string name, Reach reach, bool isRecursive, HashSet<INamespace> visited)
            {
                var pending = new Stack<INamespace>();
                pending.Push(imported);

                while (pending.Count > 0)
                {
                    var current = pending.Pop();

                    if (!visited.Add(current))
                    {
                        continue;
                    }

                    if (this.Lookup(current, name, reach) is { } membership)
                    {
                        return membership;
                    }

                    if (!isRecursive)
                    {
                        continue;
                    }

                    var memberNamespaces = current.OwnedRelationship
                        .OfType<IOwningMembership>()
                        .Where(owningMembership => IsReachable(owningMembership.Visibility, reach))
                        .SelectMany(owningMembership => owningMembership.OwnedRelatedElement.OfType<INamespace>())
                        .Reverse();

                    foreach (var memberNamespace in memberNamespaces)
                    {
                        pending.Push(memberNamespace);
                    }
                }

                return null;
            }
        }
    }
}
