// ------------------------------------------------------------------------------------------------
// <copyright file="ConformancePoint.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers
{
    /// <summary>
    /// The service conformance points a Systems Modeling API server can claim, per Systems Modeling API and Services Clause 2
    /// </summary>
    public enum ConformancePoint
    {
        /// <summary>
        /// Every operation of the ProjectService
        /// </summary>
        ProjectService,

        /// <summary>
        /// The query operations of the ProjectService
        /// </summary>
        ProjectServiceRead,

        /// <summary>
        /// Every operation of the ElementNavigationService
        /// </summary>
        ElementNavigationService,

        /// <summary>
        /// Every operation of the ProjectDataVersioningService
        /// </summary>
        ProjectDataVersioningService,

        /// <summary>
        /// The query operations of the ProjectDataVersioningService
        /// </summary>
        ProjectDataVersioningServiceRead,

        /// <summary>
        /// Every operation of the QueryService
        /// </summary>
        QueryService,

        /// <summary>
        /// The executeQuery operation of the QueryService
        /// </summary>
        QueryServiceRead,

        /// <summary>
        /// Every operation of the ExternalRelationshipService
        /// </summary>
        ExternalRelationshipService,

        /// <summary>
        /// Every operation of the ProjectUsageService
        /// </summary>
        ProjectUsageService,

        /// <summary>
        /// The getProjectUsages operation of the ProjectUsageService
        /// </summary>
        ProjectUsageServiceRead,

        /// <summary>
        /// The datatype operations the REST/HTTP PSM tags "Meta", which Clause 2 assigns to no service
        /// </summary>
        Meta
    }
}
