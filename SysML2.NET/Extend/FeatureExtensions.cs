// ------------------------------------------------------------------------------------------------
// <copyright file="FeatureExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Core.POCO.Core.Features
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Connectors;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Kernel.Metadata;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Decorators;
    using SysML2.NET.Extensions;

    /// <summary>
    /// The <see cref="FeatureExtensions" /> class provides extensions methods for
    /// the <see cref="IFeature" /> interface
    /// </summary>
    internal static class FeatureExtensions
    {
        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// chainingFeature = ownedFeatureChaining.chainingFeature
        /// </code>
        /// The chainingFeatures of a Feature are the chainingFeatures of its ownedFeatureChainings.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.chainingFeature))]
        internal static List<IFeature> ComputeChainingFeature(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : [..featureSubject.OwnedRelationship.OfType<IFeatureChaining>().Select(fc => fc.ChainingFeature).Where(chainingFeature => chainingFeature != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// crossFeature =
        ///     if ownedCrossSubsetting = null then null
        ///     else
        ///     let chainingFeatures: Sequence(Feature) =
        ///     ownedCrossSubsetting.crossedFeature.chainingFeature in
        ///     if chainingFeatures-&gt;size() &lt; 2 then null
        ///     else chainingFeatures-&gt;at(2)
        ///     endif
        /// </code>
        /// The crossFeature of a Feature is the second chainingFeature of the crossedFeature of the ownedCrossSubsetting of the Feature, if any.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.crossFeature))]
        internal static IFeature ComputeCrossFeature(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var ownedCrossSubsetting = featureSubject.OwnedRelationship.OfType<ICrossSubsetting>().FirstOrDefault();

            var crossedFeature = ownedCrossSubsetting?.CrossedFeature;

            var chainingFeatures = crossedFeature?.chainingFeature;
            return chainingFeatures?.Count >= 2 ? chainingFeatures[1] : null;
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// No explicit OCL derivation rule in XMI. Derived from UML association semantics:
        /// endOwningType is the owningType but only when the owningFeatureMembership is an EndFeatureMembership.
        /// Since endOwningType subsets owningType, it must equal owningType when the condition holds, and be null otherwise.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.endOwningType))]
        internal static IType ComputeEndOwningType(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : featureSubject.OwningRelationship is IEndFeatureMembership efm
                    ? efm.OwningRelatedElement as IType
                    : null;
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// featureTarget = if chainingFeature-&gt;isEmpty() then self else chainingFeature-&gt;last() endif
        /// </code>
        /// If a Feature has no chainingFeatures, then its featureTarget is the Feature itself, otherwise the featureTarget is the last of the chainingFeatures.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.featureTarget))]
        internal static IFeature ComputeFeatureTarget(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var chainingFeatures = featureSubject.OwnedRelationship.OfType<IFeatureChaining>().ToList();

            return chainingFeatures.Count == 0
                ? featureSubject
                : chainingFeatures[^1].ChainingFeature;
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// featuringType =
        ///     let featuringTypes : OrderedSet(Type) =
        ///     typeFeaturing.type-&gt;asOrderedSet() in
        ///     if chainingFeature-&gt;isEmpty() then featuringTypes
        ///     else
        ///     featuringTypes-&gt;
        ///     union(chainingFeature-&gt;first().featuringType)-&gt;
        ///     asOrderedSet()
        ///     endif
        /// </code>
        /// The featuringTypes of a Feature include the featuringTypes of all the typeFeaturings of the Feature.
        /// If the Feature has chainingFeatures, then its featuringTypes also include the featuringTypes of the first chainingFeature.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.featuringType))]
        internal static List<IType> ComputeFeaturingType(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var featuringTypes = new List<IType>();
            var visited = new HashSet<IFeature>();

            for (var current = featureSubject; current != null && visited.Add(current); current = current.chainingFeature.FirstOrDefault())
            {
                featuringTypes.AddRange(current.OwnedRelationship
                    .OfType<ITypeFeaturing>()
                    .Where(typeFeaturing => ReferenceEquals(typeFeaturing.FeatureOfType, current))
                    .Select(typeFeaturing => typeFeaturing.FeaturingType)
                    .Where(featuringType => featuringType != null));
            }

            return [..featuringTypes.Distinct()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedCrossSubsetting =
        ///     let crossSubsettings: Sequence(CrossSubsetting) =
        ///     ownedSubsetting-&gt;selectByKind(CrossSubsetting) in
        ///     if crossSubsettings-&gt;isEmpty() then null
        ///     else crossSubsettings-&gt;first()
        ///     endif
        /// </code>
        /// The ownedCrossSubsetting of a Feature is the ownedSubsetting that is a CrossSubsetting, if any.
        /// A Feature must have at most one (validated by validateFeatureOwnedCrossSubsetting).
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedCrossSubsetting))]
        internal static ICrossSubsetting ComputeOwnedCrossSubsetting(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : featureSubject.OwnedRelationship.OfType<ICrossSubsetting>().FirstOrDefault();
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedFeatureChaining = ownedRelationship-&gt;selectByKind(FeatureChaining)
        /// </code>
        /// The ownedFeatureChainings of a Feature are the ownedRelationships that are FeatureChainings.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedFeatureChaining))]
        internal static List<IFeatureChaining> ComputeOwnedFeatureChaining(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : [..featureSubject.OwnedRelationship.OfType<IFeatureChaining>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedFeatureInverting = ownedRelationship-&gt;selectByKind(FeatureInverting)-&gt;
        ///     select(fi | fi.featureInverted = self)
        /// </code>
        /// The ownedFeatureInvertings of a Feature are its ownedRelationships that are FeatureInvertings
        /// and for which the Feature is the featureInverted.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedFeatureInverting))]
        internal static List<IFeatureInverting> ComputeOwnedFeatureInverting(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : [..featureSubject.OwnedRelationship.OfType<IFeatureInverting>().Where(fi => fi.FeatureInverted == featureSubject)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedRedefinition = ownedSubsetting-&gt;selectByKind(Redefinition)
        /// </code>
        /// The ownedRedefinitions of a Feature are its ownedSubsettings that are Redefinitions.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedRedefinition))]
        internal static List<IRedefinition> ComputeOwnedRedefinition(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : [..featureSubject.OwnedRelationship.OfType<IRedefinition>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedReferenceSubsetting =
        ///     let referenceSubsettings : OrderedSet(ReferenceSubsetting) =
        ///     ownedSubsetting-&gt;selectByKind(ReferenceSubsetting) in
        ///     if referenceSubsettings-&gt;isEmpty() then null
        ///     else referenceSubsettings-&gt;first() endif
        /// </code>
        /// The ownedReferenceSubsetting of a Feature is the first ownedSubsetting that is a ReferenceSubsetting (if any).
        /// A Feature must have at most one (validated by validateFeatureOwnedReferenceSubsetting).
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedReferenceSubsetting))]
        internal static IReferenceSubsetting ComputeOwnedReferenceSubsetting(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : featureSubject.OwnedRelationship.OfType<IReferenceSubsetting>().FirstOrDefault();
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedSubsetting = ownedSpecialization-&gt;selectByKind(Subsetting)
        /// </code>
        /// The ownedSubsettings of a Feature are its ownedSpecializations that are Subsettings.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedSubsetting))]
        internal static List<ISubsetting> ComputeOwnedSubsetting(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : [..featureSubject.OwnedRelationship.OfType<ISubsetting>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedTypeFeaturing = ownedRelationship-&gt;selectByKind(TypeFeaturing)-&gt;
        ///     select(tf | tf.featureOfType = self)
        /// </code>
        /// The ownedTypeFeaturings of a Feature are its ownedRelationships that are TypeFeaturings
        /// and which have the Feature as their featureOfType.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedTypeFeaturing))]
        internal static List<ITypeFeaturing> ComputeOwnedTypeFeaturing(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : [..featureSubject.OwnedRelationship.OfType<ITypeFeaturing>().Where(tf => tf.FeatureOfType == featureSubject)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedTyping = ownedGeneralization-&gt;selectByKind(FeatureTyping)
        /// </code>
        /// The ownedTypings of a Feature are its ownedSpecializations that are FeatureTypings.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.ownedTyping))]
        internal static List<IFeatureTyping> ComputeOwnedTyping(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : [..featureSubject.OwnedRelationship.OfType<IFeatureTyping>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// No explicit OCL derivation rule in XMI. Derived from UML association semantics:
        /// owningFeatureMembership is the owningRelationship of this Element, if that Relationship is a FeatureMembership.
        /// It subsets owningMembership (which is the owningRelationship if it is a Membership).
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.owningFeatureMembership))]
        internal static IFeatureMembership ComputeOwningFeatureMembership(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : featureSubject.OwningRelationship as IFeatureMembership;
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// No explicit OCL derivation rule in XMI. Derived from UML association semantics:
        /// owningType is the Type that is the owningType of the owningFeatureMembership of this Feature.
        /// Navigate through owningFeatureMembership to its owningType. Subsets typeWithFeature, owningNamespace, featuringType.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.owningType))]
        internal static IType ComputeOwningType(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : (featureSubject.OwningRelationship as IFeatureMembership)?.OwningRelatedElement as IType;
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// type =
        ///     let types : OrderedSet(Types) = OrderedSet{self}-&gt;
        ///     -- Note: The closure operation automatically handles circular relationships.
        ///     closure(typingFeatures()).typing.type-&gt;asOrderedSet() in
        ///     types-&gt;reject(t1 | types-&gt;exist(t2 | t2 &lt;&gt; t1 and t2.specializes(t1)))
        /// </code>
        /// The types of a Feature are the union of the types of its typings and the types of the Features it subsets,
        /// with all redundant supertypes removed. If the Feature has chainingFeatures, then the union also includes the types of the last chainingFeature.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(IFeature.type))]
        internal static List<IType> ComputeType(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var types = ComputeTypingFeatureClosure(featureSubject)
                .SelectMany(typingFeature => typingFeature.OwnedRelationship.OfType<IFeatureTyping>())
                .Select(featureTyping => featureTyping.Type)
                .Where(type => type != null)
                .Distinct()
                .ToList();

            return [..types.Where(candidate => !types.Any(other => other != candidate && other.Specializes(candidate)))];
        }

        /// <summary>
        /// Return the directionOf this Feature relative to the given type.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// type.directionOf(self)
        /// </code>
        /// Return the directionOf this Feature relative to the given type.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="type">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="FeatureDirectionKind" />
        /// </returns>
        [Operation(nameof(IFeature.DirectionFor))]
        internal static FeatureDirectionKind? ComputeDirectionForOperation(this IFeature featureSubject, IType type)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : type?.DirectionOf(featureSubject);
        }

        /// <summary>
        /// If a Feature has no declaredShortName or declaredName, then its effective shortName is given by the
        /// effective shortName of the Feature returned by the namingFeature() operation, if any.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if declaredShortName &lt;&gt; null or declaredName &lt;&gt; null then
        ///     declaredShortName
        /// else
        ///     let namingFeature : Feature = namingFeature() in
        ///     if namingFeature = null then
        ///         null
        ///     else
        ///         namingFeature.effectiveShortName()
        ///     endif
        /// endif
        /// </code>
        /// If a Feature has no declaredShortName or declaredName, then its effective shortName is given by the
        /// effective shortName of the Feature returned by the namingFeature() operation, if any.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected <see cref="string" />
        /// </returns>
        [Operation(nameof(IFeature.EffectiveShortName))]
        internal static string ComputeRedefinedEffectiveShortNameOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            return FindNamedFeature(featureSubject)?.DeclaredShortName;
        }

        /// <summary>
        /// If a Feature has no declaredName or declaredShortName                            , then its
        /// effective name is given by the effective name of the Feature returned by the namingFeature()
        /// operation, if any.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if declaredShortName &lt;&gt; null or declaredName &lt;&gt; null then
        ///     declaredName
        /// else
        ///     let namingFeature : Feature = namingFeature() in
        ///     if namingFeature = null then
        ///         null
        ///     else
        ///         namingFeature.effectiveName()
        ///     endif
        /// endif
        /// </code>
        /// If a Feature has no declaredName or declaredShortName, then its effective name is given by the
        /// effective name of the Feature returned by the namingFeature() operation, if any.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected <see cref="string" />
        /// </returns>
        [Operation(nameof(IFeature.EffectiveName))]
        internal static string ComputeRedefinedEffectiveNameOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            return FindNamedFeature(featureSubject)?.DeclaredName;
        }

        /// <summary>
        /// By default, the naming Feature of a Feature is given by its first redefinedFeature of its first
        /// ownedRedefinition, if any.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if ownedRedefinition-&gt;isEmpty() then
        ///     null
        /// else
        ///     ownedRedefinition-&gt;at(1).redefinedFeature
        /// endif
        /// </code>
        /// By default, the naming Feature of a Feature is given by its first redefinedFeature of its first ownedRedefinition, if any.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected <see cref="IFeature" />
        /// </returns>
        [Operation(nameof(IFeature.NamingFeature))]
        internal static IFeature ComputeNamingFeatureOperation(this IFeature featureSubject)
        {
            return featureSubject == null
                ? throw new ArgumentNullException(nameof(featureSubject))
                : featureSubject.OwnedRelationship.OfType<IRedefinition>().FirstOrDefault()?.RedefinedFeature;
        }

        /// <summary>
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// let supertypes : OrderedSet(Type) =
        ///     self.oclAsType(Type).supertypes(excludeImplied) in
        /// if featureTarget = self then supertypes
        /// else supertypes-&gt;append(featureTarget)
        /// endif
        /// </code>
        /// If featureTarget is not self (i.e., this Feature has chainingFeatures), then the featureTarget is appended to the supertypes.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="excludeImplied">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IType" />
        /// </returns>
        [Operation(nameof(IFeature.Supertypes))]
        internal static List<IType> ComputeRedefinedSupertypesOperation(this IFeature featureSubject, bool excludeImplied)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            // Inline Type-level supertypes to avoid recursion into the Feature override
            List<IType> supertypes;

            if (featureSubject.isConjugated)
            {
                var originalType = featureSubject.ownedConjugator?.OriginalType;
                supertypes = originalType != null ? [originalType] : [];
            }
            else
            {
                var specializations = featureSubject.OwnedRelationship.OfType<ISpecialization>();

                if (excludeImplied)
                {
                    specializations = specializations.Where(specialization => !specialization.IsImplied);
                }

                supertypes = [..specializations.Select(specialization => specialization.General).Where(general => general != null).Distinct()];
            }

            var featureTarget = featureSubject.featureTarget;

            if (featureTarget != null && !ReferenceEquals(featureTarget, featureSubject) && !supertypes.Contains(featureTarget))
            {
                supertypes.Add(featureTarget);
            }

            return supertypes;
        }

        /// <summary>
        /// Check whether this Feature directly redefines the given redefinedFeature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedRedefinition.redefinedFeature-&gt;includes(redefinedFeature)
        /// </code>
        /// Check whether this Feature directly redefines the given redefinedFeature.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="redefinedFeature">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.Redefines))]
        internal static bool ComputeRedefinesOperation(this IFeature featureSubject, IFeature redefinedFeature)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            return featureSubject.OwnedRelationship
                .OfType<IRedefinition>()
                .Any(r => r.RedefinedFeature == redefinedFeature);
        }

        /// <summary>
        /// Check whether this Feature directly redefines the named library Feature. libraryFeatureName must
        /// conform to the syntax of a KerML qualified name and must resolve to a Feature in global scope.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// let mem: Membership = resolveGlobal(libraryFeatureName) in
        /// mem &lt;&gt; null and mem.memberElement.oclIsKindOf(Feature) and
        /// redefines(mem.memberElement.oclAsType(Feature))
        /// </code>
        /// Check whether this Feature directly redefines the named library Feature. libraryFeatureName must
        /// conform to the syntax of a KerML qualified name and must resolve to a Feature in global scope.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="libraryFeatureName">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.RedefinesFromLibrary))]
        internal static bool ComputeRedefinesFromLibraryOperation(this IFeature featureSubject, string libraryFeatureName)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var membership = featureSubject.ResolveGlobal(libraryFeatureName);

            return membership?.MemberElement is IFeature libraryFeature
                   && featureSubject.OwnedRelationship
                       .OfType<IRedefinition>()
                       .Any(r => r.RedefinedFeature == libraryFeature);
        }

        /// <summary>
        /// Check whether this Feature directly or indirectly specializes a Feature whose last two
        /// chainingFeatures are the given Features first and second.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// allSuperTypes()-&gt;selectAsKind(Feature)-&gt;
        ///     exists(f | let n: Integer = f.chainingFeature-&gt;size() in
        ///         n &gt;= 2 and
        ///         f.chainingFeature-&gt;at(n-1) = first and
        ///         f.chainingFeature-&gt;at(n) = second)
        /// </code>
        /// Check whether this Feature directly or indirectly specializes a Feature whose last two chainingFeatures
        /// are the given Features first and second.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="first">
        /// No documentation provided
        /// </param>
        /// <param name="second">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.SubsetsChain))]
        internal static bool ComputeSubsetsChainOperation(this IFeature featureSubject, IFeature first, IFeature second)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            return featureSubject.AllSupertypes()
                .OfType<IFeature>()
                .Any(supertype =>
                {
                    var chainingFeatures = supertype.chainingFeature;
                    var chainingFeatureCount = chainingFeatures.Count;

                    return chainingFeatureCount >= 2
                           && ReferenceEquals(chainingFeatures[chainingFeatureCount - 2], first)
                           && ReferenceEquals(chainingFeatures[chainingFeatureCount - 1], second);
                });
        }

        /// <summary>
        /// A Feature is compatible with an otherType if it either directly or indirectly specializes the
        /// otherType or if the otherType is also a Feature and all of the following are true.
        /// <ol>
        ///  <li>
        ///  Neither this Feature or the otherType have any
        ///  ownedFeatures.
        ///  </li>
        ///  <li>
        ///  This Feature directly or indirectly redefines a
        ///  Feature that is also directly or indirectly redefined by the otherType.
        ///  </li>
        ///  <li>This Feature can access the otherType.                            </li>
        /// </ol>
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// specializes(otherType) or
        /// supertype.oclIsKindOf(Feature) and
        /// ownedFeature-&gt;isEmpty() and
        /// otherType.ownedFeature-&gt;isEmpty() and
        /// ownedRedefinitions.allRedefinedFeatures()-&gt;exists(f |
        ///     otherType.oclAsType(Feature).allRedefinedFeatures()-&gt;includes(f)) and
        /// canAccess(otherType.oclAsType(Feature))
        /// </code>
        /// A Feature is compatible with an otherType if it either directly or indirectly specializes the
        /// otherType or if the otherType is also a Feature and all of the following are true: (1) Neither has
        /// ownedFeatures. (2) They share a common allRedefinedFeature. (3) This Feature can access the otherType.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="otherType">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.IsCompatibleWith))]
        internal static bool ComputeRedefinedIsCompatibleWithOperation(this IFeature featureSubject, IType otherType)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            if (featureSubject.Specializes(otherType))
            {
                return true;
            }

            if (otherType is not IFeature otherFeature)
            {
                return false;
            }

            return HoldsBetween(FeatureAccessRule.IsCompatibleWith, featureSubject, otherFeature);
        }

        /// <summary>
        /// Return the Features used to determine the types of this Feature (other than this Feature itself). If
        /// this Feature is not conjugated, then the typingFeatures consist of all subsetted Features, except
        /// from CrossSubsetting, and the last chainingFeature (if any). If this Feature is conjugated, then the
        /// typingFeatures are only its originalType (if the originalType is a Feature).
        /// <strong>Note.</strong> CrossSubsetting is excluded from the determination of the type of a
        /// Feature in order to avoid circularity in the construction of implied CrossSubsetting relationships.
        /// The validateFeatureCrossFeatureType requires that the crossFeature of a Feature have the same type
        /// as the Feature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if not isConjugated then
        ///     let subsettedFeatures : OrderedSet(Feature) =
        ///         subsetting-&gt;reject(s | s.oclIsKindOf(CrossSubsetting)).subsettedFeatures in
        ///     if chainingFeature-&gt;isEmpty() or
        ///         subsettedFeature-&gt;includes(chainingFeature-&gt;last())
        ///     then subsettedFeatures
        ///     else subsettedFeatures-&gt;append(chainingFeature-&gt;last())
        ///     endif
        /// else if conjugator.originalType.oclIsKindOf(Feature) then
        ///     OrderedSet{conjugator.originalType.oclAsType(Feature)}
        /// else OrderedSet{}
        /// endif endif
        /// </code>
        /// Return the Features used to determine the types of this Feature (other than this Feature itself).
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IFeature" />
        /// </returns>
        [Operation(nameof(IFeature.TypingFeatures))]
        internal static List<IFeature> ComputeTypingFeaturesOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            if (!featureSubject.isConjugated)
            {
                var subsettedFeatures = featureSubject.OwnedRelationship
                    .OfType<ISubsetting>()
                    .Where(s => s is not ICrossSubsetting)
                    .Select(s => s.SubsettedFeature)
                    .Where(f => f != null)
                    .Distinct()
                    .ToList();

                var chainingFeatures = featureSubject.chainingFeature;

                if (chainingFeatures.Count > 0 && !subsettedFeatures.Contains(chainingFeatures[^1]))
                {
                    subsettedFeatures.Add(chainingFeatures[^1]);
                }

                return subsettedFeatures;
            }

            var conjugator = featureSubject.ownedConjugator;

            if (conjugator?.OriginalType is IFeature originalFeature)
            {
                return [originalFeature];
            }

            return [];
        }

        /// <summary>
        /// If isCartesianProduct is true, then return the list of Types whose Cartesian product can be
        /// represented by this Feature. (If isCartesianProduct is not true, the operation will still return a
        /// valid value, it will just not represent anything useful.)
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// featuringType-&gt;select(t | t.owner &lt;&gt; self)-&gt;
        ///     union(featuringType-&gt;select(t | t.owner = self)-&gt;
        ///         selectByKind(Feature).asCartesianProduct())-&gt;
        ///     union(type)
        /// </code>
        /// If isCartesianProduct is true, then return the list of Types whose Cartesian product can be
        /// represented by this Feature. (If isCartesianProduct is not true, the operation will still return a
        /// valid value, it will just not represent anything useful.)
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IType" />
        /// </returns>
        [Operation(nameof(IFeature.AsCartesianProduct))]
        internal static List<IType> ComputeAsCartesianProductOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var result = new List<IType>();
            var visited = new HashSet<IFeature>();
            var pending = new Stack<(IFeature Feature, bool AreFeaturingTypesAdded)>();
            pending.Push((featureSubject, false));

            while (pending.TryPop(out var step))
            {
                if (step.AreFeaturingTypesAdded)
                {
                    result.AddRange(step.Feature.type);
                    continue;
                }

                if (!visited.Add(step.Feature))
                {
                    continue;
                }

                var featuringTypes = step.Feature.featuringType.ToLookup(featuringType => ReferenceEquals(featuringType.owner, step.Feature));
                result.AddRange(featuringTypes[false]);
                pending.Push((step.Feature, true));

                foreach (var ownedFeaturingType in featuringTypes[true].OfType<IFeature>().Reverse())
                {
                    pending.Push((ownedFeaturingType, false));
                }
            }

            return [..result.Distinct()];
        }

        /// <summary>
        /// Check whether this Feature can be used to represent a Cartesian product of Types.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// type-&gt;size() = 1 and
        /// featuringType.size() = 1 and
        /// (featuringType.first().owner = self implies
        ///     featuringType.first().oclIsKindOf(Feature) and
        ///     featuringType.first().oclAsType(Feature).isCartesianProduct())
        /// </code>
        /// Check whether this Feature can be used to represent a Cartesian product of Types.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.IsCartesianProduct))]
        internal static bool ComputeIsCartesianProductOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var visited = new HashSet<IFeature>();

            for (var current = featureSubject; current != null && visited.Add(current); current = current.featuringType[0] as IFeature)
            {
                if (current.type.Count != 1 || current.featuringType.Count != 1)
                {
                    return false;
                }

                if (current.featuringType[0].owner != current)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Return whether this Feature is an owned cross Feature of an end Feature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// owningNamespace &lt;&gt; null and
        /// owningNamespace.oclIsKindOf(Feature) and
        /// owningNamespace.oclAsType(Feature).ownedCrossFeature() = self
        /// </code>
        /// Return whether this Feature is an owned cross Feature of an end Feature.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.IsOwnedCrossFeature))]
        internal static bool ComputeIsOwnedCrossFeatureOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            return featureSubject.owningNamespace is IFeature owningFeature
                   && owningFeature.OwnedCrossFeature() == featureSubject;
        }

        /// <summary>
        /// If this Feature is an end Feature of its owningType, then return the first ownedMember of the
        /// Feature that is a Feature, but not a Multiplicity, MetadataFeature, or BindingConnector, and whose
        /// owningMembership is not a FeatureMembership or FeatureValue. If this exists, it is the crossFeature
        /// of the end Feature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if not isEnd or owningType = null then null
        /// else
        ///     let ownedMemberFeatures: Sequence(Feature) =
        ///         ownedMember-&gt;selectByKind(Feature)-&gt;
        ///             reject(oclIsKindOf(Multiplicity) or
        ///                    oclIsKindOf(MetadataFeature) or
        ///                    oclIsKindOf(BindingConnector))-&gt;
        ///             reject(owningMembership.oclIsKindOf(FeatureMembership) or
        ///                    owningMembership.oclIsKindOf(FeatureValue)) in
        ///     if ownedMemberFeatures.isEmpty() then null
        ///     else ownedMemberFeatures-&gt;first()
        ///     endif
        /// endif
        /// </code>
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected <see cref="IFeature" />
        /// </returns>
        [Operation(nameof(IFeature.OwnedCrossFeature))]
        internal static IFeature ComputeOwnedCrossFeatureOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            if (!featureSubject.IsEnd || featureSubject.owningType == null)
            {
                return null;
            }

            return featureSubject.OwnedRelationship
                .OfType<IOwningMembership>()
                .Where(owningMembership => owningMembership is not IFeatureMembership and not IFeatureValue)
                .SelectMany(owningMembership => owningMembership.OwnedRelatedElement)
                .OfType<IFeature>()
                .FirstOrDefault(ownedMemberFeature => ownedMemberFeature is not IMultiplicity
                    and not IMetadataFeature
                    and not IBindingConnector);
        }

        /// <summary>
        /// Return this Feature and all the Features that are directly or indirectly Redefined by this Feature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedRedefinition.redefinedFeature-&gt;
        ///     closure(ownedRedefinition.redefinedFeature)-&gt;
        ///     asOrderedSet()-&gt;prepend(self)
        /// </code>
        /// Return this Feature and all the Features that are directly or indirectly Redefined by this Feature.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IFeature" />
        /// </returns>
        [Operation(nameof(IFeature.AllRedefinedFeatures))]
        internal static List<IFeature> ComputeAllRedefinedFeaturesOperation(this IFeature featureSubject)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            var result = new List<IFeature> { featureSubject };
            var visited = new HashSet<IFeature> { featureSubject };
            var queue = new Queue<IFeature>();

            foreach (var redefinition in featureSubject.OwnedRelationship.OfType<IRedefinition>())
            {
                if (redefinition.RedefinedFeature != null && visited.Add(redefinition.RedefinedFeature))
                {
                    queue.Enqueue(redefinition.RedefinedFeature);
                }
            }

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                result.Add(current);

                foreach (var redefinition in current.OwnedRelationship.OfType<IRedefinition>())
                {
                    if (redefinition.RedefinedFeature != null && visited.Add(redefinition.RedefinedFeature))
                    {
                        queue.Enqueue(redefinition.RedefinedFeature);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Return if the featuringTypes of this Feature are compatible with the given type. If type is null,
        /// then check if this Feature is explicitly or implicitly featured by Base::Anything. If this Feature
        /// has isVariable = true, then also consider it to be featured within its owningType. If this Feature
        /// is a feature chain whose first chainingFeature has isVariable = true, then also consider it to be
        /// featured within the owningType of its first chainingFeature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if type = null then
        ///     featuringType-&gt;forAll(f | f = resolveGlobal('Base::Anything').memberElement)
        /// else
        ///     featuringType-&gt;forAll(f | type.isCompatibleWith(f)) or
        ///     isVariable and type.specializes(owningType) or
        ///     chainingFeature-&gt;notEmpty() and chainingFeature-&gt;first().isVariable and
        ///     type.specializes(chainingFeature-&gt;first().owningType)
        /// endif
        /// </code>
        /// Return if the featuringTypes of this Feature are compatible with the given type. If type is null,
        /// then check if this Feature is explicitly or implicitly featured by Base::Anything.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="type">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.IsFeaturedWithin))]
        internal static bool ComputeIsFeaturedWithinOperation(this IFeature featureSubject, IType type)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            if (type == null)
            {
                var anythingMembership = featureSubject.ResolveGlobal("Base::Anything");
                var anythingElement = anythingMembership?.MemberElement;

                return featureSubject.featuringType.All(f => f == anythingElement);
            }

            if (featureSubject.featuringType.All(f => type.IsCompatibleWith(f)))
            {
                return true;
            }

            return IsVariableFeatureOf(featureSubject, type);
        }

        /// <summary>
        /// A Feature can access another feature if the other feature is featured within one of the direct or
        /// indirect featuringTypes of this Feature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// let anythingType: Element =
        ///     subsettingFeature.resolveGlobal('Base::Anything').memberElement in
        /// let allFeaturingTypes : Sequence(Type) =
        ///     featuringTypes-&gt;closure(t |
        ///         if not t.oclIsKindOf(Feature) then Sequence{}
        ///         else
        ///         let featuringTypes : OrderedSet(Type) = t.oclAsType(Feature).featuringType in
        ///         if featuringTypes-&gt;isEmpty() then Sequence{anythingType}
        ///         else featuringTypes
        ///         endif
        ///         endif) in
        /// allFeaturingTypes-&gt;exists(t | feature.isFeaturedWithin(t))
        /// </code>
        /// A Feature can access another feature if the other feature is featured within one of the direct or
        /// indirect featuringTypes of this Feature.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="feature">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.CanAccess))]
        internal static bool ComputeCanAccessOperation(this IFeature featureSubject, IFeature feature)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            return HoldsBetween(FeatureAccessRule.CanAccess, featureSubject, feature);
        }

        /// <summary>
        /// Return whether the given type must be a featuringType of this Feature. If this Feature has
        /// isVariable = false, then return true if the type is the owningType of the Feature. If isVariable =
        /// true, then return true if the type is a Feature representing the snapshots of the owningType of this
        /// Feature.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// owningType &lt;&gt; null and
        /// if not isVariable then type = owningType
        /// else if owningType = resolveGlobal('Occurrences::Occurrence').memberElement then
        ///     type = resolveGlobal('Occurrences::Occurrence::snapshots').memberElement
        /// else
        ///     type.oclIsKindOf(Feature) and
        ///     let feature : Feature = type.oclAsType(Feature) in
        ///     feature.featuringType-&gt;includes(owningType) and
        ///     feature.redefinesFromLibrary('Occurrences::Occurrence::snapshots')
        /// endif
        /// </code>
        /// Return whether the given type must be a featuringType of this Feature. If this Feature has
        /// isVariable = false, then return true if the type is the owningType of the Feature. If isVariable =
        /// true, then return true if the type is a Feature representing the snapshots of the owningType of this Feature.
        /// </remarks>
        /// <param name="featureSubject">
        /// The subject <see cref="IFeature" />
        /// </param>
        /// <param name="type">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="bool" />
        /// </returns>
        [Operation(nameof(IFeature.IsFeaturingType))]
        internal static bool ComputeIsFeaturingTypeOperation(this IFeature featureSubject, IType type)
        {
            if (featureSubject == null)
            {
                throw new ArgumentNullException(nameof(featureSubject));
            }

            if (featureSubject.owningType == null)
            {
                return false;
            }

            if (!featureSubject.IsVariable)
            {
                return type == featureSubject.owningType;
            }

            var occurrenceMembership = featureSubject.ResolveGlobal("Occurrences::Occurrence");

            if (occurrenceMembership?.MemberElement == featureSubject.owningType)
            {
                var snapshotsMembership = featureSubject.ResolveGlobal("Occurrences::Occurrence::snapshots");
                return snapshotsMembership?.MemberElement == type;
            }

            return type is IFeature typeFeature
                   && typeFeature.featuringType.Contains(featureSubject.owningType)
                   && typeFeature.RedefinesFromLibrary("Occurrences::Occurrence::snapshots");
        }

        /// <summary>
        /// The mutually dependent rules that decide whether one Feature can access another.
        /// </summary>
        private enum FeatureAccessRule
        {
            /// <summary>
            /// Feature::isCompatibleWith
            /// </summary>
            IsCompatibleWith,

            /// <summary>
            /// Feature::canAccess
            /// </summary>
            CanAccess,

            /// <summary>
            /// The accessed Feature is featured within a Type or within one of the Types that transitively feature it
            /// </summary>
            IsFeaturedWithinReach
        }

        /// <summary>
        /// Determines whether a Feature, or the first Feature of its chain, is a variable Feature owned by a generalization of a Type.
        /// </summary>
        /// <param name="feature">
        /// The <see cref="IFeature"/>
        /// </param>
        /// <param name="type">
        /// The <see cref="IType"/>
        /// </param>
        /// <returns>
        /// True when it is
        /// </returns>
        private static bool IsVariableFeatureOf(IFeature feature, IType type)
        {
            return IsVariableAndOwnedByGeneralization(feature)
                   || (feature.chainingFeature.FirstOrDefault() is { } firstChaining && IsVariableAndOwnedByGeneralization(firstChaining));

            bool IsVariableAndOwnedByGeneralization(IFeature candidate)
            {
                return candidate.IsVariable && candidate.owningType != null && type.Specializes(candidate.owningType);
            }
        }

        /// <summary>
        /// Determines whether two Features have no owned Features and share a redefined Feature.
        /// </summary>
        /// <param name="feature">
        /// The first <see cref="IFeature"/>
        /// </param>
        /// <param name="otherFeature">
        /// The second <see cref="IFeature"/>
        /// </param>
        /// <returns>
        /// True when they do
        /// </returns>
        private static bool HasCommonRedefinition(IFeature feature, IFeature otherFeature)
        {
            if (feature.ownedFeature.Count != 0 || otherFeature.ownedFeature.Count != 0)
            {
                return false;
            }

            var redefinedFeatures = feature.OwnedRelationship
                .OfType<IRedefinition>()
                .Where(redefinition => redefinition.RedefinedFeature != null)
                .SelectMany(redefinition => redefinition.RedefinedFeature.AllRedefinedFeatures())
                .ToHashSet();

            return otherFeature.AllRedefinedFeatures().Any(redefinedFeatures.Contains);
        }

        /// <summary>
        /// Determines whether a <see cref="FeatureAccessRule"/> holds between two Features.
        /// </summary>
        /// <param name="rule">
        /// The <see cref="FeatureAccessRule"/>
        /// </param>
        /// <param name="subject">
        /// The <see cref="IFeature"/> the rule starts from
        /// </param>
        /// <param name="feature">
        /// The <see cref="IFeature"/> the rule is about
        /// </param>
        /// <returns>
        /// True when it holds
        /// </returns>
        private static bool HoldsBetween(FeatureAccessRule rule, IFeature subject, IFeature feature)
        {
            return LeastFixedPoint.Holds<(FeatureAccessRule, IType, IFeature, IType)>((rule, subject, feature, null), QueryAccessAlternatives);
        }

        /// <summary>
        /// Returns the alternatives under which a <see cref="FeatureAccessRule"/> holds, for <see cref="LeastFixedPoint"/>.
        /// </summary>
        /// <param name="node">
        /// The rule, the Type or Feature it starts from, the Feature it is about, and Base::Anything where the rule needs it
        /// </param>
        /// <returns>
        /// The alternatives, each listing the nodes that must all hold
        /// </returns>
        private static IEnumerable<IReadOnlyCollection<(FeatureAccessRule Rule, IType Subject, IFeature Feature, IType Anything)>> QueryAccessAlternatives(
            (FeatureAccessRule Rule, IType Subject, IFeature Feature, IType Anything) node)
        {
            var (rule, subject, feature, anything) = node;
            var subjectFeature = subject as IFeature;

            switch (rule)
            {
                case FeatureAccessRule.IsCompatibleWith when subject.Specializes(feature):
                    return [[]];

                case FeatureAccessRule.IsCompatibleWith:
                    return HasCommonRedefinition(subjectFeature, feature) ? [[(FeatureAccessRule.CanAccess, subject, feature, null)]] : [];

                case FeatureAccessRule.CanAccess:
                    var resolvedAnything = subjectFeature.ResolveGlobal("Base::Anything")?.MemberElement as IType;

                    return WithinReachOf(subjectFeature.featuringType, resolvedAnything);
            }

            if (IsVariableFeatureOf(feature, subject))
            {
                return [[]];
            }

            List<IType> outerTypes = subjectFeature?.featuringType ?? [];

            if (subjectFeature != null && outerTypes.Count == 0 && anything != null)
            {
                outerTypes = [anything];
            }

            var alternatives = WithinReachOf(outerTypes, anything);
            var undecidedTypes = feature.featuringType.Where(featuringType => !subject.Specializes(featuringType)).ToList();

            return undecidedTypes.All(featuringType => subjectFeature != null && featuringType is IFeature)
                ? alternatives.Append([..undecidedTypes.OfType<IFeature>().Select(featuringType => (FeatureAccessRule.IsCompatibleWith, subject, featuringType, (IType)null))])
                : alternatives;

            IEnumerable<IReadOnlyCollection<(FeatureAccessRule, IType, IFeature, IType)>> WithinReachOf(List<IType> types, IType reachedAnything)
            {
                return types.Select(type => new[] { (FeatureAccessRule.IsFeaturedWithinReach, type, feature, reachedAnything) });
            }
        }

        /// <summary>
        /// Finds the Feature that supplies the effective names of a Feature: itself when it declares one, else the first that does along its naming Features.
        /// </summary>
        /// <param name="start">
        /// The <see cref="IFeature"/> to name
        /// </param>
        /// <returns>
        /// The naming <see cref="IFeature"/>, or null when no Feature declares a name
        /// </returns>
        private static IFeature FindNamedFeature(IFeature start)
        {
            if (DeclaresName(start))
            {
                return start;
            }

            var visited = new HashSet<IFeature> { start };
            var current = start.NamingFeature();

            while (current != null && !DeclaresName(current))
            {
                current = visited.Add(current) ? current.NamingFeature() : null;
            }

            return current;

            static bool DeclaresName(IFeature feature) => feature.DeclaredShortName != null || feature.DeclaredName != null;
        }

        /// <summary>
        /// Computes the reflexive-transitive closure of <paramref name="start" /> over
        /// <see cref="IFeature.TypingFeatures" />, using a visited set for cycle protection.
        /// </summary>
        /// <param name="start">
        /// The seed <see cref="IFeature" />, which is itself included in the result.
        /// </param>
        /// <returns>
        /// The seed and every transitively typing Feature, in breadth-first order.
        /// </returns>
        /// <remarks>
        /// <see cref="IFeature.TypingFeatures" /> returns the typing Features "other than this Feature
        /// itself" (KerML §8.3.3.3.4), so the seed reaches the result only through the closure's source and
        /// must be included for the Feature's own FeatureTypings to count.
        /// </remarks>
        private static List<IFeature> ComputeTypingFeatureClosure(IFeature start)
        {
            var visited = new HashSet<IFeature> { start };
            var result = new List<IFeature> { start };
            var queue = new Queue<IFeature>();

            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();

                foreach (var typingFeature in current.TypingFeatures().Where(typingFeature => typingFeature != null && visited.Add(typingFeature)))
                {
                    queue.Enqueue(typingFeature);
                    result.Add(typingFeature);
                }
            }

            return result;
        }
    }
}
