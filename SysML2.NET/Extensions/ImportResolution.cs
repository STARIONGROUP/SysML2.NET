// ------------------------------------------------------------------------------------------------
// <copyright file="ImportResolution.cs" company="Starion Group S.A.">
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
    /// The excluded Namespaces of a query on one Namespace, together with the Memberships its Imports resolve to, so that each
    /// Import is resolved at most once per query.
    /// </summary>
    internal sealed class ImportResolution : ExcludedNamespaces
    {
        /// <summary>
        /// The Memberships resolved so far, per Import.
        /// </summary>
        private readonly Dictionary<IImport, List<IMembership>> membershipsByImport = [];

        /// <summary>
        /// The Namespace whose Imports are resolved.
        /// </summary>
        private readonly INamespace importingNamespace;

        /// <summary>
        /// The result of <see cref="INamespace.ImportedMemberships"/>, once computed.
        /// </summary>
        private List<IMembership> importedMemberships;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImportResolution"/> class.
        /// </summary>
        /// <param name="importingNamespace">The Namespace whose Imports are resolved</param>
        /// <param name="excluded">The excluded Namespaces</param>
        internal ImportResolution(INamespace importingNamespace, List<INamespace> excluded) : base(From(excluded))
        {
            this.importingNamespace = importingNamespace;
        }

        /// <summary>
        /// Returns the resolution that <paramref name="excluded"/> already is for a Namespace, or a new one.
        /// </summary>
        /// <param name="importingNamespace">The Namespace whose Imports are resolved</param>
        /// <param name="excluded">The excluded Namespaces</param>
        /// <returns>The <see cref="ImportResolution"/></returns>
        internal static ImportResolution For(INamespace importingNamespace, List<INamespace> excluded)
        {
            return excluded is ImportResolution resolution && ReferenceEquals(resolution.importingNamespace, importingNamespace)
                ? resolution
                : new ImportResolution(importingNamespace, excluded);
        }

        /// <summary>
        /// Returns the imported Memberships of the Namespace, as defined by its metaclass.
        /// </summary>
        /// <returns>The imported <see cref="IMembership"/>s</returns>
        internal List<IMembership> QueryImportedMemberships()
        {
            return this.importedMemberships ??= this.importingNamespace.ImportedMemberships(this);
        }

        /// <summary>
        /// Returns the Memberships that one Import of the Namespace resolves to.
        /// </summary>
        /// <param name="import">The <see cref="IImport"/></param>
        /// <returns>The <see cref="IMembership"/>s</returns>
        internal List<IMembership> QueryImportedMemberships(IImport import)
        {
            if (!this.membershipsByImport.TryGetValue(import, out var memberships))
            {
                memberships = import.ImportedMemberships(this.Including(this.importingNamespace));
                this.membershipsByImport.Add(import, memberships);
            }

            return memberships;
        }
    }
}
