// -------------------------------------------------------------------------------------------------
// <copyright file="QualifiedNameResolution.cs" company="Starion Group S.A.">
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
    using System.Runtime.CompilerServices;
    using System.Threading;

    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Connectors;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Actions;
    using SysML2.NET.Core.POCO.Systems.Constraints;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Core.POCO.Systems.Requirements;
    using SysML2.NET.Core.POCO.Systems.States;
    using SysML2.NET.Core.POCO.Systems.UseCases;
    using SysML2.NET.Core.POCO.Systems.Views;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Core.Systems.States;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;

    /// <summary>
    /// One run of the name resolution process of KerML §8.2.3.5 over the qualified names of a set of models, whether these are
    /// read from a text or chosen for one.
    /// </summary>
    internal abstract class QualifiedNameResolution
    {
        /// <summary>
        /// The property of a membership import, which holds the resolved membership itself (KerML §8.2.3.5.1).
        /// </summary>
        internal const string ImportedMembership = "importedMembership";

        /// <summary>
        /// The property of a redefinition that is resolved in the general types of the owning type (KerML §8.2.3.5.1).
        /// </summary>
        internal const string RedefinedFeature = "redefinedFeature";

        /// <summary>
        /// The property through which the KerML notation gives the redefined feature of a redefinition (KerML §8.2.4.3.4).
        /// </summary>
        private const string General = "general";

        /// <summary>
        /// The number of times the imports that leaned on each other are resolved again before their targets are kept.
        /// </summary>
        private const int MaximumProvisionalPasses = 8;

        /// <summary>
        /// The memberships of the other available root namespaces, or <c>null</c>.
        /// </summary>
        private readonly IGlobalNamespace globalNamespace;

        /// <summary>
        /// The provider of implied specializations, or <c>null</c>.
        /// </summary>
        private readonly IImpliedRelationshipProvider impliedRelationshipProvider;

        /// <summary>
        /// The token that cancels the resolution.
        /// </summary>
        private readonly CancellationToken cancellationToken;

        /// <summary>
        /// The results derived so far from the answers of names.
        /// </summary>
        private DerivedResults results = new();

        /// <summary>
        /// The results derived so far in a finished model for names that are read strictly.
        /// </summary>
        private DerivedResults strictResults = new();

        /// <summary>
        /// The invocations whose result types are being derived, which guards against a value that invokes its own feature.
        /// </summary>
        private readonly HashSet<IExpression> activeResults = [];

        /// <summary>
        /// Whether the names are answered again in the finished model.
        /// </summary>
        private bool isAnsweringAgain;

        /// <summary>
        /// The features whose implied redefinitions are being derived, which guards against specialization cycles.
        /// </summary>
        private readonly HashSet<IFeature> activeImpliedRedefinitions = [];

        /// <summary>
        /// The lookups under way, which a lookup must not enter again.
        /// </summary>
        private readonly HashSet<(INamespace Namespace, string Name, Reach Reach, PendingReference NamingFor)> activeLookups = [];

        /// <summary>
        /// The results of the lookups that the outermost lookup under way already made and could not complete, which it does
        /// not make again (KerML §8.2.3.5.1: a namespace already visited is not processed again).
        /// </summary>
        private readonly Dictionary<(INamespace Namespace, string Name, Reach Reach, PendingReference NamingFor, bool IncludesRedefinedFeatures), (IMembership Membership, PendingReference ExactFor)> visitedLookups = [];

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
        /// The number of references whose resolution is under way, one inside the other.
        /// </summary>
        private int resolutionDepth;

        /// <summary>
        /// The imports resolved while a name they leaned on had no answer, which are resolved once more when no resolution is under way.
        /// </summary>
        private readonly List<PendingReference> provisionalImports = [];

        /// <summary>
        /// The references that took an answer, or none, while a name they leaned on had no answer yet.
        /// </summary>
        private readonly List<PendingReference> provisionalReferences = [];

        /// <summary>
        /// Whether a lookup keeps the inherited features that a type redefines, which no completed lookup does.
        /// </summary>
        private bool includesRedefinedFeatures;

        /// <summary>
        /// The results that are accepted although they leaned on a name or lookup that had no answer yet.
        /// </summary>
        private Tolerance tolerance;

        /// <summary>
        /// The deferrals that left out what depends on the reference being resolved, which is exact for that reference and
        /// for no other (KerML §8.2.3.5.1: a name already pending resolution is not resolved again).
        /// </summary>
        private int exactDeferrals;

        /// <summary>
        /// The references being resolved, the innermost last.
        /// </summary>
        private readonly Stack<PendingReference> resolving = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="QualifiedNameResolution" /> class.
        /// </summary>
        /// <param name="globalNamespace">The memberships of the other available root namespaces, or <c>null</c>.</param>
        /// <param name="impliedRelationshipProvider">The provider of implied specializations, or <c>null</c>.</param>
        /// <param name="isChoosing">Whether names are resolved one by one while the names of a finished model are chosen.</param>
        /// <param name="cancellationToken">The token that cancels the resolution.</param>
        protected QualifiedNameResolution(IGlobalNamespace globalNamespace, IImpliedRelationshipProvider impliedRelationshipProvider, bool isChoosing, CancellationToken cancellationToken)
        {
            this.globalNamespace = globalNamespace;
            this.impliedRelationshipProvider = impliedRelationshipProvider;
            this.IsChoosing = isChoosing;
            this.isAnsweringAgain = isChoosing;
            this.tolerance = isChoosing ? Tolerance.Final : Tolerance.Settled;
            this.cancellationToken = cancellationToken;
        }

        /// <summary>
        /// Gets the reference being resolved, or <c>null</c> when none is.
        /// </summary>
        protected PendingReference CurrentReference => this.resolving.TryPeek(out var reference) ? reference : null;

        /// <summary>
        /// Gets a value indicating whether names are resolved one by one while the names of a finished model are chosen.
        /// </summary>
        protected bool IsChoosing { get; }

        /// <summary>
        /// Gets the references by the relationship that holds them.
        /// </summary>
        protected Dictionary<IElement, List<PendingReference>> ReferencesByOwner { get; } = [];

        /// <summary>
        /// Queries a type together with every type it specializes, directly or not, by a stated or an implied specialization.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The types, without those at the end of a chain that is too long.</returns>
        public HashSet<IType> QueryAllGeneralTypes(IType type)
        {
            var visited = new HashSet<IType>();
            var pending = new Stack<IType>([type]);

            while (pending.Count > 0)
            {
                var general = pending.Pop();

                if (general == null || !visited.Add(general))
                {
                    continue;
                }

                try
                {
                    foreach (var ancestor in this.QueryGeneralTypes(general))
                    {
                        pending.Push(ancestor);
                    }
                }
                catch (InsufficientExecutionStackException)
                {
                    break;
                }
            }

            return visited;
        }

        /// <summary>
        /// Forgets what was derived from the answers of names, so that it is derived again from the answers they have.
        /// </summary>
        public void ForgetDerivedResults()
        {
            this.results = new DerivedResults();
            this.strictResults = new DerivedResults();
        }

        /// <summary>
        /// Queries the names a feature without any takes from the feature it redefines by its position.
        /// </summary>
        /// <param name="feature">The feature.</param>
        /// <returns>The name and the short name, each of which may be <c>null</c>, as both are at the end of a chain that is too long.</returns>
        public (string Name, string ShortName) TryQueryImpliedNames(IFeature feature)
        {
            try
            {
                return this.QueryImpliedNames(feature, [feature]);
            }
            catch (InsufficientExecutionStackException)
            {
                return default;
            }
        }

        /// <summary>
        /// Queries what a relationship refers to while names are being resolved.
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <param name="held">The element its property holds.</param>
        /// <returns>The element, or <c>null</c> when it cannot be relied on.</returns>
        protected abstract IElement QueryReferredElement(IElement owner, IElement held);

        /// <summary>
        /// Sets a property to the element that a name is resolved to, or queries whether that is possible where the model is left as it is.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="target">The element, or <c>null</c>.</param>
        /// <returns><c>true</c> when the property can hold the element.</returns>
        protected abstract bool TryAssign(PendingReference reference, string property, IElement target);

        /// <summary>
        /// Finds the type of the models that stands for the general type of an implied specialization.
        /// </summary>
        /// <param name="type">The general type.</param>
        /// <returns>The type, which is the given one unless the models hold another copy of it.</returns>
        protected virtual IType FindType(IType type)
        {
            return type;
        }

        /// <summary>
        /// Queries the names that relationships hold.
        /// </summary>
        /// <param name="owners">The relationships.</param>
        /// <returns>The names, in the order of the relationships.</returns>
        protected virtual List<QualifiedNameSyntax> QueryWrittenNames(IEnumerable<IElement> owners)
        {
            return this.QueryReferences(owners).Select(reference => reference.Name).ToList();
        }

        /// <summary>
        /// Records that the global namespace is asked for a name, which by default is not kept.
        /// </summary>
        /// <param name="name">The simple name.</param>
        protected virtual void RecordGlobalName(string name)
        {
        }

        /// <summary>
        /// Records that the resolution looked into the root namespace of an element, which by default is not kept.
        /// </summary>
        /// <param name="element">The element, or <c>null</c>.</param>
        protected virtual void RecordUse(IElement element)
        {
        }

        /// <summary>
        /// Makes the public members of root namespaces visible in the global namespace.
        /// </summary>
        /// <param name="roots">The root namespaces.</param>
        protected void AddRootMemberships(IEnumerable<INamespace> roots)
        {
            foreach (var named in roots.SelectMany(this.QueryOwnedNames).Where(named => named.Value.Visibility == VisibilityKind.Public))
            {
                this.rootMemberships.TryAdd(named.Key, named.Value);
            }
        }

        /// <summary>
        /// Looks a simple name up among the memberships of a namespace: owned, inherited, then imported (KerML §8.2.3.5.3).
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="name">The simple name.</param>
        /// <param name="reach">The memberships taken into account.</param>
        /// <returns>The membership, or <c>null</c>.</returns>
        protected IMembership Lookup(INamespace scope, string name, Reach reach)
        {
            this.RecordUse(scope);
            var membership = this.LookupUnrecorded(scope, name, reach);
            this.RecordUse(membership);

            return membership;
        }

        /// <summary>
        /// Looks a simple name up among the owned memberships of a namespace.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="name">The simple name.</param>
        /// <param name="reach">The memberships taken into account.</param>
        /// <returns>The membership, or <c>null</c>.</returns>
        protected IMembership LookupOwned(INamespace scope, string name, Reach reach)
        {
            var names = this.QueryOwnedNames(scope);

            if (this.IsNamingLookup(scope, name))
            {
                this.deferrals++;
                this.exactDeferrals++;

                var found = names.TryGetValue(name, out var declared) && !IsUnnamedMember(declared) ? declared : this.QueryIndependentMember(scope, name);

                return found != null && IsReachable(found.Visibility, reach) ? found : null;
            }

            if ((!names.TryGetValue(name, out var membership) || IsUnnamedMember(membership)) && this.results.UnnamedMembers[scope].Count != 0)
            {
                this.NameUnnamedMembers(scope, names, name);
                names.TryGetValue(name, out membership);
            }

            if (this.IsNamedThroughCurrent(membership))
            {
                this.deferrals++;
                this.exactDeferrals++;
                names.Remove(name);
                this.results.UnnamedMembers[scope] = scope.OwnedRelationship.OfType<IOwningMembership>()
                    .Where(candidate => IsUnnamedMember(candidate) && candidate.OwnedRelatedElement[0] is IFeature or IConjugatedPortDefinition)
                    .ToList();

                this.NameUnnamedMembers(scope, names, name);

                if (!names.TryGetValue(name, out membership) || this.IsNamedThroughCurrent(membership))
                {
                    return null;
                }
            }

            return membership != null && IsReachable(membership.Visibility, reach) ? membership : null;
        }

        /// <summary>
        /// Queries the member element of a membership, resolving the name that gives it when needed.
        /// </summary>
        /// <param name="membership">The membership.</param>
        /// <returns>The member element, or <c>null</c>.</returns>
        protected IElement QueryMemberElement(IMembership membership)
        {
            if (membership is IOwningMembership)
            {
                return membership.OwnedRelatedElement.FirstOrDefault();
            }

            this.EnsureOwned(membership);

            return this.QueryAnswer(membership, membership.MemberElement);
        }

        /// <summary>
        /// Resolves a name in a model whose references all have an answer, without what leans on the answer of that name.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="fallback">What is returned when the name depends on a chain of names that is too long.</param>
        /// <returns>The element, or <c>null</c> when the name has no resolution.</returns>
        protected IElement ResolveAgain(PendingReference reference, IElement fallback)
        {
            var state = reference.State;
            var sharedResults = this.results;
            var includedRedefinedFeatures = this.includesRedefinedFeatures;

            if (reference.IsReadStrictly)
            {
                this.results = this.strictResults;
            }

            if (this.results.UsedOwners.Contains(reference.Owner)
                || reference.ValuedFeatures.Any(this.results.UsedValues.Contains)
                || reference is { IsReadStrictly: true, Owner: IImport })
            {
                this.results = new DerivedResults();
            }

            this.includesRedefinedFeatures = false;
            reference.State = ReferenceState.InProgress;
            this.resolving.Push(reference);

            try
            {
                return this.QueryTarget(reference, this.ResolveName(reference));
            }
            catch (InsufficientExecutionStackException)
            {
                return fallback;
            }
            finally
            {
                this.resolving.Pop();
                reference.State = state;
                this.results = sharedResults;
                this.includesRedefinedFeatures = includedRedefinedFeatures;
            }
        }

        /// <summary>
        /// Gives each reference its answer.
        /// </summary>
        /// <param name="references">The references, in the order of the text.</param>
        /// <param name="roots">The root namespaces of the models that hold them.</param>
        protected void ResolveReferences(IReadOnlyList<PendingReference> references, IEnumerable<INamespace> roots)
        {
            foreach (var reference in references)
            {
                if (!this.ReferencesByOwner.TryGetValue(reference.Owner, out var ownerReferences))
                {
                    ownerReferences = [];
                    this.ReferencesByOwner[reference.Owner] = ownerReferences;
                }

                ownerReferences.Add(reference);
            }

            this.AddRootMemberships(roots);

            var pending = references;

            foreach (var nextTolerance in new[] { Tolerance.Settled, Tolerance.Found, Tolerance.Final })
            {
                this.tolerance = nextTolerance;
                var pendingBefore = int.MaxValue;

                while (pending.Count != 0 && pending.Count < pendingBefore)
                {
                    pendingBefore = pending.Count;
                    pending = this.ResolveAll(pending);
                }
            }

            this.SettleProvisionalReferences(references);
        }

        /// <summary>
        /// Resolves a simple name in the global namespace (KerML §8.2.3.5.4).
        /// </summary>
        /// <param name="name">The simple name.</param>
        /// <returns>The membership, or <c>null</c>.</returns>
        protected IMembership ResolveGlobal(string name)
        {
            this.RecordGlobalName(name);

            var resolved = this.rootMemberships.TryGetValue(name, out var membership) ? membership : this.globalNamespace?.Resolve(name);
            this.RecordUse(resolved);

            return resolved;
        }

        /// <summary>
        /// Queries the names under which a membership is found before any name is resolved.
        /// </summary>
        /// <param name="membership">The membership.</param>
        /// <returns>The declared name and short name of the owned member, or the names the membership itself states.</returns>
        internal static (string Name, string ShortName) QueryDeclaredNames(IMembership membership)
        {
            var member = membership is IOwningMembership ? membership.OwnedRelatedElement.FirstOrDefault() : null;

            return member == null ? (membership.MemberName, membership.MemberShortName) : (member.DeclaredName, member.DeclaredShortName);
        }

        /// <summary>
        /// Queries the element or relationship that owns an element.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The owner, or <c>null</c> for a root namespace.</returns>
        internal static IElement QueryOwner(IElement element)
        {
            return (IElement)element.OwningRelationship ?? (element as IRelationship)?.OwningRelatedElement;
        }

        /// <summary>
        /// Queries what is reported for a name without a resolution.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <returns>The message.</returns>
        private static string QueryUnresolvedMessage(PendingReference reference)
        {
            return $"The name '{reference.Name}' cannot be resolved.";
        }

        /// <summary>
        /// Queries what is reported for a name that is resolved to an element the property cannot hold.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="target">The element.</param>
        /// <returns>The message.</returns>
        private static string QueryUnsuitedMessage(PendingReference reference, IElement target)
        {
            return $"'{reference.Name}' names an element of {target.GetType().Name}, which the property '{reference.Property}' of {reference.Owner.GetType().Name} cannot refer to.";
        }

        /// <summary>
        /// Queries the property that holds the general type of a specialization, which <c>general</c> does not take away
        /// from a specialization that redefines it.
        /// </summary>
        /// <param name="specialization">The specialization.</param>
        /// <returns>The name of the property.</returns>
        private static string QueryStoredGeneral(IElement specialization)
        {
            return specialization switch
            {
                IRedefinition => RedefinedFeature,
                IReferenceSubsetting => "referencedFeature",
                ICrossSubsetting => "crossedFeature",
                ISubsetting => "subsettedFeature",
                IFeatureTyping => "type",
                ISubclassification => "superclassifier",
                _ => General
            };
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
        /// Queries the specialization that gives a member its name, with the feature chainings in it. The other references
        /// of the member have no part in its name.
        /// </summary>
        /// <param name="member">The member without a declared name.</param>
        /// <returns>The relationships whose references give the member its name.</returns>
        private static List<IElement> QueryNamingOwners(IElement member)
        {
            return QueryReferenceOwners(EffectiveNaming.QueryNamingSpecialization(member));
        }

        /// <summary>
        /// Queries specializations with the feature chainings in them, which own the references to the general features.
        /// </summary>
        /// <param name="specializations">The specializations.</param>
        /// <returns>The relationships.</returns>
        private static List<IElement> QueryReferenceOwners(IEnumerable<ISpecialization> specializations)
        {
            return specializations
                .SelectMany(specialization => specialization.OwnedRelatedElement
                    .OfType<IFeature>()
                    .SelectMany(chain => chain.OwnedRelationship.OfType<IFeatureChaining>())
                    .Prepend<IElement>(specialization))
                .ToList();
        }

        /// <summary>
        /// Queries whether a namespace owns one membership before another.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="membership">The membership.</param>
        /// <param name="other">The other membership.</param>
        /// <returns><c>true</c> when the membership comes first, so that its member is the one a name they share stands for.</returns>
        private static bool IsOwnedBefore(INamespace scope, IMembership membership, IMembership other)
        {
            return ReferenceEquals(scope.OwnedRelationship.FirstOrDefault(relationship => ReferenceEquals(relationship, membership) || ReferenceEquals(relationship, other)), membership);
        }

        /// <summary>
        /// Queries whether a membership owns a member that has no declared name.
        /// </summary>
        /// <param name="membership">The membership.</param>
        /// <returns><c>true</c> when the member is found under a name it derives.</returns>
        private static bool IsUnnamedMember(IMembership membership)
        {
            return membership is IOwningMembership && membership.OwnedRelatedElement.FirstOrDefault() is { DeclaredName: null, DeclaredShortName: null };
        }

        /// <summary>
        /// Queries the member without a declared name that takes its name from a reference.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <returns>The member, or <c>null</c> when the reference gives no member its name; of a feature chain the last feature gives it.</returns>
        private static IElement QueryNamedMember(PendingReference reference)
        {
            var specialization = reference.Owner;

            if (specialization is IFeatureChaining chaining)
            {
                var chain = chaining.OwningRelatedElement;

                specialization = ReferenceEquals(chain?.OwnedRelationship.OfType<IFeatureChaining>().LastOrDefault(), chaining) ? chain.OwningRelationship : null;
            }

            return specialization is IRedefinition or IReferenceSubsetting
                && ((IRelationship)specialization).OwningRelatedElement is { DeclaredName: null, DeclaredShortName: null } member
                && EffectiveNaming.QueryNamingSpecialization(member).Contains((ISpecialization)specialization)
                ? member
                : null;
        }

        /// <summary>
        /// Queries whether an implied specialization is the one a feature has through its value, which
        /// <see cref="QueryValueTypes" /> gives (KerML checkFeatureValuationSpecialization).
        /// </summary>
        /// <param name="specialization">The implied specialization.</param>
        /// <returns><c>true</c> when it relates a feature that is no result parameter to one that is.</returns>
        private static bool IsValuation(ISpecialization specialization)
        {
            return specialization is { General: { OwningRelationship: IReturnParameterMembership }, Specific: { OwningRelationship: not IReturnParameterMembership } };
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
        /// Resolves again, once every name has an answer, the names that were answered while another name had none and,
        /// when one of those answers changes, every name, since any of them may have leaned on it, until no answer changes.
        /// </summary>
        /// <param name="references">The references of the models.</param>
        private void SettleProvisionalReferences(IReadOnlyList<PendingReference> references)
        {
            IReadOnlyList<PendingReference> unsettled = this.provisionalReferences;
            var isChanged = unsettled.Count != 0;
            this.isAnsweringAgain = isChanged;

            for (var pass = 0; isChanged && pass < MaximumProvisionalPasses; pass++)
            {
                isChanged = false;
                this.ForgetDerivedResults();

                foreach (var reference in unsettled)
                {
                    var target = this.ResolveAgain(reference, reference.Target);

                    isChanged |= TryAnswerAgain(reference, this.TakesItsNameFrom(QueryNamedMember(reference), target) ? null : target);
                }

                unsettled = references;
            }

            if (isChanged)
            {
                this.ForgetDerivedResults();
            }
        }

        /// <summary>
        /// Gives a reference that has an answer another one, which is a failure when the name has no resolution.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="target">The element the name is resolved to, or <c>null</c>.</param>
        /// <returns><c>true</c> when the reference has another target afterwards.</returns>
        private bool TryAnswerAgain(PendingReference reference, IElement target)
        {
            if (ReferenceEquals(target, reference.Target))
            {
                return false;
            }

            var isChanged = true;
            var failure = target == null ? QueryUnresolvedMessage(reference) : null;

            if (!TryAssignAgain(reference, target))
            {
                failure ??= QueryUnsuitedMessage(reference, target);
                target = null;
                isChanged = reference.Target != null;
                TryAssignAgain(reference, null);
            }

            reference.Target = target;
            reference.State = target == null ? ReferenceState.Failed : ReferenceState.Resolved;
            reference.Failure = failure;

            return isChanged;
        }

        /// <summary>
        /// Sets the property a reference stands for again, except the ends of a dependency, which are set in the end.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="target">The new target, or <c>null</c> to take the previous one away.</param>
        /// <returns><c>true</c> when the property holds the new target afterwards.</returns>
        private bool TryAssignAgain(PendingReference reference, IElement target)
        {
            var owner = reference.Owner;

            var property = target == null && reference.Property == General
                ? QueryStoredGeneral(owner)
                : reference.Property;

            return owner is IDependency || this.TryAssign(reference, property, target);
        }

        /// <summary>
        /// Resolves each of a list of references.
        /// </summary>
        /// <param name="references">The references.</param>
        /// <returns>The references that are left pending.</returns>
        private List<PendingReference> ResolveAll(IReadOnlyList<PendingReference> references)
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
                    reference.Failure = $"The name '{reference.Name}' depends on a chain of names that is too long to resolve.";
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

                    if (this.resolving.TryPeek(out var current) && ReferenceEquals(current, reference))
                    {
                        this.exactDeferrals++;
                    }

                    return false;
                case ReferenceState.Resolved or ReferenceState.Failed:
                    return true;
            }

            reference.State = ReferenceState.InProgress;
            var includedRedefinedFeatures = this.includesRedefinedFeatures;
            var sharedResults = this.results;

            if (reference.ValuedFeatures.Any(sharedResults.UsedValues.Contains))
            {
                this.results = new DerivedResults();
            }

            this.includesRedefinedFeatures = false;
            this.resolutionDepth++;
            this.resolving.Push(reference);

            try
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
                this.cancellationToken.ThrowIfCancellationRequested();

                var deferralsBefore = this.deferrals;
                var exactDeferralsBefore = this.exactDeferrals;
                var target = this.QueryTarget(reference, this.ResolveName(reference));

                if (this.TakesItsNameFrom(QueryNamedMember(reference), target))
                {
                    target = null;
                }

                if (this.deferrals - deferralsBefore == this.exactDeferrals - exactDeferralsBefore)
                {
                    this.deferrals = deferralsBefore;
                    this.exactDeferrals = exactDeferralsBefore;
                }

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

                if (this.deferrals != deferralsBefore)
                {
                    this.provisionalReferences.Add(reference);
                }

                if (target == null)
                {
                    reference.State = ReferenceState.Failed;
                    reference.Failure = QueryUnresolvedMessage(reference);
                }
                else if (this.TryAssign(reference, reference.Property, target))
                {
                    reference.State = ReferenceState.Resolved;
                    reference.Target = target;

                    if (this.deferrals != deferralsBefore && reference.Owner is IImport)
                    {
                        reference.ProvisionalTarget = target;
                        this.provisionalImports.Add(reference);
                    }
                }
                else
                {
                    reference.State = ReferenceState.Failed;
                    reference.Failure = QueryUnsuitedMessage(reference, target);
                }
            }
            finally
            {
                this.resolving.Pop();
                this.resolutionDepth--;
                this.results = sharedResults;

                if (reference.State == ReferenceState.InProgress)
                {
                    reference.State = ReferenceState.Pending;
                }

                if (this.resolutionDepth == 0 && this.provisionalImports.Count != 0)
                {
                    this.ResolveProvisionalImportsAgain();
                }

                this.includesRedefinedFeatures = includedRedefinedFeatures;
            }

            return true;
        }

        /// <summary>
        /// Resolves again each import that was resolved while a name it leaned on had no answer, until none changes,
        /// so that an import does not depend on which of two imports that lean on each other came first (KerML §8.2.3.5.4).
        /// </summary>
        private void ResolveProvisionalImportsAgain()
        {
            var provisional = this.provisionalImports.ToList();
            this.provisionalImports.Clear();
            this.resolutionDepth++;

            try
            {
                var isChanged = true;

                for (var pass = 0; isChanged && pass < MaximumProvisionalPasses; pass++)
                {
                    isChanged = false;

                    foreach (var reference in provisional)
                    {
                        reference.State = ReferenceState.InProgress;
                        this.resolving.Push(reference);
                        IElement target;

                        try
                        {
                            target = this.QueryTarget(reference, this.ResolveName(reference));
                        }
                        catch (InsufficientExecutionStackException)
                        {
                            target = null;
                        }
                        finally
                        {
                            this.resolving.Pop();
                            reference.State = ReferenceState.Resolved;
                        }

                        if (target != null
                            && !ReferenceEquals(target, reference.ProvisionalTarget)
                            && this.TryAssign(reference, reference.Property, target))
                        {
                            reference.ProvisionalTarget = target;
                            reference.Target = target;
                            this.results.Lookups.Clear();
                            isChanged = true;
                        }
                    }
                }
            }
            finally
            {
                this.resolutionDepth--;
            }
        }

        /// <summary>
        /// Resolves the references that a relationship holds.
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <returns><c>true</c> when all are settled.</returns>
        private bool EnsureOwned(IElement owner)
        {
            if (this.isAnsweringAgain)
            {
                this.results.UsedOwners.Add(owner);
            }

            if (!this.ReferencesByOwner.TryGetValue(owner, out var ownerReferences))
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
        /// Queries the names of a member. One that takes its names from another feature has those of the feature that the
        /// references between them lead to, and none while one of these references waits for an answer.
        /// </summary>
        /// <param name="member">The member.</param>
        /// <returns>The name and the short name, each of which may be <c>null</c>.</returns>
        private (string Name, string ShortName) QueryEffectiveNames(IElement member)
        {
            if (member is not IFeature)
            {
                return (member.name, member.shortName);
            }

            var visited = new HashSet<IElement>();
            var naming = member;

            while (naming is IFeature { DeclaredName: null, DeclaredShortName: null } unnamed && visited.Add(unnamed))
            {
                if (!this.EnsureNaming(unnamed))
                {
                    return default;
                }

                naming = this.QueryNamingFeature(unnamed);
            }

            return (naming?.DeclaredName, naming?.DeclaredShortName);
        }

        /// <summary>
        /// Queries what a relationship refers to while names are being resolved.
        /// </summary>
        /// <typeparam name="TElement">The type of the element referred to.</typeparam>
        /// <param name="owner">The relationship.</param>
        /// <param name="held">The element its property holds.</param>
        /// <returns>The element, or <c>null</c> when it cannot be relied on.</returns>
        private TElement QueryAnswer<TElement>(IElement owner, TElement held) where TElement : class, IElement
        {
            return this.QueryReferredElement(owner, held) as TElement;
        }

        /// <summary>
        /// Queries the element a property is set to once its name is resolved to a membership (KerML §8.2.3.5.1).
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="membership">The membership the name identifies, or <c>null</c>.</param>
        /// <returns>The element, or <c>null</c> when there is none.</returns>
        private IElement QueryTarget(PendingReference reference, IMembership membership)
        {
            if (membership == null || reference.Property == ImportedMembership)
            {
                return membership;
            }

            var element = this.QueryMemberElement(membership);
            this.RecordUse(element);

            if (!reference.Name.IsConjugated)
            {
                return element;
            }

            return (element as IPortDefinition)?.OwnedRelationship
                .OfType<IOwningMembership>()
                .SelectMany(owningMembership => owningMembership.OwnedRelatedElement.OfType<IConjugatedPortDefinition>())
                .FirstOrDefault();
        }

        /// <summary>
        /// Resolves the qualified name of a reference to a membership (KerML §8.2.3.5.1).
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
        private IMembership ResolveName(PendingReference reference)
        {
            var name = reference.Name;
            var context = reference.Owner;

            while (context is IFeatureChaining { OwningRelatedElement: IFeature { OwningRelationship: { } chainOwner } chained } firstChaining
                   && ReferenceEquals(chained.OwnedRelationship.OfType<IFeatureChaining>().FirstOrDefault(), firstChaining))
            {
                context = chainOwner;
            }

            if (reference.Property is RedefinedFeature or General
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
                case IFeatureChaining chaining when !name.IsGlobal:
                    return this.QueryLocalNamespace(chaining) is { } previousFeature
                        ? this.ResolveQualified(name, this.Lookup(previousFeature, name.Segments[0], Reach.Public))
                        : null;
                case IImport { IsImportAll: true } import:
                    return this.ResolveBasic(name, this.QueryLocalNamespace(import), Reach.All);
            }

            return this.ResolveBasic(name, this.QueryLocalNamespace(context));
        }

        /// <summary>
        /// Resolves the name after the dot of a feature chain expression relative to the result parameter of its argument
        /// (KerML §8.2.3.5.2): among its visible members, those it inherits from the feature the argument refers to included,
        /// which it specializes (KerML §7.4.9.3, checkFeatureReferenceExpressionResultSpecialization). The referent of an
        /// assignment is resolved the same way relative to its target expression (SysML §7.17.9).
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
                    .Prepend(resultParameter)
                    .Where(source => source != null)
                    .Select(source => this.Lookup(source, name.Segments[0], Reach.Public))
                    .FirstOrDefault(found => found != null);

            return this.ResolveQualified(name, membership);
        }

        /// <summary>
        /// Resolves the name of a redefined feature among the members of the general types of the owning type, one of which must
        /// contain it (KerML §7.3.4.5), then by the full resolution relative to each (KerML §8.2.3.5.1). The Kernel Model Libraries
        /// (KerML Clause 9) redefine features that no general type has: a name without resolution is looked for among the features
        /// that the general types redefine, then from the namespace of the owning type.
        /// </summary>
        /// <param name="name">The qualified name.</param>
        /// <param name="owningType">The type that owns the redefining feature.</param>
        /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
        private IMembership ResolveRedefinedFeature(QualifiedNameSyntax name, IType owningType)
        {
            var deferralsBefore = this.deferrals;
            var exactDeferralsBefore = this.exactDeferrals;
            var generals = this.QueryGeneralTypes(owningType);

            var membership = name.IsGlobal
                ? null
                : this.ResolveAmongGenerals(owningType, generals, generalType => this.ResolveQualified(name, this.Lookup(generalType, name.Segments[0], Reach.All)));

            if (membership != null || this.IsWaiting(deferralsBefore, exactDeferralsBefore))
            {
                return membership;
            }

            membership = this.ResolveAmongGenerals(owningType, generals, generalType => this.ResolveBasic(name, generalType));

            if (membership != null || this.IsWaiting(deferralsBefore, exactDeferralsBefore))
            {
                return membership;
            }

            this.includesRedefinedFeatures = true;

            try
            {
                membership = this.ResolveAmongGenerals(owningType, generals, generalType => this.ResolveBasic(name, generalType));
            }
            finally
            {
                this.includesRedefinedFeatures = false;
            }

            return membership ?? this.ResolveBasic(name, QueryContainingNamespace(owningType));
        }

        /// <summary>
        /// Queries whether a lookup without a result is made again in a later round, because it leaned on a name without an answer.
        /// </summary>
        /// <param name="deferralsBefore">The number of deferrals before the lookup.</param>
        /// <param name="exactDeferralsBefore">The number of exact deferrals before the lookup.</param>
        /// <returns><c>true</c> when the lookup is made again.</returns>
        private bool IsWaiting(int deferralsBefore, int exactDeferralsBefore)
        {
            return this.tolerance != Tolerance.Final && this.deferrals - deferralsBefore != this.exactDeferrals - exactDeferralsBefore;
        }

        /// <summary>
        /// Resolves a name relative to each stated general type of a type in turn (KerML §8.2.3.5.1) and, when none
        /// resolves it, relative to the implied general types, of which the feature that no other one redefines is taken.
        /// </summary>
        /// <param name="owningType">The type that owns the redefining feature.</param>
        /// <param name="generals">The general types of the owning type, stated and implied.</param>
        /// <param name="resolve">The resolution of the name relative to a general type.</param>
        /// <returns>The membership, or <c>null</c> when no general type resolves the name.</returns>
        private IMembership ResolveAmongGenerals(IType owningType, List<IType> generals, Func<IType, IMembership> resolve)
        {
            var statedGenerals = owningType.OwnedRelationship.OfType<ISpecialization>().Select(specialization => this.QueryAnswer(specialization, specialization.General)).ToList();

            var stated = generals
                .Where(statedGenerals.Contains)
                .Select(resolve)
                .FirstOrDefault(resolved => resolved != null && this.QueryMemberElement(resolved) is null or IFeature);

            if (stated != null || (this.resolving.TryPeek(out var reference) && reference is { IsReadStrictly: true, Owner: IRedefinition }))
            {
                return stated;
            }

            var candidates = generals
                .Where(generalType => !statedGenerals.Contains(generalType))
                .Select(resolve)
                .Where(resolved => resolved != null && this.QueryMemberElement(resolved) is null or IFeature)
                .Distinct()
                .Select(resolved => (Membership: resolved, Element: this.QueryMemberElement(resolved)))
                .ToList();

            var redefined = candidates
                .SelectMany(candidate => this.QueryAllRedefinedFeatures(candidate.Element).Skip(1))
                .ToHashSet();

            return candidates
                .Where(candidate => candidate.Element is not IFeature feature || !redefined.Contains(feature))
                .Select(candidate => candidate.Membership)
                .FirstOrDefault() ?? candidates.Select(candidate => candidate.Membership).FirstOrDefault();
        }

        /// <summary>
        /// Carries out the basic name resolution process relative to a local namespace (KerML §8.2.3.5.1).
        /// </summary>
        /// <param name="name">The qualified name.</param>
        /// <param name="localNamespace">The local namespace, or <c>null</c> to start at the global namespace.</param>
        /// <param name="visibleReach">The memberships that count as visible, all of them for an <c>import all</c> (KerML §8.3.2.4.2).</param>
        /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
        private IMembership ResolveBasic(QualifiedNameSyntax name, INamespace localNamespace, Reach visibleReach = Reach.Public)
        {
            var membership = name.IsGlobal || localNamespace == null
                ? this.ResolveGlobal(name.Segments[0])
                : this.ResolveFull(name.Segments[0], localNamespace);

            return this.ResolveQualified(name, membership, visibleReach);
        }

        /// <summary>
        /// Resolves the segments of a qualified name after the first by visible resolution, each in the namespace the one before names (KerML §8.2.3.5.1).
        /// </summary>
        /// <param name="name">The qualified name.</param>
        /// <param name="membership">The resolution of the first segment, or <c>null</c>.</param>
        /// <param name="visibleReach">The memberships that count as visible.</param>
        /// <returns>The membership, or <c>null</c> when the name has no resolution.</returns>
        private IMembership ResolveQualified(QualifiedNameSyntax name, IMembership membership, Reach visibleReach = Reach.Public)
        {
            for (var index = 1; index < name.Segments.Count && membership != null; index++)
            {
                membership = this.QueryMemberElement(membership) is INamespace qualification
                    ? this.Lookup(qualification, name.Segments[index], visibleReach)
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
                if (current is IFeature valuedFeature && this.resolving.TryPeek(out var reference) && reference.IsReadStrictly && reference.ValuedFeatures.Contains(valuedFeature))
                {
                    continue;
                }

                if (this.Lookup(current, name, Reach.All) is { } membership)
                {
                    return membership;
                }
            }

            return this.ResolveGlobal(name);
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
                        return this.QueryAnswer(chainings[position - 1], chainings[position - 1].ChainingFeature);
                    }

                    return chained.OwningRelationship != null ? this.QueryLocalNamespace(chained.OwningRelationship) : QueryContainingNamespace(chained);
                case IRelationship relationship:
                    return QueryContainingNamespace(relationship.OwningRelatedElement ?? relationship);
                default:
                    return QueryContainingNamespace(context);
            }
        }

        /// <summary>
        /// Queries the types that a feature specializes by its place or its value: the result of an expression what the
        /// expression evaluates to, the payload parameter of a transition that of its trigger (SysML
        /// checkTransitionUsagePayloadSpecialization), and a feature without direction or specializations the result of its
        /// value (KerML checkFeatureValuationSpecialization).
        /// </summary>
        /// <param name="feature">The feature.</param>
        /// <returns>The general types.</returns>
        private IEnumerable<IType> QueryUnstatedGeneralTypes(IFeature feature)
        {
            switch (feature.OwningRelationship)
            {
                case IReturnParameterMembership { OwningRelatedElement: IExpression expression }:
                    return this.QueryResultTypes(expression).Where(resultType => !ReferenceEquals(resultType, feature));
                case IParameterMembership { OwningRelatedElement: ITransitionUsage transition } parameterMembership when ReferenceEquals(transition.OwnedRelationship.OfType<IParameterMembership>().ElementAtOrDefault(1), parameterMembership):
                    return transition.OwnedRelationship
                        .OfType<ITransitionFeatureMembership>()
                        .Where(membership => membership.Kind == TransitionFeatureKind.Trigger)
                        .SelectMany(membership => membership.OwnedRelatedElement)
                        .Take(1)
                        .SelectMany(trigger => trigger.OwnedRelationship.OfType<IParameterMembership>().Take(1))
                        .SelectMany(membership => membership.OwnedRelatedElement.OfType<IType>());
                default:
                    return this.QueryValueTypes(feature);
            }
        }

        /// <summary>
        /// Queries the types that a feature without direction or specializations takes from its value, which it takes only
        /// once no name in that value is pending resolution (KerML §8.2.3.5.1).
        /// </summary>
        /// <param name="feature">The feature.</param>
        /// <returns>The types.</returns>
        private IEnumerable<IType> QueryValueTypes(IFeature feature)
        {
            var value = feature.Direction != null || feature.OwnedRelationship.OfType<ISpecialization>().Any()
                ? null
                : feature.OwnedRelationship
                    .OfType<IFeatureValue>()
                    .SelectMany(featureValue => featureValue.OwnedRelatedElement.OfType<IExpression>())
                    .FirstOrDefault();

            if (value == null)
            {
                return [];
            }

            if (!this.resolving.Any(reference => reference.ValuedFeatures.Contains(feature)))
            {
                this.results.UsedValues.Add(feature);
                return this.QueryResultTypes(value);
            }

            this.deferrals++;

            if (this.resolving.Peek().ValuedFeatures.Contains(feature))
            {
                this.exactDeferrals++;
            }

            return [];
        }

        /// <summary>
        /// Queries the types of what an expression evaluates to: for an invocation the result of the function or, for any
        /// other type, that type (KerML checkInvocationExpressionBehaviorResultSpecialization), and for another expression
        /// what <see cref="QueryResultSources" /> returns.
        /// </summary>
        /// <param name="expression">The expression.</param>
        /// <returns>The types.</returns>
        private IEnumerable<IType> QueryResultTypes(IExpression expression)
        {
            if (expression is not IInvocationExpression or IFeatureChainExpression or IIndexExpression or ISelectExpression || this.QueryInstantiatedType(expression) is not { } invokedType)
            {
                return this.QueryResultSources(expression).OfType<IType>();
            }

            if (!this.activeResults.Add(expression))
            {
                this.deferrals++;
                return [];
            }

            try
            {
                var isSettled = true;
                var resultParameters = this.QueryPositionalFeatures(invokedType, false, [], ref isSettled);

                return resultParameters.Count == 0 ? [invokedType] : resultParameters.Take(1).ToList();
            }
            finally
            {
                this.activeResults.Remove(expression);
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

            return this.QueryAnswer(lastChaining, lastChaining.ChainingFeature);
        }

        /// <summary>
        /// Looks a simple name up among the memberships of a namespace, without recording the use.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="name">The simple name.</param>
        /// <param name="reach">The memberships taken into account.</param>
        /// <returns>The membership, or <c>null</c>.</returns>
        private IMembership LookupUnrecorded(INamespace scope, string name, Reach reach)
        {
            var asker = this.resolving.Count == 0 ? null : this.resolving.Peek();
            var namingFor = this.IsNamingLookup(scope, name) ? asker : null;
            var key = (scope, name, reach);
            var activeKey = (scope, name, reach, namingFor);
            var visitKey = (scope, name, reach, namingFor, this.includesRedefinedFeatures);

            if (this.includesRedefinedFeatures)
            {
                this.deferrals++;
            }
            else if (namingFor == null && this.results.Lookups.TryGetValue(key, out var known) && !this.IsNamedThroughCurrent(known))
            {
                return known;
            }

            if (this.visitedLookups.TryGetValue(visitKey, out var visited))
            {
                this.deferrals++;

                if (visited.ExactFor != null && ReferenceEquals(visited.ExactFor, asker))
                {
                    this.exactDeferrals++;
                }

                return visited.Membership;
            }

            if (!this.activeLookups.Add(activeKey))
            {
                this.deferrals++;
                return null;
            }

            var deferralsBefore = this.deferrals;
            var exactDeferralsBefore = this.exactDeferrals;
            IMembership membership;
            this.lookupDepth++;

            try
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
                this.cancellationToken.ThrowIfCancellationRequested();

                membership = this.LookupOwned(scope, name, reach) ?? this.LookupInherited(scope, name, reach) ?? this.LookupImported(scope, name, reach);
            }
            finally
            {
                this.activeLookups.Remove(activeKey);
                this.lookupDepth--;
            }

            if (this.deferrals == deferralsBefore && !this.includesRedefinedFeatures)
            {
                this.results.Lookups[key] = membership;
            }
            else if (this.lookupDepth != 0)
            {
                var exactDeferred = this.exactDeferrals - exactDeferralsBefore;
                var isExact = exactDeferred != 0 && exactDeferred == this.deferrals - deferralsBefore;

                this.visitedLookups[visitKey] = (membership, isExact ? asker : null);
            }

            if (this.lookupDepth == 0)
            {
                this.visitedLookups.Clear();
            }

            return membership;
        }

        /// <summary>
        /// Queries whether the reference being resolved gives, alone or as a step of a chain, the member of a membership its
        /// name, so that the member is not found under that name yet (KerML §8.2.3.5.1, implementation note).
        /// </summary>
        /// <param name="membership">The membership, or <c>null</c>.</param>
        /// <returns><c>true</c> when the name of the member is pending.</returns>
        private bool IsNamedThroughCurrent(IMembership membership)
        {
            return this.resolving.Count != 0
                && IsUnnamedMember(membership)
                && this.QueryReferences(QueryNamingOwners(membership.OwnedRelatedElement[0])).Contains(this.resolving.Peek());
        }

        /// <summary>
        /// Queries the owned memberships of a namespace by the declared names of their members.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <returns>The memberships by name and short name; of two with one name, the first.</returns>
        private Dictionary<string, IMembership> QueryOwnedNames(INamespace scope)
        {
            this.RecordUse(scope);

            if (this.results.OwnedNames.TryGetValue(scope, out var names))
            {
                return names;
            }

            names = new Dictionary<string, IMembership>(StringComparer.Ordinal);
            var unnamed = new List<IOwningMembership>();

            foreach (var membership in scope.OwnedRelationship.OfType<IMembership>())
            {
                var member = membership is IOwningMembership ? membership.OwnedRelatedElement.FirstOrDefault() : null;
                var (name, shortName) = QueryDeclaredNames(membership);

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

            this.results.OwnedNames[scope] = names;
            this.results.UnnamedMembers[scope] = unnamed;
            this.results.IndependentMembers[scope] = !this.IsChoosing ? unnamed.Where(this.IsNamedIndependently).ToList() : [..unnamed];

            return names;
        }

        /// <summary>
        /// Adds the members without a declared name under the name they derive, once the names that give it are settled.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="names">The owned memberships of the namespace by name.</param>
        /// <param name="name">The name that is looked for.</param>
        private void NameUnnamedMembers(INamespace scope, Dictionary<string, IMembership> names, string name)
        {
            var unnamed = this.results.UnnamedMembers[scope];
            var unsettled = new List<IOwningMembership>();

            foreach (var membership in unnamed)
            {
                var member = membership.OwnedRelatedElement[0];
                var deferralsBefore = this.deferrals;

                if (this.IsLeftOut(QueryNamingOwners(member), name))
                {
                    this.deferrals++;
                    this.exactDeferrals++;
                    unsettled.Add(membership);
                    continue;
                }

                if (!this.EnsureNaming(member) || this.deferrals != deferralsBefore)
                {
                    unsettled.Add(membership);
                    continue;
                }

                var (effectiveName, effectiveShortName) = this.QueryEffectiveNames(member);

                if (effectiveName == null && effectiveShortName == null && member is IFeature unnamedFeature && !member.OwnedRelationship.OfType<IRedefinition>().Any())
                {
                    (effectiveName, effectiveShortName) = this.QueryImpliedNames(unnamedFeature, [unnamedFeature]);
                }

                if (this.deferrals != deferralsBefore)
                {
                    unsettled.Add(membership);
                    continue;
                }

                foreach (var derivedName in new[] { effectiveName, effectiveShortName }.Where(derivedName => derivedName != null))
                {
                    if (!names.TryGetValue(derivedName, out var holder) || (IsUnnamedMember(holder) && IsOwnedBefore(scope, membership, holder)))
                    {
                        names[derivedName] = membership;
                    }
                }
            }

            this.results.UnnamedMembers[scope] = unsettled;
        }

        /// <summary>
        /// Resolves the references that give a member its name; when a reference that names it has no resolution, the
        /// redefinition is the one that does (SysML §8.3.17.14).
        /// </summary>
        /// <param name="member">The member without a declared name.</param>
        /// <returns><c>true</c> when all are settled.</returns>
        private bool EnsureNaming(IElement member)
        {
            var namingOwners = QueryNamingOwners(member);
            var isSettled = true;

            foreach (var namingOwner in namingOwners)
            {
                isSettled &= this.EnsureOwned(namingOwner);
            }

            if (isSettled
                && EffectiveNaming.IsNamedByReference(member)
                && this.QueryReferences(namingOwners).Any(reference => reference.State == ReferenceState.Failed)
                && member.OwnedRelationship.OfType<IRedefinition>().FirstOrDefault() is { } redefinition)
            {
                isSettled = this.EnsureOwned(redefinition);
            }

            return isSettled;
        }

        /// <summary>
        /// Queries whether a member without a declared name takes a name that does not depend on the names the other members take.
        /// </summary>
        /// <param name="membership">The membership that owns the member.</param>
        /// <returns>
        /// <c>true</c> when the member is named by the feature it redefines, or by one it refers to by a qualified name or a chain.
        /// </returns>
        private bool IsNamedIndependently(IOwningMembership membership)
        {
            var member = membership.OwnedRelatedElement[0];
            var namingOwners = QueryNamingOwners(member);

            return EffectiveNaming.IsNamedByReference(member)
                ? this.QueryWrittenNames(namingOwners).Sum(name => name.Segments.Count + (name.IsGlobal ? 1 : 0)) > 1
                : namingOwners.Count != 0;
        }

        /// <summary>
        /// Queries the references that relationships hold.
        /// </summary>
        /// <param name="owners">The relationships.</param>
        /// <returns>The references, in the order of the relationships.</returns>
        private List<PendingReference> QueryReferences(IEnumerable<IElement> owners)
        {
            return owners
                .SelectMany(owner => this.ReferencesByOwner.TryGetValue(owner, out var ownerReferences) ? ownerReferences : [])
                .ToList();
        }

        /// <summary>
        /// Queries the first member of a namespace that has no declared name and takes the name looked for from a feature
        /// it redefines or refers to, for the reference that gives another member of the namespace its name.
        /// </summary>
        /// <remarks>
        /// A redefined feature is looked up in the general types of the namespace, and a qualified name or a chain by its
        /// first name. A member whose own name starts with the name looked for is left out: it is pending as well (KerML §8.2.3.5.1).
        /// </remarks>
        /// <param name="scope">The namespace.</param>
        /// <param name="name">The simple name.</param>
        /// <returns>The membership, or <c>null</c> when there is none or the member named by the reference redefines as well.</returns>
        private IMembership QueryIndependentMember(INamespace scope, string name)
        {
            var namedMember = QueryNamedMember(this.resolving.Peek());

            if (namedMember?.OwnedRelationship.OfType<IReferenceSubsetting>().Any() != true)
            {
                return null;
            }

            foreach (var membership in this.results.IndependentMembers[scope].Where(candidate => !ReferenceEquals(candidate.OwnedRelatedElement[0], namedMember)))
            {
                var member = membership.OwnedRelatedElement[0];

                if (!this.IsChoosing && this.IsNamedByPathThrough(member, name))
                {
                    continue;
                }

                var deferralsBefore = this.deferrals;

                if (this.EnsureNaming(member)
                    && this.deferrals == deferralsBefore
                    && this.QueryEffectiveNames(member) is var (effectiveName, effectiveShortName)
                    && (effectiveName == name || effectiveShortName == name)
                    && (!this.IsChoosing || (this.IsNamedIndependently(membership) && !this.IsNamedByPathThrough(member, name))))
                {
                    return membership;
                }
            }

            return null;
        }

        /// <summary>
        /// Queries whether a member takes its name from a feature it refers to by a name that starts with a given one.
        /// </summary>
        /// <param name="member">The member without a declared name.</param>
        /// <param name="name">The simple name.</param>
        /// <returns><c>true</c> when the first name written for the reference is the given one.</returns>
        private bool IsNamedByPathThrough(IElement member, string name)
        {
            return EffectiveNaming.IsNamedByReference(member)
                && this.QueryWrittenNames(QueryNamingOwners(member)).FirstOrDefault() is { IsGlobal: false } firstName
                && firstName.Segments[0] == name;
        }

        /// <summary>
        /// Queries whether a lookup is for the name that gives a member of the namespace, one without a declared name,
        /// its own name.
        /// </summary>
        /// <param name="scope">The namespace.</param>
        /// <param name="name">The simple name.</param>
        /// <returns>
        /// <c>true</c> when the name is looked for among the declared names of the namespace and the names its members take
        /// independently of each other: a member found under a name that depends on this one would make the answer
        /// depend on the order in which the references are resolved.
        /// </returns>
        private bool IsNamingLookup(INamespace scope, string name)
        {
            if (this.resolving.Count == 0)
            {
                return false;
            }

            var reference = this.resolving.Peek();

            return reference.Name.Segments[^1] == name
                && QueryNamedMember(reference) is { } named
                && ReferenceEquals(named.OwningRelationship?.OwningRelatedElement, scope);
        }

        /// <summary>
        /// Queries whether the feature that gives a member its name takes its own name, directly or not, from that member.
        /// </summary>
        /// <param name="member">The member without a declared name, or <c>null</c> when the target names no member.</param>
        /// <param name="target">The feature the member would take its name from.</param>
        /// <returns><c>true</c> when the names would depend on each other.</returns>
        private bool TakesItsNameFrom(IElement member, IElement target)
        {
            if (member == null)
            {
                return false;
            }

            var visited = new HashSet<IElement>();

            for (var current = target; current is { DeclaredName: null, DeclaredShortName: null } && visited.Add(current); current = current is IFeature feature ? this.QueryNamingFeature(feature) : null)
            {
                if (ReferenceEquals(current, member))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Queries whether a member without a declared name is no candidate for a name while the names that give it its
        /// own name are being resolved.
        /// </summary>
        /// <param name="namingOwners">The specialization that names the member, with the feature chainings in it.</param>
        /// <param name="name">The name that is looked for.</param>
        /// <returns>
        /// <c>true</c> when the lookup is made for one of those names itself, since a member does not redefine itself, or when
        /// one of them is being resolved further out and none ends in <paramref name="name" />.
        /// </returns>
        private bool IsLeftOut(List<IElement> namingOwners, string name)
        {
            var references = this.QueryReferences(namingOwners);

            if (this.resolving.Count != 0 && references.Contains(this.resolving.Peek()))
            {
                return true;
            }

            return references.Any(reference => reference.State == ReferenceState.InProgress)
                && references.All(reference => reference.Name.Segments[^1] != name);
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
            if (this.results.InheritedRedefinedFeatures.TryGetValue(type, out var known))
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

                if (this.results.InheritedRedefinedFeatures.TryGetValue(general, out var knownOfGeneral))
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
                this.results.InheritedRedefinedFeatures[type] = redefined;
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

            return [..redefinitions.Select(redefinition => this.QueryAnswer(redefinition, redefinition.RedefinedFeature)).Where(redefinedFeature => redefinedFeature != null).Distinct()];
        }

        /// <summary>
        /// Queries the types a type inherits from: the general types of its owned specializations, the original type of its
        /// conjugation, the last feature of its chain, then the general types of its implied specializations.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The general types.</returns>
        private List<IType> QueryGeneralTypes(IType type)
        {
            if (this.results.GeneralTypes.TryGetValue(type, out var known))
            {
                return known;
            }

            RuntimeHelpers.EnsureSufficientExecutionStack();
            this.cancellationToken.ThrowIfCancellationRequested();

            var generals = new List<IType>();
            var isSettled = true;
            var deferralsBefore = this.deferrals;

            foreach (var relationship in type.OwnedRelationship)
            {
                switch (relationship)
                {
                    case ISpecialization specialization:
                        isSettled &= this.EnsureOwned(specialization);
                        generals.Add(this.QueryAnswer(specialization, specialization.General));
                        break;
                    case IConjugation conjugation:
                        isSettled &= this.EnsureOwned(conjugation);
                        generals.Add(this.QueryAnswer(conjugation, conjugation.OriginalType));
                        break;
                }
            }

            if (type.OwnedRelationship.OfType<IFeatureChaining>().LastOrDefault() is { } lastChaining)
            {
                isSettled &= this.EnsureOwned(lastChaining);
                generals.Add(this.QueryAnswer(lastChaining, lastChaining.ChainingFeature));
            }

            if (this.QueryInstantiatedType(type) is { } instantiatedType)
            {
                generals.Add(instantiatedType);
            }

            if (type is IFeature ownedFeature)
            {
                generals.AddRange(this.QueryUnstatedGeneralTypes(ownedFeature));

                if (!type.OwnedRelationship.OfType<IRedefinition>().Any())
                {
                    generals.AddRange(this.QueryImpliedRedefinedFeatures(ownedFeature));
                }
            }

            if (this.impliedRelationshipProvider != null)
            {
                generals.AddRange(this.impliedRelationshipProvider.GetImpliedSpecializations(type)
                    .Where(specialization => ReferenceEquals(specialization.Specific, type) && !IsValuation(specialization))
                    .Select(specialization => this.FindType(specialization.General)));
            }

            generals = [..generals.Where(general => general != null && !ReferenceEquals(general, type)).Distinct()];

            if (isSettled && this.deferrals == deferralsBefore)
            {
                this.results.GeneralTypes[type] = generals;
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

            if (this.results.ImpliedRedefinedFeatures.TryGetValue(feature, out var known))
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
                isSettled = this.results.GeneralTypes.ContainsKey(owningType);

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
                this.results.ImpliedRedefinedFeatures[feature] = redefined;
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
            isSettled &= this.results.GeneralTypes.ContainsKey(type);

            var redefinedByOwned = new HashSet<IFeature>();

            foreach (var redefinition in owned.SelectMany(ownedFeature => ownedFeature.OwnedRelationship.OfType<IRedefinition>()))
            {
                isSettled &= this.EnsureOwned(redefinition);

                if (this.QueryAnswer(redefinition, redefinition.RedefinedFeature) is { } redefinedFeature)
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
        /// Queries the names a feature without any takes from the feature it redefines without the notation saying so.
        /// </summary>
        /// <param name="feature">The feature.</param>
        /// <param name="visited">The features already asked.</param>
        /// <returns>The name and the short name, each of which may be <c>null</c>.</returns>
        public (string Name, string ShortName) QueryImpliedNames(IFeature feature, HashSet<IFeature> visited)
        {
            foreach (var redefined in this.QueryImpliedRedefinedFeatures(feature).Where(visited.Add))
            {
                if (redefined.DeclaredName != null || redefined.DeclaredShortName != null)
                {
                    return (redefined.DeclaredName, redefined.DeclaredShortName);
                }

                var redefinitions = redefined.OwnedRelationship.OfType<IRedefinition>().ToList();

                if (redefinitions.Count == 0)
                {
                    var impliedNames = this.QueryImpliedNames(redefined, visited);

                    if (impliedNames != default)
                    {
                        return impliedNames;
                    }

                    continue;
                }

                var isSettled = true;

                foreach (var redefinition in redefinitions)
                {
                    isSettled &= this.EnsureOwned(redefinition);
                }

                if (isSettled && this.QueryEffectiveNames(redefined) is var effectiveNames && effectiveNames != default)
                {
                    return effectiveNames;
                }
            }

            return default;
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
            if (this.results.RedefinedFeatures.TryGetValue(type, out var known))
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
                this.results.RedefinedFeatures[type] = redefined;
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
            var isReadStrictly = this.resolving.TryPeek(out var asker) && asker.IsReadStrictly;

            if (isReadStrictly && (scope.OwnedRelationship.OfType<IElementFilterMembership>().Any() || (asker.Owner is IImport import && ReferenceEquals(import.OwningRelatedElement, scope))))
            {
                return null;
            }

            IMembership found = null;

            foreach (var ownedImport in scope.OwnedRelationship.OfType<IImport>().Where(ownedImport => IsReachable(ownedImport.Visibility, reach)))
            {
                // An import brings in no name that its own name is resolved by, so leaving it out is exact for that name.
                if (ReferenceEquals(asker?.Owner, ownedImport))
                {
                    this.deferrals++;
                    this.exactDeferrals++;
                    continue;
                }

                if (!this.EnsureOwned(ownedImport))
                {
                    continue;
                }

                var membership = ownedImport switch
                {
                    IMembershipImport membershipImport when this.QueryAnswer(ownedImport, membershipImport.ImportedMembership) is { } imported => this.LookupImportedMembership(membershipImport, imported, name),
                    INamespaceImport namespaceImport when this.QueryAnswer(ownedImport, namespaceImport.ImportedNamespace) is { } imported => this.LookupImportedNamespace(imported, name, namespaceImport.IsImportAll ? Reach.All : Reach.Public, namespaceImport.IsRecursive, []),
                    _ => null
                };

                if (membership == null || ReferenceEquals(membership, found))
                {
                    continue;
                }

                if (!isReadStrictly)
                {
                    return membership;
                }

                if (found != null)
                {
                    return null;
                }

                found = membership;
            }

            return found;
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
            var (memberName, memberShortName) = (imported.MemberName, imported.MemberShortName);

            if (imported is IOwningMembership && member != null)
            {
                this.EnsureNaming(member);
                (memberName, memberShortName) = this.QueryEffectiveNames(member);
            }

            var isNamed = memberName == name || memberShortName == name;

            if (!import.IsRecursive || member is not INamespace memberNamespace || (isNamed && !(this.resolving.TryPeek(out var asker) && asker.IsReadStrictly)))
            {
                return isNamed ? imported : null;
            }

            var nested = this.LookupImportedNamespace(memberNamespace, name, import.IsImportAll ? Reach.All : Reach.Public, true, []);

            if (!isNamed)
            {
                return nested;
            }

            return nested == null || ReferenceEquals(nested, imported) ? imported : null;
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
            var isReadStrictly = this.resolving.TryPeek(out var asker) && asker.IsReadStrictly;
            IMembership found = null;
            var pending = new Stack<INamespace>();
            pending.Push(imported);

            while (pending.Count > 0)
            {
                var current = pending.Pop();

                if (!visited.Add(current))
                {
                    continue;
                }

                if (this.Lookup(current, name, reach) is { } membership && !ReferenceEquals(membership, found))
                {
                    if (!isReadStrictly)
                    {
                        return membership;
                    }

                    if (found != null)
                    {
                        return null;
                    }

                    found = membership;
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

            return found;
        }

        /// <summary>
        /// Queries the feature that gives a feature its names, as <c>Feature::namingFeature</c> (KerML §8.3.3.3.4) and its
        /// redefinitions do, by the answers of the references.
        /// </summary>
        /// <param name="feature">The feature without a declared name.</param>
        /// <returns>The feature, or <c>null</c> when there is none.</returns>
        private IFeature QueryNamingFeature(IFeature feature)
        {
            var reference = feature.OwnedRelationship.OfType<IReferenceSubsetting>().FirstOrDefault();

            switch (feature)
            {
                case IExhibitStateUsage when this.QueryReferencedFeatureTarget(reference) is { } exhibited:
                    return exhibited as IStateUsage;
                case IIncludeUseCaseUsage when this.QueryReferencedFeatureTarget(reference) is { } included:
                    return included as IUseCaseUsage;
                case IPerformActionUsage when this.QueryReferencedFeatureTarget(reference) is { } performed:
                    return performed as IActionUsage;
                case IConstraintUsage { OwningRelationship: IRequirementConstraintMembership } or IRenderingUsage { OwningRelationship: IViewRenderingMembership } when reference != null:
                    return this.QueryReferencedFeatureTarget(reference);
                case { OwningRelationship: IVariantMembership }:
                    return reference == null ? null : this.QueryAnswer(reference, reference.ReferencedFeature);
            }

            if (feature.OwnedRelationship.OfType<IRedefinition>().FirstOrDefault() is { } redefinition)
            {
                return this.QueryAnswer(redefinition, redefinition.RedefinedFeature);
            }

            return (feature as IReferenceUsage)?.NamingFeature();
        }

        /// <summary>
        /// Queries the feature that a reference leads to, which is the last one of a feature chain.
        /// </summary>
        /// <param name="reference">The reference, or <c>null</c>.</param>
        /// <returns>The feature, or <c>null</c>.</returns>
        private IFeature QueryReferencedFeatureTarget(IReferenceSubsetting reference)
        {
            var referenced = reference == null ? null : this.QueryAnswer(reference, reference.ReferencedFeature);
            var lastChaining = referenced?.OwnedRelationship.OfType<IFeatureChaining>().LastOrDefault();

            return lastChaining == null ? referenced : this.QueryAnswer(lastChaining, lastChaining.ChainingFeature);
        }

        /// <summary>
        /// The memberships a lookup takes into account.
        /// </summary>
        protected enum Reach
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
        /// What is derived from the answers of names, kept while those answers do not change.
        /// </summary>
        private sealed class DerivedResults
        {
            /// <summary>
            /// Gets the owned memberships of a namespace by name and short name.
            /// </summary>
            public Dictionary<INamespace, Dictionary<string, IMembership>> OwnedNames { get; } = [];

            /// <summary>
            /// Gets the owned memberships of a namespace whose member has no declared name and may derive one.
            /// </summary>
            public Dictionary<INamespace, List<IOwningMembership>> UnnamedMembers { get; } = [];

            /// <summary>
            /// Gets the owned memberships of a namespace whose member has no declared name and takes one that does not depend on the
            /// names the other members take: from a feature it redefines, or from one it refers to by a qualified name or a chain.
            /// </summary>
            public Dictionary<INamespace, List<IOwningMembership>> IndependentMembers { get; } = [];

            /// <summary>
            /// Gets the general types of a type, once every name they are given by is settled.
            /// </summary>
            public Dictionary<IType, List<IType>> GeneralTypes { get; } = [];

            /// <summary>
            /// Gets the features that the owned features of a type redefine, once every name they are given by is settled.
            /// </summary>
            public Dictionary<IType, HashSet<IFeature>> RedefinedFeatures { get; } = [];

            /// <summary>
            /// Gets the features that the features a type inherits redefine, once every name they are given by is settled.
            /// </summary>
            public Dictionary<IType, HashSet<IFeature>> InheritedRedefinedFeatures { get; } = [];

            /// <summary>
            /// Gets the features each feature redefines without the notation saying so, once the names they depend on are settled.
            /// </summary>
            public Dictionary<IFeature, List<IFeature>> ImpliedRedefinedFeatures { get; } = [];

            /// <summary>
            /// Gets the results of completed lookups.
            /// </summary>
            public Dictionary<(INamespace Namespace, string Name, Reach Reach), IMembership> Lookups { get; } = [];

            /// <summary>
            /// Gets the relationships whose references the results lean on.
            /// </summary>
            public HashSet<IElement> UsedOwners { get; } = [];

            /// <summary>
            /// Gets the features whose results lean on the type they take from their value.
            /// </summary>
            public HashSet<IFeature> UsedValues { get; } = [];
        }
    }
}
