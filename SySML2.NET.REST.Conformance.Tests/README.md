# Systems Modeling API conformance suite

This suite verifies whether the REST client `SySML2.NET.REST` respects the Systems Modeling API and Services specification. The measure is the specification, never the behaviour of one server. A passing run does not by itself prove conformance.

| Folder | Holds |
|---|---|
| `Contract/` | The checks of requests and responses against the OpenAPI document |
| `Scenarios/` | The calls made through the client, and what the specification expects of the answers |
| `Reporting/` | The report of a run against a server |
| `Servers/` | One folder per server: how to start it, the services it claims and its known deviations |

**Only `Servers/` may name a server.** `TestServersTestFixture` fails when code in another folder does. The one exception is the provenance of test data: `Scenarios/Data/Apollo11/README.md` names the server that produced `elements.json`.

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

## Scenarios

`ReadScenarioTestFixture` covers the read operations and `WriteScenarioTestFixture` the write operations. Both run once per server in `TestServers`, on a project that holds the model of `Scenarios/Data/seed.sysml`.

`ApolloScenarioTestFixture` reads a model of realistic size and variety: 3,551 elements of 63 metaclasses. A server that imports textual notation gets the `*.sysml` files; to the others, the suite commits `elements.json`.

`ModelScenarioTestFixture` creates, updates, moves and deletes the content of a model, and commits external data and project usages. `ModelProject` reads every commit back: the commit and its changes, the elements, the roots and relationships, the previous version of an element, and the diff with the previous commit. Two of the deletions send only the deleted element, so that the server must delete what it owns and its incoming relationships (Clause 7.2.3, `createCommit`). The query test commits the KerML model and runs `ScenarioQueries.ModelQueries`, which together use every operator, `inverse`, and both join operators, nested. `QueryEvaluation` gives the expected result of each query from the model; Clause 7.1.4 names the operators by their symbols only, so its remarks state the reading it takes.

`Scenarios/Models/` builds the model for these tests, step by step, in one `ModelBuilder`. Each step adds or changes content, and only the difference goes into the next commit:

| Model | Adds or changes |
|---|---|
| `RootModel` | The root package, and the KerML Root and Packages metaclasses |
| `CoreModel`, `KernelModel` | The KerML Core and Kernel metaclasses |
| `KerMLUpdateModel` | Names, attributes, relationship ends and the order of owned relationships in the KerML content |
| `SystemsStructureModel`, `SystemsBehaviorModel` | The SysML metaclasses |
| `SystemsUpdateModel` | Names and attributes in the SysML content |
| `MoveModel`, `DeletionModel` | Content that moves to another owner, and content to delete |
| `LibraryModel` | The model of a second project, for project usages |

The models are written as objects, not as textual notation, and refer to no model library. Their element ids are the same in every run. `ModelBuilderTestFixture` checks, without a server, that every commit request conforms to the OpenAPI document. `ModelCoverageTestFixture` checks that the commits of `ScenarioCommits` hold every concrete metaclass and every enumeration literal, and set and change every property. The only exceptions are the properties that a constraint of the metamodel fixes to their default, such as `Expose.visibility`, and `Element.elementId`, which must not change (KerML 8.3.2.1.2); `ModelCoverage` lists both.

| Result | Meaning |
|---|---|
| Failure "SysML2.NET defect" | The client sent a request that breaks the OpenAPI document, or could not read a conforming answer. |
| Failure "to be triaged" | An unknown deviation. Verify it with Hypha, then fix the client, or record it in the folder of the server. |
| Warning "Known deviation" | The server deviates as recorded. A test may stop there, when the deviation leaves it nothing to check. |
| Ignored | The server is not available, or does not claim the service. |

`dotnet test` counts warnings and ignored tests alike as skipped. Their messages tell them apart; show them with `--logger "console;verbosity=detailed"`.

At the end of a run, each server gets a report `conformance-<server>.md` in the output folder of the project, for example `bin/Debug/net10.0/`. It lists the unknown deviations to be triaged, the known deviations that were observed, with their upstream issues, and those that were not, the projects that could not be deleted, and the operations of the OpenAPI document that the run did not call with a success, or with a client error where the operation declares one. After a run of all scenarios, remove a known deviation that was not observed from the folder of the server, unless it is described as intermittent; after a filtered run, that list says nothing. Reports are not committed, and nothing in them is filed upstream before a person has reviewed it.

### The Apollo 11 model is third-party material

`Scenarios/Data/Apollo11/` holds an excerpt of the [Apollo 11 SysML v2 Model](https://github.com/airbus/apollo-11-sysml-v2), Copyright (c) 2026 AIRBUS and its affiliates. **It is licensed under the Mozilla Public License 2.0, not under the Apache License 2.0 of SysML2.NET.** Its `README.md` records the version, the authors and how `elements.json` was derived; `LICENSE.md` holds the licence. Do not edit the `*.sysml` files, and do not copy their content to other folders.

## Servers

### Flexo

`FlexoServer` starts Flexo in containers, with images pinned by digest, and removes them afterwards. It needs Docker, or Podman with its Docker-compatible endpoint. Without one, the scenarios are ignored.

### SysON

`SysONServer` starts Eclipse SysON and its database the same way. SysON documents that each project has one commit and one branch, and that creating further commits does not work. The suite therefore assigns it `ProjectServiceRead`, `ElementNavigationService` and `ProjectDataVersioningServiceRead` only; the scenarios for other services are ignored. The seed model is loaded through the GraphQL document upload of SysON, outside the API under test.

### Fabric

`FabricServer` starts the Concurrent Server of [mycelium-fabric](https://github.com/mycelium-cmbse/mycelium-fabric) and its PostgreSQL database the same way. It claims every conformance point except `Meta`, `ProjectUsageService` and `ProjectUsageServiceRead`, and the scenarios commit the seed model through the API. Fabric is built on SysML2.NET, so a defect in its serializer surfaces as a Fabric deviation that names SysML2.NET as the cause; a defect the client and the server share does not show at all, so Flexo and SysON remain the independent checks of the client.

### A server of your own

`ConfiguredServer` uses a running server, described by environment variables:

| Environment variable | Meaning |
|---|---|
| `SYSML2_API_BASE_ADDRESS` | Absolute base address of the API. When unset or unreachable, the scenarios are ignored. |
| `SYSML2_API_CONFORMANCE` | Comma-separated conformance points (Clause 2) the server claims, named as in `ConformancePoint`. When unset, every point is claimed. |
| `SYSML2_API_SEED_PROJECT` | Identifier of a project whose default branch head is a single commit holding `Scenarios/Data/seed.sysml`. When unset, the suite creates a project and commits the model, which needs `ProjectService` and `ProjectDataVersioningService`. |
| `SYSML2_API_TOKEN` | Bearer token, when the server requires one. |

For a read-only server, load `seed.sysml` with the import of the server itself. Its elements are found by name, so the server may assign its own identifiers.

### Adding a server

1. Implement `ITestServer` in a folder of its own under `Servers/`, and add it to `TestServers`.
2. Run the scenarios without any deviation, and triage every failure.
3. Record each server deviation with what is expected, what is observed, the part of the specification and the upstream issue.

A deviation explains as little as possible: a predicate that is too wide hides the next defect.

## Running the tests

Without a server, as in CI:

```bash
dotnet test SySML2.NET.REST.Conformance.Tests --filter "TestCategory!=Integration"
```

With the servers:

```bash
dotnet test SySML2.NET.REST.Conformance.Tests --filter "TestCategory=Integration" --logger "console;verbosity=detailed"
```

## Continuous integration

The workflow `.github/workflows/conformance.yml` runs the tests with the servers every night on `development`, and on demand from the Actions tab. It does not run on pull requests, so it never blocks a merge. Each run shows the reports in its summary, and keeps them and the test results as the artifact `conformance-reports`. A failed run means a SysML2.NET defect or an unknown deviation to be triaged.
