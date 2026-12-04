// ------------------------------------------------------------------------------------------------
// <copyright file="IdentifierExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System;

    using SysML2.NET.Common;
    using SysML2.NET.Identifiers;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;
    using PimDataVersion = SysML2.NET.PIM.DTO.DataVersion;
    using PocoElement = SysML2.NET.Core.POCO.Root.Elements.IElement;
    using PsmDataVersion = SysML2.NET.PSM.DTO.DataVersion;

    /// <summary>
    /// Extension methods that give new data its identifier
    /// </summary>
    public static class IdentifierExtensions
    {
        /// <summary>
        /// Identifier assignment for anything identified by a <see cref="Guid"/>
        /// </summary>
        /// <param name="subject">The new data to identify</param>
        /// <typeparam name="T">The type of the identified data</typeparam>
        extension<T>(T subject) where T : class, IIdentified
        {
            /// <summary>
            /// Sets the <see cref="IIdentified.Id"/> of the subject, and the <c>ElementId</c> of an element, to a new <see cref="Identifier.NewId"/>,
            /// except a data version, which receives a random version 4 UUID (Systems Modeling API and Services §7.1.2)
            /// </summary>
            /// <returns>The subject.</returns>
            /// <exception cref="ArgumentNullException">If the subject is null</exception>
            /// <exception cref="InvalidOperationException">If the subject already has an identifier</exception>
            public T AssignNewId()
            {
                if (subject == null)
                {
                    throw new ArgumentNullException(nameof(subject));
                }

                EnsureUnidentified(subject.Id);

                var identifier = subject is PimDataVersion or PsmDataVersion ? Guid.NewGuid() : Identifier.NewId();

                switch (subject)
                {
                    case DtoElement element:
                        element.ElementId = identifier.ToString();
                        break;
                    case PocoElement element:
                        element.ElementId = identifier.ToString();
                        break;
                }

                subject.Id = identifier;
                return subject;
            }
        }

        /// <summary>
        /// Ensures that data has no identifier yet
        /// </summary>
        /// <param name="current">The identifier the data carries, <c>null</c> or <see cref="Guid.Empty"/> when it has none.</param>
        /// <exception cref="InvalidOperationException">If <paramref name="current"/> is already an identifier</exception>
        internal static void EnsureUnidentified(Guid? current)
        {
            if (current.GetValueOrDefault() != Guid.Empty)
            {
                throw new InvalidOperationException($"The data is already identified by {current}; an identifier never changes.");
            }
        }
    }
}
