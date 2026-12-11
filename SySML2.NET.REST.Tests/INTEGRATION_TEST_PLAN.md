# REST client integration test plan — building a complete SysML v2 model against Flexo

Issue: #407 — *Verify REST Api client against compliant server*.

## 1. Goal

One integration scenario that, through `SysML2.NET.REST` only, **builds a model step by step on a
live Flexo server** until it contains an instance of every KerML / SysML v2 metaclass, and that on
the way **calls every operation of the OpenAPI document** — creating, reading, updating and
deleting both model elements and API objects (projects, branches, tags, commits, queries).

Nothing is pre-seeded: Flexo starts empty and the scenario is the seed. Each step commits the next
part of the model, reads it back, and asserts it against what was sent and against the
specification.

### What is under test

**The system under test is the SysML2.NET REST client** — `SysML2.NET.REST` (`Session`,
`PsmApiClient`, `QueryStringBuilder`) together with the JSON serializer and deserializer it uses
for request and response bodies. A step passes when our client sends what the OpenAPI document
specifies, and turns what the server returns into the right DTOs, including paging, error and
merge-conflict handling.

**Flexo is the counterpart, not the subject.** It is there because the client can only be
checked against a real server; it stands in for any compliant implementation. So:

- Expectations come from the specifications, the OpenAPI document `Resources/ptc-25-02-30.json`
  first, never from what Flexo happens to do.
- A difference is triaged (§8) and never absorbed by weakening an assertion: either our client is
  wrong (we file an issue and the check stays red), or Flexo is (we record it, report it upstream,
  and keep the scenario running).
- The client is not changed while the scenario is built. The scenario is the complete fixture the
  client is fixed against later, so its checks must tell a client defect from a server divergence.

### Non-goals

- **Verifying Flexo.** The scenario does not set out to test Flexo's correctness or completeness.
  It covers only the server behaviour our client depends on, and finds Flexo issues only as a side
  effect of that.
- **Claiming conformance** of the client or the serializer. This adds their first write → re-read →
  same-model tests; it does not cover per-invariant metamodel semantics.

## 2. Coverage target and its sources

| Axis | Count | Source of truth |
|---|---:|---|
| Concrete metaclasses | 167 | Hypha `hypha:metamodel-lookup`, release **2026-07**; identical to the 167 classes in `SysML2.NET/Core/AutoGenDto/` |
| Abstract metaclasses | 8 | Hypha 2026-07 — covered through concrete subclasses (Appendix A.2) |
| Non-derived attributes | 97 | Hypha 2026-07 (Appendix A.3) |
| Enumerations / literals | 7 / 21 | Hypha 2026-07 (Appendix A.4) |
| PIM types | 17 + PSM `Error` | `SysML2.NET/PIM/DTO/` (from `ptc/25-02-29`) |
| PIM enumerations | 4 | `Operator` (7), `JoinOperator` (2), `Direction` (3), `ChangeType` (3) |
| API operations | 35 | `Resources/ptc-25-02-30.json` = `IPsmApiClient` (Appendix C) |

Hypha does not cover the API & Services specification: PIM facts come from `ptc/25-02-29` and the
specification PDF, PSM facts from the OpenAPI document (CLAUDE.md, "PIM vs PSM").

The appendices are the progress checklist; the final step (§5, step 14) enforces them at run time.

## 3. Test environment

### 3.1 Flexo host — `Helpers/FlexoTestHost.cs`

Testcontainers, three containers on one network, following `TESTING.md` §10 and
`PostgreSqlSchemaTestHost`:

| Container | Image (pinned) | Role |
|---|---|---|
| quad store | `atomgraph/fuseki:4.6`, pinned by digest | triplestore, loaded from `cluster.trig` |
| layer1 | `openmbee/flexo-mms-layer1-service:v0.3.1`, pinned by digest | Flexo MMS core |
| SysML v2 | `openmbee/flexo-sysmlv2@sha256:71f1ee9e…` (the `develop` build of commit `6fbd8c42`, pinned by digest) | the API under test |

`v0.2.1` is not used: it has no paging, no commit changes and no 404 for a missing element. The
pinned `develop` build has all three and stays reproducible; its error answers still carry no
`Error` JSON (§8).

- `cluster.trig` is copied verbatim from Flexo commit `6fbd8c42` into
  `SySML2.NET.REST.Tests/Resources/Flexo/` (Apache-2.0; attribution in `NOTICE`). The file holds
  only users, access control and the metaclass vocabulary — no model data.
- Network aliases `quad-server` and `layer1-service`, which `cluster.trig` and the layer1
  configuration name. Containers start in order: Fuseki (ready on its `Start Fuseki` log line) →
  layer1 (ready on any HTTP answer) → `PUT {layer1}/orgs/sysmlv2` through a plain `HttpClient` →
  SysML v2 service (ready on `GET /meta/datatypes`). layer1 is not the SysML v2 API and stays
  outside the client under test.
- Docker unreachable → `Assert.Ignore`; any later start failure → `Assert.Fail` with the container
  logs. `[Category("Integration")]`, which CI already excludes.
- Fresh containers per run: every run starts from an empty server.

### 3.2 Client wiring

A test `IHttpClientFactory` returns an `HttpClient` whose handler chain is:

1. **`BearerTokenHandler`** — adds `Authorization: Bearer <JWT>` (Flexo requires it; `Session` has
   no auth option — separate issue). `FlexoJwt` generates a random secret per run, configures layer1
   with it and signs an HS256 token, so no secret is stored in source. The SysML v2 service gets no
   `FLEXO_AUTH` fallback token, so only the client's own token reaches layer1.
2. **`EndpointRecorder`** — records `(method, path template, status)` of every request by matching
   the URL against the path templates of `Resources/ptc-25-02-30.json`, and every request body that
   references the empty GUID. Step 14 uses it. It also checks every request and every response
   against the OpenAPI document (§3.3).

The scenario then uses the production entry point unchanged:
`new Session(factory, deSerializer, serializer).Open(flexoUri, …)`.

### 3.3 OpenAPI conformance of every call

The measure of the client is the OpenAPI document. `OpenApiDocument` reads it as JSON Schema 2020-12
(OpenAPI 3.1) with JsonSchema.Net, and the recorder checks the raw HTTP traffic of every call:

- **request** (the client's side): query parameters declared, required ones present, values of the
  declared type (`page[size]` an integer, `direction` one of its literals, ids in `uuid` format);
  the body of a declared media type and valid against the request schema;
- **response** (the server's side): the status declared, explicitly or by `default`; the body of a
  declared media type and valid against the response schema.

After each step, `OpenApiConformance` fails on any request violation: it is a client defect. A
response violation is reported as the known divergence that explains it (§8), or fails. So a
client defect and a server divergence never pass for each other: a 404 whose body conforms but
reaches the caller without a parsed `Error` fails as a client defect.

The document is read as published, with two adjustments the validator needs, neither of which
changes what it allows: the component schemas carry `$id`s, some relative, and are referenced both as
`#/components/schemas/…` and by those `$id`s, so the `$id`s are removed and every reference is made
absolute. `PrimitiveConstraintRequest` carries the `$id` of `PrimitiveConstraint`; nothing
references it by that `$id`.

## 4. How the model is built

### 4.1 Scenario state and the model builder

- **`ScenarioState`** (one per fixture) — server-assigned ids (projects, branches, tags, commits,
  queries), plus a local **expected model**: the DTOs as they should exist at each commit.
- **`ModelBuilder`** — creates **POCOs** with deterministic ids (UUID v5 of `"<step>/<name>"`); the
  step wires ownership with `AssignOwnership` (`SysML2.NET/Extensions/ElementExtensions.cs`). Once
  the step is wired, the builder converts every POCO with its generated Dal
  `ToDto(includeDerivedProperties: true)`, naming the element when a conversion fails, and produces
  the `DataVersionRequest`s for the commit.
- **One builder holds the whole model.** Each step starts its own scope (`BeginStep`) and wires into
  the elements of earlier steps, through the `StepModel` base class (`Helpers/Models/`). A commit
  sends only the delta against the head of its branch: the elements that are new, or whose DTO differs from the previous commit
  under `ComparerProvider` (`ModelBuilder.Changed`); every check runs against the whole model.
- **Derived values that cannot be computed.** An element whose `ToDto(true)` throws is converted
  without derived values and listed in `ModelBuilder.WithoutDerivedValues`; derived values are never
  sent, so the payload is unaffected. A derivation returns a value whatever the model state (#340),
  so the model fixtures pin that list to empty.
- Why POCOs: a DTO cannot hold the value of a non-derived member that a derived property redefines
  (`OwningMembership.memberElement`, `Import.source`, … — 173 no-op setters in 90 DTO classes), so a
  hand-built DTO would send the empty GUID for it. Only the POCO conversion fills those values.
- Payloads are `Core.DTO` elements (`Core.DTO.IElement` implements `IDataRequest`). The scenario
  uses the client with its default `PsmApiClientOptions`, so `PsmApiClient` serializes them without
  derived properties. A property that a derived property redefines in a class is derived in that
  class and is not sent either: an `OwningMembership` goes out without `memberElement`,
  `memberName`, `source` and `target`, a plain `Membership` with `memberElement` and `target` but
  without `source`. `ComparerProvider` (`SysML2.NET.Extensions`) compares non-derived content and
  skips the redefined members; §4.3 checks those separately. `DtoMetadata.PropertiesOf` lists the
  properties that are not derived in a class, read from the `[RedefinedByProperty]` decorators.

### 4.2 Modelling rules

1. Each step's model extends the previous one: later steps type, specialize, redefine and connect
   what earlier steps created — so a SysML `PartUsage` in step 6 is typed by a `PartDefinition`
   from step 6 and nested in packages from step 2.
2. **Self-contained**: no model-library references (`ScalarValues`, `Parts::Part`, …) — Flexo has no
   libraries loaded. Implied relationships (`isImplied = true`) are not sent.
3. Before writing a step, look every metaclass it adds up with **`hypha:metamodel-lookup`** (owned
   and inherited features, multiplicities, ordering, redefinitions); use the
   **`hypha:metamodel-navigator`** agent for a whole metamodel package; satisfy every lower bound.
4. Write the step's model as textual notation too and validate it with
   **`hypha:sysml-validation`**; attach the report to the review, not to the code.
5. Consult **`hypha:spec-citation`** where well-formedness depends on prose (connector ends,
   conjugation, `namingFeature`).
6. Across the scenario, every attribute in A.3 gets a non-default value at least once, and every
   literal in A.4 appears at least once.

### 4.3 What every model step asserts

After each commit:

- `PostCommitByProjectAsync` returned a commit on the expected branch whose `previousCommits` is
  the previous head; the branch `head` moved (`GetBranchesByProjectAndIdAsync`).
- `GetChangesByProjectCommitAsync` / `GetChangeByProjectCommitIdAsync` → exactly the sent
  `DataVersion`s: one per element, its payload equal to the element sent; a commit that changes
  more than a page of 100 elements must be read over several pages.
- `GetElementByProjectCommitIdAsync` for one element of each metaclass the commit created or
  changed → equal to the expected DTO under `ComparerProvider`. Every other element is compared as
  listed; the list already compares every element, so one read by id per metaclass covers the
  operation for each. Reads by id run four at a time; a read that fails is excused only by its own
  response.
- `GetElementsByProjectCommitAsync`, in pages of 100 following `Link` to the end → exactly the
  expected id set at that commit, no duplicates, and every element equal to the expected DTO.
  Paging itself is checked on the first three pages of 10 (`page[size]=10`, `page[after]` from
  `Link`): the model spans several pages, and the pages hold distinct elements of the model.
- `GetRootsByProjectCommitAsync` → exactly the elements owned by no other element: no
  `owningRelationship` and, for a relationship, no `owningRelatedElement`. Systems Modeling API and
  Services, Clause 7.2.2, Table 2, says only "Get all the root elements in the given project at the
  given commit" and does not define a root element, so this reading is ours. Both properties are
  non-derived. The derived `owner` is not used: KerML derives it only through the
  `owningRelationship`, so a relationship owned through its `owningRelatedElement` has none.
  Flexo filters on the stored `owner` and `owningRelatedElement`; when the derived `owner` is not
  sent, an element owned through its `owningRelationship` is a root too. The known divergence
  `RootsByStoredOwner` (§8) accepts that exact set in the variant that does not send derived
  properties only; anything else fails.
- `GetRelationshipsByProjectCommitRelatedElementAsync`, `Direction` `in` / `out` / `both`, for the
  step's relationship ends. Flexo finds a relationship through the `source` and `target` it stored,
  so one whose end is derived, and therefore not sent, is not found: the known divergence
  `RelationshipsByStoredEnds` (§8) accepts exactly the relationships whose sent ends name the
  element, and anything else fails.
- History is immutable: one element of an earlier commit is re-read at that commit and is unchanged.
- Every changed `Membership` read back, by id or as listed, has the `memberElement` and
  `memberName` of the model, and no reference of a changed element read back that is not derived in
  its class is the empty GUID. The comparers do not cover these members. Where `memberElement` and
  `memberName` are derived in the class of the membership they are not sent; a server owes them as
  it owes every derived property, so a membership read back without both is left to the conformance
  check of its response (`ElementsWithoutDerivedProperties`), and one read back with either must
  match.
- No request body references the empty GUID.
- A negative case expects 404 for an unknown resource where the OpenAPI document declares 404, and
  any 4xx where it does not; a 404 whose body conforms must reach the caller with its `Error`. A
  call may tolerate one named known divergence (§8); any other answer fails.
- Every request and response of the step conforms to the OpenAPI document (§3.3).
- An element that differs from what was sent names the properties that differ.
- Every read is guarded: a read that throws is a failure naming the call, and the step's other checks
  still run. It is a warning instead only when a response of that very read shows a known divergence
  that breaks deserialization (today only `PreviousCommitAsObject`), because a client cannot be
  faulted for an answer the document does not allow; the conformance check reports that answer.
  Every Flexo response breaks the document in some tolerated way, so any other violation excuses
  nothing.

Comparisons over a list of elements run inside `Assert.EnterMultipleScope`, so one run reports
every failing metaclass, not just the first.

## 5. The scenario

`FlexoModelScenarioTestFixture` — `[Category("Integration")]`, one `[Test]` per step. Each step
declares `[DependsOnTest(previous step, AllowFailure = true)]` (NUnit 5 deprecates `[Order]`), so
the steps run in order and an assertion failure in one step does not hide the outcome of the next;
a step ignores itself only when the state it builds on is missing. The verdict always runs.

| # | Step | Model content | Operations exercised (Appendix C #) |
|---:|---|---|---|
| 1 | **Empty server** | — | `GET /meta/datatypes` (34), by id (35); `GET /projects` is empty (1); unknown project → 404 `Error` (3) |
| 2 | **Project and root model** | `POST`/`GET`/`PUT` project (2, 3, 4, 1); commit on the default branch: root `Package`, nested `Package`s, `Namespace`, `LibraryPackage`, `AnnotatingElement`, `Comment`, `Documentation`, `TextualRepresentation`, `Annotation`, `OwningMembership`, `Membership`, `NamespaceImport`, `MembershipImport`, `Dependency`, `ElementFilterMembership` (Root, Packages — 14); the filter condition is a `LiteralBoolean` with its `result` parameter (a `Feature` through a `ReturnParameterMembership`), which KerML requires of every `Expression` | 15, 14, 16, 17, 18, 19, 20, 22, 23 |
| 3 | **KerML Core** | `Type`, `Classifier`, `Feature`, `Specialization`, `Subclassification`, `FeatureTyping`, `Subsetting`, `Redefinition`, `ReferenceSubsetting`, `CrossSubsetting`, `Conjugation`, `Disjoining`, `Differencing`, `Intersecting`, `Unioning`, `FeatureChaining`, `FeatureInverting`, `TypeFeaturing`, `FeatureMembership`, `EndFeatureMembership`, `Multiplicity` (21) — typing and specializing step-2 content | as step 2 |
| 4 | **KerML Kernel** | data types, classes, structures, associations, connectors, behaviors, steps, functions, all expression and literal kinds, feature values, multiplicity ranges, interactions, flows, metaclasses and metadata (43); then **tag** `kernel` on this commit | as step 2; `POST`/`GET` tags (11, 10, 12) |
| 5 | **Update the KerML model** | U1–U4 (§6.1) on step 2–4 content | 15, 17, 20; `DiffAsync` `kernel` → head shows `UPDATED` (24) |
| 6 | **Branch, SysML structure** | **branch** `systems` from head (7, 6, 8); commits with `branchId`: definitions and usages, attributes, enumerations, occurrences, items, parts, ports (incl. conjugated), connections, interfaces, allocations, flows (31) | 15 with `branchId`; as step 2 on the branch |
| 7 | **SysML behaviour and requirements** | actions (all node and loop kinds), states and transitions, calculations, constraints, requirements, concerns, cases, analysis / verification / use cases, views, viewpoints, renderings, metadata (58) | as step 6 |
| 8 | **Merge** | update the same element on default and on `systems` → merge reports the conflict (`MergeConflictException`, `MergeResult.conflict`); merge again with a resolution body; then a clean merge of the remaining `systems` work; U1–U2 on SysML content, committed on `systems` before the merges so that they do not depend on a working merge | 25, 24, 8 |
| 9 | **Queries** | `POST` a query with an `or` `CompositeConstraint` holding a nested `and` and `PrimitiveConstraint`s; across the step's queries all 7 `Operator` literals and `inverse`; `select`; list, get, `PUT`, results three ways, at the default head and at the `kernel` commit; negative cases; `DELETE` | 27, 26, 28, 29, 31, 32, 33, 30 |
| 10 | **Project usage** | second project `UsedLibrary` with a small model; **branch** `data` from the default head; a commit of a `ProjectUsage` of the library's commit; the project usage of a library element; `excludeUsed` on elements and roots | 2, 7, 15, 21, 19, 22 |
| 11 | **External data** | on `data`: commit `ExternalData` and an `ExternalRelationship` to the root package, update both, delete both | 15, 17, 18 |
| 12 | **Move and delete model elements** | commit a package `Moves` for U5 (§6.1) and a package `Deletions` built for the cases D1–D3 (§6.2); one commit moves relationships to new owners; then one commit per case deleting elements with their owning memberships (`payload = null`) and updating the owner's `ownedRelationship` in the same commit; the deleted elements answer 404 at the new commit and are readable at the previous one; `DiffAsync` shows `DELETED` | 15, 19, 20, 24 |
| 13 | **Tear down** | delete the tag `kernel` (13), the branches `systems` and `data` (9), the `UsedLibrary` project and the main project (5); each is unreadable and unlisted afterwards; deleting a tag or branch again answers 404, a project a client error, as the OpenAPI document declares no 404 for it; negative cases (§6.3) | 13, 9, 5, 3, 8, 12, 10, 6, 1, 22 |
| 14 | **Coverage verdict** | — | asserts §7 |

Step 9's expected results are computed from the expected model with a predicate per query
(`Helpers/ScenarioQueries.cs`); every `@type` a query names is a metaclass that no other metaclass
specializes, so open question 1 does not change them. The PSM `QueryRequest` has only `select` and
`where`; `scope` and `orderBy` belong to the PIM `Query` alone. On `select` the specification
disagrees with itself: Systems Modeling API and Services, Clause 7.1.4, says `select` lists the
properties included for each `Data` object of the response, while the OpenAPI document declares
every result a complete `Data` item. The scenario follows the OpenAPI document, which Clause 2 ranks
first, so a result that keeps only the selected properties is the divergence
`QueryResultsProjected`; Flexo follows Clause 7.1.4.

Steps 10 and 11 commit data that is no element. A client reads it back through the changes of its
commit (`VerifyDataCommitAsync`), since the element operations answer elements only. The steps
commit on their own branch `data`, so that the default branch, which steps 12 and 13 build on,
keeps a model of elements only.

Steps 6 and 7 follow the metamodel where the grammar differs from it (`ConjugatedPortTyping` has
no `originalPortDefinition`). `validateSubjectMembershipOwningType` and
`validateObjectiveMembershipOwningType` test the owning type with `oclIsType`, which, read
literally, admits only the exact metaclass; the OCL admits a second reading (any kind of it), so
step 7 declares the subject and objective on a `RequirementDefinition` and a `CaseDefinition` and
lets the other definitions inherit them by specialization, which satisfies both. Step 8 checks the
two conflicting commits in the same scope as the merges, so a red read-back does not hide the
merge.

Step numbers are fixed in Appendix A.1, which assigns every concrete metaclass to the step that
creates it.

## 6. Update, delete and negative cases

### 6.1 Update scenarios

Every concrete metaclass gets U1 and at least one of U2–U4, in step 5 (KerML) or step 8 (SysML).
Exceptions, asserted by `KerMLUpdateModelTestFixture`: an owning membership is not retargeted,
because that moves its member, which the public SDK cannot do (#427), so it gets U2 (its
visibility); a `TypeFeaturing` keeps its ends, because its featuring type is the type that owns its
feature. A connector, flow or association is retargeted through the reference or typing of an end.

| Id | Change | Applies to |
|---|---|---|
| U1 | `declaredName` / `declaredShortName` changed | all 167 |
| U2 | the carried non-derived attribute changed (flip a boolean, another literal value, another enum literal) | every row of A.3 / A.4 |
| U3 | a relationship end retargeted (`FeatureTyping.type`, `Redefinition.redefinedFeature`, …) | the 62 concrete `Relationship` subclasses |
| U4 | an ordered collection reordered, extended and shrunk (`ownedRelationship` of a `Namespace`) | one per metamodel package — ordering survives the round trip; only *extended* for now: the public SDK cannot reorder or shrink an ownership list (#427) |
| U5 | a relationship moved to a new owner, which becomes its source end (`Specialization.specific`, `FeatureTyping.typedFeature`, …); two port definitions exchanging their conjugated port definitions, so each still owns exactly one (`validatePortDefinitionConjugatedPortDefinition`); two members exchanging their owning memberships | every relationship whose source end is its owner, in step 12 (`Helpers/Models/MoveModel.cs`): the public SDK cannot take a relationship out of an ownership list (#427), so the moved content is built in a model builder of its own, with the same names and ids and correct derived values, and the moves come after the last commit built from the scenario's model builder |

KerML lets a relationship's source end differ from its owner, but the owner's derived sets
(`ownedSpecialization`, `ownedTypeFeaturing`, …) select by source end, so a moved relationship
changes both. The SysML part of U2 (step 8) keeps the constraints it touches: a variation is
abstract and owns no feature memberships, an initial value needs a variable feature, the subaction
kinds of a state stay unique, an accept action stays an action as an effect, and the trigger of
`accept at` becomes a `when` trigger, the kind its Boolean argument fits. Step 5 makes the feature
`b`, with multiplicity `[1]` and no direction, an end feature.

### 6.2 Delete scenarios

The cases delete the content of a package `Deletions` that step 12 first commits for them
(`Helpers/Models/DeletionModel.cs`), so that no element of an earlier step loses a reference.

- D1 (step 12): a subject deleted together with its owning membership, the owner updated in the
  same commit — keeps the model well-formed.
- D2 (step 12): a whole nested package's content deleted in one commit.
- D3 (step 12): **delete cascade**. One commit deletes only an owner with nested content (and its
  own owning membership, so its parent stays well-formed); none of its owned elements is listed. At
  the new commit, everything in the owner's composition tree is gone: its `ownedRelationship`s,
  their `ownedRelatedElement`s, and so on down. Basis: "if an `Element` is deleted from a model,
  then so are all the `Elements` that it owns" and "those `ownedRelatedElements` will be deleted
  from a model if their `owningRelationship` is" (KerML 1.0, Clauses 8.3.2.1.2 and 8.3.2.1.3);
  both properties are composite. The Systems Modeling API & Services specification does not repeat
  this for a commit, but its Element data is KerML. Asserted on:
  - `GetElementByProjectCommitIdAsync` → 404 for every element of the tree;
  - `GetElementsByProjectCommitAsync` → the tree's ids are absent, everything else is unchanged;
  - `DiffAsync` previous → new commit → `DELETED` for every element of the tree, not only the owner;
  - the previous commit still returns the whole tree.
- D4 (step 12): **incoming relationships**. One commit deletes only a classifier `General` (and its
  own owning membership) that another classifier `Special` specializes, through a `Subclassification`
  that `Special` owns and whose `superclassifier` is `General`. At the new commit the
  `Subclassification` is gone, and `Special` is kept but no longer owns it. Basis: "for Element Data
  (KerML), deletion of an Element must also result in deletion of incoming Relationships", and "any
  references from other DataIdentity are also removed to maintain data integrity" (Systems Modeling
  API & Services, Clause 7.2.3, `createCommit`); the `superclassifier` of a `Subclassification`
  redefines `Specialization::general`, which redefines `Relationship::target` (KerML 1.0, Clauses
  8.3.3.2.3 and 8.3.3.1.8). Asserted as for D3, and `Special`,
  read at the new commit or listed as a change of it, owns no deleted relationship.

### 6.3 Negative cases (spread over the steps, every operation has at least one)

Unknown project / commit / element / branch / tag / query id; commit to an unknown branch;
malformed commit; merge into an unknown branch; reading a deleted project → `PsmApiException` with
status code and parsed `Error` body.

## 7. Coverage verdict (step 14)

Computed from what the **server returned**, not from what was sent:

- **Metaclasses**: the set of `@type`s read back across all commits = every concrete DTO class in
  `SysML2.NET.Core.DTO` (generated from the XMI, so a metaclass added to the metamodel fails the
  verdict until a step creates it).
- **Attributes**: for every non-derived property (`[Property(isDerived: false)]` on the generated
  DTO interfaces), some element read back carried a non-default value, and some update changed it.
  Exempt, each with its reason in `CoverageVerdict`:
  - from both, a property whose value a constraint fixes: the operators of collect, feature chain,
    index and select expressions, `ConnectionDefinition.isSufficient`,
    `EnumerationDefinition.isVariation`, `Expose.isImportAll` and `visibility`, and the `kind` of a
    framed concern or requirement verification membership;
  - from "changed": `Element.elementId`, which "must not change during the lifetime of the
    Element" (KerML 1.0, Clause 8.3.2.1.2).
- **Literals**: every enumeration literal was read back at least once.
- **Endpoints**: `EndpointRecorder` saw every `(method, path template)` of
  `Resources/ptc-25-02-30.json` (35) with a success status, and with a client error status where
  the document declares a 4xx response for it. A 5xx counts as a divergence, not as coverage. Every
  request must address an operation of the document.

All four lists are self-calibrating: extending the metamodel or the OpenAPI document never needs a
change to the verdict, only to the steps.

## 8. Handling differences

| Finding | Action |
|---|---|
| Our client or serializer is wrong per the spec | not fixed while the scenario is built: a GitHub issue is filed and the check stays red, so the scenario is the fixture the client is fixed against later |
| Flexo diverges from the spec | not a failure of the client, so not a failure of this suite: the case goes in one `KnownServerDivergences` table and is reported through `Assert.Warn` quoting its reference, so later steps still run — the expectation stays spec-based. The reference is the Flexo source location, or the route it was observed on, at the pinned commit until an upstream issue on `Open-MBEE/flexo-mms-sysmlv2` exists, which then replaces it. A divergence that a response violation shows (§3.3) carries a matcher as narrow as the violation, so it cannot hide another one. An entry is added with the step that first observes it |
| The spec is ambiguous | pick a reading, cite the clause, note in one line that it admits more than one (CLAUDE.md) |

Known divergences of the pinned build. Observed, in `Helpers/KnownServerDivergences.cs`:

- `RootsByStoredOwner`: the roots are computed from the stored derived `owner`, so without derived
  properties sent every element owned through its `owningRelationship` is a root too (step 2); a
  consequence of storing derived properties as sent, accepted only when they are not sent;
- `UnknownResourceNotFound`, `UnknownResourceAccepted`: an unknown project answers 403 instead of
  404, and the relationships of an unknown element answer 200 (step 2), as do the results of an
  unknown query and an update of one, which creates it (step 9), reported as
  Open-MBEE/flexo-mms-sysmlv2#43;
- `ErrorWithoutErrorBody`: an error answer carries an empty or `text/plain` body, never an
  `application/json` `Error` (steps 1, 2), reported as Open-MBEE/flexo-mms-sysmlv2#40;
- `CreatedAnsweredOk`: every create (`POST /projects`, `…/branches`, `…/tags`, `…/commits`,
  `…/queries`) answers 200 instead of 201 (steps 2, 4, 6, 9), reported as
  Open-MBEE/flexo-mms-sysmlv2#39;
- `RecordsWithoutRequiredProperties`: projects, branches, tags, commits, queries, data versions and
  data identities leave out the required `alias`, `name`, `description` and `deleted`, and send
  `null` for an empty `previousCommit` (step 2), reported as Open-MBEE/flexo-mms-sysmlv2#41 and #38;
- `PreviousCommitAsObject`: a commit with one previous commit sends `previousCommit` as that one
  object instead of an array (step 3); the client's deserializer then throws on a response it cannot
  be expected to read, so that read is reported as a warning (§4.3) and the step's other checks
  still run; reported as Open-MBEE/flexo-mms-sysmlv2#38;
- `ElementsWithoutDerivedProperties`: elements come back without their derived properties
  (`owner`, `qualifiedName`, …), which the response schemas require; it matches only when every
  missing property is derived in some class, as declared or by redefinition (`memberElement`,
  `source`), so a property that is derived nowhere still fails. A violation does not name the class
  of its element, so a property missing where it is not derived is caught by the read-back checks
  of §4.3, not here (step 2);
- `RelationshipsByStoredEnds`: the relationships of an element are those whose stored `source` or
  `target` names it, so a relationship whose end is derived is not found (step 2);
- `DatatypeIdNotUri`: a datatype comes back with an `$id` that is not a URI (step 1), from a bundled
  OpenAPI document earlier than `ptc/25-02-30`; reported as Open-MBEE/flexo-mms-sysmlv2#47;
- `DiffNotImplemented`: diff answers 501 Not Implemented (step 5);
- `MergeNotImplemented`: merge answers 501 Not Implemented (step 8);
- `MergeRequiresArrayBody`: merge reads its optional body as a required array, so a merge without
  a body answers 500 and one with a `null` body 400, before the 501 (step 8). Step 8 then sends
  the resolution merge, whose body is an array, and stops at its 501;
- `QueryLosesNameAndDescription`: a query is stored without its `name`, `alias` and `description`
  (step 9);
- `QueryResultsProjected`: query results keep only the properties in `select`, as Clause 7.1.4
  says and the OpenAPI document does not allow, leaving out `@type`, so the client cannot read them
  (step 9), reported as Open-MBEE/flexo-mms-sysmlv2#42;
- `InstanceOfRejected`: a `PrimitiveConstraint` with the `instanceOf` operator answers 400 (step 9),
  reported as Open-MBEE/flexo-mms-sysmlv2#48;
- `QueryResultsGetNotImplemented`: `GET /projects/{projectId}/query-results` answers 501 (step 9);
- `DataListedAsElements`: the elements and roots of a commit include its project usages, so the
  client cannot read the list (step 10); from the code, external data and external relationships are
  listed the same way; reported as Open-MBEE/flexo-mms-sysmlv2#45;
- `ProjectUsageAsArray`: the project usage of an element is answered as an array of every project
  usage of the commit, whatever the element, so the client cannot read it (step 10), reported as
  Open-MBEE/flexo-mms-sysmlv2#46;
- `DeleteDoesNotCascade`: deleting an element leaves the elements it owns and its incoming
  relationships in the model, listed
  and readable, and removes their reference to it, which the commit lists as a further change; a
  read at a later commit returns such an element without the required `owningRelatedElement`
  (§6.2 D3 and D4, step 12), reported as Open-MBEE/flexo-mms-sysmlv2#44;
- `DeleteUnknownBranchFails`: deleting an unknown branch answers 500, not 404 (step 13); deleting
  a deleted tag or branch answers 200 with its record again, which `UnknownResourceAccepted` covers;
  reported as Open-MBEE/flexo-mms-sysmlv2#43;
- `DeletedProjectDeletedAgain`: deleting a deleted project answers 200 again instead of a client
  error (step 13), reported as Open-MBEE/flexo-mms-sysmlv2#43.

The conformance check reports an item of a list whose `@type` is none of the types the schema
admits at that item, so such an item cannot hide behind the errors of the other items.

Not a divergence from the specification, but it sets the run time: layer1's requests to the quad
store slow down during a run, from a few milliseconds to hundreds, while the quad store stays fast
(Open-MBEE/flexo-mms-layer1-service#293). The scenario therefore keeps its call count low (§4.3).

Expected from the Flexo source, added with the step that observes them:

- real values come back as single-precision floats (step 4); 2.5 and 3.5 are exact in single
  precision, so this is not observed yet.

Client defects found so far, each red until fixed:

- #429 — `MergeAsync` sends its resolution elements without the derived properties that the
  `Data` schema of the merge body requires (step 8). The fix made them an option,
  `PsmApiClientOptions.SerializeDerivedProperties`, which is off by default, so the default client
  the scenario uses still breaks the document.

Step 9 sets `inverse` on every query but one, the query definition sent with `GET`, which checks
that an unset `inverse` is left out of the request.

Fixed defects, whose checks the scenario keeps:

- #424 — the JSON round trip lost members that a derived property redefines (`memberElement`,
  `memberName`, `source`, `target`); they are derived in those classes, read back when a server
  answers them and no longer sent;
- #426 — the generated comparers treated equal floating-point values as different;
- #427 — `AssignOwnership` duplicated the member when an owning membership was re-assigned, and the
  public API could not reorder or shrink an ownership list. The scenario still carries what it did
  in its place: step 3 makes the feature chain of its `CrossSubsetting` a member of the package,
  step 5 only extends (U4), and step 12 builds its moves in a model builder of its own (U5);
- #425 — the PSM JSON serializers wrote `null` for optional references that the OpenAPI document
  does not make nullable (`ProjectRequest.defaultBranch`, `PrimitiveConstraintRequest.inverse`, …);
- #428 — the Dal conversions shared value lists (`aliasIds`, `text`) between a POCO and its DTO.

## 9. Open questions

1. **Query by `@type` and subtypes** — Flexo matches subtypes; check whether the spec requires it.
2. **ProjectUsage / ExternalData / ExternalRelationship on Flexo** — answered: stored and read back through the changes as sent, but listed as elements (`DataListedAsElements`, step 10).
3. **Flexo image** — decided: the `develop` build pinned by digest (§3.1).
4. **CI** — local only (recommended for now), or a separate opt-in workflow.
5. **One `[Test]` per step vs `TESTING.md` §2** — decided: in the scope of this integration test, going against the rules of `TESTING.md` is accepted. One scenario is split into one `[Test]` per step, and the order is set with `[DependsOnTest(…, AllowFailure = true)]` (§5).

## 10. Work breakdown

| Step | Deliverable | Depends on |
|---|---|---|
| 1 | Branch from `origin/development`; `Testcontainers` `<PackageVersion>`; `FlexoTestHost`, handlers, factory, Flexo resources, `NOTICE` | — |
| 2 | `ScenarioState`, `ModelBuilder`, the step-4.3 read-back assertions; scenario steps 1–2 green | 1 |
| 3 | Step 14 (verdict) — red, listing everything still missing | 2 |
| 4 | Steps 3–4 (KerML), 5 (update) | 2 |
| 5 | Steps 6–8 (SysML, merge) | 4 |
| 6 | Steps 9–13 (queries, usage, external data, delete, teardown) | 2 |
| 7 | Triage (§8): upstream issues, divergence table; verdict green | 3–6 |

Writing the verdict early (deliverable 3) makes it the to-do list: each later deliverable shrinks
its output. Steps 3, 4, 6 and 7 of the scenario are the bulk of the work (153 of the 167
metaclasses).

Per CLAUDE.md: no commits by the agent; the `textual-notation-reviewer` is not required (no
textual-notation paths are touched).

## Appendix A — metamodel coverage (generated from Hypha, release 2026-07)

### A.1 Concrete metaclasses (167)

One row per concrete metaclass. Step = the scenario step (§5) that creates it. Every one is also updated in step 5 or 8 and deleted in step 12.

| Step | Package | Metaclass | Created | Read back | Updated | Deleted |
|:-:|---|---|:-:|:-:|:-:|:-:|
| 3 | KerML::Core::Classifiers | `Classifier` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Classifiers | `Subclassification` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `CrossSubsetting` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `EndFeatureMembership` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `Feature` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `FeatureChaining` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `FeatureInverting` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `FeatureTyping` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `Redefinition` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `ReferenceSubsetting` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `Subsetting` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Features | `TypeFeaturing` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Conjugation` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Differencing` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Disjoining` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `FeatureMembership` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Intersecting` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Multiplicity` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Specialization` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Type` | ☐ | ☐ | ☐ | ☐ |
| 3 | KerML::Core::Types | `Unioning` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Associations | `Association` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Associations | `AssociationStructure` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Behaviors | `Behavior` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Behaviors | `ParameterMembership` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Behaviors | `Step` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Classes | `Class` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Connectors | `BindingConnector` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Connectors | `Connector` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Connectors | `Succession` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::DataTypes | `DataType` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `CollectExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `ConstructorExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `FeatureChainExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `FeatureReferenceExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `IndexExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `InvocationExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `LiteralBoolean` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `LiteralExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `LiteralInfinity` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `LiteralInteger` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `LiteralRational` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `LiteralString` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `MetadataAccessExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `NullExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `OperatorExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Expressions | `SelectExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::FeatureValues | `FeatureValue` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Functions | `BooleanExpression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Functions | `Expression` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Functions | `Function` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Functions | `Invariant` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Functions | `Predicate` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Functions | `ResultExpressionMembership` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Functions | `ReturnParameterMembership` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Interactions | `Flow` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Interactions | `FlowEnd` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Interactions | `Interaction` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Interactions | `PayloadFeature` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Interactions | `SuccessionFlow` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Metadata | `Metaclass` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Metadata | `MetadataFeature` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Multiplicities | `MultiplicityRange` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Kernel::Packages | `ElementFilterMembership` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Kernel::Packages | `LibraryPackage` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Kernel::Packages | `Package` | ☐ | ☐ | ☐ | ☐ |
| 4 | KerML::Kernel::Structures | `Structure` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Annotations | `AnnotatingElement` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Annotations | `Annotation` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Annotations | `Comment` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Annotations | `Documentation` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Annotations | `TextualRepresentation` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Dependencies | `Dependency` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Namespaces | `Membership` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Namespaces | `MembershipImport` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Namespaces | `Namespace` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Namespaces | `NamespaceImport` | ☐ | ☐ | ☐ | ☐ |
| 2 | KerML::Root::Namespaces | `OwningMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `AcceptActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `ActionDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `ActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `AssignmentActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `DecisionNode` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `ForLoopActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `ForkNode` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `IfActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `JoinNode` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `MergeNode` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `PerformActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `SendActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `TerminateActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `TriggerInvocationExpression` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Actions | `WhileLoopActionUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Allocations | `AllocationDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Allocations | `AllocationUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::AnalysisCases | `AnalysisCaseDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::AnalysisCases | `AnalysisCaseUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Attributes | `AttributeDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Attributes | `AttributeUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Calculations | `CalculationDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Calculations | `CalculationUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Cases | `CaseDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Cases | `CaseUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Cases | `ObjectiveMembership` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Connections | `BindingConnectorAsUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Connections | `ConnectionDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Connections | `ConnectionUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Connections | `SuccessionAsUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Constraints | `AssertConstraintUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Constraints | `ConstraintDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Constraints | `ConstraintUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::DefinitionAndUsage | `Definition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::DefinitionAndUsage | `ReferenceUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::DefinitionAndUsage | `Usage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::DefinitionAndUsage | `VariantMembership` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Enumerations | `EnumerationDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Enumerations | `EnumerationUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Flows | `FlowDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Flows | `FlowUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Flows | `SuccessionFlowUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Interfaces | `InterfaceDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Interfaces | `InterfaceUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Items | `ItemDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Items | `ItemUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Metadata | `MetadataDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Metadata | `MetadataUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Occurrences | `EventOccurrenceUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Occurrences | `OccurrenceDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Occurrences | `OccurrenceUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Parts | `PartDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Parts | `PartUsage` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Ports | `ConjugatedPortDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Ports | `ConjugatedPortTyping` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Ports | `PortConjugation` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Ports | `PortDefinition` | ☐ | ☐ | ☐ | ☐ |
| 6 | SysML::Systems::Ports | `PortUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `ActorMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `ConcernDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `ConcernUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `FramedConcernMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `RequirementConstraintMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `RequirementDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `RequirementUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `SatisfyRequirementUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `StakeholderMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Requirements | `SubjectMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::States | `ExhibitStateUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::States | `StateDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::States | `StateSubactionMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::States | `StateUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::States | `TransitionFeatureMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::States | `TransitionUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::UseCases | `IncludeUseCaseUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::UseCases | `UseCaseDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::UseCases | `UseCaseUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::VerificationCases | `RequirementVerificationMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::VerificationCases | `VerificationCaseDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::VerificationCases | `VerificationCaseUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `MembershipExpose` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `NamespaceExpose` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `RenderingDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `RenderingUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `ViewDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `ViewRenderingMembership` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `ViewUsage` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `ViewpointDefinition` | ☐ | ☐ | ☐ | ☐ |
| 7 | SysML::Systems::Views | `ViewpointUsage` | ☐ | ☐ | ☐ | ☐ |

### A.2 Abstract metaclasses (8)

Not instantiable; covered through their concrete subclasses.

| Package | Metaclass | Concrete subclasses |
|---|---|---|
| KerML::Kernel::Expressions | `InstantiationExpression` | `CollectExpression`, `ConstructorExpression`, `FeatureChainExpression`, `IndexExpression`, `InvocationExpression`, `OperatorExpression` … (8 in total) |
| KerML::Root::Elements | `Element` | `AcceptActionUsage`, `ActionDefinition`, `ActionUsage`, `ActorMembership`, `AllocationDefinition`, `AllocationUsage` … (167 in total) |
| KerML::Root::Elements | `Relationship` | `ActorMembership`, `AllocationDefinition`, `AllocationUsage`, `Annotation`, `Association`, `AssociationStructure` … (62 in total) |
| KerML::Root::Namespaces | `Import` | `MembershipExpose`, `MembershipImport`, `NamespaceExpose`, `NamespaceImport` |
| SysML::Systems::Actions | `ControlNode` | `DecisionNode`, `ForkNode`, `JoinNode`, `MergeNode` |
| SysML::Systems::Actions | `LoopActionUsage` | `ForLoopActionUsage`, `WhileLoopActionUsage` |
| SysML::Systems::Connections | `ConnectorAsUsage` | `AllocationUsage`, `BindingConnectorAsUsage`, `ConnectionUsage`, `FlowUsage`, `InterfaceUsage`, `SuccessionAsUsage` … (7 in total) |
| SysML::Systems::Views | `Expose` | `MembershipExpose`, `NamespaceExpose` |

### A.3 Non-derived attributes (97)

Every non-derived attribute declared in the metamodel. Each must be set to a non-default value on at least one created element, and changed on at least one updated element. *Carrier* is the declaring metaclass if it is concrete, otherwise a concrete subclass.

| Declared on | Attribute | Type | Multiplicity | Carrier | Set | Changed |
|---|---|---|---|---|:-:|:-:|
| `Annotation` | `annotatedElement` | Element | [1..1] | `Annotation` | ☐ | ☐ |
| `CollectExpression` | `operator` | String | [1..1] | `CollectExpression` | ☐ | ☐ |
| `Comment` | `body` | String | [1..1] | `Comment` | ☐ | ☐ |
| `Comment` | `locale` | String | [0..1] | `Comment` | ☐ | ☐ |
| `ConjugatedPortTyping` | `conjugatedPortDefinition` | ConjugatedPortDefinition | [1..1] | `ConjugatedPortTyping` | ☐ | ☐ |
| `Conjugation` | `conjugatedType` | Type | [1..1] | `Conjugation` | ☐ | ☐ |
| `Conjugation` | `originalType` | Type | [1..1] | `Conjugation` | ☐ | ☐ |
| `ConnectionDefinition` | `isSufficient` | Boolean | [1..1] | `ConnectionDefinition` | ☐ | ☐ |
| `CrossSubsetting` | `crossedFeature` | Feature | [1..1] | `CrossSubsetting` | ☐ | ☐ |
| `Definition` | `isVariation` | Boolean | [1..1] | `Definition` | ☐ | ☐ |
| `Dependency` | `client` | Element | [1..*] | `Dependency` | ☐ | ☐ |
| `Dependency` | `supplier` | Element | [1..*] | `Dependency` | ☐ | ☐ |
| `Differencing` | `differencingType` | Type | [1..1] | `Differencing` | ☐ | ☐ |
| `Disjoining` | `disjoiningType` | Type | [1..1] | `Disjoining` | ☐ | ☐ |
| `Disjoining` | `typeDisjoined` | Type | [1..1] | `Disjoining` | ☐ | ☐ |
| `Element` | `aliasIds` | String | [0..*] | `AcceptActionUsage` | ☐ | ☐ |
| `Element` | `declaredName` | String | [0..1] | `AcceptActionUsage` | ☐ | ☐ |
| `Element` | `declaredShortName` | String | [0..1] | `AcceptActionUsage` | ☐ | ☐ |
| `Element` | `elementId` | String | [1..1] | `AcceptActionUsage` | ☐ | ☐ |
| `Element` | `isImpliedIncluded` | Boolean | [1..1] | `AcceptActionUsage` | ☐ | ☐ |
| `Element` | `ownedRelationship` | Relationship (composite) | [0..*] | `AcceptActionUsage` | ☐ | ☐ |
| `Element` | `owningRelationship` | Relationship | [0..1] | `AcceptActionUsage` | ☐ | ☐ |
| `EnumerationDefinition` | `isVariation` | Boolean | [1..1] | `EnumerationDefinition` | ☐ | ☐ |
| `Expose` | `isImportAll` | Boolean | [1..1] | `MembershipExpose` | ☐ | ☐ |
| `Expose` | `visibility` | VisibilityKind | [1..1] | `MembershipExpose` | ☐ | ☐ |
| `Feature` | `direction` | FeatureDirectionKind | [0..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isComposite` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isConstant` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isDerived` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isEnd` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isOrdered` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isPortion` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isUnique` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `Feature` | `isVariable` | Boolean | [1..1] | `Feature` | ☐ | ☐ |
| `FeatureChainExpression` | `operator` | String | [1..1] | `FeatureChainExpression` | ☐ | ☐ |
| `FeatureChaining` | `chainingFeature` | Feature | [1..1] | `FeatureChaining` | ☐ | ☐ |
| `FeatureInverting` | `featureInverted` | Feature | [1..1] | `FeatureInverting` | ☐ | ☐ |
| `FeatureInverting` | `invertingFeature` | Feature | [1..1] | `FeatureInverting` | ☐ | ☐ |
| `FeatureTyping` | `type` | Type | [1..1] | `FeatureTyping` | ☐ | ☐ |
| `FeatureTyping` | `typedFeature` | Feature | [1..1] | `FeatureTyping` | ☐ | ☐ |
| `FeatureValue` | `isDefault` | Boolean | [1..1] | `FeatureValue` | ☐ | ☐ |
| `FeatureValue` | `isInitial` | Boolean | [1..1] | `FeatureValue` | ☐ | ☐ |
| `FramedConcernMembership` | `kind` | RequirementConstraintKind | [1..1] | `FramedConcernMembership` | ☐ | ☐ |
| `Import` | `isImportAll` | Boolean | [1..1] | `MembershipExpose` | ☐ | ☐ |
| `Import` | `isRecursive` | Boolean | [1..1] | `MembershipExpose` | ☐ | ☐ |
| `Import` | `visibility` | VisibilityKind | [1..1] | `MembershipExpose` | ☐ | ☐ |
| `IndexExpression` | `operator` | String | [1..1] | `IndexExpression` | ☐ | ☐ |
| `Intersecting` | `intersectingType` | Type | [1..1] | `Intersecting` | ☐ | ☐ |
| `Invariant` | `isNegated` | Boolean | [1..1] | `Invariant` | ☐ | ☐ |
| `LibraryPackage` | `isStandard` | Boolean | [1..1] | `LibraryPackage` | ☐ | ☐ |
| `LiteralBoolean` | `value` | Boolean | [1..1] | `LiteralBoolean` | ☐ | ☐ |
| `LiteralInteger` | `value` | Integer | [1..1] | `LiteralInteger` | ☐ | ☐ |
| `LiteralRational` | `value` | Real | [1..1] | `LiteralRational` | ☐ | ☐ |
| `LiteralString` | `value` | String | [1..1] | `LiteralString` | ☐ | ☐ |
| `Membership` | `memberElement` | Element | [1..1] | `Membership` | ☐ | ☐ |
| `Membership` | `memberName` | String | [0..1] | `Membership` | ☐ | ☐ |
| `Membership` | `memberShortName` | String | [0..1] | `Membership` | ☐ | ☐ |
| `Membership` | `visibility` | VisibilityKind | [1..1] | `Membership` | ☐ | ☐ |
| `MembershipImport` | `importedMembership` | Membership | [1..1] | `MembershipImport` | ☐ | ☐ |
| `NamespaceImport` | `importedNamespace` | Namespace | [1..1] | `NamespaceImport` | ☐ | ☐ |
| `OccurrenceDefinition` | `isIndividual` | Boolean | [1..1] | `OccurrenceDefinition` | ☐ | ☐ |
| `OccurrenceUsage` | `isIndividual` | Boolean | [1..1] | `OccurrenceUsage` | ☐ | ☐ |
| `OccurrenceUsage` | `portionKind` | PortionKind | [0..1] | `OccurrenceUsage` | ☐ | ☐ |
| `OperatorExpression` | `operator` | String | [1..1] | `OperatorExpression` | ☐ | ☐ |
| `PortConjugation` | `originalPortDefinition` | PortDefinition | [1..1] | `PortConjugation` | ☐ | ☐ |
| `Redefinition` | `redefinedFeature` | Feature | [1..1] | `Redefinition` | ☐ | ☐ |
| `Redefinition` | `redefiningFeature` | Feature | [1..1] | `Redefinition` | ☐ | ☐ |
| `ReferenceSubsetting` | `referencedFeature` | Feature | [1..1] | `ReferenceSubsetting` | ☐ | ☐ |
| `Relationship` | `isImplied` | Boolean | [1..1] | `ActorMembership` | ☐ | ☐ |
| `Relationship` | `ownedRelatedElement` | Element (composite) | [0..*] | `ActorMembership` | ☐ | ☐ |
| `Relationship` | `owningRelatedElement` | Element | [0..1] | `ActorMembership` | ☐ | ☐ |
| `Relationship` | `source` | Element | [0..*] | `ActorMembership` | ☐ | ☐ |
| `Relationship` | `target` | Element | [0..*] | `ActorMembership` | ☐ | ☐ |
| `RequirementConstraintMembership` | `kind` | RequirementConstraintKind | [1..1] | `RequirementConstraintMembership` | ☐ | ☐ |
| `RequirementDefinition` | `reqId` | String | [0..1] | `RequirementDefinition` | ☐ | ☐ |
| `RequirementUsage` | `reqId` | String | [0..1] | `RequirementUsage` | ☐ | ☐ |
| `RequirementVerificationMembership` | `kind` | RequirementConstraintKind | [1..1] | `RequirementVerificationMembership` | ☐ | ☐ |
| `SelectExpression` | `operator` | String | [1..1] | `SelectExpression` | ☐ | ☐ |
| `Specialization` | `general` | Type | [1..1] | `Specialization` | ☐ | ☐ |
| `Specialization` | `specific` | Type | [1..1] | `Specialization` | ☐ | ☐ |
| `StateDefinition` | `isParallel` | Boolean | [1..1] | `StateDefinition` | ☐ | ☐ |
| `StateSubactionMembership` | `kind` | StateSubactionKind | [1..1] | `StateSubactionMembership` | ☐ | ☐ |
| `StateUsage` | `isParallel` | Boolean | [1..1] | `StateUsage` | ☐ | ☐ |
| `Subclassification` | `subclassifier` | Classifier | [1..1] | `Subclassification` | ☐ | ☐ |
| `Subclassification` | `superclassifier` | Classifier | [1..1] | `Subclassification` | ☐ | ☐ |
| `Subsetting` | `subsettedFeature` | Feature | [1..1] | `Subsetting` | ☐ | ☐ |
| `Subsetting` | `subsettingFeature` | Feature | [1..1] | `Subsetting` | ☐ | ☐ |
| `TextualRepresentation` | `body` | String | [1..1] | `TextualRepresentation` | ☐ | ☐ |
| `TextualRepresentation` | `language` | String | [1..1] | `TextualRepresentation` | ☐ | ☐ |
| `TransitionFeatureMembership` | `kind` | TransitionFeatureKind | [1..1] | `TransitionFeatureMembership` | ☐ | ☐ |
| `TriggerInvocationExpression` | `kind` | TriggerKind | [1..1] | `TriggerInvocationExpression` | ☐ | ☐ |
| `Type` | `isAbstract` | Boolean | [1..1] | `Type` | ☐ | ☐ |
| `Type` | `isSufficient` | Boolean | [1..1] | `Type` | ☐ | ☐ |
| `TypeFeaturing` | `featureOfType` | Feature | [1..1] | `TypeFeaturing` | ☐ | ☐ |
| `TypeFeaturing` | `featuringType` | Type | [1..1] | `TypeFeaturing` | ☐ | ☐ |
| `Unioning` | `unioningType` | Type | [1..1] | `Unioning` | ☐ | ☐ |
| `Usage` | `isVariation` | Boolean | [1..1] | `Usage` | ☐ | ☐ |

### A.4 Enumeration literals (7 enumerations, 21 literals)

Every literal must appear on at least one created element.

| Enumeration | Literals | Carried by |
|---|---|---|
| `FeatureDirectionKind` | `in`, `inout`, `out` | `Feature.direction` |
| `PortionKind` | `timeslice`, `snapshot` | `OccurrenceUsage.portionKind` |
| `RequirementConstraintKind` | `assumption`, `requirement` | `FramedConcernMembership.kind`, `RequirementConstraintMembership.kind`, `RequirementVerificationMembership.kind` |
| `StateSubactionKind` | `entry`, `do`, `exit` | `StateSubactionMembership.kind` |
| `TransitionFeatureKind` | `trigger`, `guard`, `effect` | `TransitionFeatureMembership.kind` |
| `TriggerKind` | `when`, `at`, `after` | `TriggerInvocationExpression.kind` |
| `VisibilityKind` | `private`, `protected`, `public` | `Expose.visibility`, `Import.visibility`, `Membership.visibility` |

## Appendix B — PIM type coverage

`—` means the API defines no such operation for the type; that is asserted by absence, not tested.

| PIM type | Create | Read | Update | Delete | Members to assert |
|---|---|---|---|---|---|
| `Project` | `PostProjectAsync` | `GetProjectsAsync`, `GetProjectByIdAsync` | `PutProjectByIdAsync` | `DeleteProjectByIdAsync` | name, description, alias, created, defaultBranch |
| `Branch` | `PostBranchByProjectAsync` | `GetBranchesByProjectAsync`, `GetBranchesByProjectAndIdAsync` | — (head moves by commit / merge) | `DeleteBranchByProjectAndIdAsync` | head, referencedCommit, owningProject, created, deleted |
| `Tag` | `PostTagByProjectAsync` | `GetTagsByProjectAsync`, `GetTagByProjectAndIdAsync` | — | `DeleteTagByProjectAndIdAsync` | taggedCommit / referencedCommit, owningProject, created |
| `CommitReference` (abstract) | via `Branch`, `Tag` | | | | |
| `Record` (abstract) | via every type above | | | | id, name, alias, description, resourceIdentifier |
| `Commit` | `PostCommitByProjectAsync` (with / without `branchId`) | `GetCommitsByProjectAsync`, `GetCommitByProjectAndIdAsync` | — (immutable) | — | owningProject, previousCommits, created, description |
| `DataVersion` | in `Commit.change` | `GetChangesByProjectCommitAsync`, `GetChangeByProjectCommitIdAsync` | new payload, same identity | `payload = null` | identity, payload |
| `DataIdentity` | in `DataVersion.identity` | as above | — | — | id |
| `DataDifference` | — | `DiffAsync` | — | — | baseData, compareData (all three `ChangeType`s) |
| `MergeResult` | `MergeAsync` | — | — | — | mergeCommit, conflict |
| `Query` | `PostQueryByProjectAsync` | `GetQueriesByProjectAsync`, `GetQueryByProjectAndIdAsync` | `PutQueryByProjectAndIdAsync` | `DeleteQueryByProjectAndIdAsync` | select, where, scope, orderBy, project |
| `PrimitiveConstraint` | in `Query.where` | the three query-result operations | via `PUT` query | via `PUT` / `DELETE` query | property, operator (7 literals), value, inverse |
| `CompositeConstraint` | in `Query.where` | as above | as above | as above | constraint (nested), operator (`AND`, `OR`) |
| `ProjectUsage` | commit payload | `GetProjectUsageByProjectCommitElementAsync`, `excludeUsed` | new payload | `payload = null` | usedProject, usedProjectCommit |
| `ExternalData` | commit payload | changes | new payload | `payload = null` | resourceIdentifier |
| `ExternalRelationship` | commit payload | changes | new payload | `payload = null` | elementEnd, externalDataEnd, specification, language |
| `Error` (PSM only) | — | every failing call | — | — | status code, parsed body |

## Appendix C — operation checklist (35, `IPsmApiClient`)

*Steps* = scenario steps (§5) that call the operation. Step 14 checks every row has a success and a
failure.

| # | Operation | Method | Steps | Success | Failure |
|---:|---|---|---|:-:|:-:|
| 1 | `GET /projects` | `GetProjectsAsync` | 1, 2 | ☐ | ☐ |
| 2 | `POST /projects` | `PostProjectAsync` | 2, 10 | ☐ | ☐ |
| 3 | `GET /projects/{projectId}` | `GetProjectByIdAsync` | 1, 2, 13 | ☐ | ☐ |
| 4 | `PUT /projects/{projectId}` | `PutProjectByIdAsync` | 2 | ☐ | ☐ |
| 5 | `DELETE /projects/{projectId}` | `DeleteProjectByIdAsync` | 13 | ☐ | ☐ |
| 6 | `GET …/branches` | `GetBranchesByProjectAsync` | 6 | ☐ | ☐ |
| 7 | `POST …/branches` | `PostBranchByProjectAsync` | 6 | ☐ | ☐ |
| 8 | `GET …/branches/{branchId}` | `GetBranchesByProjectAndIdAsync` | every commit, 13 | ☐ | ☐ |
| 9 | `DELETE …/branches/{branchId}` | `DeleteBranchByProjectAndIdAsync` | 13 | ☐ | ☐ |
| 10 | `GET …/tags` | `GetTagsByProjectAsync` | 4 | ☐ | ☐ |
| 11 | `POST …/tags` | `PostTagByProjectAsync` | 4 | ☐ | ☐ |
| 12 | `GET …/tags/{tagId}` | `GetTagByProjectAndIdAsync` | 4, 13 | ☐ | ☐ |
| 13 | `DELETE …/tags/{tagId}` | `DeleteTagByProjectAndIdAsync` | 13 | ☐ | ☐ |
| 14 | `GET …/commits` | `GetCommitsByProjectAsync` | 2 | ☐ | ☐ |
| 15 | `POST …/commits` | `PostCommitByProjectAsync` | 2–8, 10–12 | ☐ | ☐ |
| 16 | `GET …/commits/{commitId}` | `GetCommitByProjectAndIdAsync` | every commit | ☐ | ☐ |
| 17 | `GET …/commits/{commitId}/changes` | `GetChangesByProjectCommitAsync` | every commit | ☐ | ☐ |
| 18 | `GET …/changes/{changeId}` | `GetChangeByProjectCommitIdAsync` | every commit | ☐ | ☐ |
| 19 | `GET …/commits/{commitId}/elements` | `GetElementsByProjectCommitAsync` | every commit | ☐ | ☐ |
| 20 | `GET …/elements/{elementId}` | `GetElementByProjectCommitIdAsync` | every commit | ☐ | ☐ |
| 21 | `GET …/elements/{elementId}/projectUsage` | `GetProjectUsageByProjectCommitElementAsync` | 10 | ☐ | ☐ |
| 22 | `GET …/commits/{commitId}/roots` | `GetRootsByProjectCommitAsync` | every commit, 10 | ☐ | ☐ |
| 23 | `GET …/elements/{relatedElementId}/relationships` | `GetRelationshipsByProjectCommitRelatedElementAsync` | every commit | ☐ | ☐ |
| 24 | `GET …/commits/{compareCommitId}/diff` | `DiffAsync` | 5, 8, 12 | ☐ | ☐ |
| 25 | `POST …/branches/{targetBranchId}/merge` | `MergeAsync` | 8 | ☐ | ☐ |
| 26 | `GET …/queries` | `GetQueriesByProjectAsync` | 9 | ☐ | ☐ |
| 27 | `POST …/queries` | `PostQueryByProjectAsync` | 9 | ☐ | ☐ |
| 28 | `GET …/queries/{queryId}` | `GetQueryByProjectAndIdAsync` | 9 | ☐ | ☐ |
| 29 | `PUT …/queries/{queryId}` | `PutQueryByProjectAndIdAsync` | 9 | ☐ | ☐ |
| 30 | `DELETE …/queries/{queryId}` | `DeleteQueryByProjectAndIdAsync` | 9 | ☐ | ☐ |
| 31 | `GET …/queries/{queryId}/results` | `GetQueryResultsByProjectIdQueryIdAsync` | 9 | ☐ | ☐ |
| 32 | `GET …/query-results` | `GetQueryResultsByProjectIdQueryAsync` | 9 | ☐ | ☐ |
| 33 | `POST …/query-results` | `GetQueryResultsByProjectIdQueryPostAsync` | 9 | ☐ | ☐ |
| 34 | `GET /meta/datatypes` | `GetDatatypesAsync` | 1 | ☐ | ☐ |
| 35 | `GET /meta/datatypes/{datatypeId}` | `GetDatatypeByIdAsync` | 1 | ☐ | ☐ |

Every list operation is also exercised with `page[size]`, `page[after]` and `page[before]`.
