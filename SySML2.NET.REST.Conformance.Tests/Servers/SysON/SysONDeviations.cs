// ------------------------------------------------------------------------------------------------
// <copyright file="SysONDeviations.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.SysON
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    /// <summary>
    /// The known ways in which SysON deviates from the Systems Modeling API and Services specification
    /// </summary>
    public static class SysONDeviations
    {
        /// <summary>
        /// The required properties that the records leave out
        /// </summary>
        private static readonly HashSet<string> RecordProperties = ["alias", "name", "description", "deleted"];

        /// <summary>
        /// The mandatory derived references that are null although the elements that determine them are answered
        /// </summary>
        private static readonly HashSet<string> DerivableReferences =
        [
            "conjugatedPortDefinition",
            "eventOccurrence",
            "exhibitedState",
            "performedAction",
            "portDefinition"
        ];

        /// <summary>
        /// The mandatory derived references that are null when they depend on implied or library elements
        /// </summary>
        private static readonly HashSet<string> ImpliedReferences = ["instantiatedType", "result", "subjectParameter"];

        /// <summary>
        /// Gets the deviation that the identity of a change is not the identifier of its element
        /// </summary>
        public static ServerDeviation ChangeIdentityNotElement { get; } = new()
        {
            Title = "the identity of a change differs from the identifier of its element",
            Operations = "GET /projects/{projectId}/commits/{commitId}/changes and GET /projects/{projectId}/commits/{commitId}/changes/{changeId}",
            Expected = "the identity has the identifier of the data",
            Observed = "a generated identifier",
            Specification = "Systems Modeling API and Services, Clause 7.1.2, Data Identity",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2816",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects/{projectId}/commits/{commitId}/changes" or "GET /projects/{projectId}/commits/{commitId}/changes/{changeId}" }
                && (observation.Detail.StartsWith("the identities of the changes", StringComparison.Ordinal) || observation.Detail.StartsWith("the identity of the change", StringComparison.Ordinal))
        };

        /// <summary>
        /// Gets the deviation that the declared values of the direction are not accepted
        /// </summary>
        public static ServerDeviation DirectionInLowerCaseRefused { get; } = new()
        {
            Title = "the direction in, out or both is answered with the page of the web application",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships",
            Expected = "the relationships, for the declared values in, out and both",
            Observed = "200 with text/html; only upper-case values are accepted",
            Specification = "ptc/25-02-30, parameter direction",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2817",
            PreventsReading = true,
            Explains = observation => observation is { Expectation: Expectation.ResponseConforms, Operation: "GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships", Call.StatusCode: HttpStatusCode.OK, Violation.Kind: ContractViolationKind.UndeclaredMediaType }
                && observation.Call.RequestLine.Contains("direction=", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a failed diff is answered with the page of the web application
        /// </summary>
        public static ServerDeviation DiffFailureAnsweredWithPage { get; } = new()
        {
            Title = "a failed diff is answered with the page of the web application",
            Operations = "GET /projects/{projectId}/commits/{compareCommitId}/diff",
            Expected = "an Error with a client or server error status, for example for an unknown commit",
            Observed = "200 with text/html",
            Specification = "ptc/25-02-30, diff; Systems Modeling API and Services, Clause 7.2.3, diffCommits",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2542",
            PreventsReading = true,
            Explains = observation => observation is { Expectation: Expectation.ResponseConforms, Operation: "GET /projects/{projectId}/commits/{compareCommitId}/diff", Call.StatusCode: HttpStatusCode.OK, Violation.Kind: ContractViolationKind.UndeclaredMediaType }
        };

        /// <summary>
        /// Gets the deviation that an error answer carries no <c>Error</c>
        /// </summary>
        public static ServerDeviation ErrorWithoutErrorBody { get; } = new()
        {
            Title = "a 404 answer carries no body instead of an Error",
            Operations = "every operation with a path parameter",
            Expected = "an application/json body with an Error",
            Observed = "no body",
            Specification = "ptc/25-02-30, response 404",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2838",
            Explains = observation => observation is { Expectation: Expectation.ResponseConforms, Call.StatusCode: HttpStatusCode.NotFound, Violation.Kind: ContractViolationKind.UnexpectedBody }
        };

        /// <summary>
        /// Gets the deviation that the elements are not paged
        /// </summary>
        public static ServerDeviation PagesIgnored { get; } = new()
        {
            Title = "the elements are answered in one page, whatever the page size",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements",
            Expected = "a page of at most page[size] elements, with a link to the next page",
            Observed = "every element in one answer, without a link",
            Specification = "ptc/25-02-30, parameter page[size]; Systems Modeling API and Services, Clause 8.1.3, Pagination",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2818",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects/{projectId}/commits/{commitId}/elements" }
                && (observation.Detail.StartsWith("the elements of the first page", StringComparison.Ordinal) || observation.Detail.StartsWith("the link to the next page", StringComparison.Ordinal))
        };

        /// <summary>
        /// Gets the deviation that a commit names its previous commits <c>previousCommits</c>
        /// </summary>
        public static ServerDeviation PreviousCommitMisnamed { get; } = new()
        {
            Title = "a commit holds previousCommits instead of previousCommit",
            Operations = "GET of commits",
            Expected = "the required property previousCommit",
            Observed = "the undeclared property previousCommits",
            Specification = "ptc/25-02-30, Commit.previousCommit",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2835",
            Explains = observation => observation.Violation?.Error is { } error
                && ((error.Keyword == "additionalProperties" && error.Location.EndsWith("/previousCommits", StringComparison.Ordinal))
                    || (error.Keyword == "required" && error.MissingProperties.Contains("previousCommit") && error.MissingProperties.All(name => name == "previousCommit" || RecordProperties.Contains(name))))
        };

        /// <summary>
        /// Gets the deviation that a reference usage can leave out <c>ownedReferenceSubsetting</c>
        /// </summary>
        public static ServerDeviation OwnedReferenceSubsettingLeftOut { get; } = new()
        {
            Title = "an element leaves out the required ownedReferenceSubsetting",
            Operations = "every operation that answers elements",
            Expected = "null when the feature owns no reference subsetting",
            Observed = "the property is left out",
            Specification = "ptc/25-02-30, required of ReferenceUsage",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2840",
            Explains = observation => observation.Violation?.Error is { Keyword: "required", MissingProperties: ["ownedReferenceSubsetting"] }
        };

        /// <summary>
        /// Gets the deviation that the API records leave out required properties
        /// </summary>
        public static ServerDeviation RecordsWithoutRequiredProperties { get; } = new()
        {
            Title = "records leave out the required alias, name, description and deleted",
            Operations = "every operation that answers projects, branches, commits or changes",
            Expected = "every required property, empty or null when not set",
            Observed = "the properties are left out",
            Specification = "ptc/25-02-30, required of Project, Branch, Commit, DataVersion and DataIdentity",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2836",
            Explains = observation => observation.Violation?.Error is { Keyword: "required" } error && error.MissingProperties.Contains("alias") && error.MissingProperties.All(RecordProperties.Contains)
        };

        /// <summary>
        /// Gets the deviation that the membership of the root namespace is not among the elements of the commit
        /// </summary>
        public static ServerDeviation RootMembershipNotListed { get; } = new()
        {
            Title = "the root namespace and its membership are not among the elements of the commit",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements and GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships",
            Expected = "every relationship of an element is among the elements of the commit",
            Observed = "the relationships of a top-level element include a membership that the elements leave out",
            Specification = "Systems Modeling API and Services, Clause 7.2.2, getElements",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2709",
            Explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships" }
                && observation.Detail.StartsWith("the relationships of the package without a direction", StringComparison.Ordinal)
                && observation.Detail.Contains("Extra (1)", StringComparison.Ordinal)
                && !observation.Detail.Contains("Missing", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a feature holds <c>isNonunique</c>
        /// </summary>
        public static ServerDeviation UndeclaredIsNonunique { get; } = new()
        {
            Title = "a feature holds the undeclared property isNonunique",
            Operations = "every operation that answers elements",
            Expected = "the declared properties only, with isUnique",
            Observed = "isNonunique next to isUnique",
            Specification = "ptc/25-02-30, additionalProperties of Feature and its specializations",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2709",
            Explains = observation => observation.Violation?.Error is { Keyword: "additionalProperties" } error && error.Location.EndsWith("/isNonunique", StringComparison.Ordinal)
        };

        /// <summary>
        /// Gets the deviation that a mandatory derived reference is null although the elements that determine it are answered
        /// </summary>
        public static ServerDeviation DerivableReferenceIsNull { get; } = new()
        {
            Title = "a mandatory derived reference is null although the elements that determine it are answered",
            Operations = "every operation that answers elements",
            Expected = "a reference to the derived element",
            Observed = "null, for example for the portDefinition of a conjugated port typing",
            Specification = "ptc/25-02-30, for example ConjugatedPortTyping.portDefinition; SysML v2, Clauses 8.3.12.3 and 8.3.9.2, deriveConjugatedPortTypingPortDefinition and deriveEventOccurrenceUsageEventOccurrence",
            SpecificationConflict = "Clause 2 makes Derived Property Conformance optional, so the PDF admits the null; the OpenAPI document requires the reference and prevails by Clause 2",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2839",
            Explains = observation => IsNullReference(observation, DerivableReferences)
        };

        /// <summary>
        /// Gets the deviation that a mandatory derived reference is null when it depends on implied or library elements
        /// </summary>
        public static ServerDeviation ImpliedReferenceIsNull { get; } = new()
        {
            Title = "a mandatory derived reference is null when it depends on implied or library elements",
            Operations = "every operation that answers elements",
            Expected = "a reference to the derived element",
            Observed = "null, for example for the result of a literal expression",
            Specification = "ptc/25-02-30, for example LiteralInteger.result",
            SpecificationConflict = "Clause 2 makes Derived Property Conformance optional, so the PDF admits the null; the OpenAPI document requires the reference and prevails by Clause 2",
            Explains = observation => IsNullReference(observation, ImpliedReferences)
        };

        /// <summary>
        /// Gets the deviation that a feature typing can have no type
        /// </summary>
        public static ServerDeviation UnresolvedTypeIsNull { get; } = new()
        {
            Title = "the type of a feature typing is null when the import did not resolve its name",
            Operations = "every operation that answers elements",
            Expected = "a reference to the type",
            Observed = "null for type and general",
            Specification = "ptc/25-02-30, FeatureTyping.type and FeatureTyping.general",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2540",
            Explains = observation => observation.Violation?.Error is { Keyword: "type" } error && (error.Location.EndsWith("/type", StringComparison.Ordinal) || error.Location.EndsWith("/general", StringComparison.Ordinal))
        };

        /// <summary>
        /// Gets the deviation that an unknown commit is answered as if it were the only commit
        /// </summary>
        public static ServerDeviation UnknownCommitIgnored { get; } = new()
        {
            Title = "the elements and roots of an unknown commit are those of the only commit",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements and GET /projects/{projectId}/commits/{commitId}/roots",
            Expected = "404 Not Found",
            Observed = "200 with the elements of the only commit",
            Specification = "ptc/25-02-30, response 404 of both operations",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2819",
            Explains = observation => observation is { Expectation: Expectation.UnknownResourceIsNotFound, Operation: "GET /projects/{projectId}/commits/{commitId}/elements" or "GET /projects/{projectId}/commits/{commitId}/roots", Call.StatusCode: HttpStatusCode.OK }
        };

        /// <summary>
        /// Gets the deviation that an unknown element has an empty list of relationships
        /// </summary>
        public static ServerDeviation UnknownElementWithoutRelationships { get; } = new()
        {
            Title = "the relationships of an unknown element are an empty list",
            Operations = "GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships",
            Expected = "404 Not Found",
            Observed = "200 with an empty list",
            Specification = "ptc/25-02-30, response 404",
            UpstreamIssue = "https://github.com/eclipse-syson/syson/issues/2837",
            Explains = observation => observation is { Expectation: Expectation.UnknownResourceIsNotFound, Operation: "GET /projects/{projectId}/commits/{commitId}/elements/{relatedElementId}/relationships", Call.StatusCode: HttpStatusCode.OK }
        };

        /// <summary>
        /// Gets every known deviation
        /// </summary>
        public static IReadOnlyList<ServerDeviation> All { get; } =
        [
            ChangeIdentityNotElement,
            DerivableReferenceIsNull,
            DiffFailureAnsweredWithPage,
            DirectionInLowerCaseRefused,
            ErrorWithoutErrorBody,
            ImpliedReferenceIsNull,
            OwnedReferenceSubsettingLeftOut,
            PagesIgnored,
            PreviousCommitMisnamed,
            RecordsWithoutRequiredProperties,
            RootMembershipNotListed,
            UndeclaredIsNonunique,
            UnknownCommitIgnored,
            UnknownElementWithoutRelationships,
            UnresolvedTypeIsNull
        ];

        /// <summary>
        /// Queries whether an observation is one of the given references not holding a reference
        /// </summary>
        /// <param name="observation">The observation</param>
        /// <param name="names">The names of the references</param>
        /// <returns>
        /// True when the violation is a wrong type at one of the references
        /// </returns>
        private static bool IsNullReference(Observation observation, HashSet<string> names)
        {
            return observation.Violation?.Error is { Keyword: "type" } error && names.Contains(error.Location[(error.Location.LastIndexOf('/') + 1)..]);
        }
    }
}
