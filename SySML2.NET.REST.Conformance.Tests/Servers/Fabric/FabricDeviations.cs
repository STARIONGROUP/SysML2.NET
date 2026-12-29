// ------------------------------------------------------------------------------------------------
// <copyright file="FabricDeviations.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Fabric
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;

    using SySML2.NET.REST.Conformance.Tests.Contract;
    using SySML2.NET.REST.Conformance.Tests.Scenarios.Models;

    /// <summary>
    /// The known ways in which the Concurrent Server of mycelium-fabric deviates from the Systems Modeling API and Services specification
    /// </summary>
    public static class FabricDeviations
    {
        /// <summary>
        /// The operations that create, update or execute a query
        /// </summary>
        private static readonly HashSet<string> QueryOperations =
        [
            "POST /projects/{projectId}/queries",
            "PUT /projects/{projectId}/queries/{queryId}",
            "GET /projects/{projectId}/query-results",
            "POST /projects/{projectId}/query-results"
        ];

        /// <summary>
        /// Gets the deviation that element payloads leave out the derived properties
        /// </summary>
        public static ServerDeviation DerivedPropertiesLeftOut { get; } = new()
        {
            Title = "element payloads leave out the derived properties",
            Operations = "every operation that answers elements, also as the payload of a change or a difference",
            Expected = "every property the schema of the metaclass requires, including the derived ones such as name, owner and qualifiedName",
            Observed = "only the properties that are not derived, also when the commit sent the derived values",
            Specification = "ptc/25-02-30, required of every element schema; Systems Modeling API and Services, Clause 2, Derived Property Conformance",
            SpecificationConflict = "Clause 2 lets a provider claim no Derived Property Conformance, so the PDF admits the omission; the OpenAPI document requires the properties and prevails by Clause 2",
            Explains = observation => observation.Violation?.Error is { Keyword: "required" } error && error.MissingProperties.Count > 0 && error.MissingProperties.All(DtoMetadata.DerivedPropertyNames.Contains)
        };

        /// <summary>
        /// Gets the deviation that a commit referring to data the branch does not hold is refused
        /// </summary>
        public static ServerDeviation ReferenceOutsideBranchRefused { get; } = new()
        {
            Title = "a commit that refers to data the branch does not hold is refused",
            Operations = "POST /projects/{projectId}/commits",
            Expected = "201 with the commit",
            Observed = "400, naming the data the branch never held",
            Specification = "Systems Modeling API and Services, Clause 7.1.2, Commit, whose invariants do not require referenced data to be on the branch",
            Explains = observation => observation is { Expectation: Expectation.ValidRequestSucceeds, Operation: "POST /projects/{projectId}/commits", Call: { StatusCode: HttpStatusCode.BadRequest, ResponseBody: var body } }
                && body.Contains("never held", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that the relationships of an element leave out those it is a derived end of
        /// </summary>
        public static ServerDeviation RelationshipsByDerivedEndMissing { get; } = new()
        {
            Title = "the relationships of an element leave out those whose end is derived",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships",
            Expected = "every relationship whose source or target is the element, such as a membership of its namespace",
            Observed = "only the relationships that hold the element in a property that is not derived",
            Specification = "ptc/25-02-30, getRelationshipsByProjectCommitRelatedElement; KerML, Clause 8.3.2.4.3, membershipOwningNamespace redefines source",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships" }
                && observation.Detail.StartsWith("the relationships", StringComparison.Ordinal)
                && observation.Detail.Contains("Missing", StringComparison.Ordinal)
                && !observation.Detail.Contains("Extra", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a query that selects properties is refused
        /// </summary>
        public static ServerDeviation SelectingQueryRefused { get; } = new()
        {
            Title = "a query that selects properties is refused",
            Operations = "POST and PUT of a query, and the execution of a query",
            Expected = "the query is saved or executed, and an unknown query is answered 404",
            Observed = "400, the server does not execute a query that selects properties yet",
            Specification = "ptc/25-02-30, QueryRequest.select; Systems Modeling API and Services, Clause 7.1.4, Query",
            Explains = observation => observation is { Expectation: Expectation.ValidRequestSucceeds or Expectation.UnknownResourceIsNotFound, Call: { StatusCode: HttpStatusCode.BadRequest, ResponseBody: var body } }
                && QueryOperations.Contains(observation.Operation)
                && body.Contains("does not execute a query that selects properties", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that the changes of a commit holding external data stop at the first payload
        /// </summary>
        public static ServerDeviation ChangesCutOffAtPayload { get; } = new()
        {
            Title = "the changes of a commit stop at a payload that is not an element",
            Operations = "GET /projects/{projectId}/commits/{commitId}/changes",
            Expected = "200 with every change, including those whose payload is external data, an external relationship or a project usage",
            Observed = "200 with a body that ends after the first such \"payload\" key, because the SysML2.NET 0.32.0 serializer throws once the response has started",
            Specification = "ptc/25-02-30, DataVersion.payload; Systems Modeling API and Services, Clause 7.1.2, Data and its realizations",
            PreventsReading = true,
            Explains = observation => observation is { Expectation: Expectation.ResponseConforms, Operation: "GET /projects/{projectId}/commits/{commitId}/changes", Violation.Kind: ContractViolationKind.InvalidJson, Call.ResponseBody: var body }
                && body.TrimEnd().EndsWith("\"payload\":", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a query with a composite constraint fails
        /// </summary>
        public static ServerDeviation CompositeConstraintQueryFails { get; } = new()
        {
            Title = "a query with a composite constraint fails",
            Operations = "POST and PUT of a query, and the execution of a query",
            Expected = "the query is saved or executed",
            Observed = "500, because the SysML2.NET 0.32.0 deserializer casts the nested constraint requests to IConstraint",
            Specification = "ptc/25-02-30, CompositeConstraintRequest.constraint; Systems Modeling API and Services, Clause 7.1.4, CompositeConstraint",
            Explains = observation => observation is { Expectation: Expectation.ValidRequestSucceeds, Call: { StatusCode: HttpStatusCode.InternalServerError, RequestBody: var request } }
                && QueryOperations.Contains(observation.Operation)
                && request.Contains("\"CompositeConstraint\"", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets every known deviation
        /// </summary>
        public static IReadOnlyList<ServerDeviation> All { get; } =
        [
            DerivedPropertiesLeftOut,
            ReferenceOutsideBranchRefused,
            RelationshipsByDerivedEndMissing,
            SelectingQueryRefused,
            ChangesCutOffAtPayload,
            CompositeConstraintQueryFails
        ];
    }
}
