// ------------------------------------------------------------------------------------------------
// <copyright file="IElementLookup.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Resolves element identifiers to POCOs while a POCO graph is assembled, and collects the references it cannot resolve.
    /// </summary>
    public interface IElementLookup
    {
        /// <summary>
        /// Queries the POCO identified by <paramref name="identifier"/>.
        /// </summary>
        /// <param name="identifier">The identifier of the element</param>
        /// <param name="element">The POCO, or <c>null</c> when the lookup does not hold it</param>
        /// <returns><c>true</c> when the lookup holds the element</returns>
        bool TryGetElement(Guid identifier, out IElement element);

        /// <summary>
        /// Records that a reference of <paramref name="referencing"/> names an element the lookup does not hold.
        /// </summary>
        /// <param name="referencing">The POCO that holds the reference</param>
        /// <param name="propertyName">The metamodel name of the referencing property</param>
        /// <param name="identifier">The identifier of the missing element</param>
        void ReportUnresolved(IElement referencing, string propertyName, Guid identifier);
    }
}
