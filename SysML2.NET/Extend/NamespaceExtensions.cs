// ------------------------------------------------------------------------------------------------
// <copyright file="NamespaceExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Core.POCO.Root.Namespaces
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Decorators;
    using SysML2.NET.Extensions;

    /// <summary>
    /// The <see cref="NamespaceExtensions" /> class provides extensions methods for
    /// the <see cref="INamespace" /> interface
    /// </summary>
    internal static class NamespaceExtensions
    {
        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// importedMembership = importedMemberships(Set{})
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(INamespace.importedMembership))]
        internal static List<IMembership> ComputeImportedMembership(this INamespace namespaceSubject)
        {
            return namespaceSubject == null ? throw new ArgumentNullException(nameof(namespaceSubject)) : namespaceSubject.ImportedMemberships([]);
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// member = membership.memberElement
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(INamespace.member))]
        internal static List<IElement> ComputeMember(this INamespace namespaceSubject)
        {
            return namespaceSubject == null ? throw new ArgumentNullException(nameof(namespaceSubject)) : [..namespaceSubject.membership.Select(x => x.MemberElement).Where(element => element != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(INamespace.membership))]
        internal static List<IMembership> ComputeMembership(this INamespace namespaceSubject)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            // `membership` is a derived UNION; its subsets are ownedMembership, importedMembership and —
            // only when the Namespace is a Type — inheritedMembership. KerML §8.2.3.5.3: memberships
            // "include owned, imported and (if the Namespace is a Type) inherited". Each subset is taken
            // from its own derived property rather than re-deriving it here.
            var result = namespaceSubject.ownedMembership.Union(namespaceSubject.importedMembership);

            return namespaceSubject is IType typeSubject
                ? [..result.Union(typeSubject.inheritedMembership)]
                : [..result];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedImport = ownedRelationship-&gt;selectByKind(Import)
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(INamespace.ownedImport))]
        internal static List<IImport> ComputeOwnedImport(this INamespace namespaceSubject)
        {
            return namespaceSubject == null ? throw new ArgumentNullException(nameof(namespaceSubject)) : [..namespaceSubject.OwnedRelationship.OfType<IImport>()];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedMember = ownedMembership-&gt;selectByKind(OwningMembership).ownedMemberElement
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(INamespace.ownedMember))]
        internal static List<IElement> ComputeOwnedMember(this INamespace namespaceSubject)
        {
            return namespaceSubject == null
                ? throw new ArgumentNullException(nameof(namespaceSubject))
                : [..namespaceSubject.ownedMembership.OfType<IOwningMembership>().Select(x => x.ownedMemberElement).Where(element => element != null)];
        }

        /// <summary>
        /// Computes the derived property.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedMembership = ownedRelationship-&gt;selectByKind(Membership)
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <returns>
        /// the computed result
        /// </returns>
        [DerivedProperty(nameof(INamespace.ownedMembership))]
        internal static List<IMembership> ComputeOwnedMembership(this INamespace namespaceSubject)
        {
            return namespaceSubject == null ? throw new ArgumentNullException(nameof(namespaceSubject)) : [..namespaceSubject.OwnedRelationship.OfType<IMembership>()];
        }

        /// <summary>
        /// Return the names of the given element as it is known in this Namespace.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// let elementMemberships : Sequence(Membership) = memberships-&gt;select(memberElement = element) in
        /// memberships.memberShortName-&gt;union(memberships.memberName)-&gt;asSet()
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="element">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="string" />
        /// </returns>
        [Operation(nameof(INamespace.NamesOf))]
        internal static List<string> ComputeNamesOfOperation(this INamespace namespaceSubject, IElement element)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (element == null)
            {
                throw new ArgumentNullException(nameof(element));
            }

            var elementMemberships = namespaceSubject.membership
                .Where(membership => ReferenceEquals(membership.MemberElement, element))
                .ToList();

            return
            [
                ..elementMemberships.Select(membership => membership.MemberShortName)
                    .Union(elementMemberships.Select(membership => membership.MemberName))
                    .Where(name => !string.IsNullOrWhiteSpace(name))
            ];
        }

        /// <summary>
        /// Returns this visibility of mem relative to this Namespace. If mem is an importedMembership, this is
        /// the visibility of its Import. Otherwise it is the visibility of the Membership itself.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if importedMembership-&gt;includes(mem) then
        ///     ownedImport-&gt;select(importedMemberships(Set{})-&gt;includes(mem)).first().visibility
        /// else
        ///     if memberships-&gt;includes(mem) then mem.visibility
        ///     else VisibilityKind::private endif
        /// endif
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="mem">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="VisibilityKind" />
        /// </returns>
        [Operation(nameof(INamespace.VisibilityOf))]
        internal static VisibilityKind ComputeVisibilityOfOperation(this INamespace namespaceSubject, IMembership mem)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (mem == null)
            {
                throw new ArgumentNullException(nameof(mem));
            }

            if (namespaceSubject.importedMembership.Contains(mem))
            {
                var declaringImport = namespaceSubject.ownedImport.FirstOrDefault(ownedImport => ownedImport.ImportedMemberships([]).Contains(mem));

                if (declaringImport != null)
                {
                    return declaringImport.Visibility;
                }
            }

            return namespaceSubject.membership.Contains(mem) ? mem.Visibility : VisibilityKind.Private;
        }

        /// <summary>
        /// If includeAll = true, then return all the Memberships of this Namespace. Otherwise, return only the
        /// publicly visible Memberships of this Namespace, including ownedMemberships that have a visibility of
        /// public and Memberships imported with a visibility of public. If isRecursive = true, also recursively
        /// include all visible Memberships of any public owned Namespaces, or, if IncludeAll = true, all
        /// Memberships of all owned Namespaces. When computing imported Memberships, ignore this Namespace and
        /// any Namespaces in the given excluded set.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// let visibleMemberships : OrderedSet(Membership) =
        ///     if includeAll then membershipsOfVisibility(null, excluded)
        ///     else membershipsOfVisibility(VisibilityKind::public, excluded) endif
        /// in
        /// if not isRecursive then visibleMemberships
        /// else visibleMemberships-&gt;union(
        ///     ownedMember-&gt;selectAsKind(Namespace).
        ///     select(includeAll or owningMembership.visibility = VisibilityKind::public)-&gt;
        ///     visibleMemberships(excluded-&gt;including(self), true, includeAll))
        /// endif
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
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
        [Operation(nameof(INamespace.VisibleMemberships))]
        internal static List<IMembership> ComputeVisibleMembershipsOperation(this INamespace namespaceSubject, List<INamespace> excluded, bool isRecursive, bool includeAll)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (!DerivationGuard.HasSufficientStack)
            {
                return DerivationGuard.ContinueOnNewStack((namespaceSubject, excluded, isRecursive, includeAll),
                    static state => state.namespaceSubject.ComputeVisibleMembershipsOperation(state.excluded, state.isRecursive, state.includeAll));
            }

            var safeExcluded = ExcludedNamespaces.From(excluded);

            // Sourced from membershipsOfVisibility — NOT from `membership`. For a Type the two differ:
            // `membership` carries inheritedMembership, which Type::visibleMemberships adds back separately
            // with the excluded set threaded in. Reading `membership` here would double-count the inherited
            // part and drop that cycle guard.
            var result = namespaceSubject.MembershipsOfVisibility(includeAll ? null : VisibilityKind.Public, safeExcluded);

            if (!isRecursive)
            {
                return result;
            }

            // `excluded->including(self)`: descending into a nested Namespace must not round-trip back into
            // this one. KerML §8.2.3.5.1 makes that guard normative — a nested Namespace importing its own
            // owner would otherwise re-export this Namespace's members, private ones included when the
            // Import is `import all`.
            var excludedWithSelf = safeExcluded.Including(namespaceSubject);
            var selfAndOwningNamespaces = QuerySelfAndOwningNamespaces(namespaceSubject).ToHashSet();

            var nestedNamespaces = namespaceSubject.ownedMembership
                .OfType<IOwningMembership>()
                .Where(mem => includeAll || mem.Visibility == VisibilityKind.Public)
                .Select(mem => mem.ownedMemberElement)
                .OfType<INamespace>()
                .Where(nestedNamespace => !selfAndOwningNamespaces.Contains(nestedNamespace)
                                          || !excludedWithSelf.Excludes(nestedNamespace));

            return
            [
                ..result.Union(nestedNamespaces.SelectMany(nestedNamespace => excludedWithSelf.QueryVisibleMemberships(nestedNamespace, true, includeAll)))
            ];
        }

        /// <summary>
        /// Derive the imported Memberships of this Namespace as the importedMembership of all ownedImports,
        /// excluding those Imports whose importOwningNamespace is in the excluded set, and excluding
        /// Memberships that have distinguisibility collisions with each other or with any ownedMembership.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedImport.importedMemberships(excluded-&gt;including(self))
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="excluded">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMembership" />
        /// </returns>
        [Operation(nameof(INamespace.ImportedMemberships))]
        internal static List<IMembership> ComputeImportedMembershipsOperation(this INamespace namespaceSubject, List<INamespace> excluded)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            var resolution = ImportResolution.For(namespaceSubject, excluded);

            var importedMemberships = namespaceSubject.ownedImport
                .SelectMany(resolution.QueryImportedMemberships)
                .Distinct()
                .ToList();

            if (importedMemberships.Count == 0)
            {
                return importedMemberships;
            }

            var ownedMemberships = namespaceSubject.ownedMembership;
            var ownedMembershipsByName = CreateNameLookup(ownedMemberships);
            var importedMembershipsByName = CreateNameLookup(importedMemberships);

            var distinguishableMemberships = importedMemberships
                .Where(import => QueryNames(import).All(name =>
                    ownedMembershipsByName[name].All(import.IsDistinguishableFrom)
                    && importedMembershipsByName[name].All(other => other == import || import.IsDistinguishableFrom(other))))
                .ToList();

            // A Membership that an import cycle brings back to its owner is left out whichever path is taken.
            if (distinguishableMemberships.Count != importedMemberships.Count
                && importedMemberships.Except(distinguishableMemberships).Except(ownedMemberships).Any())
            {
                resolution.RecordPathDependence();
            }

            return distinguishableMemberships;
        }

        /// <summary>
        /// If visibility is not null, return the Memberships of this Namespace with the given visibility,
        /// including ownedMemberships with the given visibility and Memberships imported with the given
        /// visibility. If visibility is null, return all ownedMemberships and imported Memberships regardless
        /// of visibility. When computing imported Memberships, ignore this Namespace and any Namespaces in the
        /// given excluded set.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// ownedMembership-&gt;select(mem | visibility = null or mem.visibility = visibility)-&gt;union(
        ///     ownedImport-&gt;select(imp | visibility = null or imp.visibility = visibility).
        ///     importedMemberships(excluded-&gt;including(self)))
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="visibility">
        /// No documentation provided
        /// </param>
        /// <param name="excluded">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected collection of <see cref="IMembership" />
        /// </returns>
        [Operation(nameof(INamespace.MembershipsOfVisibility))]
        internal static List<IMembership> ComputeMembershipsOfVisibilityOperation(this INamespace namespaceSubject, VisibilityKind? visibility, List<INamespace> excluded)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            var result = new List<IMembership>(
                namespaceSubject.ownedMembership.Where(mem => visibility == null || mem.Visibility == visibility.Value));

            var visibleImports = namespaceSubject.ownedImport.Where(import => visibility == null || import.Visibility == visibility.Value).ToList();

            if (visibleImports.Count == 0)
            {
                return result;
            }

            var resolution = ImportResolution.For(namespaceSubject, excluded);
            var membershipsOfVisibleImports = visibleImports.SelectMany(resolution.QueryImportedMemberships).ToHashSet();

            // KerML §8.2.3.5.1: importedMemberships also drops the Memberships that are not distinguishable.
            result.AddRange(resolution.QueryImportedMemberships().Where(membershipsOfVisibleImports.Contains));

            return result;
        }

        /// <summary>
        /// Resolve the given qualified name to the named Membership (if any), starting with this Namespace as
        /// the local scope. The qualified name string must conform to the concrete syntax of the KerML textual
        /// notation. According to the KerML name resolution rules every qualified name will resolve to either a
        /// single Membership, or to none.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// let qualification : String = qualificationOf(qualifiedName) in
        /// let name : String = unqualifiedNameOf(qualifiedName) in
        /// if qualification = null then resolveLocal(name)
        /// else
        ///     if qualification = '$' then resolveGlobal(name)
        ///     else
        ///         let namespaceMembership : Membership = resolve(qualification) in
        ///         if namespaceMembership = null or
        ///             not namespaceMembership.memberElement.oclIsKindOf(Namespace) then null
        ///         else namespaceMembership.memberElement.oclAsType(Namespace).resolveVisible(name)
        ///         endif
        ///     endif
        /// endif
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="qualifiedName">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="IMembership" />
        /// </returns>
        [Operation(nameof(INamespace.Resolve))]
        internal static IMembership ComputeResolveOperation(this INamespace namespaceSubject, string qualifiedName)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (string.IsNullOrWhiteSpace(qualifiedName))
            {
                return null;
            }

            var pendingNames = new Stack<string>();
            var remainingName = qualifiedName;
            var qualification = namespaceSubject.QualificationOf(remainingName);

            while (qualification != null && qualification != "$")
            {
                pendingNames.Push(namespaceSubject.UnqualifiedNameOf(remainingName));
                remainingName = qualification;
                qualification = namespaceSubject.QualificationOf(remainingName);
            }

            var simpleName = namespaceSubject.UnqualifiedNameOf(remainingName);
            var resolved = qualification == null ? namespaceSubject.ResolveLocal(simpleName) : namespaceSubject.ResolveGlobal(simpleName);

            while (pendingNames.TryPop(out var pendingName))
            {
                if (resolved?.MemberElement is not INamespace qualificationNamespace)
                {
                    return null;
                }

                resolved = qualificationNamespace.ResolveVisible(pendingName);
            }

            return resolved;
        }

        /// <summary>
        /// Resolve the given qualified name to the named Membership (if any) in the effective global Namespace
        /// that is the outermost naming scope. The qualified name string must conform to the concrete syntax of
        /// the KerML textual notation.
        /// </summary>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="qualifiedName">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="IMembership" />
        /// </returns>
        [Operation(nameof(INamespace.ResolveGlobal))]
        internal static IMembership ComputeResolveGlobalOperation(this INamespace namespaceSubject, string qualifiedName)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (string.IsNullOrWhiteSpace(qualifiedName))
            {
                return null;
            }

            var rootNamespace = QuerySelfAndOwningNamespaces(namespaceSubject).Last();
            var qualification = rootNamespace.QualificationOf(qualifiedName);
            var simpleName = rootNamespace.UnqualifiedNameOf(qualifiedName);

            if (qualification == null)
            {
                return rootNamespace.ResolveVisible(simpleName);
            }

            var qualificationMembership = rootNamespace.Resolve(qualification);

            if (qualificationMembership?.MemberElement is INamespace qualificationNamespace)
            {
                return qualificationNamespace.ResolveVisible(simpleName);
            }

            return null;
        }

        /// <summary>
        /// Resolve a simple name starting with this Namespace as the local scope, and continuing with
        /// containing outer scopes as necessary. However, if this Namespace is a root Namespace, then the
        /// resolution is done directly in global scope.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// if owningNamespace = null then resolveGlobal(name)
        /// else
        ///     let memberships : Membership = membership-&gt;select(memberShortName = name or memberName = name)
        ///     in
        ///     if memberships-&gt;notEmpty() then memberships-&gt;first()
        ///     else owningNamespace.resolveLocal(name)
        ///     endif
        /// endif
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="name">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="IMembership" />
        /// </returns>
        [Operation(nameof(INamespace.ResolveLocal))]
        internal static IMembership ComputeResolveLocalOperation(this INamespace namespaceSubject, string name)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            foreach (var currentNamespace in QuerySelfAndOwningNamespaces(namespaceSubject))
            {
                if (currentNamespace.owningNamespace == null)
                {
                    return currentNamespace.ResolveGlobal(name);
                }

                // KerML §8.2.3.5.3: local resolution searches every membership, whatever its visibility.
                var resolved = currentNamespace.membership
                    .FirstOrDefault(membership => string.Equals(membership.MemberShortName, name, StringComparison.Ordinal)
                                                  || string.Equals(membership.MemberName, name, StringComparison.Ordinal));

                if (resolved != null)
                {
                    return resolved;
                }
            }

            return null;
        }

        /// <summary>
        /// Resolve a simple name from the visible Memberships of this Namespace.
        /// </summary>
        /// <remarks>
        /// OCL (KerML XMI):
        /// <code>
        /// let memberships : Sequence(Membership) =
        ///     visibleMemberships(Set{}, false, false)-&gt;select(memberShortName = name or memberName = name)
        /// in
        /// if memberships-&gt;isEmpty() then null else memberships-&gt;first() endif
        /// </code>
        /// </remarks>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="name">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="IMembership" />
        /// </returns>
        [Operation(nameof(INamespace.ResolveVisible))]
        internal static IMembership ComputeResolveVisibleOperation(this INamespace namespaceSubject, string name)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var visibleMemberships = namespaceSubject.VisibleMemberships([], false, false);

            return visibleMemberships.FirstOrDefault(m => m.MemberName == name || m.MemberShortName == name);
        }

        /// <summary>
        /// Return a string with valid KerML syntax representing the qualification part of a given
        /// qualifiedName, that is, a qualified name with all the segment names of the given name except the
        /// last. If the given qualifiedName has only one segment, then return null.
        /// </summary>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="qualifiedName">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="string" />
        /// </returns>
        [Operation(nameof(INamespace.QualificationOf))]
        internal static string ComputeQualificationOfOperation(this INamespace namespaceSubject, string qualifiedName)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (string.IsNullOrWhiteSpace(qualifiedName))
            {
                return null;
            }

            var lastSeparatorIndex = qualifiedName.FindLastQualifiedNameSeparatorIndex();

            return lastSeparatorIndex < 0 ? null : qualifiedName[..lastSeparatorIndex];
        }

        /// <summary>
        /// Return the simple name that is the last segment name of the given qualifiedName. If this segment
        /// name has the form of a KerML unrestricted name, then "unescape" it by removing the surrounding
        /// single quotes and replacing all escape sequences with the specified character.
        /// </summary>
        /// <param name="namespaceSubject">
        /// The subject <see cref="INamespace" />
        /// </param>
        /// <param name="qualifiedName">
        /// No documentation provided
        /// </param>
        /// <returns>
        /// The expected <see cref="string" />
        /// </returns>
        [Operation(nameof(INamespace.UnqualifiedNameOf))]
        internal static string ComputeUnqualifiedNameOfOperation(this INamespace namespaceSubject, string qualifiedName)
        {
            if (namespaceSubject == null)
            {
                throw new ArgumentNullException(nameof(namespaceSubject));
            }

            if (string.IsNullOrWhiteSpace(qualifiedName))
            {
                return null;
            }

            var lastSeparatorIndex = qualifiedName.FindLastQualifiedNameSeparatorIndex();

            var lastSegment = lastSeparatorIndex < 0
                ? qualifiedName
                : qualifiedName.Substring(lastSeparatorIndex + 2);

            return lastSegment.UnescapeUnrestrictedName();
        }

        /// <summary>
        /// Groups Memberships by name; only Memberships that share a name can be indistinguishable.
        /// </summary>
        /// <param name="memberships">
        /// The <see cref="IMembership"/>s to group
        /// </param>
        /// <returns>
        /// The <see cref="IMembership"/>s per memberShortName and memberName
        /// </returns>
        private static ILookup<string, IMembership> CreateNameLookup(IEnumerable<IMembership> memberships)
        {
            return memberships
                .SelectMany(QueryNames, (membership, name) => (Membership: membership, Name: name))
                .ToLookup(entry => entry.Name, entry => entry.Membership);
        }

        /// <summary>
        /// Returns the distinct names of a Membership.
        /// </summary>
        /// <param name="membership">
        /// The <see cref="IMembership"/>
        /// </param>
        /// <returns>
        /// The memberShortName and memberName that are not blank
        /// </returns>
        private static IEnumerable<string> QueryNames(IMembership membership)
        {
            return new[] { membership.MemberShortName, membership.MemberName }.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct();
        }

        /// <summary>
        /// Enumerates a Namespace and the Namespaces that transitively own it, innermost first, each at most once.
        /// </summary>
        /// <param name="start">
        /// The <see cref="INamespace"/> to start from
        /// </param>
        /// <returns>
        /// The <see cref="INamespace"/>s, ending at the root Namespace unless the ownership is circular
        /// </returns>
        private static IEnumerable<INamespace> QuerySelfAndOwningNamespaces(INamespace start)
        {
            var visited = new HashSet<INamespace>();

            for (var current = start; current != null && visited.Add(current); current = current.owningNamespace)
            {
                yield return current;
            }
        }
    }
}
