// ------------------------------------------------------------------------------------------------
// <copyright file="SysONDeviationsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Servers.SysON
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;

    using NUnit.Framework;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    [TestFixture]
    public class SysONDeviationsTestFixture
    {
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
                Assert.That(SysONDeviations.All.Select(deviation => deviation.Title), Is.Unique);
                Assert.That(SysONDeviations.All.Select(deviation => deviation.UpstreamIssue), Is.All.Null.Or.StartsWith("https://github.com/eclipse-syson/syson/issues/"));
            }

            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/changes", HttpStatusCode.OK, detail: "the identities of the changes"), Is.SameAs(SysONDeviations.ChangeIdentityNotElement));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/changes/1", HttpStatusCode.OK, detail: "the identity of the change"), Is.SameAs(SysONDeviations.ChangeIdentityNotElement));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/changes", HttpStatusCode.OK, detail: "the change of the part definition"), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/diff", HttpStatusCode.OK, kind: ContractViolationKind.UndeclaredMediaType, query: "?baseCommitId=1"), Is.SameAs(SysONDeviations.DiffFailureAnsweredWithPage));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/diff", HttpStatusCode.InternalServerError, kind: ContractViolationKind.UndeclaredMediaType, query: "?baseCommitId=1"), Is.Null);
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK, kind: ContractViolationKind.UndeclaredMediaType, query: "?direction=in"), Is.SameAs(SysONDeviations.DirectionInLowerCaseRefused));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK, kind: ContractViolationKind.UndeclaredMediaType), Is.Null);
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, kind: ContractViolationKind.UndeclaredMediaType), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1", HttpStatusCode.NotFound, kind: ContractViolationKind.UnexpectedBody), Is.SameAs(SysONDeviations.ErrorWithoutErrorBody));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1", HttpStatusCode.OK, kind: ContractViolationKind.UnexpectedBody), Is.Null);

            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/elements", HttpStatusCode.OK, detail: "the link to the next page"), Is.SameAs(SysONDeviations.PagesIgnored));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/elements", HttpStatusCode.OK, detail: "the elements of every page"), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits", HttpStatusCode.OK, new SchemaError("/0/previousCommits", "additionalProperties", "x")), Is.SameAs(SysONDeviations.PreviousCommitMisnamed));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["alias", "name", "previousCommit"] }), Is.SameAs(SysONDeviations.PreviousCommitMisnamed));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["previousCommit", "owningProject"] }), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["alias"] }), Is.SameAs(SysONDeviations.RecordsWithoutRequiredProperties));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["alias", "defaultBranch"] }), Is.Null);

            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK, detail: "the relationships of the package without a direction Extra (1)"), Is.SameAs(SysONDeviations.RootMembershipNotListed));
            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK, detail: "the relationships of the package without a direction Missing (1) Extra (1)"), Is.Null);
            Assert.That(this.Explain(Expectation.ContentIsCorrect, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK, detail: "the relationships of the package without a direction Missing (1)"), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["ownedReferenceSubsetting"] }), Is.SameAs(SysONDeviations.OwnedReferenceSubsettingLeftOut));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError(string.Empty, "required", "x") { MissingProperties = ["ownedReferenceSubsetting", "owner"] }), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/isNonunique", "additionalProperties", "x")), Is.SameAs(SysONDeviations.UndeclaredIsNonunique));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/isOther", "additionalProperties", "x")), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/portDefinition", "type", "x")), Is.SameAs(SysONDeviations.DerivableReferenceIsNull));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/portDefinition", "required", "x")), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/result", "type", "x")), Is.SameAs(SysONDeviations.ImpliedReferenceIsNull));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/owner", "type", "x")), Is.Null);

            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/type", "type", "x")), Is.SameAs(SysONDeviations.UnresolvedTypeIsNull));
            Assert.That(this.Explain(Expectation.ResponseConforms, "projects/1/commits/1/elements", HttpStatusCode.OK, new SchemaError("/0/@type", "type", "x")), Is.Null);

            Assert.That(this.Explain(Expectation.UnknownResourceIsNotFound, "projects/1/commits/1/roots", HttpStatusCode.OK), Is.SameAs(SysONDeviations.UnknownCommitIgnored));
            Assert.That(this.Explain(Expectation.UnknownResourceIsNotFound, "projects/1/commits/1/elements/1/relationships", HttpStatusCode.OK), Is.SameAs(SysONDeviations.UnknownElementWithoutRelationships));
            Assert.That(this.Explain(Expectation.UnknownResourceIsNotFound, "projects/1", HttpStatusCode.OK), Is.Null);
        }

        private ServerDeviation Explain(Expectation expectation, string path, HttpStatusCode statusCode, SchemaError error = null, ContractViolationKind? kind = null, string detail = "observed", string query = "")
        {
            var violationKind = error == null ? kind : ContractViolationKind.SchemaMismatch;
            var violation = violationKind is { } value ? new ContractViolation(value, detail) { Error = error } : null;
            var observation = new Observation(expectation, new EndpointCall(this.openApi.Match(HttpMethod.Get, path), $"GET {path}{query}", statusCode), detail, violation);

            return SysONDeviations.All.FirstOrDefault(deviation => deviation.Explains(observation));
        }
    }
}
