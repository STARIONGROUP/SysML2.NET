// ------------------------------------------------------------------------------------------------
// <copyright file="ImportFixpoint.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System.Collections.Generic;

    using SysML2.NET.Core.POCO.Root.Namespaces;

    /// <summary>
    /// Resolves Namespaces that import each other by evaluating each of them once per round until no result grows, instead of
    /// once per path (KerML §8.2.3.5.1).
    /// </summary>
    internal sealed class ImportFixpoint
    {
        /// <summary>
        /// The Namespaces evaluated in the current round, per kind of visibility.
        /// </summary>
        private readonly HashSet<(INamespace Subject, bool IsRecursive, bool IncludeAll)> evaluated = [];

        /// <summary>
        /// The single kind of visibility each Namespace is queried with.
        /// </summary>
        private readonly Dictionary<INamespace, (bool IsRecursive, bool IncludeAll)> visibilities = [];

        /// <summary>
        /// Whether a result grew in the current round.
        /// </summary>
        private bool hasChanged;

        /// <summary>
        /// Gets a value indicating whether the results can differ from those resolved per path, and must not be used.
        /// </summary>
        internal bool IsPathDependent { get; private set; }

        /// <summary>
        /// Gets the visible Memberships found so far, per Namespace and kind of visibility.
        /// </summary>
        internal Dictionary<(INamespace Subject, bool IsRecursive, bool IncludeAll), List<IMembership>> Results { get; } = [];

        /// <summary>
        /// Computes the visible Memberships of a Namespace and of every Namespace it reaches.
        /// </summary>
        /// <param name="excluded">The <see cref="ExcludedNamespaces"/> that belong to this fixpoint</param>
        /// <param name="subject">The Namespace</param>
        /// <param name="isRecursive">Whether the Memberships of owned Namespaces are included</param>
        /// <param name="includeAll">Whether Memberships that are not public are included</param>
        internal void Compute(ExcludedNamespaces excluded, INamespace subject, bool isRecursive, bool includeAll)
        {
            do
            {
                this.hasChanged = false;
                this.evaluated.Clear();
                this.QueryVisibleMemberships(excluded, subject, isRecursive, includeAll);
            }
            while (this.hasChanged && !this.IsPathDependent);
        }

        /// <summary>
        /// Returns the visible Memberships of a Namespace found so far, evaluating it when the current round has not yet.
        /// </summary>
        /// <param name="excluded">The excluded Namespaces</param>
        /// <param name="subject">The Namespace</param>
        /// <param name="isRecursive">Whether the Memberships of owned Namespaces are included</param>
        /// <param name="includeAll">Whether Memberships that are not public are included</param>
        /// <returns>The visible <see cref="IMembership"/>s, not to be modified</returns>
        internal List<IMembership> QueryVisibleMemberships(ExcludedNamespaces excluded, INamespace subject, bool isRecursive, bool includeAll)
        {
            if (!this.visibilities.TryAdd(subject, (isRecursive, includeAll)) && this.visibilities[subject] != (isRecursive, includeAll))
            {
                this.RecordPathDependence();
            }

            var key = (subject, isRecursive, includeAll);

            if (!this.IsPathDependent && this.evaluated.Add(key))
            {
                var memberships = subject.VisibleMemberships(excluded, isRecursive, includeAll);

                // Results only grow from one round to the next, so an equal count means an equal content.
                this.hasChanged |= !this.Results.TryGetValue(key, out var previous) || previous.Count != memberships.Count;
                this.Results[key] = memberships;
            }

            return this.Results.TryGetValue(key, out var result) ? result : [];
        }

        /// <summary>
        /// Records that the results can differ from those resolved per path.
        /// </summary>
        internal void RecordPathDependence()
        {
            this.IsPathDependent = true;
        }
    }
}
