// ------------------------------------------------------------------------------------------------
// <copyright file="ISession.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST
{
    /// <summary>
    /// Definition of the <see cref="ISession"/> that holds the connection to a server of the Systems Modeling API and Services
    /// </summary>
    public interface ISession : ISessionContext, ISessionLifecycle
    {
    }
}
