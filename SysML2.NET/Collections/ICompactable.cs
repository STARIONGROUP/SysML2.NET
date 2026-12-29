// ------------------------------------------------------------------------------------------------
// <copyright file="ICompactable.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Collections
{
    /// <summary>
    /// A stored sequence whose removals can be deferred and then dropped together in one pass
    /// </summary>
    internal interface ICompactable
    {
        /// <summary>
        /// Drops, in one pass, the items whose removal was deferred.
        /// </summary>
        void Compact();
    }
}
