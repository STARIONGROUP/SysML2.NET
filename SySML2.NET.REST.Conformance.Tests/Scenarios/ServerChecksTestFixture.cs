// ------------------------------------------------------------------------------------------------
// <copyright file="ServerChecksTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading.Tasks;

    using NUnit.Framework;
    using NUnit.Framework.Interfaces;
    using NUnit.Framework.Internal;

    using RichardSzalay.MockHttp;

    using SySML2.NET.REST.Conformance.Tests.Contract;
    using SySML2.NET.REST.Conformance.Tests.Servers;

    using SysML2.NET.PSM;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.REST.Exceptions;

    [TestFixture]
    public class ServerChecksTestFixture
    {
        private const string ErrorBody = """{ "@type": "Error", "description": "x" }""";

        private static readonly Error ReadError = new() { Description = "x" };

        private MockHttpMessageHandler server;

        private EndpointRecorder recorder;

        private HttpClient httpClient;

        private ServerDeviation deviation;

        private Predicate<Observation> explains;

        private ServerChecks checks;

        [SetUp]
        public void SetUp()
        {
            var openApi = OpenApiDocument.Load(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "ptc-25-02-30.json"));

            this.server = new MockHttpMessageHandler();
            this.recorder = new EndpointRecorder(openApi, new Uri("http://localhost/"), this.server);
            this.httpClient = new HttpClient(this.recorder) { BaseAddress = new Uri("http://localhost/") };
            this.explains = _ => false;

            this.deviation = new ServerDeviation
            {
                Title = "known",
                Operations = "any",
                Expected = "a",
                Observed = "b",
                Specification = "c",
                PreventsReading = true,
                Explains = observation => this.explains(observation)
            };

            this.checks = new ServerChecks([this.deviation], this.recorder);
        }

        [TearDown]
        public void TearDown() => this.httpClient.Dispose();

        [Test]
        public void VerifyServerChecks()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new ServerChecks(null, this.recorder), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new ServerChecks([], null), Throws.TypeOf<ArgumentNullException>());
            }
        }

        [Test]
        public async Task VerifyContent()
        {
            Assert.That(() => this.checks.Content(1, null, "x"), Throws.TypeOf<ArgumentNullException>());

            await this.CallAsync(HttpStatusCode.OK, "[]");

            Assert.That(await RunAsync(() => this.Content(1)), Is.Empty);

            Assert.That(await RunAsync(() => this.Content(2)), Has.Exactly(1).Matches<AssertionResult>(result => result.Status == AssertionStatus.Failed && result.Message.Contains("the number")));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.checks.UntriagedObservations, Has.Count.EqualTo(1));
                Assert.That(this.checks.UntriagedObservations[0], Does.StartWith("ContentIsCorrect: GET /projects answered 200"));
                Assert.That(this.checks.ObservedDeviations, Is.Empty);
            }

            this.explains = observation => observation is { Expectation: Expectation.ContentIsCorrect, Operation: "GET /projects" };

            Assert.That(this.checks.UnobservedDeviations, Is.EqualTo([this.deviation]));
            Assert.That(await RunAsync(() => this.Content(2)), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Warning));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.checks.UnobservedDeviations, Is.Empty);
                Assert.That(this.checks.ObservedDeviations, Is.EqualTo([this.deviation]));
                Assert.That(this.checks.UntriagedObservations, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyNotFoundAsync()
        {
            await Assert.ThatAsync(() => this.checks.NotFoundAsync(null), Throws.TypeOf<ArgumentNullException>());

            Assert.That(await RunAsync(() => this.checks.NotFoundAsync(() => this.FailAsync(HttpStatusCode.NotFound, ErrorBody, ReadError))), Is.Empty);
            Assert.That(await RunAsync(() => this.checks.NotFoundAsync(() => this.FailAsync(HttpStatusCode.NotFound, ErrorBody, null))), Has.Exactly(1).Matches<AssertionResult>(result => result.Message.Contains("SysML2.NET defect")));
            Assert.That(await RunAsync(() => this.checks.NotFoundAsync(() => this.FailAsync(HttpStatusCode.Forbidden, ErrorBody, ReadError))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Failed));
            Assert.That(await RunAsync(() => this.checks.NotFoundAsync(() => this.CallAsync(HttpStatusCode.OK, "[]"))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Failed));

            var isNonConformingNotFound = false;

            Assert.That(await RunAsync(async () => isNonConformingNotFound = await this.checks.NotFoundAsync(() => this.FailAsync(HttpStatusCode.NotFound, "{}", null))), Is.Empty);
            Assert.That(isNonConformingNotFound, Is.True);

            this.explains = observation => observation.Expectation == Expectation.UnknownResourceIsNotFound;

            var isNotFound = await this.checks.NotFoundAsync(() => this.FailAsync(HttpStatusCode.NotFound, ErrorBody, ReadError));
            Assert.That(isNotFound, Is.True);

            await RunAsync(async () => isNotFound = await this.checks.NotFoundAsync(() => this.CallAsync(HttpStatusCode.OK, "[]")));
            Assert.That(isNotFound, Is.False);

            await Assert.ThatAsync(() => this.checks.NotFoundAsync(() => this.MisreadAsync("{}")), Throws.TypeOf<JsonException>());

            this.explains = observation => observation.Expectation is Expectation.UnknownResourceIsNotFound or Expectation.ResponseConforms;

            Assert.That(await RunAsync(() => this.checks.NotFoundAsync(() => this.MisreadAsync("{}"))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Warning));
            await Assert.ThatAsync(() => this.checks.NotFoundAsync(() => this.MisreadAsync("[]")), Throws.TypeOf<JsonException>());
            await Assert.ThatAsync(() => this.checks.NotFoundAsync(() => throw new HttpRequestException("reset")), Throws.TypeOf<HttpRequestException>());
        }

        [Test]
        public async Task VerifyRejectedAsync()
        {
            Assert.That(await RunAsync(() => this.checks.RejectedAsync(() => this.FailAsync(HttpStatusCode.BadRequest, ErrorBody, ReadError))), Is.Empty);
            Assert.That(await RunAsync(() => this.checks.RejectedAsync(() => this.FailAsync(HttpStatusCode.InternalServerError, ErrorBody, ReadError))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Failed));
            Assert.That(await RunAsync(() => this.checks.RejectedAsync(() => this.CallAsync(HttpStatusCode.OK, "[]"))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Failed));

            this.explains = observation => observation.Expectation == Expectation.InvalidRequestIsRejected;

            Assert.That(await RunAsync(() => this.checks.RejectedAsync(() => this.CallAsync(HttpStatusCode.OK, "[]"))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Warning));
        }

        [Test]
        public async Task VerifyCompletesAsync()
        {
            await Assert.ThatAsync(() => this.checks.CompletesAsync(null), Throws.TypeOf<ArgumentNullException>());

            Assert.That(await this.checks.CompletesAsync(() => this.CallAsync(HttpStatusCode.OK, "[]")), Is.True);

            this.explains = observation => observation.Expectation == Expectation.ValidRequestSucceeds;
            var completes = true;

            var results = await RunAsync(async () => completes = await this.checks.CompletesAsync(() => this.FailAsync(HttpStatusCode.NotImplemented, ErrorBody, ReadError)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(completes, Is.False);
                Assert.That(results, Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Warning));
            }
        }

        [Test]
        public async Task VerifySucceedsAsync()
        {
            Assert.That(await this.checks.SucceedsAsync(() => Task.FromResult("result")), Is.EqualTo("result"));
            Assert.That(await RunAsync(() => this.checks.SucceedsAsync(() => this.FailAsync(HttpStatusCode.BadRequest, ErrorBody, ReadError))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Failed));
            await Assert.ThatAsync(() => this.checks.SucceedsAsync(() => this.MisreadAsync("{}")), Throws.TypeOf<JsonException>());

            this.explains = observation => observation.Expectation == Expectation.ResponseConforms;

            Assert.That(await RunAsync(() => this.checks.SucceedsAsync(() => this.MisreadAsync("{}"))), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Warning));
            await Assert.ThatAsync(() => this.checks.SucceedsAsync(() => this.MisreadAsync("[]")), Throws.TypeOf<JsonException>());
            await Assert.ThatAsync(() => this.checks.SucceedsAsync<string>(() => throw new HttpRequestException("reset")), Throws.TypeOf<HttpRequestException>());

            var readable = new ServerDeviation
            {
                Title = "readable",
                Operations = "any",
                Expected = "a",
                Observed = "b",
                Specification = "c",
                Explains = observation => observation.Expectation == Expectation.ResponseConforms
            };

            var checksOfReadable = new ServerChecks([readable], this.recorder);

            await Assert.ThatAsync(() => checksOfReadable.SucceedsAsync(() => this.MisreadAsync("{}")), Throws.TypeOf<JsonException>());
            Assert.That(checksOfReadable.UnobservedDeviations, Is.EqualTo([readable]));
        }

        [Test]
        public async Task VerifyReadAllAsync()
        {
            await Assert.ThatAsync(() => this.checks.ReadAllAsync<string>(null), Throws.TypeOf<ArgumentNullException>());

            var requested = new List<(int? Size, string After)>();

            var records = await this.checks.ReadAllAsync(parameters =>
            {
                requested.Add((parameters.PageSize, parameters.PageAfter?.Token));

                return Task.FromResult(requested.Count == 1 ? new PagedResult<string> { Records = ["a", "b"], Next = new Page("next") } : new PagedResult<string> { Records = ["c"] });
            }, 2);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(records, Is.EqualTo(["a", "b", "c"]));
                Assert.That(requested, Is.EqualTo([(2, null), (2, "next")]));
            }

            await this.CallAsync(HttpStatusCode.OK, "[]");

            Assert.That(await RunAsync(() => this.checks.ReadAllAsync(_ => Task.FromResult(new PagedResult<string> { Records = ["a"], Next = new Page("same") }))), Has.Exactly(1).Matches<AssertionResult>(result => result.Message.Contains("repeats an earlier page")));

            this.explains = observation => observation.Expectation == Expectation.ValidRequestSucceeds;
            records = ["unread"];

            await RunAsync(async () => records = await this.checks.ReadAllAsync<string>(async _ =>
            {
                await this.FailAsync(HttpStatusCode.NotImplemented, ErrorBody, ReadError);

                return null;
            }));

            Assert.That(records, Is.Null);
        }

        [Test]
        public async Task VerifyVerifyContract()
        {
            await this.CallAsync(HttpStatusCode.OK, "[]");

            Assert.That(await RunAsync(this.VerifyContractAsync), Is.Empty);

            await this.CallAsync(HttpStatusCode.OK, "{}");

            Assert.That(await RunAsync(this.VerifyContractAsync), Has.Exactly(1).Matches<AssertionResult>(result => result.Status == AssertionStatus.Failed && result.Message.Contains("Unknown deviation")));
            Assert.That(await RunAsync(this.VerifyContractAsync), Is.Empty);
            Assert.That(this.checks.UntriagedObservations, Has.Count.EqualTo(1).And.Some.StartsWith("ResponseConforms: GET /projects answered 200"));

            await this.CallAsync(HttpStatusCode.OK, "{}");

            Assert.That(await RunAsync(() => this.VerifyContractAsync(violation => violation.Kind == ContractViolationKind.SchemaMismatch)), Is.Empty);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.checks.UntriagedObservations, Has.Count.EqualTo(1));
                Assert.That(this.checks.UnobservedDeviations, Is.EqualTo([this.deviation]));
            }

            await this.CallAsync(HttpStatusCode.OK, "{}");

            Assert.That(await RunAsync(() => this.VerifyContractAsync(_ => false)), Has.Exactly(1).Matches<AssertionResult>(result => result.Status == AssertionStatus.Failed && result.Message.Contains("Unknown deviation")));

            this.explains = observation => observation.Violation is { Kind: ContractViolationKind.SchemaMismatch };
            await this.CallAsync(HttpStatusCode.OK, "{}");

            Assert.That(await RunAsync(this.VerifyContractAsync), Has.Exactly(1).Property(nameof(AssertionResult.Status)).EqualTo(AssertionStatus.Warning));

            await this.CallAsync(HttpStatusCode.OK, "[]", "projects?undeclared=1");

            Assert.That(await RunAsync(this.VerifyContractAsync), Has.Exactly(1).Matches<AssertionResult>(result => result.Status == AssertionStatus.Failed && result.Message.Contains("SysML2.NET defect")));

            await this.CallAsync(HttpStatusCode.OK, "[]", "projects?undeclared=1");

            Assert.That(await RunAsync(() => this.VerifyContractAsync(_ => true)), Has.Exactly(1).Matches<AssertionResult>(result => result.Status == AssertionStatus.Failed && result.Message.Contains("SysML2.NET defect")));
        }

        private static async Task<IReadOnlyList<AssertionResult>> RunAsync(Func<Task> check)
        {
            using (new TestExecutionContext.IsolatedContext())
            {
                try
                {
                    await check();
                }
                catch (Exception exception) when (exception is AssertionException or MultipleAssertException)
                {
                    Assert.That(TestExecutionContext.CurrentContext.CurrentResult.AssertionResults, Is.Not.Empty);
                }

                return [.. TestExecutionContext.CurrentContext.CurrentResult.AssertionResults.Where(result => result.Status is AssertionStatus.Failed or AssertionStatus.Warning)];
            }
        }

        private async Task CallAsync(HttpStatusCode statusCode, string body, string path = "projects")
        {
            this.server.Clear();
            this.server.When("*").Respond(statusCode, "application/json", body);

            using var response = await this.httpClient.GetAsync(path);
        }

        private Task Content(int actual)
        {
            this.checks.Content(actual, Is.EqualTo(1), "the number");

            return Task.CompletedTask;
        }

        private async Task<string> FailAsync(HttpStatusCode statusCode, string body, Error error)
        {
            await this.CallAsync(statusCode, body);

            throw new PsmApiException(statusCode, error);
        }

        private async Task<string> MisreadAsync(string body)
        {
            await this.CallAsync(HttpStatusCode.OK, body);

            throw new JsonException();
        }

        private Task VerifyContractAsync() => this.VerifyContractAsync(null);

        private Task VerifyContractAsync(Func<ContractViolation, bool> isInherentToData)
        {
            this.checks.VerifyContract(isInherentToData);

            return Task.CompletedTask;
        }
    }
}
