// ------------------------------------------------------------------------------------------------
// <copyright file="DtoConversion.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using Microsoft.Extensions.Logging;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;
    using PocoElement = SysML2.NET.Core.POCO.Root.Elements.IElement;

    /// <summary>
    /// The shape of the generated Dal <c>ToDto</c> extension methods, which convert a POCO to its DTO
    /// </summary>
    /// <typeparam name="TPoco">
    /// The type of the POCO
    /// </typeparam>
    /// <param name="poco">
    /// The POCO to convert
    /// </param>
    /// <param name="includeDerivedProperties">
    /// Whether the derived properties are computed and set on the DTO
    /// </param>
    /// <param name="logger">
    /// The <see cref="ILogger"/> of the conversion, or <c>null</c>
    /// </param>
    /// <returns>
    /// The DTO
    /// </returns>
    public delegate DtoElement DtoConversion<in TPoco>(TPoco poco, bool includeDerivedProperties, ILogger logger) where TPoco : PocoElement;
}
