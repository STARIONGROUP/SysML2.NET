# Textual notation writer and reader: implementation status

Status on 2027-01-02. Steps 1 and 2: branch `textual-notation-reader`, PR #547. Step 3: branch
`textual-notation-async`, which starts from it.

This file tracks what is built, what is open and in which order the work continues. How the reader and
writer work, and why, is in `SysML2.NET.CodeGenerator/GRAMMAR.md`. Update this file in the change that
closes or adds an item.

Status values: **done**, **open**, **in progress**, **not started**.

## What works

| Part | Status |
|---|---|
| Reading KerML and SysML: lexer, parser, model synthesis, name resolution, error recovery | done |
| Workspace: add, remove, submit; a change reads only the documents it can affect | done |
| Name-based identifiers (KerML §9.1); identifiers kept over an edit | done |
| Writing SysML and KerML | done |
| Libraries that do not change: what is computed about them is used again for each reading and writing | done |
| Writer defects #543 to #546 and #549 to #552, writer setting #553 | done, in PR #547 |

Round trip (read, write, read again, compare the models). This measures non-regression against sample
data and is no claim of conformance.

| Files | Same model |
|---|---|
| SysML library | 58 of 58 |
| KerML library | 36 of 36 |
| Writer baselines | 92 of 92 |
| Apollo 11 model of Airbus, release 1.1.0 | 33 of 33 |

## Order of work

| Step | Work | Items | Status |
|---|---|---|---|
| 1 | Corrections: content the writer loses, and the reader | W1, W2, W3, R1, R9, L1 | done |
| 2 | Review of PR #547; later steps go on a new branch | | not started |
| 3 | Asynchronous and cancellable reading and writing; the writer stops on what it cannot write; better error reports | A1 to A4, W4 to W7, W9, W12, W13, R2 to R7 | in progress: part 1 done |
| 4 | Measure XMI → text → model again | M1 | not started |
| 5 | Exact-text writer: unchanged text is written back as it was read | T1, T2 | not started |
| 6 | Implied relationships: ask for them, and write XMI and JSON with or without them. A separate PR | I0 to I5 | not started |
| 7 | Kpar with JSON, XMI and text of one model, with stable identifiers | K1, K2 | not started |

Step 4 comes before step 7 because it shows how well the elements of the XMI and of the text can be
matched, which the identifiers in the kpar depend on.

## Step 1: corrections

| Item | Problem | Status |
|---|---|---|
| W1 | `connection nonunique connect a to b` was written without `nonunique`, as were `flow` and `message`; the payload of `accept` and `flow of` lost what follows its typing or multiplicity | done |
| W2 | A named multiplicity in the body of a type lost its name: `classifier C :> A { multiplicity m [1]; }` was written `classifier C[1] :> A;` | done |
| W3 | A `multiplicity` declaration with a body was written as text that cannot be read | done |
| W10 | A `flow` or a `message` in the body of a state was written as an action, without an error: `state def T { item a; item b; flow f from a to b; }` gave `action f { }` | done |
| W11 | An empty reference ended the body it is in, and everything after it was lost: `part c { ref; part b; }` was written `part c;`. The same for `private ref;`, `derived ref;`, `abstract ref;` and `constant ref;`. In the body of an `end` the first reference was taken for the cross feature of the end | done, but an empty `ref;` that comes last in the body of a transition is still left out (`GRAMMAR.md`, "An empty reference") |
| W14 | Metadata in the body of `require constraint`, `frame concern`, `verify requirement` and `render rendering` was written before the keyword, without its name, its values and what it is about: `require constraint c { @M { mm = 1; } }` gave `#M constraint c;` | done |
| W15 | `satisfy requirement q { subject s; }` was written with a `by` without a name, which cannot be read, and a subject with a value moved to the front of the body | done |
| W16 | `private @M;` in a body was written before the keyword of the element as `#M`, which made it public | done |
| W17 | `state s parallel { }` was written `state s;`, without `parallel` | done |
| R1 | In `part def P { perform A::run; perform run; }` the second `run` is the first usage, which has the name `run` in `P` (KerML §8.2.3.5.4 step 1), whatever the order of the statements. Members that would name each other are looked for outside `P` | done |
| R9 | A name that is also a keyword is hashed without quotes for the identifier (KerML §8.3.2.1.2, `escapedName`), and `qualifiedName` has none either. Of the elements of the 94 library files, 6121 of the 6126 with a declared name and 92508 of the 95562 others get the identifier the XMI has. The five and the reason for the others are in `GRAMMAR.md`, "Reader: identifiers"; K2 covers the elements without a name | done |
| L1 | Six files did not come back the same. The writer names an inherited member through a type that is visible (`AnalysisTest`) and knows the names features take from an implied redefinition (`VectorFunctions.kerml`); the test reads the models that four examples import from their XMI | done |

Found by the check before the pull request, and corrected with a test for each:

| Item | Problem | Status |
|---|---|---|
| P1 | Reading `perform action :>> x ::> run; perform action :>> y ::> run;` ended the program (stack overflow), as did other members that take their names from each other, also across types that specialize each other. Such features have no name (`Feature::effectiveName`), and a reference that would name a member after itself is reported as unresolved | done |
| P2 | An inherited member of a private type was written with the private type in its path outside the types that specialize it, which cannot be read | done |
| P3 | `ordered`, `nonunique`, the name and the short name of a transition were lost in the short form, also after an entry action, where a type and a multiplicity were lost too | done |
| P4 | The effect of a transition without trigger or guard was written in a body after `then`, as another model; after an entry action a trigger, an effect and a body were lost, and so was a source other than the entry action | done |
| P5 | `perform action r ::> L::run;` lost the name `r`, and `perform action [1] ::> b;` the keyword; the same for `event`, `exhibit`, `include`, `assert`, `satisfy`, `require`, `frame`, `verify` and `render`. `assert constraint ::> c = true;` lost its value, as did `require`, `frame`, `verify` and `render` | done |
| P6 | A path through a feature that takes its name from an implied redefinition was not found under the short name | done |
| P7 | Step 1 made writing slower. The names, the inherited members and the implied redefinitions are derived once per write: the 94 library files take 19 to 20 s, against 29 to 31 s before step 1, measured one after the other on one computer | done |
| P8 | In `perform P::run; event run;` the event was read as `P::run`, although the namespace has a member `run`: the performed action. The same for `ref ::> run;` and `assert c;`, whose reference gives them no name | done |
| P9 | `variant ref q ::> p;` was written `variant p;`, as was a variant reference with a short name, a value, a multiplicity, `ordered`, `nonunique`, a direction, `abstract`, `variation`, `derived` or `constant` | done |
| P10 | `require constraint ::> c { true }` stopped the writer, and a `return`, an action node such as `fork` or `accept`, or a conditional succession in such a body was written as something else | done |
| P11 | The reference of a member that takes its name from a redefinition was looked for as if it named the member. `assert constraint :>> c ::> c; assert c;` referred to an outer `c` or the second statement was refused, and `::> B::c` was reported as unresolved. The reference finds the member itself, as KerML §8.2.3.5.1 states; an outer `c` is written `P::c`. `perform action :>> c ::> c;` still finds the outer one, because there the reference gives the name | done |
| P12 | The second step of a path was not found when an outer element has the name of the first step: `event engine.start; event engine.stop;` in a part that inherits `engine`, beside a `part engine` outside it. The same for `event x.go; perform x { action go; }` | done |
| P13 | When a package is imported that has a member of the same name, `perform P::x;` was written `perform x;`, which reads as the imported `x`; the same for `exhibit` and `include`, and for a name that two imports bring in | done |
| P14 | In a text with an unresolved name, another name could keep a target that no longer followed from the text, without an error. It loses that target and is reported | done |
| P15 | `expose B::a;` and `private import all B::a;` of a private member were refused, although both ignore visibility (SysML §8.3.26.2, KerML §8.3.2.4.2) | done |
| P16 | A later step of a path that the feature before it does not have was looked for outside that feature: a misspelled `pump.sped` silently referred to any outer `sped`, and a private member was accepted. Only visible members of the feature before it count | done |
| P17 | Names were linked to the wrong element without an error when an implied relationship of a nested element was taken for one of the element itself, and the payload of a transition and a feature typed by its value had no type: `frames` in a transition was a feature of the accepted item in place of the one of the state | done |
| P18 | The name of a redefined feature was read outward from the first general type before the second general type was looked at, so in `part def D :> R::G, H { part :>> x; }` an `x` beside `G` won over the `x` of `H`. Members of the general types come first (KerML §7.3.4.5). OMG example 15_11 was read wrong because of it and gives the feature its XMI records | done |
| P19 | A redefined feature that no general type has was written with a name that can mean another feature: one of the same type, one around a general type, one that a general type already redefined, or one of the type of a value. The same when the redefining feature declares, or refers to, that name itself | done |
| P20 | A KerML redefinition whose name lost its resolution kept its target, or ended the reader with an error of its own (`NullReferenceException`) | done |
| P21 | When two members of a type take the same name and the first takes it through the name that is looked up, the second was not found: `exhibit state :>> w ::> w.x; exhibit P::w;` could take an imported `w` | done |
| P22 | A `protected` feature that a general type in another file has was redefined by a name that cannot be read (`:>> L::G::x` for `:>> x`), and its name was not seen beside another feature of that name | done |
| P23 | The writer did not know the type that a feature takes from its value, which the reader does: in `part v = d { part w :> P::g; }` it wrote `:> g`, which is the `g` of the type of `d` | done |
| P24 | A member named after its value, such as `attribute x = x();`, ended the program (stack overflow) | done |
| P25 | A name in the value of a feature was looked for among the members that the feature has only because of that value: in `part engine = vehicle.engine;` it could find itself, or nothing | done |
| P26 | The clients and suppliers of a dependency could change places when one of them waited for another name | done |
| P27 | The writer decided by rules of its own whether a name can be read, and those were never quite the rules of the reader: of the generated models below more than half came back with an error or another reference. It has no such rules anymore: it asks the resolver of the reader for each name, and for all names together | done |
| P28 | A name was looked for in a member that takes its own name from it when a second member stood between them: `require s; require b::s; require s;` gave an error, or another result when the names were asked in another order | done |

How W10, W11 and W14 to W17 were checked: 250 kinds of members were put in 108 kinds of SysML bodies, first and last in the
body and after an attribute, metadata or documentation, and 112 kinds in 40 kinds of KerML bodies in the same way. Of the
158245 SysML texts that could be read without an error, 86 did not come back the same: 80 end the body of a transition with
an empty reference (`GRAMMAR.md`, "An empty reference"), and in 6 the value of a subject loses its unnamed result parameter
(`GRAMMAR.md`, "The subject after `by`"). Of the 31516 KerML texts 56 did not come back the same, all of them W7. A part of
these texts is a test.

How P8 and P11 to P23 were checked:

- A separate, small resolver that applies KerML §8.2.3.5 step by step was compared with the reader on generated
  models with definitions, redefinitions, references, chains, imports and nested bodies, each also with its
  statements in another order. Of the 24200 texts in the last run in which every name resolves, 8 differ: four
  models in which a type refers to a member of its own specialization that takes its name from that type. The
  clause leaves open where to break such a circle. Of 7400 texts with unresolved names 10 differ, for the same
  reason or because two members of one type need each other's name. About 10000 of the texts were also written and
  read again; none changed.
- About 3400 generated models with redefinitions under several general types, in one or two root packages and with
  distinct names in every type, were written and read again, and 625 more with `protected` and `private` members
  and the packages in separate files, and about 9300 with features typed by their value. No reference changed. These
  models hold few kinds of statements, which is why they did not show P27.
- 24000 generated KerML models with circular redefinitions were read: none ends the reader, and no name that is
  reported as unresolved keeps a target.
- The targets that the 434 name resolution test files of the pilot implementation expect were compared with what
  the reader finds: 185 of the 186 that could be compared are the same, and the other one needs a file that the
  comparison did not load. The differences in reported names are the filters of imports (R5), the names
  of parameters by position and the base type of semantic metadata (known gaps in `GRAMMAR.md`, #341), and a
  redefinition of a feature that a general type already redefined, which the reader accepts because the model
  libraries contain it. This is a comparison with one implementation and no claim of conformance.

How P24 to P28 were checked:

- `ModelTextGenerator`, in the tests, writes small KerML and SysML models with all kinds of names: imports of every form, filters,
  aliases, dependencies, comments, redefinitions, chains, expressions, private and protected members, short names, members of
  unnamed elements, several members with one name, and references to members that take their names from a reference. It uses few
  distinct names, so that many hide each other. Of 15062 generated models that read without errors, 2 did not come back the
  same, one for each reason at "No readable name" in `GRAMMAR.md`. A fixed part of these models is a test.
- The same models, also with unresolved names, were read with their names asked in another order: 29 of 8509 changed, all
  with names that need each other (`GRAMMAR.md`, "Names that need each other"). A fixed part is a test here too.
- The separate resolver named above agrees with the reader on more texts than before P28: it differs on 56 of 27749 texts,
  against 74. Not one of them is written differently from how it was read.
- The files of the libraries and the examples come back as before. The expected texts of three examples changed, each to a
  name that the reader finds. Writing the models of the 94 library files takes 3.0 s, against 6.9 s before P27 on the same computer.

## Step 3: asynchronous reading and writing

Order within this step:

| Part | Work | Items | Status |
|---|---|---|---|
| 1 | Asynchronous reading and writing that can be cancelled, and the writer class | A1, A2, A3 | done |
| 2 | The writer writes nothing and reports why when it cannot write a model; this needs the writer class of part 1 | W4, W5, W9 | not started |
| 3 | The other content the writer still loses or moves | W6, W7, W12 | not started |
| 4 | Error handling and warnings of the reader, `Update` and `Delete` | R2 to R7 | not started |
| 5 | Speed: resolving the model libraries, and writing small models with many inherited members | A4, W13 | not started |

What exists today:

| Format | Reading | Writing |
|---|---|---|
| JSON | async | async |
| XMI | async | async |
| MessagePack | async | async |
| Kpar | async | async |
| Textual notation | async | async |

How the asynchronous methods behave, and what a caller sees while one is under way, is in `GRAMMAR.md`,
"Reading and writing asynchronously".

| Item | Work | Status |
|---|---|---|
| A1 | `ReadAsync` on `TextualNotationReader`, from a text, from several texts and from a stream. Parsing, synthesis and name resolution check the `CancellationToken`, which `Read` and `Parse` take as well | done |
| A2 | `AddRangeAsync`, `SubmitAsync` and `RemoveAsync` on `TextualNotationWorkspace`. A cancelled call leaves the workspace as it was; until a call is done the caller sees the workspace as before; a later submit of a whole text replaces an earlier one that is still under way, unless the later text has a syntax error | done |
| A3 | `TextualNotationWriter` with `Write` and `WriteAsync`, to a text and to a stream, and `TextualNotationWriterOptions` for the language, the notation of transitions and the parentheses | done |
| A4 | Resolving the model libraries takes about 5 seconds at start: profile it, and let it run in the background | not started |

Reading and writing are work for the processor, not waiting for a file. Asynchronous methods therefore
keep a caller responsive and make the work cancellable, but do not make it faster; A4 is the item about speed.

| Item | Work | Status |
|---|---|---|
| W4 | A reference without a target is written as `part x:;` or `perform;` today: the name is lost and the text cannot be read. The writer class of A3 stops and reports each such reference: the element, the property and, when the model was read from text, the name as written. Diagnostics get a kind (syntax error, unresolved name), and an unresolved name suggests a close match | not started |
| W5 | The writer does not check that a model fits the language: a KerML model written as SysML (the default) gives an empty package, and a SysML model written as KerML becomes another model or text that cannot be read. The writer class of A3 stops and reports the elements that have no notation in the stated language; when no language is stated it takes the one that fits the model | not started |
| W6 | A named conditional succession that is followed by an `else t;`, a `then t;` or a transition without a writable source loses its name, because only the short form, which has no name, can stand before those. Right after an entry action, a transition without a recorded source, or with an entry action without a name as its source, loses its trigger, its effect and its body, because the short form there has only a condition and a target: `if true do action y then t;` is written `if true then t;`. Such a model does not come from text. The writer class of A3 stops and reports it | not started |
| W7 | An unnamed multiplicity in the body of a KerML type, after other members, is written in the declaration: `classifier D { feature a; private multiplicity [2]; }` is written `classifier D[2] { … }`, which loses its place and its visibility. In the same way an unnamed `member feature;` that comes first in the body of a KerML end is taken for the cross feature of the end, and is lost | not started |
| W8 | The names that hide an imported member did not include the names features take from an implied redefinition. The resolver of the reader, which the writer uses since P27, knows them | done |
| W9 | A later step of a path to a feature that is not visible in the step before it has no name that can be read; it is written as a path, which the reader refuses. In a model that does not come from text, the path to a member of an element without a name starts after that element, so it can be read as another element without an error: `part r :> y;` for the `y` of an unnamed part, beside another `y`. Two rare kinds of text that read without errors can give it as well, and an import can then even lose its name (`GRAMMAR.md`, "Writer: the choice of a name"). The writer class of A3 stops and reports it | not started |
| W12 | `individual occurrence def I :> O;` is written `individual def I :> O;`, which reads with its owned relationships in another order. Found while P27 was checked; it is older | not started |
| W13 | Writing is slow for a small model in which types inherit each other's members along many paths: a generated model of about 110 statements takes 26 s, nearly all of it in the derived properties of the SDK (`Type::inheritedMembership`, `Feature::mayTimeVary`). No library or example does this. It is older | not started |
| R2 | A body or a comment that is not closed before the end of the text gives no model and an error at the last line. Close what is open at the end of the text, so that the model holds what could be read; report where each open `{` or `/*` starts; shorten the list of expected words. The text stays invalid, so a submit still refuses it | not started |
| R3 | A text with a syntax error is never accepted by `Submit`, so errors cannot be fixed one at a time and the workspace stands still while a statement is half typed. Add `Update` for typing beside `Submit` for a finished change; see below | not started |
| R4 | There is no operation that deletes one element, and cutting its text by hand leaves its visibility behind, which then applies to the next element. Add `Delete`: it removes the whole statement with its visibility or `then`. When the element is used elsewhere it stops and lists the uses, and deletes only when the caller confirms. In `a; then b; then c;` deleting `b` leaves `a; then c;`. A `//` note above the element stays | not started |
| R5 | A filtered import brings in every member: the filter is kept and written back, but not applied (`Package::importedMemberships`). Give a warning on each filter that is not applied. Applying it waits for the evaluation of expressions, issues #322 and #365 | not started |
| R6 | A whole number beyond 2147483647 is reported and read as `0`. `LiteralInteger.Value` becomes a `long` for the whole SDK in issue #554, outside this work. Here: a warning when a decimal number has more digits than a `double` keeps | not started |
| R7 | The reader does not check the 180 `validate…` rules of the metamodel. They belong to one validator for the whole SDK, issue #451, outside this work. Here: a warning when a name is declared twice in one namespace (`validateNamespaceDistinguishibility`), because references then use the first one. A round trip does not keep a reference to the second one either, also when the two get their name from what they refer to (`exhibit run.run; exhibit run.run;`). A text can also state a feature that redefines a member of its own type, which the reader accepts | not started |

`Update` and `Submit`, decided on 2026-12-30:

- `Update` is always accepted. The workspace follows the text, errors included, and reports them.
- An element does not disappear while its statement is broken: the model keeps its last correct version,
  marked as out of date, with the same identifier. References to it keep resolving, so one mistake
  gives one error.
- A statement that is deleted takes its element with it. A statement that was never correct has no
  element until it is.
- When the first line of a block is broken, the whole block stays at its last correct version.
- `Submit` stays strict. A model with out-of-date elements has errors, so it cannot be submitted and is
  not written.
- To work out: a `{` that is typed before its `}` must not move the elements after it into the new body (see R2).

Decided on 2026-12-30: when a model cannot be written as proper text, the writer writes nothing and
reports why. There is no setting to write it anyway.

## Step 4: measurement

| Item | Work | Status |
|---|---|---|
| M1 | Compare the XMI of the examples with the model read from the text written from it. The last measurement is older than KerML writing and the later fixes | not started |

## Step 5: exact text

Requirement: text that is read and written again without a change is the same text, `//` notes and
layout included. Today the model is kept and the layout and notes are not.

| Item | Work | Status |
|---|---|---|
| T1 | Keep what a model does not record (notes, layout, the form of a name, optional keywords) beside the model | not started |
| T2 | Change tracking: write the original text of what did not change and generate the rest | not started |

## Step 6: implied relationships

Decided on 2026-12-30. The model holds what the author wrote, unless the caller asks for more:

- `Include` calculates the implied relationships (KerML §8.4.2), adds them to the model with
  `isImplied`, and sets `isImpliedIncluded` on each element. `Remove` takes out exactly those again.
- An element holds all of its implied relationships or none (KerML §8.3.2.1.2).
- XMI and JSON are written with or without them. Writing "with" from a model that does not hold them
  stops and reports why. The text writer always leaves them out.
- Asking for the implied relationships of an element works in both cases, and names the rules that are missing.
- "With" is not offered until I1 is done.

| Id | What | Status |
|---|---|---|
| I0 | First: whether the rules for results, ends and objectives also look at implied general types, as the rule for parameters does. The constraints `checkFeatureParameterRedefinition`, `checkFeatureEndRedefinition`, `checkFeatureResultRedefinition` and `checkRequirementUsageObjectiveRedefinition` are all stated over `owningType.ownedSpecialization.general`, and an implied Specialization is one of those once a tool has added it (KerML §8.4.2). SysML §8.4.12.2 and §8.4.18.1 describe redefinitions that depend on it, for the ends of a flow and for the objective of a case. Only `FeatureParameterRedefinitionRule` does it today. Names of ends and results are found already, so this is about the implied relationships that a caller asks for; check objectives too. Begin with a failing test | not started |
| I1 | 22 rules are not covered (`NotCoveredConstraints`): 11 for binding connectors, 7 for type featuring, 3 specializations, 1 redefinition. `checkMetadataFeatureSemanticSpecialization` waits in issue #341 | not started |
| I2 | An implied relationship gets a random identifier each time. Derive it from the element, the rule and the target | not started |
| I3 | `Include` and `Remove` on a model | not started |
| I4 | The choice in XMI and JSON. `XmiWriterOptions.IncludeImplied` adds nothing today, yet marks every element with `isImpliedIncluded="true"`; the JSON serializer has no option | not started |
| I5 | Test: include, write, read back, remove, and compare with the original model | not started |

## Step 7: identifiers in the kpar

Requirement: one kpar can hold the JSON, XMI and text of one model with the same identifiers, also for
XMI that comes from another tool.

Decided: one archive; the primary notation is stored as the model interchange files, the other
notations and an identifier map as extra files.

| Item | Work | Status |
|---|---|---|
| K1 | Write and read an archive with the three notations and the identifier map | not started |
| K2 | Give the elements read from text the identifiers in the map, also when the XMI records elements that the text does not | not started |
