# Systems Modeling API conformance suite

This suite verifies whether the REST client `SySML2.NET.REST` respects the Systems Modeling API and Services specification. The measure is the specification, never the behaviour of one server. A passing run does not by itself prove conformance.

The suite holds `Contract/`, which needs no server and runs in CI.

## What decides

The specification consists of two parts, and the goal is conformance to both:

- the specification document (PDF), which describes the services and their behaviour;
- the machine-readable files published with it, of which the OpenAPI document `Resources/ptc-25-02-30.json` defines the REST/HTTP binding.

**Where the PDF and the OpenAPI document conflict, the OpenAPI document prevails.** This follows from Clause 2 (Conformance) of the Systems Modeling API and Services specification:

> If there are any conflicts between this document and the machine-readable files, the machine-readable files take precedence.

A subject that only the PDF covers is no conflict: there, the PDF decides.

## Verifying against the PDF with Hypha

The automated checks cover the OpenAPI document only. Hypha, the plugin that answers questions from the text of the OMG specifications, shall be used to verify correctness against the PDF:

- when a check is added or changed, verify its expectation against the clause that governs it;
- when a result is triaged, find the clause before calling it a client defect or a server deviation;
- cite the document and clause, for example "Systems Modeling API and Services, Clause 7.1.4";
- when the PDF and the OpenAPI document conflict, follow the OpenAPI document and record the conflict with its clause.

Hypha is used while writing and triaging checks. The tests themselves never call it.

## Contract

`EndpointRecorder` sits in the HTTP handler chain of the client under test and records every request as an `EndpointCall`. `OpenApiDocument` finds the operation that the request addresses, and checks both sides of the call:

| Found in | Meaning |
|---|---|
| `EndpointCall.RequestViolations` | The client breaks the document: a SysML2.NET defect. A request to an operation the document does not declare is one of these. |
| `EndpointCall.ResponseViolations` | The server breaks the document: a server deviation. |

`Contract/` names no server. It receives the base address of the API, because a server may serve the API below a path of its own.

## Running the tests

```bash
dotnet test SySML2.NET.REST.Conformance.Tests/SySML2.NET.REST.Conformance.Tests.csproj
```
