// ------------------------------------------------------------------------------------------------
// <copyright file="OptionallyIdentifiedExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System;

    using SysML2.NET.Identifiers;
    using SysML2.NET.PSM.DTO;

    /// <summary>
    /// Extension methods that give a new request its version 7 identifier
    /// </summary>
    public static class OptionallyIdentifiedExtensions
    {
        /// <summary>
        /// Identifier assignment for a request whose identifier is optional
        /// </summary>
        /// <param name="request">The request whose new data to identify</param>
        /// <typeparam name="T">The type of the request</typeparam>
        extension<T>(T request) where T : class, IOptionallyIdentified
        {
            /// <summary>
            /// Sets the <see cref="IOptionallyIdentified.Id"/> of the request to a new <see cref="Identifier.NewId"/>
            /// </summary>
            /// <returns>The request.</returns>
            /// <exception cref="ArgumentNullException">If the request is null</exception>
            /// <exception cref="InvalidOperationException">If the request already has an identifier</exception>
            public T AssignNewId()
            {
                if (request == null)
                {
                    throw new ArgumentNullException(nameof(request));
                }

                IdentifierExtensions.EnsureUnidentified(request.Id);

                request.Id = Identifier.NewId();
                return request;
            }
        }
    }
}
