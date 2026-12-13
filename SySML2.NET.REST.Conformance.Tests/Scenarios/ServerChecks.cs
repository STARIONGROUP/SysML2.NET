// ------------------------------------------------------------------------------------------------
// <copyright file="ServerChecks.cs" company="Starion Group S.A.">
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
    using System.Linq;
    using System.Net;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;

    using NUnit.Framework;
    using NUnit.Framework.Constraints;
    using NUnit.Framework.Internal;

    using SySML2.NET.REST.Conformance.Tests.Contract;
    using SySML2.NET.REST.Conformance.Tests.Servers;

    using SysML2.NET.PSM;
    using SysML2.NET.REST.Exceptions;

    /// <summary>
    /// The checks of what a server answers: an unmet expectation is a warning when a known deviation of the server
    /// explains it, and a failure otherwise
    /// </summary>
    public sealed partial class ServerChecks
    {
        /// <summary>
        /// The known deviations of the server
        /// </summary>
        private readonly IReadOnlyList<ServerDeviation> deviations;

        /// <summary>
        /// The recorder of the calls to the server
        /// </summary>
        private readonly EndpointRecorder recorder;

        /// <summary>
        /// The deviations that explained an observation
        /// </summary>
        private readonly HashSet<ServerDeviation> observedDeviations = [];

        /// <summary>
        /// The unmet expectations that no known deviation explained
        /// </summary>
        private readonly List<string> untriagedObservations = [];

        /// <summary>
        /// The number of recorded calls that <see cref="VerifyContract"/> covered
        /// </summary>
        private int verifiedCalls;

        /// <summary>
        /// Initializes a new instance of the <see cref="ServerChecks"/> class
        /// </summary>
        /// <param name="deviations">
        /// The known deviations of the server
        /// </param>
        /// <param name="recorder">
        /// The recorder of the calls to the server
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when an argument is <c>null</c>
        /// </exception>
        public ServerChecks(IReadOnlyList<ServerDeviation> deviations, EndpointRecorder recorder)
        {
            this.deviations = deviations ?? throw new ArgumentNullException(nameof(deviations));
            this.recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
        }

        /// <summary>
        /// Gets the known deviations that explained no observation so far
        /// </summary>
        public IReadOnlyList<ServerDeviation> UnobservedDeviations => [.. this.deviations.Where(deviation => !this.observedDeviations.Contains(deviation))];

        /// <summary>
        /// Gets the known deviations that explained an observation so far, in the order they are recorded
        /// </summary>
        public IReadOnlyList<ServerDeviation> ObservedDeviations => [.. this.deviations.Where(this.observedDeviations.Contains)];

        /// <summary>
        /// Gets the unmet expectations so far that no known deviation explained, and that are to be triaged
        /// </summary>
        public IReadOnlyList<string> UntriagedObservations => this.untriagedObservations;

        /// <summary>
        /// Matches an array index in the location of a schema error
        /// </summary>
        [GeneratedRegex(@"/\d+(?=[/ ])")]
        private static partial Regex ArrayIndex { get; }

        /// <summary>
        /// Checks the content of the answer to the last call
        /// </summary>
        /// <param name="actual">
        /// The content that was read
        /// </param>
        /// <param name="expression">
        /// The constraint on the content
        /// </param>
        /// <param name="description">
        /// What the content is
        /// </param>
        public void Content(object actual, IResolveConstraint expression, string description)
        {
            ArgumentNullException.ThrowIfNull(expression);

            var result = expression.Resolve().ApplyTo(actual);

            if (!result.IsSuccess)
            {
                using var writer = new TextMessageWriter(description);
                result.WriteMessageTo(writer);

                this.Report(Expectation.ContentIsCorrect, writer.ToString().Trim());
            }
        }

        /// <summary>
        /// Makes a call for an unknown resource, which must be answered 404 Not Found
        /// </summary>
        /// <param name="call">
        /// The call of the client
        /// </param>
        /// <returns>
        /// <c>true</c> when the server answered 404, <c>false</c> when a known deviation of the server prevents that
        /// </returns>
        public async Task<bool> NotFoundAsync(Func<Task> call)
        {
            var failure = await this.FailureOfAsync(call);

            if (failure?.StatusCode != HttpStatusCode.NotFound)
            {
                this.Report(Expectation.UnknownResourceIsNotFound, "404 was expected for an unknown resource");

                return false;
            }

            if (this.recorder.LastCall.ResponseViolations.Count == 0)
            {
                Assert.That(failure.Error, Is.Not.Null, "SysML2.NET defect: the client read no Error from a conforming 404 response");
            }

            return true;
        }

        /// <summary>
        /// Makes a call that cannot be carried out, which must be answered with a client error
        /// </summary>
        /// <param name="call">
        /// The call of the client
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        public async Task RejectedAsync(Func<Task> call)
        {
            var failure = await this.FailureOfAsync(call);

            if (failure == null || (int)failure.StatusCode is < 400 or >= 500)
            {
                this.Report(Expectation.InvalidRequestIsRejected, "a client error was expected for a request that cannot be carried out");
            }
        }

        /// <summary>
        /// Makes a valid call without a result
        /// </summary>
        /// <param name="call">
        /// The call of the client
        /// </param>
        /// <returns>
        /// <c>true</c> when the call succeeded, <c>false</c> when a known deviation of the server prevents that
        /// </returns>
        public async Task<bool> CompletesAsync(Func<Task> call)
        {
            ArgumentNullException.ThrowIfNull(call);

            return await this.SucceedsAsync(async () =>
            {
                await call();

                return string.Empty;
            }) != null;
        }

        /// <summary>
        /// Makes a valid call
        /// </summary>
        /// <typeparam name="T">
        /// The type of the result
        /// </typeparam>
        /// <param name="call">
        /// The call of the client
        /// </param>
        /// <returns>
        /// The result, or <c>null</c> when a known deviation of the server prevents one
        /// </returns>
        public async Task<T> SucceedsAsync<T>(Func<Task<T>> call) where T : class
        {
            ArgumentNullException.ThrowIfNull(call);

            var callsBefore = this.recorder.Calls.Count;

            try
            {
                return await call();
            }
            catch (PsmApiException)
            {
                this.Report(Expectation.ValidRequestSucceeds, "a valid request was refused");
            }
            catch (Exception exception) when (this.FindUnreadable(callsBefore) is { } deviation)
            {
                this.Warn(deviation, $"the client cannot read the response: {exception.Message}");
            }

            return null;
        }

        /// <summary>
        /// Reads every page of a list
        /// </summary>
        /// <typeparam name="T">
        /// The type of the records
        /// </typeparam>
        /// <param name="readPage">
        /// Reads the page for the given parameters
        /// </param>
        /// <param name="pageSize">
        /// The number of records to request for each page
        /// </param>
        /// <returns>
        /// The records, or <c>null</c> when a known deviation of the server prevents reading them
        /// </returns>
        public async Task<IReadOnlyList<T>> ReadAllAsync<T>(Func<QueryParameters, Task<PagedResult<T>>> readPage, int pageSize = 100)
        {
            ArgumentNullException.ThrowIfNull(readPage);

            var records = new List<T>();
            var cursors = new HashSet<string>();
            Page? pageAfter = null;

            do
            {
                var parameters = new QueryParameters { PageSize = pageSize, PageAfter = pageAfter };

                if (await this.SucceedsAsync(() => readPage(parameters)) is not { } page)
                {
                    return null;
                }

                records.AddRange(page.Records);
                pageAfter = page.Next;

                if (pageAfter is { } next && !cursors.Add(next.Token))
                {
                    this.Content(next.Token, Is.Null, "the link to the next page, which repeats an earlier page");

                    return null;
                }
            }
            while (pageAfter.HasValue);

            return records;
        }

        /// <summary>
        /// Verifies that the calls since the previous verification conform to the OpenAPI document
        /// </summary>
        /// <param name="isInherentToData">
        /// Tells whether a violation of a response is in the data that the scenarios committed, or <c>null</c> when none is
        /// </param>
        public void VerifyContract(Func<ContractViolation, bool> isInherentToData = null)
        {
            var calls = this.recorder.Calls.Skip(this.verifiedCalls).ToList();
            this.verifiedCalls += calls.Count;

            var defects = calls.SelectMany(call => call.RequestViolations.Select(violation => $"{call.Operation?.ToString() ?? call.RequestLine}: {violation}"));
            var observations = calls.SelectMany(ObserveResponse).Where(observation => isInherentToData?.Invoke(observation.Violation) != true).ToLookup(this.Find);

            foreach (var known in observations.Where(group => group.Key != null))
            {
                this.Warn(known.Key, string.Join("; ", Summarize(known.Select(observation => observation.ToString()))));
            }

            var unknown = Summarize(observations[null].Select(observation => $"{Expectation.ResponseConforms}: {observation}"));
            this.untriagedObservations.AddRange(unknown);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(Summarize(defects), Is.Empty, "SysML2.NET defect: the client sent requests that break the OpenAPI document");
                Assert.That(unknown, Is.Empty, "Unknown deviation, to be triaged: the server sent responses that break the OpenAPI document");
            }
        }

        /// <summary>
        /// Creates an observation for each contract violation of a response
        /// </summary>
        /// <param name="call">
        /// The call
        /// </param>
        /// <returns>
        /// The observations
        /// </returns>
        private static IEnumerable<Observation> ObserveResponse(EndpointCall call)
        {
            return call.ResponseViolations.Select(violation => new Observation(Expectation.ResponseConforms, call, violation.ToString(), violation));
        }

        /// <summary>
        /// Merges the lines that differ only in an array index
        /// </summary>
        /// <param name="lines">
        /// The lines
        /// </param>
        /// <returns>
        /// The distinct lines, each with its count
        /// </returns>
        private static List<string> Summarize(IEnumerable<string> lines)
        {
            return [.. lines.GroupBy(line => ArrayIndex.Replace(line, "/*")).Select(group => $"{group.Key} ({group.Count()}x)")];
        }

        /// <summary>
        /// Makes a call and gets the API failure it ends in
        /// </summary>
        /// <param name="call">
        /// The call of the client
        /// </param>
        /// <returns>
        /// The <see cref="PsmApiException"/>, or <c>null</c> when the server answered with a success, readable or not
        /// </returns>
        private async Task<PsmApiException> FailureOfAsync(Func<Task> call)
        {
            ArgumentNullException.ThrowIfNull(call);

            var callsBefore = this.recorder.Calls.Count;

            try
            {
                await call();
            }
            catch (PsmApiException exception)
            {
                return exception;
            }
            catch (Exception) when (this.FindUnreadable(callsBefore) is not null)
            {
                return null;
            }

            return null;
        }

        /// <summary>
        /// Finds the known deviation that explains an observation
        /// </summary>
        /// <param name="observation">
        /// The observation
        /// </param>
        /// <returns>
        /// The <see cref="ServerDeviation"/>, or <c>null</c> when none explains it
        /// </returns>
        private ServerDeviation Find(Observation observation)
        {
            return this.deviations.FirstOrDefault(deviation => deviation.Explains(observation));
        }

        /// <summary>
        /// Finds the known deviation that makes the response to the last call unreadable, provided that call was made
        /// by the call under check
        /// </summary>
        /// <param name="callsBefore">
        /// The number of recorded calls before the call under check
        /// </param>
        /// <returns>
        /// The <see cref="ServerDeviation"/>, or <c>null</c> when the client should have read the response
        /// </returns>
        private ServerDeviation FindUnreadable(int callsBefore)
        {
            return this.recorder.Calls.Count > callsBefore && this.recorder.LastCall is { } call
                ? ObserveResponse(call).Select(this.Find).FirstOrDefault(deviation => deviation is { PreventsReading: true })
                : null;
        }

        /// <summary>
        /// Reports an unmet expectation about the last call
        /// </summary>
        /// <param name="expectation">
        /// The expectation
        /// </param>
        /// <param name="detail">
        /// What was observed
        /// </param>
        private void Report(Expectation expectation, string detail)
        {
            var observation = new Observation(expectation, this.recorder.LastCall, detail);

            if (this.Find(observation) is { } deviation)
            {
                this.Warn(deviation, observation.ToString());
            }
            else
            {
                this.untriagedObservations.Add($"{expectation}: {observation}");
                Assert.Fail($"{expectation} is not met, to be triaged: {observation}");
            }
        }

        /// <summary>
        /// Warns about a known deviation
        /// </summary>
        /// <param name="deviation">
        /// The deviation
        /// </param>
        /// <param name="detail">
        /// What was observed
        /// </param>
        private void Warn(ServerDeviation deviation, string detail)
        {
            this.observedDeviations.Add(deviation);
            Assert.Warn($"Known deviation: {deviation}. Observed: {detail}");
        }
    }
}
