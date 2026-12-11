// ------------------------------------------------------------------------------------------------
// <copyright file="AssemblerExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.PIM.DTO;

    /// <summary>
    /// Applies versioned element changes through the assembler's existing update and explicit-deletion contract.
    /// </summary>
    public static class AssemblerExtensions
    {
        /// <summary>
        /// Validates and synchronizes a complete set of PIM data versions without changing the caller's records.
        /// </summary>
        /// <param name="assembler">The assembler that owns the canonical model.</param>
        /// <param name="versions">The data versions whose null payloads identify deletions.</param>
        /// <exception cref="ArgumentNullException">The assembler or version collection is null.</exception>
        /// <exception cref="ArgumentException">A version has a missing, empty, duplicate or mismatched data identity.</exception>
        /// <exception cref="NotSupportedException">A payload is not a core element DTO.</exception>
        public static void Synchronize(this IAssembler assembler, IReadOnlyList<DataVersion> versions)
        {
            var target = assembler ?? throw new ArgumentNullException(nameof(assembler));
            var changes = versions ?? throw new ArgumentNullException(nameof(versions));
            var identities = new HashSet<Guid>();

            foreach (var version in changes)
            {
                if (version?.Identity == null || version.Identity.Id == Guid.Empty || !identities.Add(version.Identity.Id))
                {
                    throw new ArgumentException("Every version must have a nonempty, unique data identity.", nameof(versions));
                }

                if (version.Payload == null)
                {
                    continue;
                }

                if (version.Payload is not IElement element)
                {
                    throw new NotSupportedException("The assembler accepts only core element DTO payloads.");
                }

                if (element.Id != version.Identity.Id)
                {
                    throw new ArgumentException("An element payload must match its data identity.", nameof(versions));
                }
            }

            var elements = changes.Select(version => version.Payload).OfType<IElement>().ToArray();
            var deleted = changes.Where(version => version.Payload == null).Select(version => version.Identity.Id).ToArray();
            target.Synchronize(elements, deleted);
        }

        /// <summary>
        /// Maps REST/HTTP data versions through their native PIM conversion and synchronizes the validated changes.
        /// </summary>
        /// <param name="assembler">The assembler that owns the canonical model.</param>
        /// <param name="versions">The REST/HTTP data versions whose null payloads identify deletions.</param>
        /// <exception cref="ArgumentNullException">The assembler or version collection is null.</exception>
        /// <exception cref="ArgumentException">A version has a missing, empty, duplicate or mismatched data identity.</exception>
        /// <exception cref="NotSupportedException">A payload is not a core element DTO.</exception>
        public static void Synchronize(this IAssembler assembler, IReadOnlyList<SysML2.NET.PSM.DTO.DataVersion> versions)
        {
            var target = assembler ?? throw new ArgumentNullException(nameof(assembler));
            var changes = versions ?? throw new ArgumentNullException(nameof(versions));
            target.Synchronize(changes.Select(version => version?.ToPim()).ToArray());
        }
    }
}
