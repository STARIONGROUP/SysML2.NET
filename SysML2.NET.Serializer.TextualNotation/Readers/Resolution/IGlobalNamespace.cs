// -------------------------------------------------------------------------------------------------
// <copyright file="IGlobalNamespace.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Resolution
{
    using SysML2.NET.Core.POCO.Root.Namespaces;

    /// <summary>
    /// The global namespace of a root namespace: the visible memberships of the root namespaces that are
    /// available to it, such as those of the model libraries (KerML §8.2.3.5.2).
    /// </summary>
    public interface IGlobalNamespace
    {
        /// <summary>
        /// Resolves a simple name in the global namespace (KerML §8.2.3.5.4).
        /// </summary>
        /// <param name="name">The name or short name.</param>
        /// <returns>A visible membership of an available root namespace with that name, or <c>null</c>.</returns>
        IMembership Resolve(string name);
    }
}
