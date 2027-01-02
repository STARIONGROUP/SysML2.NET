// -------------------------------------------------------------------------------------------------
// <copyright file="NameResolutionCache.cs" company="Starion Group S.A.">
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
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;

    /// <summary>
    /// Chooses the name to write for each reference: of the names an element may be written by, shortest first, the first one
    /// that <see cref="FinishedModel" /> resolves to that element at the place of the reference (KerML §8.2.3.5).
    /// </summary>
    public sealed class NameResolutionCache
    {
        /// <summary>
        /// The part of the length of an owner's name up to which the name of a namespace that imports the owner is preferred to it.
        /// </summary>
        private const double PreferredImporterLength = 0.7;

        /// <summary>
        /// The number of times other names are chosen for those that are not resolved to their elements together.
        /// </summary>
        private const int MaximumPasses = 8;

        /// <summary>
        /// The number of segments up to which a name in a value is preferred to a shorter one that only the feature with the
        /// value gives.
        /// </summary>
        private const int MaximumStrictLength = 2;

        /// <summary>
        /// The root namespace of the model that is written.
        /// </summary>
        private readonly INamespace rootNamespace;

        /// <summary>
        /// The language by whose reserved keywords names are escaped.
        /// </summary>
        private readonly TextualNotationLanguage language;

        /// <summary>
        /// The other names and paths of the elements.
        /// </summary>
        private readonly ReferenceIndex index;

        /// <summary>
        /// The provider of the implied relationships that the model omits.
        /// </summary>
        private readonly IImpliedRelationshipProvider impliedRelationshipProvider;

        /// <summary>
        /// The model in which the names are resolved.
        /// </summary>
        private readonly FinishedModel finishedModel;

        /// <summary>
        /// The names chosen so far, by the relationship that holds the name and the element it refers to.
        /// </summary>
        private readonly Dictionary<(IElement Source, IElement Target), NameCandidate> chosenNames = [];

        /// <summary>
        /// The names that are not resolved to their element when all names are resolved together, by the relationship that holds
        /// the name and the element it refers to.
        /// </summary>
        private readonly Dictionary<(IElement Source, IElement Target), List<NameCandidate>> misreadNames = [];

        /// <summary>
        /// The references whose name is chosen while the choice of another name, which it can depend on, is under way.
        /// </summary>
        private readonly List<(IElement Source, IElement Target)> provisionalReferences = [];

        /// <summary>
        /// Whether the names on which other names can depend are chosen.
        /// </summary>
        private bool areNamesChosen;

        /// <summary>
        /// The relationships whose names are being chosen, one for the other.
        /// </summary>
        private readonly HashSet<IElement> choosing = [];

        /// <summary>
        /// The names that features without any take by implication.
        /// </summary>
        private readonly Dictionary<IFeature, (string Name, string ShortName)> impliedNames = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="NameResolutionCache" /> class.
        /// </summary>
        /// <param name="rootNamespace">The root namespace of the model that is written.</param>
        /// <param name="globalNamespaces">
        /// The other available root namespaces, such as the model libraries, which form the global namespace (KerML §8.2.3.5.2).
        /// Without them the elements they contain are written by their qualified names.
        /// </param>
        /// <param name="impliedRelationshipProvider">
        /// The provider of the implied relationships that a model exported without them omits (KerML §8.4.2). Without it a
        /// member inherited through one is written by a longer name.
        /// </param>
        /// <param name="language">The language by whose reserved keywords names are escaped.</param>
        /// <param name="cancellationToken">The token that cancels the choice of names, here and later.</param>
        /// <exception cref="ArgumentNullException"><paramref name="rootNamespace" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The choice of names is cancelled.</exception>
        public NameResolutionCache(INamespace rootNamespace, IEnumerable<INamespace> globalNamespaces = null, IImpliedRelationshipProvider impliedRelationshipProvider = null, TextualNotationLanguage language = TextualNotationLanguage.SysML, CancellationToken cancellationToken = default)
            : this(rootNamespace, globalNamespaces, impliedRelationshipProvider, language, null, cancellationToken)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="NameResolutionCache" /> class.
        /// </summary>
        /// <param name="rootNamespace">The root namespace of the model that is written.</param>
        /// <param name="globalNamespaces">The other available root namespaces.</param>
        /// <param name="impliedRelationshipProvider">The provider of the implied relationships that the model omits, or <c>null</c>.</param>
        /// <param name="language">The language by whose reserved keywords names are escaped.</param>
        /// <param name="fixedReferences">The references in those of the available root namespaces that do not change, or <c>null</c>.</param>
        /// <param name="cancellationToken">The token that cancels the choice of names, here and later.</param>
        /// <exception cref="ArgumentNullException"><paramref name="rootNamespace" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The choice of names is cancelled.</exception>
        internal NameResolutionCache(INamespace rootNamespace, IEnumerable<INamespace> globalNamespaces, IImpliedRelationshipProvider impliedRelationshipProvider, TextualNotationLanguage language, RootNamespaceReferences fixedReferences, CancellationToken cancellationToken)
        {
            this.rootNamespace = rootNamespace ?? throw new ArgumentNullException(nameof(rootNamespace));
            this.language = language;
            this.impliedRelationshipProvider = impliedRelationshipProvider ?? NullImpliedRelationshipProvider.Instance;

            var otherRoots = globalNamespaces?
                .Where(candidate => candidate != null && !ReferenceEquals(candidate, rootNamespace))
                .Distinct()
                .ToList() ?? [];

            this.index = new ReferenceIndex(rootNamespace, otherRoots, fixedReferences, cancellationToken);
            this.finishedModel = new FinishedModel(rootNamespace, new RootNamespaceIndex(otherRoots, true), this.impliedRelationshipProvider, this.QueryWrittenName, this.index.FindType, cancellationToken);
        }

        /// <summary>
        /// Chooses the name to write for a reference.
        /// </summary>
        /// <param name="target">The element referred to, or <c>null</c>.</param>
        /// <param name="sourcePoco">The relationship that holds the name.</param>
        /// <returns>The name; empty when <paramref name="target" /> is <c>null</c>.</returns>
        public string Resolve(IElement target, IElement sourcePoco)
        {
            if (target == null || target is IMembership { MemberElement: null })
            {
                return string.Empty;
            }

            if (!this.areNamesChosen)
            {
                this.areNamesChosen = true;
                this.ChooseTogether();
            }

            return this.Choose(target, sourcePoco)?.Write(this.language) ?? this.WriteUnverified(target, sourcePoco);
        }

        /// <summary>
        /// Chooses the names on which other names can depend, and corrects them until each is resolved to its element when all of
        /// them are resolved together, or no other name is left.
        /// </summary>
        private void ChooseTogether()
        {
            var references = ReferenceIndex.QueryElements([this.rootNamespace])
                .OfType<IRelationship>()
                .SelectMany(owner => ReferencePlace.QueryNamedElements(owner).Select(target => (Owner: owner, Target: target)))
                .Distinct()
                .ToList();

            foreach (var (owner, target) in references)
            {
                this.Choose(target, owner);
            }

            this.finishedModel.ForgetDerivedResults();

            foreach (var provisional in this.provisionalReferences.ToList())
            {
                this.chosenNames.Remove(provisional);
                this.Choose(provisional.Target, provisional.Source);
            }

            var isChanged = true;

            for (var pass = 0; isChanged && pass < MaximumPasses; pass++)
            {
                var named = references.Where(reference => this.Choose(reference.Target, reference.Owner) != null).ToList();
                var resolved = this.finishedModel.ResolveTogether(named.Select(reference => ((IElement)reference.Owner, this.Choose(reference.Target, reference.Owner).QuerySyntax())));
                var misread = named.Where((reference, position) => !IsSame(resolved[position], reference.Target)).Concat(references.Except(named)).ToList();

                isChanged = false;

                foreach (var (owner, target) in misread.Where(reference => !IsAfterMisread(reference.Owner, misread.Select(other => other.Owner))))
                {
                    isChanged |= this.TryCorrect(target, owner, pass >= MaximumPasses / 2);
                }

                if (isChanged)
                {
                    this.finishedModel.ForgetDerivedResults();
                }
            }
        }

        /// <summary>
        /// Queries whether a relationship holds a name of a feature chain that comes after one that is not resolved to its element,
        /// which decides what the names after it are resolved to.
        /// </summary>
        /// <param name="source">The relationship.</param>
        /// <param name="misreadSources">The relationships whose names are not resolved to their elements.</param>
        /// <returns><c>true</c> when it does.</returns>
        private static bool IsAfterMisread(IElement source, IEnumerable<IElement> misreadSources)
        {
            return source is IFeatureChaining { OwningRelatedElement: { } chained }
                && chained.OwnedRelationship.OfType<IFeatureChaining>().TakeWhile(chaining => !ReferenceEquals(chaining, source)).Any(misreadSources.Contains);
        }

        /// <summary>
        /// Corrects the name of a reference that is not resolved to its element beside the other names: by a path where the element
        /// takes its own name from, so that this name does not depend on it, or else by another name for the reference.
        /// </summary>
        /// <param name="target">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <param name="isGlobalPreferred">Whether the path from the global namespace is preferred.</param>
        /// <returns><c>true</c> when a name is changed.</returns>
        private bool TryCorrect(IElement target, IElement source, bool isGlobalPreferred)
        {
            var isCorrected = false;

            foreach (var naming in this.QueryNamingReferences(target).ToList())
            {
                if (this.Choose(naming.Target, naming.Source) is not { } written || this.IsIndependent(written, naming.Target))
                {
                    continue;
                }

                if (this.QueryReadableCandidates(naming.Target, naming.Source).Any(candidate => this.IsIndependent(candidate, naming.Target)))
                {
                    isCorrected |= this.TryChooseAnother(naming.Target, naming.Source, candidate => this.IsIndependent(candidate, naming.Target));
                }
            }

            if (this.Choose(target, source) == null)
            {
                this.chosenNames.Remove((source, target));

                return isCorrected;
            }

            return isCorrected || this.TryChooseAnother(target, source, candidate => !isGlobalPreferred || candidate.IsGlobal);
        }

        /// <summary>
        /// Queries whether a name is found without a member that takes its own names from it, as a path is that does not start
        /// with one of them.
        /// </summary>
        /// <param name="candidate">The name.</param>
        /// <param name="target">The element it is written for.</param>
        /// <returns><c>true</c> when it is.</returns>
        private bool IsIndependent(NameCandidate candidate, IElement target)
        {
            var (name, shortName) = this.QueryNames(target);

            return candidate.IsPath && !candidate.StartsWithAnyOf(name, shortName);
        }

        /// <summary>
        /// Queries the references from which an element and the namespaces that contain it take their names.
        /// </summary>
        /// <param name="element">The element, or a membership of it.</param>
        /// <returns>The references, that of the element first.</returns>
        private IEnumerable<(IElement Source, IElement Target)> QueryNamingReferences(IElement element)
        {
            for (var current = element is IMembership membership ? membership.MemberElement : element; current != null; current = current.owningNamespace)
            {
                if (current is not { DeclaredName: null, DeclaredShortName: null })
                {
                    continue;
                }

                foreach (var specialization in EffectiveNaming.QueryNamingSpecialization(current))
                {
                    var relationship = specialization.General is { } general && ReferenceEquals(general.OwningRelationship, specialization)
                        ? general.OwnedRelationship.OfType<IFeatureChaining>().FirstOrDefault()
                        : (IRelationship)specialization;

                    foreach (var named in relationship == null ? [] : ReferencePlace.QueryNamedElements(relationship))
                    {
                        yield return (relationship, named);
                    }
                }
            }
        }

        /// <summary>
        /// Chooses another name for a reference, whose name is not resolved to its element beside the other names or keeps
        /// another name from being so.
        /// </summary>
        /// <param name="target">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <param name="isPreferred">Whether a name is preferred to the ones before it.</param>
        /// <returns><c>true</c> when there is another name.</returns>
        private bool TryChooseAnother(IElement target, IElement source, Func<NameCandidate, bool> isPreferred)
        {
            var reference = (source, target);

            if (!this.misreadNames.TryGetValue(reference, out var misread))
            {
                misread = [];
                this.misreadNames[reference] = misread;
            }

            misread.Add(this.chosenNames[reference]);

            var candidates = this.QueryReadableCandidates(target, source).ToList();

            if ((this.ChooseStrict(candidates.Where(isPreferred), target, source) ?? this.ChooseStrict(candidates, target, source)) is not { } another)
            {
                return false;
            }

            this.chosenNames[reference] = another;

            return true;
        }

        /// <summary>
        /// Queries the names that are resolved to an element at the place of a reference, the preferred ones first, without those
        /// that are not beside the other names.
        /// </summary>
        /// <param name="target">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The names.</returns>
        private IEnumerable<NameCandidate> QueryReadableCandidates(IElement target, IElement source)
        {
            var misread = this.misreadNames.GetValueOrDefault((source, target), []);

            return this.QueryCandidates(target, source).Where(candidate => !misread.Any(candidate.IsSameAs) && this.IsResolvedTo(candidate, target, source));
        }

        /// <summary>
        /// Queries the name written for a relationship that gives a member its name, choosing it when it is not chosen yet.
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <returns>The name, or <c>null</c> when there is none or its choice waits for the one under way.</returns>
        private QualifiedNameSyntax QueryWrittenName(IElement owner)
        {
            return owner is IRelationship relationship && ReferencePlace.QueryNamedElements(relationship).LastOrDefault() is { } target ? this.Choose(target, owner)?.QuerySyntax() : null;
        }

        /// <summary>
        /// Chooses the first name that is resolved to an element at the place of a reference.
        /// </summary>
        /// <param name="target">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The name, or <c>null</c> when no name is resolved to the element or the choice is under way already.</returns>
        private NameCandidate Choose(IElement target, IElement source)
        {
            if (this.chosenNames.TryGetValue((source, target), out var chosen))
            {
                return chosen;
            }

            if (!this.choosing.Add(source))
            {
                return null;
            }

            try
            {
                var candidates = this.QueryReadableCandidates(target, source);
                chosen = ReferencePlace.IsPathPreferred(source, target) ? this.ChooseStrict(candidates.Where(candidate => candidate.IsPath), target, source) : null;
                chosen ??= this.ChooseStrict(candidates, target, source);
            }
            finally
            {
                this.choosing.Remove(source);
            }

            this.chosenNames[(source, target)] = chosen;

            if (this.choosing.Count != 0)
            {
                this.provisionalReferences.Add((source, target));
            }

            return chosen;
        }

        /// <summary>
        /// Queries whether a name is resolved to an element at the place of a reference.
        /// </summary>
        /// <param name="candidate">The name.</param>
        /// <param name="target">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns><c>true</c> when it is.</returns>
        private bool IsResolvedTo(NameCandidate candidate, IElement target, IElement source)
        {
            return IsSame(this.finishedModel.Resolve(source, candidate.QuerySyntax()), target);
        }

        /// <summary>
        /// Queries whether a name is resolved to the element it is written for, in whichever copy of a library.
        /// </summary>
        /// <param name="resolved">The element the name is resolved to, or <c>null</c>.</param>
        /// <param name="target">The element it is written for.</param>
        /// <returns><c>true</c> when they are the same element.</returns>
        private static bool IsSame(IElement resolved, IElement target)
        {
            return ReferenceEquals(resolved, target) || (resolved != null && resolved.Id != Guid.Empty && resolved.Id == target.Id);
        }

        /// <summary>
        /// Chooses the first name that is resolved to the element when it is read strictly as well, or else the first one, so that
        /// the text keeps its meaning where the specification admits more than one reading (KerML §8.3.2.4.5 leaves out a name that
        /// two imports share, which its OCL gives to the first of them).
        /// </summary>
        /// <param name="candidates">The names that are resolved to the element.</param>
        /// <param name="target">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The name, or <c>null</c> when there is none.</returns>
        private NameCandidate ChooseStrict(IEnumerable<NameCandidate> candidates, IElement target, IElement source)
        {
            var isInValue = ReferencePlace.IsInValue(source);
            NameCandidate first = null;

            foreach (var candidate in candidates)
            {
                if (source is IRedefinition && !candidate.IsPath)
                {
                    return candidate;
                }

                if (IsSame(this.finishedModel.Resolve(source, candidate.QuerySyntax(), true), target))
                {
                    return first == null || !isInValue || candidate.Length <= MaximumStrictLength ? candidate : first;
                }

                first ??= candidate;
            }

            return first;
        }

        /// <summary>
        /// Queries the names that may be written for a reference, the preferred ones first.
        /// </summary>
        /// <param name="target">The element referred to.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The names.</returns>
        private IEnumerable<NameCandidate> QueryCandidates(IElement target, IElement source)
        {
            if (target is IMembership membership)
            {
                return membership is not IOwningMembership && membership.OwningRelatedElement is { } aliasOwner && QueryNames(membership).FirstOrDefault() is { } aliasName
                    ? this.QueryAliasCandidates(aliasOwner, aliasName, source)
                    : this.QueryElementCandidates(membership.MemberElement, source);
            }

            return this.QueryElementCandidates(target, source);
        }

        /// <summary>
        /// Queries the names of an alias itself: its simple name, then a path through its owner or from the global namespace.
        /// </summary>
        /// <param name="aliasOwner">The namespace that owns the alias.</param>
        /// <param name="aliasName">The name of the alias.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The names.</returns>
        private IEnumerable<NameCandidate> QueryAliasCandidates(IElement aliasOwner, string aliasName, IElement source)
        {
            var paths = aliasOwner.OwningRelationship == null
                ? [new NameCandidate([aliasName], true)]
                : this.QueryCandidates(aliasOwner, source).Select(candidate => candidate.Append([aliasName]));

            return paths.Prepend(new NameCandidate([aliasName]));
        }

        /// <summary>
        /// Queries the names of an element: its own names, its aliases, a path through its owner or a namespace that imports the
        /// owner, longer paths, a path through a type that inherits it, and a path from the global namespace.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The names.</returns>
        private IEnumerable<NameCandidate> QueryElementCandidates(IElement element, IElement source)
        {
            var (name, shortName) = this.QueryNames(element);
            var ownNames = ReferencePlace.IsAfterDot(source) ? new[] { name, shortName } : [shortName, name];

            foreach (var ownName in ownNames.Where(ownName => !string.IsNullOrWhiteSpace(ownName)))
            {
                yield return new NameCandidate([ownName]);
            }

            foreach (var aliasName in this.index.QueryAliases(element).SelectMany(QueryNames).Distinct())
            {
                yield return new NameCandidate([aliasName]);
            }

            foreach (var path in this.QueryPaths(element))
            {
                yield return path;
            }

            foreach (var path in this.QueryInheritedPaths(element, source))
            {
                yield return path;
            }

            foreach (var path in this.QueryAliasPaths(element))
            {
                yield return path;
            }

            foreach (var path in this.QueryPaths(element, true))
            {
                yield return path;
            }

            foreach (var path in this.QueryIndirectPaths(element))
            {
                yield return path;
            }
        }

        /// <summary>
        /// Queries the paths to an element through an alias of a namespace that contains it, or through any namespace that brings
        /// the element or a namespace that contains it in for those outside, for an element that no other path reaches.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The paths.</returns>
        private IEnumerable<NameCandidate> QueryIndirectPaths(IElement element)
        {
            var names = new List<string>();

            for (var container = element; container.owningNamespace is { } owner && this.QueryPreferredName(container) is { } name; container = owner)
            {
                foreach (var path in this.QueryImportedPaths(container).Concat(this.QueryAliasPaths(container)))
                {
                    yield return path.Append(names);
                }

                names.Insert(0, name);
            }
        }

        /// <summary>
        /// Queries the paths to an element through each alias it has for those outside the namespace that owns the alias.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The paths.</returns>
        private IEnumerable<NameCandidate> QueryAliasPaths(IElement element)
        {
            return this.index.QueryAliases(element)
                .Where(alias => alias.Visibility == VisibilityKind.Public && alias.OwningRelatedElement != null)
                .SelectMany(alias => this.QueryPaths(alias.OwningRelatedElement).Select(path => path.Append([QueryNames(alias).First()])));
        }

        /// <summary>
        /// Queries the paths to an element through any namespace that brings it in for those outside that namespace.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The paths.</returns>
        private IEnumerable<NameCandidate> QueryImportedPaths(IElement element)
        {
            return this.QueryPreferredName(element) is not { } name
                ? []
                : this.index.QueryAllImporters()
                    .Where(importer => IsSame(this.finishedModel.FindMember(importer, name), element))
                    .SelectMany(importer => this.QueryPreferredName(importer) is { } importerName ? this.QueryPaths(importer).Prepend(new NameCandidate([importerName])) : [])
                    .Select(path => path.Append([name]));
        }

        /// <summary>
        /// Queries the paths to an element: through its owner or a namespace that imports the owner, then through the namespaces
        /// that contain the owner, then from the global namespace.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="isNamePreferred">Whether the names are preferred to the short names.</param>
        /// <returns>The paths, none when the element or its owner has no name.</returns>
        private IEnumerable<NameCandidate> QueryPaths(IElement element, bool isNamePreferred = false)
        {
            var names = this.QueryNamesFromOutermost(element, isNamePreferred);

            if (names.Count == 0)
            {
                yield break;
            }

            if (names.Count > 1 && element.owningNamespace is { } owner)
            {
                var ownerName = names[^2];
                var preferredLength = (int)(SegmentNaming.Escape(ownerName, this.language).Length * PreferredImporterLength);

                var importerNames = this.index.QueryImporters(owner)
                    .Select(importer => this.QueryPreferredName(importer))
                    .Where(importerName => !string.IsNullOrWhiteSpace(importerName))
                    .OrderBy(importerName => importerName.Length)
                    .ThenBy(importerName => importerName, StringComparer.Ordinal)
                    .ToLookup(importerName => SegmentNaming.Escape(importerName, this.language).Length <= preferredLength);

                foreach (var qualifier in importerNames[true].Append(ownerName).Concat(importerNames[false]))
                {
                    yield return new NameCandidate([qualifier, names[^1]]);
                }
            }

            for (var length = 3; length <= names.Count; length++)
            {
                yield return new NameCandidate(names.GetRange(names.Count - length, length));
            }

            if (IsNamedFromRoot(element))
            {
                yield return new NameCandidate(names, true);
            }

            bool IsNamedFromRoot(IElement member)
            {
                return member.owningNamespace is not { owningNamespace: not null } owningNamespace || (this.QueryPreferredName(owningNamespace) != null && IsNamedFromRoot(owningNamespace));
            }
        }

        /// <summary>
        /// Queries the paths to an element through a type that inherits it, or inherits a namespace that contains it, for an
        /// element whose own type cannot be named at the place of a reference (KerML §8.2.3.5.3).
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>
        /// The paths: first through the types that enclose the reference, then through the specifics of the types that are not
        /// visible, the outermost first.
        /// </returns>
        private IEnumerable<NameCandidate> QueryInheritedPaths(IElement element, IElement source)
        {
            var enclosingGenerals = ReferencePlace.QueryEnclosingTypes(source).SelectMany(this.finishedModel.QueryAllGeneralTypes).Distinct();
            var inheriting = Enumerable.Empty<(IType Type, IElement Inherited)>();
            var pathNames = new Dictionary<IElement, List<string>>();
            var names = new List<string>();

            for (var member = element; member.owningNamespace is { } owner && this.QueryPreferredName(member) is { } memberName; member = owner)
            {
                var inherited = member;
                names = [memberName, ..names];
                pathNames[member] = names;

                if (owner is IType owningType && IsHidden(owningType))
                {
                    inheriting = this.index.QuerySpecifics(owningType).Select(specific => (Type: specific, Inherited: inherited)).Concat(inheriting);
                }
            }

            return enclosingGenerals
                .Select(general => (Type: general, Inherited: element))
                .Concat(inheriting)
                .Where(pair => pathNames.ContainsKey(pair.Inherited)
                               && !ReferenceEquals(pair.Type, pair.Inherited.owningNamespace)
                               && IsSame(this.finishedModel.FindMember(pair.Type, pathNames[pair.Inherited][0]), pair.Inherited))
                .SelectMany(pair => QueryNamesOfType(pair.Type).Select(path => path.Append(pathNames[pair.Inherited])));

            IEnumerable<NameCandidate> QueryNamesOfType(IType type)
            {
                return this.QueryPreferredName(type) is { } typeName ? this.QueryPaths(type).Prepend(new NameCandidate([typeName])) : [];
            }
        }

        /// <summary>
        /// Queries whether an element or a namespace that contains it is not visible outside its owner.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns><c>true</c> when a path through the owners of the element is not resolved from outside them.</returns>
        private static bool IsHidden(IElement element)
        {
            for (var current = element; current != null; current = current.owningNamespace)
            {
                if (current.OwningRelationship is IMembership { Visibility: not VisibilityKind.Public })
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Queries the names of the namespaces that contain an element and of the element itself.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="isNamePreferred">Whether the names are preferred to the short names.</param>
        /// <returns>The names up to the first namespace without a name, the outermost first; none when the element has none.</returns>
        private List<string> QueryNamesFromOutermost(IElement element, bool isNamePreferred = false)
        {
            var names = new List<string>();

            for (var current = element; current is { owningNamespace: not null } || ReferenceEquals(current, element); current = current.owningNamespace)
            {
                if (this.QueryPreferredName(current, isNamePreferred) is not { } name)
                {
                    break;
                }

                names.Add(name);
            }

            names.Reverse();

            return names;
        }

        /// <summary>
        /// Queries the name an element is written by in a path.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="isNamePreferred">Whether the name is preferred to the short name.</param>
        /// <returns>
        /// The preferred one, or else the other one when the element has only that or only that finds it in its namespace, or
        /// <c>null</c> when the element has none.
        /// </returns>
        private string QueryPreferredName(IElement element, bool isNamePreferred = false)
        {
            var (name, shortName) = this.QueryNames(element);
            var (preferred, other) = isNamePreferred ? (name, shortName) : (shortName, name);

            if (string.IsNullOrWhiteSpace(preferred) || string.IsNullOrWhiteSpace(other) || element.owningNamespace is not { } owner)
            {
                return SegmentNaming.FirstNonBlank(preferred, other);
            }

            return !IsSame(this.finishedModel.FindMember(owner, preferred), element) && IsSame(this.finishedModel.FindMember(owner, other), element) ? other : preferred;
        }

        /// <summary>
        /// Queries the names of an element, or those it takes by implication when it has none.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The name and the short name, each of which may be <c>null</c>.</returns>
        private (string Name, string ShortName) QueryNames(IElement element)
        {
            if (element is not IFeature feature || SegmentNaming.FirstNonBlank(element.name, element.shortName) != null)
            {
                return (element.name, element.shortName);
            }

            if (!this.impliedNames.TryGetValue(feature, out var names))
            {
                this.impliedNames[feature] = default;
                names = this.finishedModel.QueryImpliedNames(feature);

                if (names == default)
                {
                    names = this.QueryImpliedRedefinedFeatures(feature).Select(this.QueryNames).FirstOrDefault(redefinedNames => redefinedNames != default);
                }

                this.impliedNames[feature] = names;
            }

            return names;
        }

        /// <summary>
        /// Queries the features that a feature redefines by an implied redefinition, such as a parameter by its position.
        /// </summary>
        /// <param name="feature">The feature.</param>
        /// <returns>The redefined features.</returns>
        private IEnumerable<IFeature> QueryImpliedRedefinedFeatures(IFeature feature)
        {
            return this.impliedRelationshipProvider
                .GetImpliedRedefinitions(feature)
                .Where(redefinition => ReferenceEquals(redefinition.RedefiningFeature, feature))
                .Select(redefinition => this.index.FindType(redefinition.RedefinedFeature))
                .OfType<IFeature>()
                .Where(redefined => !ReferenceEquals(redefined, feature));
        }

        /// <summary>
        /// Queries the names that a membership states for its member.
        /// </summary>
        /// <param name="membership">The membership.</param>
        /// <returns>The name and the short name, without those that are missing.</returns>
        private static IEnumerable<string> QueryNames(IMembership membership)
        {
            return new[] { membership.MemberName, membership.MemberShortName }.Where(name => !string.IsNullOrWhiteSpace(name));
        }

        /// <summary>
        /// Writes a reference that no name is known to be resolved to, such as one to an element of a root namespace that is not
        /// available: by its qualified name, or by its name alone after a dot when that name has no resolution or is resolved to the
        /// feature that the element redefines by its position.
        /// </summary>
        /// <param name="target">The element referred to.</param>
        /// <param name="source">The relationship that holds the name.</param>
        /// <returns>The name.</returns>
        private string WriteUnverified(IElement target, IElement source)
        {
            var element = target is IMembership membership ? membership.MemberElement : target;
            var (name, shortName) = this.QueryNames(element);
            var simpleName = SegmentNaming.FirstNonBlank(name, shortName);

            if (simpleName != null && ReferencePlace.IsAfterDot(source))
            {
                var resolved = this.finishedModel.Resolve(source, new NameCandidate([simpleName]).QuerySyntax());

                if (resolved == null || (element is IFeature feature && this.QueryImpliedRedefinedFeatures(feature).Contains(resolved)))
                {
                    return SegmentNaming.Escape(simpleName, this.language);
                }
            }

            var names = this.QueryNamesFromOutermost(element);

            if (names.Count != 0)
            {
                return new NameCandidate(names).Write(this.language);
            }

            return simpleName == null ? string.Empty : SegmentNaming.Escape(simpleName, this.language);
        }
    }
}
