// ------------------------------------------------------------------------------------------------
// <copyright file="FlexoDeviationsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Flexo
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    [TestFixture]
    public class FlexoDeviationsTestFixture
    {
        private const string CreatedProject = """{ "@id": "6a1c5e2e-4f0e-4b8e-9d9e-2b1d6f7e8a90", "@type": "Project", "alias": [], "created": "2026-01-01T00:00:00Z", "defaultBranch": { "@id": "7b2d6f3f-5a1f-4c9f-8eaf-3c2e7a8f9ba1" }, "description": null, "name": "created" }""";

        private OpenApiDocument openApi;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            this.openApi = OpenApiDocument.Load(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "ptc-25-02-30.json"));
        }

        [Test]
        public void VerifyAll()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(FlexoDeviations.All.Select(deviation => deviation.Title), Is.Unique);
                Assert.That(FlexoDeviations.All.Select(deviation => deviation.UpstreamIssue), Is.All.Null.Or.StartsWith("https://github.com/Open-MBEE/flexo-mms-"));
            }

            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Post, "projects", HttpStatusCode.OK, new SchemaError("/@type", "const", "x"), responseBody: CreatedProject), Is.SameAs(FlexoDeviations.CreatedAnsweredOk));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Post, "projects", HttpStatusCode.OK, new SchemaError("/@type", "const", "x"), responseBody: CreatedProject.Replace("\"alias\": [], ", string.Empty, StringComparison.Ordinal)), Is.SameAs(FlexoDeviations.CreatedAnsweredOk));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Post, "projects", HttpStatusCode.OK, new SchemaError("/@type", "const", "x"), responseBody: CreatedProject.Replace("\"name\"", "\"title\"", StringComparison.Ordinal)), Is.Null);
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Post, "projects", HttpStatusCode.OK, new SchemaError("/@type", "const", "x")), Is.Null);
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Put, "projects/1", HttpStatusCode.OK, new SchemaError("/@type", "const", "x")), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["alias"] }), Is.SameAs(FlexoDeviations.RecordsWithoutRequiredProperties));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["alias", "defaultBranch"] }), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits", HttpStatusCode.OK, new SchemaError("/0/previousCommit", "type", "x")), Is.SameAs(FlexoDeviations.PreviousCommitNotArray));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits", HttpStatusCode.OK, new SchemaError("/0/owningProject", "type", "x")), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Post, "projects/1/query-results", HttpStatusCode.OK, new SchemaError("/0", "required", "x") { MissingProperties = ["owner"] }), Is.SameAs(FlexoDeviations.QueryResultsProjected));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Post, "projects/1/query-results", HttpStatusCode.OK, new SchemaError("/0", "required", "x") { MissingProperties = ["@type", "owner"] }), Is.Null);

            Assert.That(this.Explain(Expectation.UnknownResourceIsNotFound, HttpMethod.Get, "projects/1/tags", HttpStatusCode.Forbidden), Is.SameAs(FlexoDeviations.UnknownResourceNotFound));
            Assert.That(this.Explain(Expectation.UnknownResourceIsNotFound, HttpMethod.Get, "projects/1/tags", HttpStatusCode.OK), Is.Null);
            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Get, "projects/1/tags", HttpStatusCode.Forbidden), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0", "required", "x") { MissingProperties = ["general", "superclassifier"] }), Is.SameAs(FlexoDeviations.DeletedReferencesAbsent));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/changes/1", HttpStatusCode.OK, new SchemaError("/payload", "required", "x") { MissingProperties = ["memberElement", "ownedMemberElement"] }), Is.SameAs(FlexoDeviations.DeletedReferencesAbsent));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0", "required", "x") { MissingProperties = ["general", "owner"] }), Is.Null);
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["general", "superclassifier"] }), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/roots", HttpStatusCode.OK, new SchemaError("/0/@type", "const", "\"ProjectUsage\" is none of the types the schema admits")), Is.SameAs(FlexoDeviations.OtherDataListedAsElements));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/roots", HttpStatusCode.OK, new SchemaError("/0/@type", "const", "\"Rocket\" is none of the types the schema admits")), Is.Null);

            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/commits", HttpStatusCode.Conflict), Is.SameAs(FlexoDeviations.CommitRefusedAfterBranch));
            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/commits", HttpStatusCode.InternalServerError), Is.Null);

            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/query-results", HttpStatusCode.BadRequest, requestBody: "{\"where\":{\"operator\":\"instanceOf\"}}"), Is.SameAs(FlexoDeviations.InstanceOfRejected));
            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/query-results", HttpStatusCode.BadRequest, requestBody: "{\"where\":{\"operator\":\"in\"}}"), Is.Null);

            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits/1", HttpStatusCode.OK, detail: "the description of the commit"), Is.SameAs(FlexoDeviations.CommitWithoutDescription));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits/1/elements", HttpStatusCode.OK, detail: "the differences of the elements that a deletion affects after \"x\""), Is.SameAs(FlexoDeviations.DeletionWithoutConsequences));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits/1/elements", HttpStatusCode.OK, detail: "the differences of the elements with the model after \"x\""), Is.Null);

            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Post, "projects/1/commits", HttpStatusCode.OK, detail: "the previous commits of the commit"), Is.SameAs(FlexoDeviations.CommitAnsweredWithoutPreviousCommit));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits", HttpStatusCode.OK, detail: "the head of the new branch among the commits of the project"), Is.SameAs(FlexoDeviations.NewBranchHeadNotCommit));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits", HttpStatusCode.OK, detail: "the commits of the project"), Is.Null);
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/branches/1", HttpStatusCode.OK, detail: "the head of the new branch among the commits of the project"), Is.Null);
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits/1", HttpStatusCode.OK, detail: "the previous commits of the commit"), Is.Null);

            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "meta/datatypes", HttpStatusCode.OK, detail: "the link to the next page"), Is.SameAs(FlexoDeviations.DatatypePagesIgnored));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "meta/datatypes", HttpStatusCode.OK, detail: "the datatype"), Is.Null);

            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Get, "meta/datatypes/Boolean", HttpStatusCode.NotFound), Is.SameAs(FlexoDeviations.DatatypesWithoutUri));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "meta/datatypes", HttpStatusCode.OK, detail: "the names of the datatypes"), Is.SameAs(FlexoDeviations.DatatypesWithoutUri));
            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Get, "meta/datatypes/Boolean", HttpStatusCode.InternalServerError), Is.Null);

            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Get, "projects/1/commits/1/diff", HttpStatusCode.NotImplemented), Is.SameAs(FlexoDeviations.DiffNotImplemented));
            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Get, "projects/1/commits/1/diff", HttpStatusCode.InternalServerError), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1", HttpStatusCode.NotFound, kind: ContractViolationKind.UnexpectedBody), Is.SameAs(FlexoDeviations.ErrorWithoutErrorBody));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1", HttpStatusCode.OK, kind: ContractViolationKind.UnexpectedBody), Is.Null);

            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/branches/1/merge", HttpStatusCode.InternalServerError), Is.SameAs(FlexoDeviations.MergeWithoutBodyFails));
            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/branches/1/merge", HttpStatusCode.Conflict), Is.Null);

            Assert.That(this.Explain(Expectation.UnknownResourceIsNotFound, HttpMethod.Get, "projects/1/commits/1/elements/1/projectUsage", HttpStatusCode.OK), Is.SameAs(FlexoDeviations.ProjectUsageAsArray));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements/1/projectUsage", HttpStatusCode.OK, new SchemaError(string.Empty, "type", "x")), Is.SameAs(FlexoDeviations.ProjectUsageAsArray));
            Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements/1/projectUsage", HttpStatusCode.OK, new SchemaError("/usedProjectCommit", "type", "x")), Is.Null);

            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Get, "projects/1/query-results", HttpStatusCode.NotImplemented), Is.SameAs(FlexoDeviations.QueryResultsGetNotImplemented));
            Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Get, "projects/1/query-results", HttpStatusCode.InternalServerError), Is.Null);

            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Put, "projects/1/queries/1", HttpStatusCode.OK, detail: "the new name of the query"), Is.SameAs(FlexoDeviations.QueryWithoutName));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Put, "projects/1/queries/1", HttpStatusCode.OK, detail: "the where of the query"), Is.Null);
        }

        private ServerDeviation Explain(Expectation expectation, HttpMethod method, string path, HttpStatusCode statusCode, SchemaError error = null, string detail = "observed", string requestBody = "", ContractViolationKind? kind = null, string responseBody = "")
        {
            var violationKind = error == null ? kind : ContractViolationKind.SchemaMismatch;
            var violation = violationKind is { } value ? new ContractViolation(value, error?.ToString() ?? detail) { Error = error } : null;
            var call = new EndpointCall(this.openApi.Match(method, path), $"{method} {path}", statusCode) { RequestBody = requestBody, ResponseMediaType = "application/json", ResponseBody = responseBody };
            var observation = new Observation(expectation, call, detail, violation);

            return FlexoDeviations.All.FirstOrDefault(deviation => deviation.Explains(observation));
        }
    }
}
