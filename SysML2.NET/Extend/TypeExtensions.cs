// ------------------------------------------------------------------------------------------------
// <copyright file="TypeExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Core.POCO.Core.Types
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Decorators;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Extensions;

    /// <summary>
    /// The <see cref="TypeExtensions"/> class provides extensions methods for
    /// the <see cref="IType"/> interface
    /// </summary>
    internal static class TypeExtensions
    {
        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// English:
        /// <code>
        /// differencingType = ownedDifferencing.differencingType
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.differencingType))]
        internal static List<IType> ComputeDifferencingType(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.ownedDifferencing.Select(x => x.DifferencingType).Where(x => x != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// directedFeature = feature-&gt;select(f | directionOf(f) &lt;&gt; null)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.directedFeature))]
        internal static List<IFeature> ComputeDirectedFeature(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.feature.Where(memberFeature => typeSubject.DirectionOf(memberFeature) != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// endFeature = feature-&gt;select(isEnd)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.endFeature))]
        internal static List<IFeature> ComputeEndFeature(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.feature.Where(memberFeature => memberFeature.IsEnd)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// feature = featureMembership.ownedMemberFeature
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.feature))]
        internal static List<IFeature> ComputeFeature(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.featureMembership.Select(membership => membership.ownedMemberFeature).Where(x => x != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// featureMembership = ownedFeatureMembership-&gt;
        ///     union(inheritedMembership-&gt;
        ///         selectByKind(FeatureMembership)-&gt;
        ///         select(mem | self.specializes(mem.owningType)))
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.featureMembership))]
        internal static List<IFeatureMembership> ComputeFeatureMembership(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.ownedFeatureMembership.Union(typeSubject.inheritedMembership
                    .OfType<IFeatureMembership>()
                    .Where(featureMembership => featureMembership.owningType != null && typeSubject.Specializes(featureMembership.owningType)))];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// inheritedFeature = inheritedMemberships-&gt;
        ///                             selectByKind(FeatureMembership).memberFeature
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.inheritedFeature))]
        internal static List<IFeature> ComputeInheritedFeature(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.inheritedMembership.OfType<IFeatureMembership>().Select(membership => membership.ownedMemberFeature).Where(x => x != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// inheritedMembership = inheritedMemberships(Set{}, Set{}, false)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.inheritedMembership))]
        internal static List<IMembership> ComputeInheritedMembership(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : typeSubject.InheritedMemberships([], [], false);
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// input = feature-&gt;select(f |
        ///                             let direction: FeatureDirectionKind = directionOf(f) in
        ///                             direction = FeatureDirectionKind::_'in' or
        ///                             direction = FeatureDirectionKind::inout)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.input))]
        internal static List<IFeature> ComputeInput(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.feature.Where(memberFeature => typeSubject.DirectionOf(memberFeature) is FeatureDirectionKind.In or FeatureDirectionKind.Inout)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// intersectingType = ownedIntersecting.intersectingType
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.intersectingType))]
        internal static List<IType> ComputeIntersectingType(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.ownedIntersecting.Select(intersecting => intersecting.IntersectingType).Where(x => x != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.isConjugated))]
        internal static bool ComputeIsConjugated(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : typeSubject.ownedConjugator != null;
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// multiplicity =
        ///                             let ownedMultiplicities: Sequence(Multiplicity) =
        ///                             ownedMember-&gt;selectByKind(Multiplicity) in
        ///                             if ownedMultiplicities-&gt;isEmpty() then null
        ///                             else ownedMultiplicities-&gt;first()
        ///                             endif
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.multiplicity))]
        internal static IMultiplicity ComputeMultiplicity(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : typeSubject.ownedMember.OfType<IMultiplicity>().FirstOrDefault();
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// output = feature-&gt;select(f |
        ///                             let direction: FeatureDirectionKind = directionOf(f) in
        ///                             direction = FeatureDirectionKind::out or
        ///                             direction = FeatureDirectionKind::inout)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.output))]
        internal static List<IFeature> ComputeOutput(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.feature.Where(memberFeature => typeSubject.DirectionOf(memberFeature) is FeatureDirectionKind.Out or FeatureDirectionKind.Inout)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedConjugator =
        ///                             let ownedConjugators: Sequence(Conjugator) =
        ///                             ownedRelationship-&gt;selectByKind(Conjugation) in
        ///                             if ownedConjugators-&gt;isEmpty() then null
        ///                             else ownedConjugators-&gt;at(1) endif
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedConjugator))]
        internal static IConjugation ComputeOwnedConjugator(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : typeSubject.OwnedRelationship.OfType<IConjugation>().FirstOrDefault();
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedDifferencing =
        ///                             ownedRelationship-&gt;selectByKind(Differencing)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedDifferencing))]
        internal static List<IDifferencing> ComputeOwnedDifferencing(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.OwnedRelationship.OfType<IDifferencing>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedDisjoining =
        ///                             ownedRelationship-&gt;selectByKind(Disjoining)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedDisjoining))]
        internal static List<IDisjoining> ComputeOwnedDisjoining(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.OwnedRelationship.OfType<IDisjoining>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedEndFeature = ownedFeature-&gt;select(isEnd)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedEndFeature))]
        internal static List<IFeature> ComputeOwnedEndFeature(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.ownedFeature.Where(memberFeature => memberFeature.IsEnd)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// English:
        /// <code>
        /// ownedFeature = ownedFeatureMembership.ownedMemberFeature
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedFeature))]
        internal static List<IFeature> ComputeOwnedFeature(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.ownedFeatureMembership.Select(membership => membership.ownedMemberFeature).Where(x => x != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedFeatureMembership = ownedRelationship-&gt;selectByKind(FeatureMembership)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedFeatureMembership))]
        internal static List<IFeatureMembership> ComputeOwnedFeatureMembership(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.OwnedRelationship.OfType<IFeatureMembership>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedRelationship-&gt;selectByKind(Intersecting)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedIntersecting))]
        internal static List<IIntersecting> ComputeOwnedIntersecting(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.OwnedRelationship.OfType<IIntersecting>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedSpecialization = ownedRelationship-&gt;selectByKind(Specialization)-&gt;
        ///                             select(s | s.special = self)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedSpecialization))]
        internal static List<ISpecialization> ComputeOwnedSpecialization(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.OwnedRelationship.OfType<ISpecialization>().Where(specialization => specialization.Specific == typeSubject)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// ownedUnioning =
        ///                             ownedRelationship-&gt;selectByKind(Unioning)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.ownedUnioning))]
        internal static List<IUnioning> ComputeOwnedUnioning(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.OwnedRelationship.OfType<IUnioning>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// unioningType = ownedUnioning.unioningType
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(name: nameof(IType.unioningType))]
        internal static List<IType> ComputeUnioningType(this IType typeSubject)
        {
            return typeSubject == null
                ? throw new ArgumentNullException(nameof(typeSubject))
                : [..typeSubject.ownedUnioning.Select(unioning => unioning.UnioningType).Where(x => x != null)];
        }

        /// <summary>
        /// The visible Memberships of a Type include inheritedMemberships.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// let visibleMemberships : OrderedSet(Membership) =
        ///                                 self.oclAsType(Namespace).
        ///                                 visibleMemberships(excluded, isRecursive, includeAll) in
        ///                                 let visibleInheritedMemberships : OrderedSet(Membership) =
        ///                                 inheritedMemberships(excluded-&gt;including(self), Set{}, isRecursive)-&gt;
        ///                                 select(includeAll or visibility = VisibilityKind::public) in
        ///                                 visibleMemberships-&gt;union(visibleInheritedMemberships)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="excluded">
        /// No documentation provided
        /// </param>
        /// <param name="isRecursive">
        /// No documentation provided
        /// </param>
        /// <param name="includeAll">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMembership" />
        /// </returns>
        [Operation(name: nameof(IType.VisibleMemberships))]
        internal static List<IMembership> ComputeRedefinedVisibleMembershipsOperation(this IType typeSubject, List<INamespace> excluded, bool isRecursive, bool includeAll)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (!DerivationGuard.HasSufficientStack)
            {
                return DerivationGuard.ContinueOnNewStack((typeSubject, excluded, isRecursive, includeAll),
                    static state => state.typeSubject.ComputeRedefinedVisibleMembershipsOperation(state.excluded, state.isRecursive, state.includeAll));
            }

            var safeExcluded = ExcludedNamespaces.From(excluded);

            // Call NamespaceExtensions directly: Type.VisibleMemberships is wired back to this method,
            // so going through INamespace.VisibleMemberships would recurse infinitely.
            var visibleMemberships = typeSubject.ComputeVisibleMembershipsOperation(safeExcluded, isRecursive, includeAll);

            var visibleInheritedMemberships = typeSubject.InheritedMemberships(safeExcluded.Including(typeSubject), [], isRecursive)
                .Where(membership => includeAll || membership.Visibility == VisibilityKind.Public);

            return [..visibleMemberships.Union(visibleInheritedMemberships)];
        }

        /// <summary>
        /// Return the Memberships inheritable from supertypes of this Type with redefined Features removed.
        /// When computing inheritable Memberships, exclude Imports of excludedNamespaces, Specializations of
        /// excludedTypes, and, if excludeImplied = true, all implied Specializations.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// removeRedefinedFeatures(
        ///                                 inheritableMemberships(excludedNamespaces, excludedTypes, excludeImplied))
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="excludedNamespaces">
        /// No documentation provided
        /// </param>
        /// <param name="excludedTypes">
        /// No documentation provided
        /// </param>
        /// <param name="excludeImplied">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMembership" />
        /// </returns>
        [Operation(name: nameof(IType.InheritedMemberships))]
        internal static List<IMembership> ComputeInheritedMembershipsOperation(this IType typeSubject, List<INamespace> excludedNamespaces, List<IType> excludedTypes, bool excludeImplied)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            var step = WalkInheritance(typeSubject, new InheritanceQuery(excludedNamespaces, excludedTypes, excludeImplied));

            return typeSubject.RemoveRedefinedFeatures(step.InheritableMemberships);
        }

        /// <summary>
        /// Carries the values that stay fixed for one top-level inheritance query, together with the
        /// specialization path being walked and the results that may be reused across branches of it.
        /// </summary>
        /// <remarks>
        /// <c>excludedNamespaces</c> and <c>excludeImplied</c> are the same for every Type walked, so
        /// within one query the only thing that varies is the path — which is why
        /// <see cref="PathIndependentResults"/> can be keyed on the Type alone.
        /// <para>The model is a mutable object graph, so the memo must not outlive a traversal of it. By
        /// default it lives and dies with the query. A caller that knows it is traversing a model that will
        /// not change can widen that lifetime to a whole traversal by opening an
        /// <see cref="InheritanceScope"/>, in which case queries carrying the default signature share one
        /// memo instead of each rebuilding the supertype chain their Types have in common.</para>
        /// </remarks>
        private sealed class InheritanceQuery
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="InheritanceQuery"/> class.
            /// </summary>
            /// <param name="excludedNamespaces">
            /// The Namespaces whose Imports are excluded, or null for none
            /// </param>
            /// <param name="excludedTypes">
            /// The Types to seed the specialization path with, or null for none
            /// </param>
            /// <param name="excludeImplied">
            /// Whether supertypes reached through implied Specializations are excluded
            /// </param>
            internal InheritanceQuery(List<INamespace> excludedNamespaces, List<IType> excludedTypes, bool excludeImplied)
            {
                this.ExcludedNamespaces = ExcludedNamespaces.From(excludedNamespaces);
                this.PathTypes = [..excludedTypes ?? []];
                this.ExcludeImplied = excludeImplied;

                var isDefaultSignature = this.ExcludedNamespaces.Count == 0 && this.PathTypes.Count == 0 && !excludeImplied;

                this.PathIndependentResults = isDefaultSignature && InheritanceScope.Current != null
                    ? InheritanceScope.Current.DefaultSignatureResults
                    : [];
            }

            /// <summary>
            /// Gets the Namespaces whose Imports are excluded.
            /// </summary>
            internal ExcludedNamespaces ExcludedNamespaces { get; }

            /// <summary>
            /// Gets the Types on the specialization path currently being walked, mutated in place as the
            /// walk descends and ascends.
            /// </summary>
            internal HashSet<IType> PathTypes { get; }

            /// <summary>
            /// Gets a value indicating whether supertypes reached through implied Specializations are excluded.
            /// </summary>
            internal bool ExcludeImplied { get; }

            /// <summary>
            /// Gets the non-private Memberships of Types whose subtree never consulted the cycle guard, and
            /// which are therefore the same no matter which path reaches them.
            /// </summary>
            /// <remarks>
            /// Shared with the open <see cref="InheritanceScope"/> when this query carries the default
            /// signature; private to the query otherwise.
            /// </remarks>
            internal Dictionary<IType, List<IMembership>> PathIndependentResults { get; }

            /// <summary>
            /// Gets the results that are path-independent but include a reentrant derivation, which only this query may reuse.
            /// </summary>
            internal Dictionary<IType, List<IMembership>> ReentrantResults { get; } = [];
        }

        /// <summary>
        /// One Type on the specialization path being walked, with the Memberships inheritable through it so far.
        /// </summary>
        private sealed class InheritanceStep
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="InheritanceStep"/> class and puts its Type on the path.
            /// </summary>
            /// <param name="type">
            /// The <see cref="IType"/> walked
            /// </param>
            /// <param name="query">
            /// The state of the top-level inheritance query
            /// </param>
            internal InheritanceStep(IType type, InheritanceQuery query)
            {
                this.Type = type;
                this.InitialReentryCount = DerivationGuard.ReentryCount;
                this.IsAddedToPath = query.PathTypes.Add(type);
                this.IsPathIndependent = this.IsAddedToPath;
                this.PendingSupertypes = new Queue<IType>(type.Supertypes(query.ExcludeImplied).Where(supertype => supertype != null));
            }

            /// <summary>
            /// Gets the Type walked.
            /// </summary>
            internal IType Type { get; }

            /// <summary>
            /// Gets the <see cref="DerivationGuard.ReentryCount"/> when the step began.
            /// </summary>
            internal int InitialReentryCount { get; }

            /// <summary>
            /// Gets the supertypes still to be walked.
            /// </summary>
            internal Queue<IType> PendingSupertypes { get; }

            /// <summary>
            /// Gets the Memberships inheritable from the supertypes walked so far.
            /// </summary>
            internal List<IMembership> InheritableMemberships { get; } = [];

            /// <summary>
            /// Gets a value indicating whether this step put its Type on the path.
            /// </summary>
            internal bool IsAddedToPath { get; }

            /// <summary>
            /// Gets or sets a value indicating whether the result is the same for every path that reaches the Type.
            /// </summary>
            internal bool IsPathIndependent { get; set; }
        }

        /// <summary>
        /// Walks the supertypes of a Type depth first, collecting the Memberships it can inherit.
        /// </summary>
        /// <remarks>
        /// A supertype already on the path is skipped (KerML §8.2.3.5.1), which makes the results below it path-dependent and
        /// therefore not reusable.
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="query">
        /// The state of the top-level inheritance query
        /// </param>
        /// <returns>
        /// The completed <see cref="InheritanceStep"/> of the subject
        /// </returns>
        private static InheritanceStep WalkInheritance(IType typeSubject, InheritanceQuery query)
        {
            var path = new Stack<InheritanceStep>();
            path.Push(new InheritanceStep(typeSubject, query));

            while (true)
            {
                var step = path.Peek();

                if (step.PendingSupertypes.TryDequeue(out var supertype))
                {
                    if (query.PathTypes.Contains(supertype))
                    {
                        step.IsPathIndependent = false;
                    }
                    else if (query.PathIndependentResults.TryGetValue(supertype, out var reusable))
                    {
                        step.InheritableMemberships.AddRange(reusable);
                    }
                    else if (query.ReentrantResults.TryGetValue(supertype, out var reentrantResult))
                    {
                        DerivationGuard.RecordReentry();
                        step.InheritableMemberships.AddRange(reentrantResult);
                    }
                    else
                    {
                        path.Push(new InheritanceStep(supertype, query));
                    }

                    continue;
                }

                path.Pop();

                if (step.IsAddedToPath)
                {
                    query.PathTypes.Remove(step.Type);
                }

                if (path.Count == 0)
                {
                    return step;
                }

                var subtypeStep = path.Peek();
                subtypeStep.InheritableMemberships.AddRange(CollectNonPrivateMemberships(step, query));
                subtypeStep.IsPathIndependent &= step.IsPathIndependent;
            }
        }

        /// <summary>
        /// Returns the public, protected and inherited Memberships of the Type of a completed step, recording them for reuse
        /// when they are path-independent.
        /// </summary>
        /// <param name="step">
        /// The completed <see cref="InheritanceStep"/>
        /// </param>
        /// <param name="query">
        /// The state of the top-level inheritance query
        /// </param>
        /// <returns>
        /// The collected <see cref="IMembership"/>
        /// </returns>
        private static List<IMembership> CollectNonPrivateMemberships(InheritanceStep step, InheritanceQuery query)
        {
            var seen = new HashSet<IMembership>();
            var result = new List<IMembership>();

            var resolution = new ImportResolution(step.Type, query.ExcludedNamespaces);

            // Imports make the Memberships a redefinition removes depend on the excluded Namespaces.
            if (step.Type.ownedImport.Count != 0)
            {
                resolution.RecordPathDependence();
            }

            AppendDistinct(result, seen, step.Type.MembershipsOfVisibility(VisibilityKind.Public, resolution));
            AppendDistinct(result, seen, step.Type.MembershipsOfVisibility(VisibilityKind.Protected, resolution));
            AppendDistinct(result, seen, step.Type.RemoveRedefinedFeatures(step.InheritableMemberships));

            if (step.IsPathIndependent)
            {
                var isReentrant = step.InitialReentryCount != DerivationGuard.ReentryCount;
                var reusableResults = isReentrant ? query.ReentrantResults : query.PathIndependentResults;
                reusableResults[step.Type] = result;
            }

            return result;
        }

        /// <summary>
        /// Appends the Memberships of <paramref name="source"/> that are not yet in <paramref name="seen"/>.
        /// </summary>
        /// <param name="target">
        /// The accumulator the Memberships are appended to
        /// </param>
        /// <param name="seen">
        /// The set of Memberships already appended, extended in place
        /// </param>
        /// <param name="source">
        /// The Memberships to append
        /// </param>
        private static void AppendDistinct(List<IMembership> target, HashSet<IMembership> seen, List<IMembership> source)
        {
            // `seen.Add` is the filter AND the record of what was taken; AddRange enumerates once, in order,
            // so the side effect is well defined here.
            target.AddRange(source.Where(seen.Add));
        }

        /// <summary>
        /// Return all the non-private Memberships of all the supertypes of this Type, excluding any supertypes
        /// that are this Type or are in the given set of excludedTypes. If excludeImplied = true, then also
        /// transitively exclude any supertypes from implied Specializations.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// let excludingSelf : Set(Type) = excludedType-&gt;including(self) in
        ///                                 supertypes(excludeImplied)-&gt;reject(t | excludingSelf-&gt;includes(t)).
        ///                                 nonPrivateMemberships(excludedNamespaces, excludingSelf, excludeImplied)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="excludedNamespaces">
        /// No documentation provided
        /// </param>
        /// <param name="excludedTypes">
        /// No documentation provided
        /// </param>
        /// <param name="excludeImplied">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMembership" />
        /// </returns>
        [Operation(name: nameof(IType.InheritableMemberships))]
        internal static List<IMembership> ComputeInheritableMembershipsOperation(this IType typeSubject, List<INamespace> excludedNamespaces, List<IType> excludedTypes, bool excludeImplied)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            return WalkInheritance(typeSubject, new InheritanceQuery(excludedNamespaces, excludedTypes, excludeImplied)).InheritableMemberships;
        }

        /// <summary>
        /// Return the public, protected and inherited Memberships of this Type. When computing imported
        /// Memberships, exclude the given set of excludedNamespaces. When computing inherited Memberships,
        /// exclude Types in the given set of excludedTypes. If excludeImplied = true, then also exclude any
        /// supertypes from implied Specializations.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// let publicMemberships : OrderedSet(Membership) =
        ///                                 membershipsOfVisibility(VisibilityKind::public, excludedNamespaces) in
        ///                                 let protectedMemberships : OrderedSet(Membership) =
        ///                                 membershipsOfVisibility(VisibilityKind::protected, excludedNamespaces) in
        ///                                 let inheritedMemberships : OrderedSet(Membership) =
        ///                                 inheritedMemberships(excludedNamespaces, excludedTypes, excludeImplied) in
        ///                                 publicMemberships-&gt;
        ///                                 union(protectedMemberships)-&gt;
        ///                                 union(inheritedMemberships)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="excludedNamespaces">
        /// No documentation provided
        /// </param>
        /// <param name="excludedTypes">
        /// No documentation provided
        /// </param>
        /// <param name="excludeImplied">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMembership" />
        /// </returns>
        [Operation(name: nameof(IType.NonPrivateMemberships))]
        internal static List<IMembership> ComputeNonPrivateMembershipsOperation(this IType typeSubject, List<INamespace> excludedNamespaces, List<IType> excludedTypes, bool excludeImplied)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            var query = new InheritanceQuery(excludedNamespaces, excludedTypes, excludeImplied);

            return
            [
                ..query.PathIndependentResults.TryGetValue(typeSubject, out var reusable)
                    ? reusable
                    : CollectNonPrivateMemberships(WalkInheritance(typeSubject, query), query)
            ];
        }

        /// <summary>
        /// Return a subset of memberships, removing those Memberships whose memberElements are Features and for
        /// which either of the following two conditions holds:                            <ol>
        ///           <li>The memberElement of the Membership is included in redefined Features of another
        /// Membership in memberships.</li>                            <li>One of the redefined Features of the
        /// Membership is a directly redefinedFeature of an ownedFeature of this Type.</li>
        ///       </ol>                            For this purpose, the redefined Features of a Membership
        /// whose memberElement is a Feature includes the memberElement and all Features directly or indirectly
        /// redefined by the memberElement.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// let reducedMemberships : Sequence(Membership) =
        ///                                 memberships-&gt;reject(mem1 |
        ///                                 memberships-&gt;excluding(mem1)-&gt;
        ///                                 exists(mem2 | allRedefinedFeaturesOf(mem2)-&gt;
        ///                                 includes(mem1.memberElement))) in
        ///                                 let redefinedFeatures : Set(Feature) =
        ///                                 ownedFeature.redefinition.redefinedFeature-&gt;asSet() in
        ///                                 reducedMemberships-&gt;reject(mem | allRedefinedFeaturesOf(mem)-&gt;
        ///                                 exists(feature | redefinedFeatures-&gt;includes(feature)))
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="memberships">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMembership" />
        /// </returns>
        [Operation(name: nameof(IType.RemoveRedefinedFeatures))]
        internal static List<IMembership> ComputeRemoveRedefinedFeaturesOperation(this IType typeSubject, List<IMembership> memberships)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (memberships == null)
            {
                throw new ArgumentNullException(nameof(memberships));
            }

            // AllRedefinedFeaturesOf walks a redefinition chain, so it is computed ONCE per membership
            // here rather than inside a nested loop: the previous form was O(n^2) calls over the whole
            // inherited closure. Condition 1 then reduces to a set lookup — a membership is rejected when
            // some OTHER membership in the same set redefines its memberElement. Because
            // AllRedefinedFeaturesOf always includes the membership's own memberElement, "some other"
            // is exactly "the feature appears in at least two memberships' redefined-sets".
            // Memberships may arrive more than once (the same supertype membership is reachable by several
            // paths through a branching hierarchy), so distinct memberships are counted — mirroring the
            // original `other != current` guard, which likewise never let a membership reject itself.
            var redefinedFeatureCounts = new Dictionary<IFeature, int>();

            foreach (var redefinedFeature in memberships
                         .Distinct()
                         .SelectMany(membership => typeSubject.AllRedefinedFeaturesOf(membership).Distinct()))
            {
                redefinedFeatureCounts.TryGetValue(redefinedFeature, out var occurrences);
                redefinedFeatureCounts[redefinedFeature] = occurrences + 1;
            }

            var reducedMemberships = memberships
                .Where(currentMembership => currentMembership.MemberElement is not IFeature memberFeature
                                            || !redefinedFeatureCounts.TryGetValue(memberFeature, out var occurrences)
                                            || occurrences < 2)
                .ToList();

            var redefinedFeatures = typeSubject.ownedFeature
                .SelectMany(ownedFeature => ownedFeature.OwnedRelationship.OfType<IRedefinition>())
                .Select(redefinition => redefinition.RedefinedFeature)
                .Where(x => x != null)
                .ToHashSet();

            return
            [
                ..reducedMemberships.Where(membership =>
                    !typeSubject.AllRedefinedFeaturesOf(membership).Any(redefinedFeatures.Contains))
            ];
        }

        /// <summary>
        /// If the memberElement of the given membership is a Feature, then return all Features directly or
        /// indirectly redefined by the memberElement.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// if not membership.memberElement.oclIsType(Feature) then Set{}
        ///                                 else membership.memberElement.oclAsType(Feature).allRedefinedFeatures()
        ///                                 endif
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="membership">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IFeature" />
        /// </returns>
        [Operation(name: nameof(IType.AllRedefinedFeaturesOf))]
        internal static List<IFeature> ComputeAllRedefinedFeaturesOfOperation(this IType typeSubject, IMembership membership)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (membership == null)
            {
                throw new ArgumentNullException(nameof(membership));
            }

            // `oclIsType(Feature)` is read as a KIND check (`is IFeature`), not as OCL's exact-type test.
            // Feature is instantiated in practice only through its subclasses, so the literal exact-type
            // reading would make redefinition hiding never fire on any real model — which cannot be the
            // intent of a rule whose whole purpose is to remove redefined Features from inheritance.
            return membership.MemberElement is IFeature memberFeature
                ? memberFeature.AllRedefinedFeatures()
                : [];
        }

        /// <summary>
        /// If the given feature is a feature of this Type, then return its direction relative to this Type,
        /// taking conjugation into account.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// directionOfExcluding(f, Set{})
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="feature">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="FeatureDirectionKind" />
        /// </returns>
        [Operation(name: nameof(IType.DirectionOf))]
        internal static FeatureDirectionKind? ComputeDirectionOfOperation(this IType typeSubject, IFeature feature)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (feature == null)
            {
                throw new ArgumentNullException(nameof(feature));
            }

            return typeSubject.DirectionOfExcluding(feature, []);
        }

        /// <summary>
        /// Return the direction of the given feature relative to this Type, excluding a given set of Types from
        /// the search of supertypes of this Type.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// let excludedSelf : Set(Type) = excluded-&gt;including(self) in
        ///                                 if feature.owningType = self then feature.direction
        ///                                 else
        ///                                 let directions : Sequence(FeatureDirectionKind) =
        ///                                 supertypes(false)-&gt;excluding(excludedSelf).
        ///                                 directionOfExcluding(feature, excludedSelf)-&gt;
        ///                                 select(d | d &lt;&gt; null) in
        ///                                 if directions-&gt;isEmpty() then null
        ///                                 else
        ///                                 let direction : FeatureDirectionKind = directions-&gt;first() in
        ///                                 if not isConjugated then direction
        ///                                 else if direction = FeatureDirectionKind::_'in' then FeatureDirectionKind::out
        ///                                 else if direction = FeatureDirectionKind::out then FeatureDirectionKind::_'in'
        ///                                 else direction
        ///                                 endif endif endif   endif
        ///                                 endif
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="feature">
        /// No documentation provided
        /// </param>
        /// <param name="excluded">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="FeatureDirectionKind" />
        /// </returns>
        [Operation(name: nameof(IType.DirectionOfExcluding))]
        internal static FeatureDirectionKind? ComputeDirectionOfExcludingOperation(this IType typeSubject, IFeature feature, List<IType> excluded)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (feature == null)
            {
                throw new ArgumentNullException(nameof(feature));
            }

            var featureOwningType = feature.owningType;

            if (featureOwningType == typeSubject)
            {
                return feature.Direction;
            }

            var visitedTypes = new HashSet<IType>(excluded ?? []) { typeSubject };
            var path = new Stack<(IType Type, Queue<IType> PendingSupertypes)>();
            path.Push((typeSubject, new Queue<IType>(typeSubject.Supertypes(false))));

            while (path.Count > 0)
            {
                if (!path.Peek().PendingSupertypes.TryDequeue(out var supertype))
                {
                    path.Pop();
                    continue;
                }

                if (supertype == null || !visitedTypes.Add(supertype))
                {
                    continue;
                }

                if (featureOwningType != supertype)
                {
                    path.Push((supertype, new Queue<IType>(supertype.Supertypes(false))));
                    continue;
                }

                if (feature.Direction is { } direction)
                {
                    return path.Count(step => step.Type.isConjugated) % 2 == 0 ? direction : ReverseDirection(direction);
                }
            }

            return null;
        }

        /// <summary>
        /// Returns the direction of a Feature as seen through one Conjugation.
        /// </summary>
        /// <param name="direction">
        /// The <see cref="FeatureDirectionKind"/> relative to the original Type
        /// </param>
        /// <returns>
        /// The <see cref="FeatureDirectionKind"/> relative to the conjugated Type
        /// </returns>
        private static FeatureDirectionKind ReverseDirection(FeatureDirectionKind direction)
        {
            return direction switch
            {
                FeatureDirectionKind.In => FeatureDirectionKind.Out,
                FeatureDirectionKind.Out => FeatureDirectionKind.In,
                _ => direction
            };
        }

        /// <summary>
        /// If this Type is conjugated, then return just the originalType of the Conjugation. Otherwise, return
        /// the general Types from all ownedSpecializations of this type, if excludeImplied = false, or all
        /// non-implied ownedSpecializations, if excludeImplied = true.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// if isConjugated then Sequence{conjugator.originalType}
        ///                                 else if not excludeImplied then ownedSpecialization.general
        ///                                 else ownedSpecialization-&gt;reject(isImplied).general
        ///                                 endif
        ///                                 endif
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="excludeImplied">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IType" />
        /// </returns>
        [Operation(name: nameof(IType.Supertypes))]
        internal static List<IType> ComputeSupertypesOperation(this IType typeSubject, bool excludeImplied)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (typeSubject.isConjugated)
            {
                var originalType = typeSubject.ownedConjugator?.OriginalType;

                return originalType == null ? [] : [originalType];
            }

            var specializations = excludeImplied
                ? typeSubject.ownedSpecialization.Where(specialization => !specialization.IsImplied)
                : typeSubject.ownedSpecialization;

            return [..specializations.Select(specialization => specialization.General).Where(x => x != null)];
        }

        /// <summary>
        /// Return this Type and all Types that are directly or transitively supertypes of this Type (as
        /// determined by the supertypes operation with excludeImplied = false).
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// OrderedSet{self}-&gt;closure(supertypes(false))
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IType" />
        /// </returns>
        [Operation(name: nameof(IType.AllSupertypes))]
        internal static List<IType> ComputeAllSupertypesOperation(this IType typeSubject)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            // The result is an OrderedSet, so discovery order is kept in `ordered` while `visited` answers
            // membership in O(1) — a List doing both made the BFS O(n^2).
            var ordered = new List<IType> { typeSubject };
            var visited = new HashSet<IType> { typeSubject };
            var queue = new Queue<IType>();
            queue.Enqueue(typeSubject);

            while (queue.Count > 0)
            {
                foreach (var supertype in queue.Dequeue().Supertypes(false).Where(supertype => supertype != null && visited.Add(supertype)))
                {
                    ordered.Add(supertype);
                    queue.Enqueue(supertype);
                }
            }

            return ordered;
        }

        /// <summary>
        /// Check whether this Type is a direct or indirect specialization of the given supertype.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// if isConjugated then
        ///                                 ownedConjugator.originalType.specializes(supertype)
        ///                                 else
        ///                                 allSupertypes()-&gt;includes(supertype)
        ///                                 endif
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="supertype">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(name: nameof(IType.Specializes))]
        internal static bool ComputeSpecializesOperation(this IType typeSubject, IType supertype)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (supertype == null)
            {
                throw new ArgumentNullException(nameof(supertype));
            }

            var currentType = typeSubject;
            var visited = new HashSet<IType>();

            while (currentType.isConjugated)
            {
                if (!visited.Add(currentType) || currentType.ownedConjugator?.OriginalType is not { } originalType)
                {
                    return false;
                }

                currentType = originalType;
            }

            return currentType.AllSupertypes().Contains(supertype);
        }

        /// <summary>
        /// Check whether this Type is a direct or indirect specialization of the named library Type.
        /// libraryTypeName must conform to the syntax of a KerML qualified name and must resolve to a Type in
        /// global scope.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// let mem : Membership = resolveGlobal(libraryTypeName) in
        ///                                 mem &lt;&gt; null and mem.memberElement.oclIsKindOf(Type) and
        ///                                 specializes(mem.memberElement.oclAsType(Type))
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="libraryTypeName">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(name: nameof(IType.SpecializesFromLibrary))]
        internal static bool ComputeSpecializesFromLibraryOperation(this IType typeSubject, string libraryTypeName)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (string.IsNullOrWhiteSpace(libraryTypeName))
            {
                return false;
            }

            var resolved = typeSubject.ResolveGlobal(libraryTypeName);

            return resolved?.MemberElement is IType libraryType && typeSubject.Specializes(libraryType);
        }

        /// <summary>
        /// By default, this Type is compatible with an otherType if it directly or indirectly specializes the
        /// otherType.
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// specializes(otherType)
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <param name="otherType">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(name: nameof(IType.IsCompatibleWith))]
        internal static bool ComputeIsCompatibleWithOperation(this IType typeSubject, IType otherType)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (otherType == null)
            {
                throw new ArgumentNullException(nameof(otherType));
            }

            return typeSubject.Specializes(otherType);
        }

        /// <summary>
        /// Return the owned or inherited Multiplicities for this Type
        /// </summary>
        /// <remarks>
        /// OCL2.0:
        /// <code>
        /// if multiplicity &lt;&gt; null then OrderedSet{multiplicity}
        ///                                 else
        ///                                 ownedSpecialization.general-&gt;closure(t |
        ///                                 if t.multiplicity &lt;&gt; null then OrderedSet{}
        ///                                 else ownedSpecialization.general
        ///                                 )-&gt;select(multiplicity &lt;&gt; null).multiplicity-&gt;asOrderedSet()
        ///                                 endif
        /// </code>
        /// </remarks>
        /// <param name="typeSubject">
        /// The subject <see cref="IType"/>
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMultiplicity" />
        /// </returns>
        [Operation(name: nameof(IType.Multiplicities))]
        internal static List<IMultiplicity> ComputeMultiplicitiesOperation(this IType typeSubject)
        {
            if (typeSubject == null)
            {
                throw new ArgumentNullException(nameof(typeSubject));
            }

            if (typeSubject.multiplicity != null)
            {
                return [typeSubject.multiplicity];
            }

            var visited = new HashSet<IType> { typeSubject };
            var result = new List<IMultiplicity>();
            var queue = new Queue<IType>();

            foreach (var general in typeSubject.ownedSpecialization.Select(specialization => specialization.General).Where(x => x != null && visited.Add(x)))
            {
                queue.Enqueue(general);
            }

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();

                if (current.multiplicity != null)
                {
                    result.Add(current.multiplicity);
                    continue;
                }

                foreach (var general in current.ownedSpecialization.Select(specialization => specialization.General).Where(x => x != null && visited.Add(x)))
                {
                    queue.Enqueue(general);
                }
            }

            return result;
        }
    }
}
