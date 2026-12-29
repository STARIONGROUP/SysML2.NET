// ------------------------------------------------------------------------------------------------
// <copyright file="FabricDeviationsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.Fabric
{
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    [TestFixture]
    public class FabricDeviationsTestFixture
    {
        private const string SelectRefused = """{ "@type": "Error", "description": "postQueryByProject: This server does not execute a query that selects properties yet." }""";

        private const string NeverHeld = """{ "@type": "Error", "description": "postCommitByProject: The change makes 1 depend on 2, which branch 3 never held." }""";

        private const string CutOffChanges = """[{"@type":"DataVersion","@id":"1","identity":{"@type":"DataIdentity","@id":"2"},"payload":""";

        private const string CompositeQuery = """{ "@type": "Query", "where": { "@type": "CompositeConstraint", "operator": "and", "constraint": [] } }""";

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
                Assert.That(FabricDeviations.All.Select(deviation => deviation.Title), Is.Unique);
                Assert.That(FabricDeviations.All.Select(deviation => deviation.UpstreamIssue), Is.All.Null.Or.StartsWith("https://github.com/mycelium-cmbse/mycelium-fabric/issues/"));

                Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["name", "owner", "qualifiedName"] }), Is.SameAs(FabricDeviations.DerivedPropertiesLeftOut));
                Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["name", "declaredName"] }), Is.Null);
                Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x")), Is.Null);

                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/commits", HttpStatusCode.BadRequest, responseBody: NeverHeld), Is.SameAs(FabricDeviations.ReferenceOutsideBranchRefused));
                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/commits", HttpStatusCode.BadRequest, responseBody: """{ "@type": "Error", "description": "The identity 1 belongs to project 2, not to project 3." }"""), Is.Null);
                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/branches", HttpStatusCode.BadRequest, responseBody: NeverHeld), Is.Null);

                Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK, detail: "the relationships in direction out of Package 1 after \"create\"\n  Missing (2): < 1, 2 >"), Is.SameAs(FabricDeviations.RelationshipsByDerivedEndMissing));
                Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK, detail: "the relationships in direction out of Package 1\n  Missing (1): < 1 >\n  Extra (1): < 2 >"), Is.Null);
                Assert.That(this.Explain(Expectation.ContentIsCorrect, HttpMethod.Get, "projects/1/commits/1/elements", HttpStatusCode.OK, detail: "the relationships\n  Missing (1): < 1 >"), Is.Null);

                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/queries", HttpStatusCode.BadRequest, responseBody: SelectRefused), Is.SameAs(FabricDeviations.SelectingQueryRefused));
                Assert.That(this.Explain(Expectation.UnknownResourceIsNotFound, HttpMethod.Put, "projects/1/queries/1", HttpStatusCode.BadRequest, responseBody: SelectRefused), Is.SameAs(FabricDeviations.SelectingQueryRefused));
                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/queries", HttpStatusCode.BadRequest, responseBody: """{ "@type": "Error", "description": "The request body requires a 'name'." }"""), Is.Null);
                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/commits", HttpStatusCode.BadRequest, responseBody: SelectRefused), Is.Null);
                Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/changes", HttpStatusCode.OK, responseBody: CutOffChanges, kind: ContractViolationKind.InvalidJson), Is.SameAs(FabricDeviations.ChangesCutOffAtPayload));
                Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/changes", HttpStatusCode.OK, responseBody: "[{\"@type\":\"DataVersion\"", kind: ContractViolationKind.InvalidJson), Is.Null);
                Assert.That(this.Explain(Expectation.ResponseConforms, HttpMethod.Get, "projects/1/commits/1/elements", HttpStatusCode.OK, responseBody: CutOffChanges, kind: ContractViolationKind.InvalidJson), Is.Null);
                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/query-results", HttpStatusCode.InternalServerError, requestBody: CompositeQuery), Is.SameAs(FabricDeviations.CompositeConstraintQueryFails));
                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/query-results", HttpStatusCode.InternalServerError, requestBody: """{ "@type": "Query", "where": { "@type": "PrimitiveConstraint" } }"""), Is.Null);
                Assert.That(this.Explain(Expectation.ValidRequestSucceeds, HttpMethod.Post, "projects/1/commits", HttpStatusCode.InternalServerError, requestBody: CompositeQuery), Is.Null);
            }
        }

        private ServerDeviation Explain(Expectation expectation, HttpMethod method, string path, HttpStatusCode statusCode, SchemaError error = null, string detail = "observed", string requestBody = "", ContractViolationKind? kind = null, string responseBody = "")
        {
            var violationKind = error == null ? kind : ContractViolationKind.SchemaMismatch;
            var violation = violationKind is { } value ? new ContractViolation(value, error?.ToString() ?? detail) { Error = error } : null;
            var call = new EndpointCall(this.openApi.Match(method, path), $"{method} {path}", statusCode) { RequestBody = requestBody, ResponseMediaType = "application/json", ResponseBody = responseBody };
            var observation = new Observation(expectation, call, detail, violation);

            return FabricDeviations.All.FirstOrDefault(deviation => deviation.Explains(observation));
        }
    }
}
