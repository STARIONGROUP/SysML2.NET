// ------------------------------------------------------------------------------------------------
// <copyright file="ExcludedNamespaces.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Namespaces;

    /// <summary>
    /// The excluded Namespaces of an import query, together with the visible Memberships that query has resolved, so that a
    /// Namespace reached through several Imports is not processed again (KerML §8.2.3.5.1).
    /// </summary>
    internal class ExcludedNamespaces : List<INamespace>
    {
        /// <summary>
        /// The fixpoint being computed, or <c>null</c> when each result is resolved for the path that reaches it.
        /// </summary>
        private readonly ImportFixpoint fixpoint;

        /// <summary>
        /// The indexes of the excluded Namespaces, not modified once the instance is constructed.
        /// </summary>
        private readonly IndexSet indexes;

        /// <summary>
        /// The state of the query, shared by every <see cref="ExcludedNamespaces"/> derived from the same one.
        /// </summary>
        private readonly QueryState query;

        /// <summary>
        /// Initializes a new instance of the <see cref="ExcludedNamespaces"/> class that belongs to the query of another one.
        /// </summary>
        /// <param name="source">The <see cref="ExcludedNamespaces"/> to copy</param>
        protected ExcludedNamespaces(ExcludedNamespaces source) : base(source)
        {
            this.fixpoint = source.fixpoint;
            this.query = source.query;
            this.indexes = source.indexes;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ExcludedNamespaces"/> class that computes a fixpoint with the exclusions of another one.
        /// </summary>
        /// <param name="source">The <see cref="ExcludedNamespaces"/> to copy</param>
        /// <param name="fixpoint">The <see cref="ImportFixpoint"/> to compute</param>
        private ExcludedNamespaces(ExcludedNamespaces source, ImportFixpoint fixpoint) : this(source)
        {
            this.fixpoint = fixpoint;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ExcludedNamespaces"/> class that starts a query.
        /// </summary>
        /// <param name="excluded">The excluded Namespaces</param>
        private ExcludedNamespaces(List<INamespace> excluded) : base(excluded)
        {
            this.query = new QueryState();
            this.indexes = new IndexSet();

            foreach (var excludedNamespace in excluded.Where(excludedNamespace => excludedNamespace != null))
            {
                this.indexes.Add(this.query.IndexOf(excludedNamespace));
            }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ExcludedNamespaces"/> class with one more Namespace than another one.
        /// </summary>
        /// <param name="source">The <see cref="ExcludedNamespaces"/> to extend</param>
        /// <param name="excludedNamespace">The Namespace to add</param>
        private ExcludedNamespaces(ExcludedNamespaces source, INamespace excludedNamespace) : base(source.Count + 1)
        {
            this.AddRange(source);
            this.Add(excludedNamespace);

            this.fixpoint = source.fixpoint;
            this.query = source.query;
            this.indexes = source.indexes;

            if (this.fixpoint == null)
            {
                this.indexes = new IndexSet(source.indexes);
                this.indexes.Add(this.query.IndexOf(excludedNamespace));
            }
        }

        /// <summary>
        /// Returns the <see cref="ExcludedNamespaces"/> that <paramref name="excluded"/> already is, or one that starts a query.
        /// </summary>
        /// <param name="excluded">The excluded Namespaces, or <c>null</c> for none</param>
        /// <returns>The <see cref="ExcludedNamespaces"/></returns>
        internal static ExcludedNamespaces From(List<INamespace> excluded)
        {
            return excluded as ExcludedNamespaces ?? new ExcludedNamespaces(excluded ?? []);
        }

        /// <summary>
        /// Determines whether a Namespace is excluded, recording that the result being resolved depends on the answer.
        /// </summary>
        /// <param name="importedNamespace">The Namespace to look for</param>
        /// <returns>True when the Namespace is excluded</returns>
        internal bool Excludes(INamespace importedNamespace)
        {
            var index = this.query.IndexOf(importedNamespace);
            var isExcluded = this.indexes.Contains(index);

            this.query.Current?.Record(index, isExcluded);

            return isExcluded;
        }

        /// <summary>
        /// Returns these excluded Namespaces with one more, for the same query.
        /// </summary>
        /// <param name="excludedNamespace">The Namespace to add</param>
        /// <returns>The new <see cref="ExcludedNamespaces"/></returns>
        internal ExcludedNamespaces Including(INamespace excludedNamespace)
        {
            return new ExcludedNamespaces(this, excludedNamespace);
        }

        /// <summary>
        /// Returns the visible Memberships of a Namespace, reusing a result of the query that these exclusions do not change.
        /// </summary>
        /// <param name="subject">The Namespace</param>
        /// <param name="isRecursive">Whether the Memberships of owned Namespaces are included</param>
        /// <param name="includeAll">Whether Memberships that are not public are included</param>
        /// <returns>The visible <see cref="IMembership"/>s, not to be modified</returns>
        internal List<IMembership> QueryVisibleMemberships(INamespace subject, bool isRecursive, bool includeAll)
        {
            if (this.fixpoint != null)
            {
                return this.fixpoint.QueryVisibleMemberships(this, subject, isRecursive, includeAll);
            }

            var key = (subject, isRecursive, includeAll);

            if (!this.query.Resolutions.TryGetValue(key, out var resolutions))
            {
                resolutions = [];
                this.query.Resolutions.Add(key, resolutions);
            }

            var enclosing = this.query.Current;
            var resolution = resolutions.Find(candidate => candidate.IsValidFor(this.indexes));

            if (resolution == null && resolutions.Count > 0 && !this.query.IsPathDependent)
            {
                resolution = this.ResolveFixpoint(subject, isRecursive, includeAll);
            }

            if (resolution == null)
            {
                var initialReentryCount = DerivationGuard.ReentryCount;

                resolution = new Resolution(this.indexes);
                this.query.Current = resolution;
                resolution.Memberships = subject.VisibleMemberships(this, isRecursive, includeAll);
                resolution.IsReentrant = initialReentryCount != DerivationGuard.ReentryCount;
                this.query.Current = enclosing;

                resolutions.Add(resolution);
            }
            else if (resolution.IsReentrant)
            {
                DerivationGuard.RecordReentry();
            }

            enclosing?.Include(resolution);

            return resolution.Memberships;
        }

        /// <summary>
        /// Records that the result being resolved can differ between the paths that reach a Namespace.
        /// </summary>
        internal void RecordPathDependence()
        {
            this.fixpoint?.RecordPathDependence();
        }

        /// <summary>
        /// Resolves the visible Memberships of a Namespace, and of every Namespace it reaches, as a fixpoint.
        /// </summary>
        /// <param name="subject">The Namespace</param>
        /// <param name="isRecursive">Whether the Memberships of owned Namespaces are included</param>
        /// <param name="includeAll">Whether Memberships that are not public are included</param>
        /// <returns>The <see cref="Resolution"/> of the Namespace, or <c>null</c> when the results depend on the path</returns>
        private Resolution ResolveFixpoint(INamespace subject, bool isRecursive, bool includeAll)
        {
            var enclosing = this.query.Current;
            var initialReentryCount = DerivationGuard.ReentryCount;
            var dependencies = new Resolution(this.indexes);
            var importFixpoint = new ImportFixpoint();

            this.query.Current = dependencies;
            importFixpoint.Compute(new ExcludedNamespaces(this, importFixpoint), subject, isRecursive, includeAll);
            this.query.Current = enclosing;

            if (importFixpoint.IsPathDependent || initialReentryCount != DerivationGuard.ReentryCount)
            {
                this.query.IsPathDependent = true;
                return null;
            }

            foreach (var result in importFixpoint.Results)
            {
                var resolution = new Resolution(this.indexes) { Memberships = result.Value };
                resolution.Include(dependencies);

                if (!this.query.Resolutions.TryGetValue(result.Key, out var resolutions))
                {
                    resolutions = [];
                    this.query.Resolutions.Add(result.Key, resolutions);
                }

                resolutions.Add(resolution);
            }

            return this.query.Resolutions[(subject, isRecursive, includeAll)][^1];
        }

        /// <summary>
        /// The state shared by the operations of one query.
        /// </summary>
        private sealed class QueryState
        {
            /// <summary>
            /// The index of each Namespace met by the query.
            /// </summary>
            private readonly Dictionary<INamespace, int> indexes = [];

            /// <summary>
            /// Gets the reusable results, per Namespace and kind of visibility.
            /// </summary>
            internal Dictionary<(INamespace Subject, bool IsRecursive, bool IncludeAll), List<Resolution>> Resolutions { get; } = [];

            /// <summary>
            /// Gets or sets the result being resolved, if any.
            /// </summary>
            internal Resolution Current { get; set; }

            /// <summary>
            /// Gets or sets a value indicating whether a fixpoint was found not to give the results of the query.
            /// </summary>
            internal bool IsPathDependent { get; set; }

            /// <summary>
            /// Returns the index of a Namespace, assigning one when it is met for the first time.
            /// </summary>
            /// <param name="subject">The Namespace</param>
            /// <returns>The index</returns>
            internal int IndexOf(INamespace subject)
            {
                if (!this.indexes.TryGetValue(subject, out var index))
                {
                    index = this.indexes.Count;
                    this.indexes.Add(subject, index);
                }

                return index;
            }
        }

        /// <summary>
        /// The visible Memberships of one Namespace, with the exclusions they depend on.
        /// </summary>
        private sealed class Resolution
        {
            /// <summary>
            /// The excluded Namespaces the result is resolved with.
            /// </summary>
            private readonly IndexSet excluded;

            /// <summary>
            /// The Namespaces that contributed to the result because they were not excluded.
            /// </summary>
            private readonly IndexSet forbiddenExclusions = new();

            /// <summary>
            /// The excluded Namespaces that were left out of the result.
            /// </summary>
            private readonly IndexSet requiredExclusions = new();

            /// <summary>
            /// Initializes a new instance of the <see cref="Resolution"/> class.
            /// </summary>
            /// <param name="excluded">The excluded Namespaces the result is resolved with</param>
            internal Resolution(IndexSet excluded)
            {
                this.excluded = excluded;
            }

            /// <summary>
            /// Gets or sets a value indicating whether a reentrant derivation was met while resolving.
            /// </summary>
            internal bool IsReentrant { get; set; }

            /// <summary>
            /// Gets or sets the visible Memberships.
            /// </summary>
            internal List<IMembership> Memberships { get; set; }

            /// <summary>
            /// Adds the dependencies of a result that this one is made of.
            /// </summary>
            /// <param name="nestedResolution">The nested <see cref="Resolution"/></param>
            internal void Include(Resolution nestedResolution)
            {
                this.forbiddenExclusions.AddRange(nestedResolution.forbiddenExclusions);
                this.requiredExclusions.AddRange(nestedResolution.requiredExclusions, this.excluded);
            }

            /// <summary>
            /// Determines whether resolving again with other exclusions gives the same result.
            /// </summary>
            /// <param name="otherExcluded">The other excluded Namespaces</param>
            /// <returns>True when the result can be reused</returns>
            internal bool IsValidFor(IndexSet otherExcluded)
            {
                return this.requiredExclusions.IsSubsetOf(otherExcluded) && !this.forbiddenExclusions.Overlaps(otherExcluded);
            }

            /// <summary>
            /// Records the answer to whether a Namespace is excluded, unless it was excluded only while this result was being resolved.
            /// </summary>
            /// <param name="index">The index of the Namespace</param>
            /// <param name="isExcluded">Whether the Namespace is excluded</param>
            internal void Record(int index, bool isExcluded)
            {
                if (!isExcluded)
                {
                    this.forbiddenExclusions.Add(index);
                }
                else if (this.excluded.Contains(index))
                {
                    this.requiredExclusions.Add(index);
                }
            }
        }
    }
}
