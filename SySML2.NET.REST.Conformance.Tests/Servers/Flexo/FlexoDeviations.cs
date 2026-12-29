// ------------------------------------------------------------------------------------------------
// <copyright file="FlexoDeviations.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Flexo
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    /// <summary>
    /// The known ways in which Flexo deviates from the Systems Modeling API and Services specification
    /// </summary>
    public static class FlexoDeviations
    {
        /// <summary>
        /// The types of data that are no element
        /// </summary>
        private static readonly IReadOnlyList<string> OtherDataTypes = ["ExternalData", "ExternalRelationship", "ProjectUsage"];

        /// <summary>
        /// The required properties that the records leave out
        /// </summary>
        private static readonly HashSet<string> RecordProperties = ["alias", "name", "description", "deleted"];

        /// <summary>
        /// The required properties that an element leaves out when the element they refer to is deleted
        /// </summary>
        private static readonly IReadOnlyList<HashSet<string>> ReferenceProperties =
        [
            ["general", "superclassifier"],
            ["memberElement", "ownedMemberElement"],
            ["membershipOwningNamespace", "owningRelatedElement"],
            ["owner", "owningNamespace"]
        ];

        /// <summary>
        /// The operations that answer an unknown resource with another status than 404, with that status
        /// </summary>
        private static readonly HashSet<(string Operation, HttpStatusCode Status)> UnknownResourceStatuses =
        [
            ("GET /projects/{projectId}/branches", HttpStatusCode.Forbidden),
            ("GET /projects/{projectId}/tags", HttpStatusCode.Forbidden),
            ("GET /projects/{projectId}/commits", HttpStatusCode.Forbidden),
            ("DELETE /projects/{projectId}/branches/{branchId}", HttpStatusCode.InternalServerError),
            ("GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships", HttpStatusCode.OK),
            ("PUT /projects/{projectId}/queries/{queryId}", HttpStatusCode.OK)
        ];

        /// <summary>
        /// Gets the deviation that the answer to a create of a commit names no previous commit
        /// </summary>
        public static ServerDeviation CommitAnsweredWithoutPreviousCommit { get; } = new()
        {
            Title = "the answer to a create of a commit names no previous commit",
            Operations = "POST /projects/{projectId}/commits",
            Expected = "previousCommit holds the head the branch had before the commit",
            Observed = "previousCommit is empty",
            Specification = "ptc/25-02-30, Commit.previousCommit; Systems Modeling API and Services, Clause 7.1.2, Branch",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/49",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "POST /projects/{projectId}/commits" } && observation.Detail.StartsWith("the previous commits of the commit", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that the default branch of a new project names a head that is no commit
        /// </summary>
        public static ServerDeviation NewBranchHeadNotCommit { get; } = new()
        {
            Title = "the default branch of a new project names a head that is no commit of the project",
            Operations = "GET /projects/{projectId}/branches/{branchId} and GET /projects/{projectId}/commits",
            Expected = "no head, or a head that the commits of the project list",
            Observed = "a head that the commits of the project do not list, and whose GET answers 404; the first commit names no previous commit",
            Specification = "Systems Modeling API and Services, Clause 7.1.2, Branch, whose head is the commit to which the branch is currently pointing",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects/{projectId}/commits" } && observation.Detail.StartsWith("the head of the new branch", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a commit to a new branch can be refused
        /// </summary>
        public static ServerDeviation CommitRefusedAfterBranch { get; } = new()
        {
            Title = "a commit right after the create of a branch can be refused",
            Operations = "POST /projects/{projectId}/commits",
            Expected = "201 Created",
            Observed = "409 Conflict, intermittently: the create of the branch is answered before its transaction is released",
            Specification = "ptc/25-02-30, postCommitByProject; Systems Modeling API and Services, Clause 7.2.3, createCommit",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-layer1-service/issues/296",
            Explains = observation => observation is { Expectation: Expectation.ValidRequestSucceeds, Operation: "POST /projects/{projectId}/commits", Call.StatusCode: HttpStatusCode.Conflict }
        };

        /// <summary>
        /// Gets the deviation that a commit loses its description
        /// </summary>
        public static ServerDeviation CommitWithoutDescription { get; } = new()
        {
            Title = "a commit is stored without its description",
            Operations = "GET /projects/{projectId}/commits/{commitId}",
            Expected = "the description that was sent",
            Observed = "an empty description: layer1 v0.3.1 ignores the message parameter, which its develop branch reads",
            Specification = "ptc/25-02-30, Commit.description; Systems Modeling API and Services, Clause 7.1.2",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects/{projectId}/commits/{commitId}" } && observation.Detail.StartsWith("the description of the commit", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a create answers 200 OK
        /// </summary>
        public static ServerDeviation CreatedAnsweredOk { get; } = new()
        {
            Title = "a create answers 200 instead of 201",
            Operations = "POST of projects, branches, tags, commits and queries",
            Expected = "201 Created",
            Observed = "200 OK, which falls under the Error schema of the default response",
            Specification = "ptc/25-02-30, responses of the five create operations",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/39",
            Explains = observation => observation is { Expectation: Expectation.ResponseConforms, Call: { StatusCode: HttpStatusCode.OK, Operation: { } operation } call } && operation.Method == HttpMethod.Post
                && !operation.Responses.ContainsKey("200") && operation.Responses.TryGetValue("201", out var created) && created.Check(call.ResponseMediaType, call.ResponseBody).All(violation => IsExplainedByOtherThanCreatedAnsweredOk(call, violation))
        };

        /// <summary>
        /// Gets the deviation that the datatypes are not paged
        /// </summary>
        public static ServerDeviation DatatypePagesIgnored { get; } = new()
        {
            Title = "the datatypes are answered in one page, whatever the page size",
            Operations = "GET /meta/datatypes",
            Expected = "a page of at most page[size] datatypes, with a link to the next page",
            Observed = "every datatype in one answer, without a link",
            Specification = "ptc/25-02-30, parameters of getDatatypes; Systems Modeling API and Services, Clause 8.1.3, Pagination, which speaks of collections of records and not of the $defs of this answer",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /meta/datatypes" } && (observation.Detail.StartsWith("the datatypes of a page", StringComparison.Ordinal) || observation.Detail.StartsWith("the link to the next page", StringComparison.Ordinal))
        };

        /// <summary>
        /// Gets the deviation that the datatypes are known by a bare name
        /// </summary>
        public static ServerDeviation DatatypesWithoutUri { get; } = new()
        {
            Title = "the datatypes are identified by a bare name instead of a URI",
            Operations = "GET /meta/datatypes and GET /meta/datatypes/{datatypeId}",
            Expected = "a datatype is listed and read by its URI",
            Observed = "the URI is neither listed nor found",
            Specification = "ptc/25-02-30, parameter datatypeId with format uri and the $id of the schemas; for the listing, only the example Datatypes",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/47",
            Explains = observation => observation is { Expectation: Expectation.ValidRequestSucceeds, Operation: "GET /meta/datatypes/{datatypeId}", Call.StatusCode: HttpStatusCode.NotFound }
                || (observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /meta/datatypes" } && observation.Detail.StartsWith("the names of the datatypes", StringComparison.Ordinal))
        };

        /// <summary>
        /// Gets the deviation that a reference to a deleted element leaves a required property absent
        /// </summary>
        public static ServerDeviation DeletedReferencesAbsent { get; } = new()
        {
            Title = "an element that referred to a deleted element leaves out the required reference",
            Operations = "GET of the changes and the elements of a commit",
            Expected = "the element is deleted as well, or the reference is null where the property admits it",
            Observed = "the property is left out",
            Specification = "ptc/25-02-30, required of the element types; Systems Modeling API and Services, Clause 7.2.3, createCommit; KerML, Clause 8.3.2.1.2",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/44",
            Explains = observation => observation is { Operation: "GET /projects/{projectId}/commits/{commitId}/changes" or "GET /projects/{projectId}/commits/{commitId}/changes/{changeId}" or "GET /projects/{projectId}/commits/{commitId}/elements", Violation.Error: { Keyword: "required" } error }
                && ReferenceProperties.Any(properties => properties.SetEquals(error.MissingProperties))
        };

        /// <summary>
        /// Gets the deviation that a deletion keeps the owned elements and the incoming relationships
        /// </summary>
        public static ServerDeviation DeletionWithoutConsequences { get; } = new()
        {
            Title = "a deletion keeps what the element owns and its incoming relationships",
            Operations = "POST /projects/{projectId}/commits, as read with GET /projects/{projectId}/commits/{commitId}/elements",
            Expected = "what the deleted element owns and its incoming relationships are deleted as well",
            Observed = "they are kept",
            Specification = "KerML, Clauses 8.3.2.1.2 and 8.3.2.1.3; Systems Modeling API and Services, Clause 7.2.3, createCommit",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/44",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects/{projectId}/commits/{commitId}/elements" } && observation.Detail.StartsWith("the differences of the elements that a deletion affects", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that the diff of two commits is not implemented
        /// </summary>
        public static ServerDeviation DiffNotImplemented { get; } = new()
        {
            Title = "the diff of two commits is not implemented",
            Operations = "GET /projects/{projectId}/commits/{compareCommitId}/diff",
            Expected = "200 with the differences, or 404 for an unknown commit",
            Observed = "501 Not Implemented",
            Specification = "ptc/25-02-30, diff; Systems Modeling API and Services, Clause 7.2.3, diffCommits",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/50",
            Explains = observation => observation is { Operation: "GET /projects/{projectId}/commits/{compareCommitId}/diff", Call.StatusCode: HttpStatusCode.NotImplemented }
        };

        /// <summary>
        /// Gets the deviation that an error answer carries no <c>Error</c>
        /// </summary>
        public static ServerDeviation ErrorWithoutErrorBody { get; } = new()
        {
            Title = "an error answer carries an empty or text/plain body instead of an Error",
            Operations = "every operation",
            Expected = "an application/json body with an Error",
            Observed = "no body, or a text/plain body",
            Specification = "ptc/25-02-30, responses 404 and default",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/40",
            Explains = observation => observation is { Expectation: Expectation.ResponseConforms, Call.IsSuccess: false, Violation.Kind: ContractViolationKind.UnexpectedBody or ContractViolationKind.UndeclaredMediaType }
        };

        /// <summary>
        /// Gets the deviation that a merge without a body fails
        /// </summary>
        public static ServerDeviation MergeWithoutBodyFails { get; } = new()
        {
            Title = "a merge without a body answers 500",
            Operations = "POST /projects/{projectId}/branches/{targetBranchId}/merge",
            Expected = "201 with the merge commit: the body is optional",
            Observed = "500 Internal Server Error",
            Specification = "ptc/25-02-30, requestBody of merge, not required; Systems Modeling API and Services, Clause 7.2.3, mergeIntoBranch, resolution [0..*]",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/50",
            Explains = observation => observation is { Expectation: Expectation.ValidRequestSucceeds, Operation: "POST /projects/{projectId}/branches/{targetBranchId}/merge", Call.StatusCode: HttpStatusCode.InternalServerError }
        };

        /// <summary>
        /// Gets the deviation that data which is no element is listed as an element
        /// </summary>
        public static ServerDeviation OtherDataListedAsElements { get; } = new()
        {
            Title = "the elements and roots of a commit include data that is no element",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements and GET /projects/{projectId}/commits/{commitId}/roots",
            Expected = "elements only",
            Observed = "project usages, external data and external relationships as well",
            Specification = "ptc/25-02-30, Element; Systems Modeling API and Services, Clause 7.2.2, getElements and getRootElements",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/45",
            PreventsReading = true,
            Explains = observation => observation is { Operation: "GET /projects/{projectId}/commits/{commitId}/elements" or "GET /projects/{projectId}/commits/{commitId}/roots", Violation.Error: { Keyword: "const" } error }
                && OtherDataTypes.Any(type => error.Message.StartsWith($"\"{type}\" is none of the types", StringComparison.Ordinal))
        };

        /// <summary>
        /// Gets the deviation that the previous commits of a commit are no array
        /// </summary>
        public static ServerDeviation PreviousCommitNotArray { get; } = new()
        {
            Title = "previousCommit is an object or null instead of an array",
            Operations = "GET of commits",
            Expected = "an array, empty for the first commit",
            Observed = "one object, or null for the first commit",
            Specification = "ptc/25-02-30, Commit.previousCommit",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/38",
            PreventsReading = true,
            Explains = observation => observation.Violation?.Error is { Keyword: "type" } error && error.Location.EndsWith("/previousCommit", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that the project usage of an element is answered as an array
        /// </summary>
        public static ServerDeviation ProjectUsageAsArray { get; } = new()
        {
            Title = "the project usage of an element is an array of every project usage of the commit",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements/{elementId}/projectUsage",
            Expected = "one project usage, or 404 for an unknown element",
            Observed = "200 with an array, whatever the element",
            Specification = "ptc/25-02-30, getProjectUsageByProjectCommitElement",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/46",
            PreventsReading = true,
            Explains = observation => observation is { Operation: "GET /projects/{projectId}/commits/{commitId}/elements/{elementId}/projectUsage", Call.StatusCode: HttpStatusCode.OK }
                && (observation.Expectation == Expectation.UnknownResourceIsNotFound || observation.Violation?.Error is { Keyword: "type", Location: "" })
        };

        /// <summary>
        /// Gets the deviation that a query with the instanceOf operator is refused
        /// </summary>
        public static ServerDeviation InstanceOfRejected { get; } = new()
        {
            Title = "a query with the instanceOf operator is refused",
            Operations = "POST /projects/{projectId}/query-results",
            Expected = "200 with the instances of the metaclass; this suite counts its specializations too, a reading Clause 7.1.4 leaves open",
            Observed = "400 Bad Request",
            Specification = "ptc/25-02-30, PrimitiveConstraint.operator; Systems Modeling API and Services, Clause 7.1.4",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/48",
            Explains = observation => observation is { Expectation: Expectation.ValidRequestSucceeds, Operation: "POST /projects/{projectId}/query-results", Call.StatusCode: HttpStatusCode.BadRequest }
                && observation.Call.RequestBody.Contains("\"operator\":\"instanceOf\"", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a query sent with GET is not implemented
        /// </summary>
        public static ServerDeviation QueryResultsGetNotImplemented { get; } = new()
        {
            Title = "the results of a query sent with GET are not implemented",
            Operations = "GET /projects/{projectId}/query-results",
            Expected = "200 with the results, or 404 for an unknown project",
            Observed = "501 Not Implemented",
            Specification = "ptc/25-02-30, getQueryResultsByProjectIdQuery; Systems Modeling API and Services, Clause 8.1.3, executeQuery: either the GET or the POST endpoint may be used",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/51",
            Explains = observation => observation is { Operation: "GET /projects/{projectId}/query-results", Call.StatusCode: HttpStatusCode.NotImplemented }
        };

        /// <summary>
        /// Gets the deviation that query results hold the selected properties only
        /// </summary>
        public static ServerDeviation QueryResultsProjected { get; } = new()
        {
            Title = "query results hold only the properties that the query selects",
            Operations = "GET /projects/{projectId}/queries/{queryId}/results and POST /projects/{projectId}/query-results",
            Expected = "complete Data",
            Observed = "Data without the properties that are not selected",
            Specification = "ptc/25-02-30, Data",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/42",
            SpecificationConflict = "Clause 7.1.4 says that select lists the properties included in the response; the OpenAPI document requires every property and prevails by Clause 2",
            Explains = observation => observation is { Operation: "GET /projects/{projectId}/queries/{queryId}/results" or "POST /projects/{projectId}/query-results", Violation.Error: { Keyword: "required" } error }
                && !error.MissingProperties.Contains("@id") && !error.MissingProperties.Contains("@type")
        };

        /// <summary>
        /// Gets the deviation that a query is stored without its name
        /// </summary>
        public static ServerDeviation QueryWithoutName { get; } = new()
        {
            Title = "a query is stored without its name",
            Operations = "PUT /projects/{projectId}/queries/{queryId}",
            Expected = "the name that was sent",
            Observed = "no name",
            Specification = "ptc/25-02-30, Query.name; Systems Modeling API and Services, Clause 7.1.4",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/41",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "PUT /projects/{projectId}/queries/{queryId}" } && observation.Detail.StartsWith("the new name of the query", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that the API records leave out required properties
        /// </summary>
        public static ServerDeviation RecordsWithoutRequiredProperties { get; } = new()
        {
            Title = "records leave out the required alias, name, description and deleted",
            Operations = "every operation that answers projects, branches, tags, commits, queries or changes",
            Expected = "every required property, empty or null when not set",
            Observed = "the properties are left out",
            Specification = "ptc/25-02-30, required of Project, Branch, Tag, Commit, Query, DataVersion and DataIdentity",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/41",
            Explains = observation => observation.Violation?.Error is { Keyword: "required" } error && error.MissingProperties.Contains("alias") && error.MissingProperties.All(RecordProperties.Contains)
        };

        /// <summary>
        /// Gets the deviation that a request for an unknown resource is not answered 404
        /// </summary>
        public static ServerDeviation UnknownResourceNotFound { get; } = new()
        {
            Title = "an unknown resource is answered 403, 500 or 200 instead of 404",
            Operations = "GET of the branches, tags and commits of an unknown project; DELETE of an unknown branch; GET of the relationships of an unknown element; PUT of an unknown query",
            Expected = "404 Not Found",
            Observed = "403, 500, 200 and 200",
            Specification = "ptc/25-02-30, response 404 of these operations",
            UpstreamIssue = "https://github.com/Open-MBEE/flexo-mms-sysmlv2/issues/43",
            Explains = observation => observation.Expectation == Expectation.UnknownResourceIsNotFound && UnknownResourceStatuses.Contains((observation.Operation, observation.Call.StatusCode))
        };

        /// <summary>
        /// Gets every known deviation
        /// </summary>
        public static IReadOnlyList<ServerDeviation> All { get; } =
        [
            CommitAnsweredWithoutPreviousCommit,
            CommitRefusedAfterBranch,
            CommitWithoutDescription,
            CreatedAnsweredOk,
            DatatypePagesIgnored,
            DatatypesWithoutUri,
            DeletedReferencesAbsent,
            DeletionWithoutConsequences,
            DiffNotImplemented,
            ErrorWithoutErrorBody,
            InstanceOfRejected,
            MergeWithoutBodyFails,
            NewBranchHeadNotCommit,
            OtherDataListedAsElements,
            PreviousCommitNotArray,
            ProjectUsageAsArray,
            QueryResultsGetNotImplemented,
            QueryResultsProjected,
            QueryWithoutName,
            RecordsWithoutRequiredProperties,
            UnknownResourceNotFound
        ];

        /// <summary>
        /// Queries whether a violation of the body of a create against its 201 response is explained by another
        /// known deviation
        /// </summary>
        /// <param name="call">
        /// The create
        /// </param>
        /// <param name="violation">
        /// The violation of the 201 response
        /// </param>
        /// <returns>
        /// <c>true</c> when a deviation other than <see cref="CreatedAnsweredOk"/> explains it
        /// </returns>
        private static bool IsExplainedByOtherThanCreatedAnsweredOk(EndpointCall call, ContractViolation violation)
        {
            var observation = new Observation(Expectation.ResponseConforms, call, violation.ToString(), violation);

            return All.Where(deviation => deviation != CreatedAnsweredOk).Any(deviation => deviation.Explains(observation));
        }
    }
}
