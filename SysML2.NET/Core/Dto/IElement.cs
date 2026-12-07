// ------------------------------------------------------------------------------------------------
// <copyright file="IElement.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Core.DTO.Root.Elements
{
    using System;

    using SysML2.NET.Common;

    /// <summary>
    /// Hand-coded <see cref="IElement"/> interface
    /// </summary>
    public partial interface IElement : IData, IDataRequest, ICloneable
    {
    }
}