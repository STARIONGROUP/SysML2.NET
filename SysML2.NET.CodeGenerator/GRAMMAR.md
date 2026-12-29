# Grammar Code Generation Guide

This file provides essential context for working on the SysML2 textual notation code generator (`RulesHelper.cs` and related files). Read this when modifying grammar processing or the `TextualNotationBuilder` generation pipeline.

> **For the end-to-end pipeline narrative** (parser → grammar model → `RuleProcessor` dispatch → patterns A/B/C/D → three-tier guard resolution → no-target lifting), see the longer companion document `TEXTUAL_NOTATION_CODEGEN.md` in this same folder.

> **⚠ Reviewer agent is mandatory for every change.** Before committing any modification to `SysML2.NET.Serializer.TextualNotation/Writers/*.cs` or to `SysML2.NET.CodeGenerator/HandleBarHelpers/RulesHelper.cs`, invoke the `textual-notation-reviewer` agent (`.claude/agents/textual-notation-reviewer.md`) to verify grammar correctness. See CLAUDE.md "Textual notation reviewer is MANDATORY" for details.

## EBNF / KEBNF Notation Legend

SysML2 grammar rules (in `Grammar/Resources/*.kebnf` and the `<para>…</para>` XML docs of generated `Build{Rule}` methods) follow this notation:

| Construct | Notation | Meaning |
|---|---|---|
| Lexical element | `LEXICAL` (uppercase) | Lexer token |
| Terminal element | `'terminal'` (single-quoted) | Literal keyword or punctuation |
| Non-terminal element | `NonterminalElement` (PascalCase) | Reference to another rule |
| Sequential elements | `Element1 Element2` | Both appear in order |
| Alternative elements | `Element1 \| Element2` | Exactly one of them |
| Optional elements | `Element ?` | **Zero or one** occurrence |
| Repeated elements | `Element *` | **Zero or more** occurrences |
| Repeated elements | `Element +` | **One or more** occurrences (minimum 1, not zero) |
| Grouping | `( Elements... )` | Parentheses scope a quantifier or alternation |

**Quantifier pitfall when hand-coding:** `+` guarantees at least one occurrence. For `(A | B)+`, alternatives may interleave — a loop is required that re-tests the cursor after each iteration until neither alternative matches.

### KEBNF Extensions (SysML2-specific)

| Construct | Notation | Meaning |
|---|---|---|
| Scalar assignment | `prop = X` | Assign the parsed value of `X` to the property `prop` |
| Collection assignment | `prop += X` | Append one parsed `X` to the collection `prop` |
| Boolean assignment | `prop ?= 'keyword'` | Set `prop = true` when the terminal is present |
| Non-parsing assignment | `{ prop = 'val' }` | Implicit side-effect in parse direction; in unparse direction it emits no output, and it does NOT participate in dispatch-guard synthesis — only parsed assignments (`prop = X`, `prop += X`, `prop ?= X`) do |
| QualifiedName value literal | `prop = [QualifiedName]` | Cross-reference by qualified name |

## Pipeline Overview

```
KEBNF grammar files (Grammar/Resources/*.kebnf)
  parsed by Grammar/TextualNotationSpecificationVisitor
  into Grammar/Model/* (RuleElement hierarchy)
  processed by HandleBarHelpers/RulesHelper.cs
  via Handlebars template (Templates/Uml/textualNotationBuilder.hbs)
  emits SysML2.NET.Serializer.TextualNotation/Writers/AutoGenTextualNotationBuilder/*.cs
```

**Hand-coded counterparts** live in `SysML2.NET.Serializer.TextualNotation/Writers/*.cs` (parent folder) as `partial` classes. When code-gen can't handle a rule, it emits `Build{RuleName}HandCoded(poco, cursorCache, stringBuilder)` which must be implemented in the hand-coded partial.

## Grammar Element Types (`Grammar/Model/`)

| Type | Grammar form | Key properties |
|------|--------------|----------------|
| `NonTerminalElement` | `RuleName`, `RuleName*`, `RuleName+` | `Name`, `IsCollection` |
| `AssignmentElement` | `prop=X`, `prop+=X`, `prop?=X` | `Property`, `Operator`, `Value: RuleElement` |
| `TerminalElement` | literal strings like keywords, `;`, `{` | `Value` |
| `GroupElement` | `(...)`, `(...)?`, `(...)*` | `Alternatives`, `IsOptional`, `IsCollection` |
| `ValueLiteralElement` | `[QualifiedName]`, `NAME` | `Value`, `QueryIsQualifiedName()` |
| `NonParsingAssignmentElement` | `{prop='val'}` | `PropertyName`, `Operator`, `Value` |

## Rule Structure

`RuleName:TargetElementName = alternative1 | alternative2 | ...`

- `TargetElementName` is the UML metaclass the rule targets (defaults to `RuleName` if omitted)
- Builder methods take `I{TargetElementName} poco` as parameter
- When a NonTerminal's target is the **declaring class** (same as calling context), it uses `poco`
- When a NonTerminal targets a different class, the cursor element is cast: `if (cursor.Current is ITargetType x) { ... }`

## Cursor Model (`ICursorCache`)

Cursors iterate over collection properties (typically `ownedRelationship`). Key mechanics:

- `cursorCache.GetOrCreateCursor(pocoId, propertyName, collection)` — same `(pocoId, propertyName)` returns the same cursor instance. Cursors are **shared** across builder methods.
- `cursor.Current` — current element (null when exhausted)
- `cursor.Move()` — advances to next element

### The Golden Rule: `Move()` ↔ `+=`

**`cursor.Move()` must be emitted exactly once per `+=` assignment processed, and nowhere else.**

The `+=` grammar operator means "consume one element from the collection" — so every `+=` processing advances the cursor by one. No other grammar construct advances it:

| Grammar construct | Advances cursor? |
|---|---|
| `prop+=X` (collection assignment) | **Yes — emit `Move()` after processing** |
| `prop=X` (scalar assignment) | No |
| `prop?='keyword'` (boolean assignment) | No |
| `'terminal'` | No |
| `RuleName` (plain NonTerminal reference) | No (the referenced rule may internally `+=`) |
| `RuleName*` / `RuleName+` (collection NonTerminal) | No (each iteration's inner `+=` advances) |
| `(...)` / `(...)?` / `(...)*` (groups) | No (inner `+=` advances) |
| `[QualifiedName]` / `NAME` (value literals) | No |

When a generated switch dispatches on `cursor.Current` for multiple `+=` alternatives, it **also** emits `default: cursor.Move(); break;` as a safety net — if an unexpected type appears in the cursor, the method still advances so callers in a `while` loop don't spin forever.

**Consequence:** `while (cursor.Current != null) { BuildDispatcher(poco); }` loops don't need an explicit outer `Move()` — the dispatcher's internal `+=` handling (or safety default) advances the cursor.

## Key Methods in `RulesHelper.cs`

| Method | Purpose |
|--------|---------|
| `ProcessAlternatives` | Entry point for processing a rule's alternatives. Dispatches to more specific handlers based on alternative structure |
| `ProcessUnitypedAlternativesWithOneElement` | Handles `A | B | C` where all alternatives have one element of the same type (NonTerminal, Terminal, or AssignmentElement) |
| `ProcessNonTerminalElement` | Processes a single NonTerminal reference. For collections, delegates to `EmitCollectionNonTerminalLoop` |
| `EmitCollectionNonTerminalLoop` | Generates `while (cursor.Current ...) { builderCall; cursor.Move(); }` |
| `ProcessAssignmentElement` | Handles `=`, `+=`, `?=` assignments. Emits property access, cursor advance, or boolean-triggered keyword |
| `OrderElementsByInheritance` | Sorts NonTerminals by UML class depth (most specific first) for switch case ordering |
| `ResolveBuilderCall` | Returns `XxxTextualNotationBuilder.BuildRuleName(var, cursorCache, stringBuilder);` or `null` if types incompatible |
| `ResolveCollectionWhileTypeCondition` | Builds while condition — positive `is Type` if collection has only `+=` assignments, negative `is not null and not NextType` as fallback |

## Guard Mechanisms for Ambiguous Dispatch

When multiple alternatives map to the same UML class (creating duplicate switch cases), these disambiguate:

1. **`?=` boolean guards** (primary) — e.g., `EndUsagePrefix` has `isEnd?='end'`, so it gets `when poco.IsEnd`
2. **`IsValidFor{RuleName}()` extension methods** (fallback) — hand-coded in `MembershipValidationExtensions.cs` or `TextualNotationValidationExtensions.cs`. Used when `?=` can't disambiguate
3. **Synthesised structural guards** (subtype-overlap defence) — when a duplicate group's target class has subtypes routed by a sibling alternative (i.e. another alternative targets a SUPERTYPE of the group's target), the would-be-default member is NOT left as a bare `case I{Target}:`. Instead, `RuleProcessor.PatternHandlers.cs#SynthesiseGuardFromRuleBody` walks the rule body and AND-combines one predicate per parsed `AssignmentElement`:
   - `prop = 'literal'` → `poco.{Prop} == "literal"`
   - `prop = [QualifiedName]` → `poco.{Prop} != null`
   - `prop = NonTerminal` → `poco.{Prop} is I{RHS-target}` (or `!= null` when the RHS target cannot be resolved)
   - first `ownedRelationship += NonTerminal` → `cursor.Current is I{RHS-target}`
   - non-cursor `prop += NonTerminal` → `poco.{Prop}.OfType<I{RHS-target}>().Any()`
   - `prop ?= 'kw'` → produced by step 1, not re-synthesised here
   - `{ prop = X }` non-parsing → ignored
4. **Type ordering** — more specific types (deeper inheritance) come first, fallback case (matching `NamedElementToGenerate`) goes last as `default:`

## Patterns Handled by Code-Gen

| Pattern | Example | Handler |
|---------|---------|---------|
| Body with collection items | `';' | '{' Items* '}'` | `ProcessAlternatives` body check with `IsCollection: true` NonTerminal |
| Body with single sub-rule | `';' | '{' SingleRule '}'` | `ProcessAlternatives` body check with `IsCollection: false` NonTerminal |
| QualifiedName or owned chain | `prop=[QualifiedName] | prop=OwnedChain{containment+=prop}` | `ProcessAlternatives` two-alternative check |
| Mixed NonTerminal + `+=` | `NonTerminal | prop+=X` | `if (cursor.Current is XType) { process + Move() } else { BuildNonTerminal(poco, ...) }` |
| Collection group | `(ownedRelationship+=A | ownedRelationship+=B)*` | `groupElement.IsCollection` handler: while loop + cursor-based switch |
| Pure dispatch | `NonFeatureMember | NamespaceFeatureMember` | `ProcessUnitypedAlternativesWithOneElement` NonTerminal case with `IsValidFor` guards |

## Switch Case Variable Scoping Gotcha

Pattern variables like `elementAsFeatureMembership` in `if (x is Type elementAsFeatureMembership)` have **block scope**, not just the `if` body — they leak into the enclosing scope. The `if (x != null) { }` wrapper around these serves as a **scoping boundary** to prevent name collisions when the same pattern appears multiple times in the same method. Don't remove outer null guards without understanding this.

## HandCoded Fallback Convention

When code-gen detects an unsupported pattern, it emits:
```csharp
Build{RuleName}HandCoded(poco, cursorCache, stringBuilder);
```

The hand-coded partial class file must:
1. Live in `SysML2.NET.Serializer.TextualNotation/Writers/{ClassName}TextualNotationBuilder.cs`
2. Declare `public static partial class {ClassName}TextualNotationBuilder`
3. Implement the method as `private static void Build{RuleName}HandCoded(...)` 
4. Use `NotSupportedException` (not `NotImplementedException`) for unimplemented stubs
5. Include the grammar rule as `<remarks>{rule}</remarks>` in XML doc

## Common Builder Conventions

- **Trailing space**: Most builders append a trailing space after their content (`stringBuilder.Append(' ')`). Chain builders already add this internally — don't double it.
- **Terminal formatting**: Special terminals like curly braces and semicolons use `AppendLine`; angle brackets and `~` have no trailing space (see `NewLineTerminals` / `NoTrailingSpaceTerminals` in `RulesHelper.cs`).
- **Repetition next to a sibling alternative**: a repeated `+=` member tests the metaclass of its member rule, which a subclass also satisfies. When the rule is an alternative of a dispatcher that is itself repeated (`FeatureSpecialization+`), the loop excludes each subclass that a sibling alternative writes (`Subsettings` leaves a `Redefinition` to `Redefinitions`), since the next iteration of the dispatcher consumes it. A repetition outside a repeated dispatcher keeps the wide test, so no element is dropped (see `ResolveSiblingAlternativeExclusion`).
- **Owned vs referenced elements**: To distinguish `type=OwnedChain{ownedRelatedElement+=type}` from `type=[QualifiedName]`, check at runtime: `poco.OwnedRelatedElement.Contains(poco.Type)` owned (call chain builder), else cross-reference (emit `qualifiedName`).

## Testing Changes to the Generator

After modifying `RulesHelper.cs`:
```bash
dotnet build SysML2.NET.CodeGenerator/SysML2.NET.CodeGenerator.csproj
dotnet test SysML2.NET.CodeGenerator.Tests/SysML2.NET.CodeGenerator.Tests.csproj --filter UmlCoreTextualNotationBuilderGeneratorTestFixture
# Generated files land in SysML2.NET.CodeGenerator.Tests/bin/Debug/net10.0/UML/_SysML2.NET.Core.UmlCoreTextualNotationBuilderGenerator/
cp SysML2.NET.CodeGenerator.Tests/bin/Debug/net10.0/UML/_SysML2.NET.Core.UmlCoreTextualNotationBuilderGenerator/*.cs SysML2.NET.Serializer.TextualNotation/Writers/AutoGenTextualNotationBuilder/
dotnet build SysML2.NET.sln
dotnet test SysML2.NET.sln
```

**Count remaining HandCoded calls** to track progress:
```bash
grep -r "HandCoded" SysML2.NET.Serializer.TextualNotation/Writers/AutoGenTextualNotationBuilder/*.cs | wc -l
```

## Known KEBNF / specification divergences

The `.kebnf` files are OMG-owned and **never edited**. Where a production cannot describe the
notation the pilot implementation actually reads and writes, the writer deviates and the deviation is
recorded here. All of these are reported upstream in
[SysML-v2-Release issue #124](https://github.com/Systems-Modeling/SysML-v2-Release/issues/124)
("Several textual KEBNF productions appear unreachable or inconsistent with release examples").

Do **not** "fix" the writer back to the literal production without checking this table first.

### #124 item 8 — `EntryTransitionMember` emits a duplicated `then` (deviation implemented)

```
EntryTransitionMember : FeatureMembership =
    MemberPrefix ( ownedRelatedElement += GuardedTargetSuccession
                 | 'then' ownedRelatedElement += TargetSuccession ) ';'

TargetSuccession : SuccessionAsUsage =
    ownedRelationship += SourceEndMember 'then' ownedRelationship += ConnectorEndMember
```

`TargetSuccession` supplies its own `'then'`, so the literal reading of the second alternative is
`then then S1;`. The corpus writes `entry; then off;`
(`Validation/05-State-based Behavior/5-State-based Behavior-2.sysml`), and the pilot's Xtext uses
`TransitionSuccession` (`EmptySourceEndMember ConnectorEndMember`, no `'then'`) at
`org.omg.sysml.xtext/src/org/omg/sysml/xtext/SysML.xtext:1798`.

Confirmed against both independent sources of the grammar — the `.kebnf` and the OMG specification
(SysML 2.0 §8.2.2.18.1 State Definitions, §8.2.2.17.8 Action Successions) — so this is a genuine
specification defect, not a transcription slip.

The model cannot discriminate the two productions: both are a `SuccessionAsUsage` with two
`EndFeatureMembership`s, and the multiplicity present on the source end is added by the pilot's
transform to *both* ends. **Deviation:** `BuildEntryTransitionMemberHandCoded` suppresses the rule's
own `'then'` and lets `TargetSuccession` supply it. The structure the KEBNF specifies is still
honoured; only the redundant keyword is dropped.

### #124 item 7 — `end` prefix on non-reference usages (deviation accepted, not implemented)

`DefaultReferenceUsage` has no `EndUsagePrefix`, so `end ref hitch` / `end port p1: P;` are
unreachable, yet appear in the corpus (`03-Function-based Behavior/3c-…-1`, `3c-…-2`). The writer
emits the pilot's form; the difference is recorded as an accepted deviation for those files.

### Items expected to affect folders not yet validated

Not yet investigated — listed so the cause is recognised on first encounter rather than
re-diagnosed:

| item | production | folder likely affected |
|---|---|---|
| #1 | `AllocationDefinition` missing from `DefinitionElement` | 12-Dependency Relationships |
| #3 | `MetadataUsage` not wired into any dispatch point | 14-Language Extensions |
| #9 | `SatisfyRequirementUsage` requires `assert` | 08-Requirements |
| #10 | `CaseBodyItem` admits no `ReturnParameterMember` | 10-Analysis and Trades |
| #11 | `EnumeratedValue` cannot carry prefix metadata (`#Security enum secret`) | **CONFIRMED** — see below | 13-Model Containment, 14-Language Extensions, `Simple Tests/MetadataTest` |

Items #2, #4, #5, #6 concern productions with no corpus coverage.

### #124 item 11 — confirmed, and it silently DROPS a FeatureTyping

```
EnumerationUsageMember : VariantMembership = MemberPrefix ownedRelatedElement += EnumeratedValue
EnumeratedValue : EnumerationUsage = 'enum'? Usage        ← no prefix slot
EnumerationUsage : EnumerationUsage = UsagePrefix 'enum' Usage
```

`EnumeratedValue` has no `UsagePrefix`, so — unlike `EnumerationUsage` — nothing consumes a
`PrefixMetadataMember` from the cursor. The consequence is worse than an unwritable keyword: the
annotation is the FIRST entry in the value's `ownedRelationship`, so the cursor is still parked on it
when `BuildUsage` reaches the positional `FeatureSpecializationPart` guard
(`cursor.Current is IFeatureTyping || …`). That guard fails and **the typing is never emitted**.

`Simple Tests/MetadataTest` shows it exactly — all three values carry a `FeatureTyping` to
`ClassificationLevel`, but only the annotated one loses it:

```
enum uncl: ClassificationLevel = 0;      ← [FeatureTyping, FeatureValue]
enum conf: ClassificationLevel = 1;      ← [FeatureTyping, FeatureValue]
enum secret = 2 { @ Security; }          ← [OwningMembership(MetadataUsage), FeatureTyping, FeatureValue]
```

**Fix when this is taken up:** emit the annotation as a prefix and advance the cursor past it before
delegating to `Usage`, which yields the pilot's `#Security enum secret : ClassificationLevel = 2;`.
That is the deviation this item already licenses, and it restores the typing as a side effect.
`BuildEnumeratedValue` is generated, so the change belongs in the generator — as a HandCoded fallback
for this rule, the way `EntryTransitionMember` (item 8) is handled. `MetadataTest` stays out of
validation until then.

## Model ↔ notation reconciliations (NOT divergences)

Cases where the grammar offers two conformant productions for one model, so the writer must choose.
Nothing here deviates from the specification — unlike the divergences above.

### `TargetTransitionUsage` — the implied transition source

```
StateBodyItem : Type = …
    | ( ownedRelationship += SourceSuccessionMember )?
      ownedRelationship += BehaviorUsageMember
      ( ownedRelationship += TargetTransitionUsageMember )*     ← shorthand
    | ownedRelationship += TransitionUsageMember                ← explicit
```

`state off; accept X then Y;` and `transition off accept X then Y;` are **both normative** and produce
the *same* model: the pilot resolves the shorthand at parse time and stores the source explicitly as a
`FeatureChainMember` (a non-owning `Membership` cross-referencing the state). The shorthand-ness is
therefore not recoverable, and `TargetTransitionUsage` has **no notation for the source at all**.

The writer prefers the shorthand (matching the corpus) only when all three hold, each required for
correctness rather than style:

- the transition is **anonymous** — `TargetTransitionUsage` has no `UsageDeclaration` slot, so a named
  transition would silently lose its name (this is what keeps `5-…-1` / `5-…-1a` on the explicit form);
- its source **is** the anchor feature of the preceding `BehaviorUsageMember` — otherwise the shorthand
  re-parses against that state and denotes a different element;
- it is positioned in the `( … )*` run following that member.

Consequence, in `TypeTextualNotationBuilder.EmitTargetTransitionRun`: the transition's own
`ownedRelationship` cursor is advanced once **past the source with no emission**. That is a deliberate
exception to the `Move()` ↔ `+=` Golden Rule, valid because the elected production has no notation for
that element. It is conditional — it only runs after `QueryImpliedSourceTransition` has confirmed
position 0 is the source membership — so it cannot consume a real element.

### `DefaultReferenceUsage` vs `ReferenceUsage` — the optional `ref` keyword

```
NonOccurrenceUsageElement : Usage = DefaultReferenceUsage | ReferenceUsage | AttributeUsage | …
DefaultReferenceUsage : ReferenceUsage = RefPrefix Usage                    ← no 'ref'
ReferenceUsage                         = ( EndUsagePrefix | RefPrefix ) 'ref' Usage
RefPrefix : Usage = ( direction = … )? ( isDerived ?= … )? ( isAbstract ?= … | isVariation ?= … )? ( isConstant ?= … )?
```

`RefPrefix` contains no `ref` keyword, and the `'ref'` in `ReferenceUsage` is a BARE terminal — not
`isReference ?= 'ref'` — so it sets no property. Both productions therefore round-trip to the same
model, and nothing records which the author wrote.

The spec settles only the OPTIONALITY, not the choice. SysML 2.0 §7.6.4 Reference Usages (p. 74,
informative): "The declaration of a reference usage may, but is not required, to include the `ref`
keyword. However, a reference usage is always, by definition, referential." So both forms are valid
and the writer must pick one; nothing normative says which.

What follows is therefore an EMPIRICAL convention fitted to the corpus, not a spec rule — and §7.6.4's
own example contradicts its "named" half (`orderedContent ordered :>> content;` is named yet omits
`ref`). It is kept because it reproduces the pilot on all validated files and is always valid output.

The corpus is consistent once both halves of the condition are taken together. `06` writes
`:>> mass = m;` (unnamed, empty `RefPrefix`), `3c-…-2` writes `abstract ref :>> trailerHitch[1];`
(unnamed but `RefPrefix` carries `isAbstract`) and `5-…-1` writes `ref vehicle: VehicleA;` (named).
Each condition alone is refuted by one of the three; the conjunction fits all of them:

> omit `ref` when the usage is unnamed AND `RefPrefix` is empty — there is no declaration for the
> keyword to qualify. Otherwise write it.

`IsValidForDefaultReferenceUsage` implements exactly that, on top of the spec-mandated case
(a directed usage is always referential, Clause 7.6.3, so the keyword is redundant there).

`IsValidForDefaultReferenceUsage` still encodes the one spec-mandated case (`!IsEnd &&
Direction.HasValue`): a directed usage is always referential, so the keyword is redundant there.

### `DefaultInterfaceEnd` vs `PortUsage` — the optional `port` keyword on an interface end

```
InterfaceOccurrenceUsageElement : Usage = DefaultInterfaceEnd | StructureUsageElement | BehaviorUsageElement
DefaultInterfaceEnd : PortUsage = isEnd ?= 'end' Usage      ← end p1: P;
PortUsage                       = OccurrenceUsagePrefix 'port' Usage   ← end port p1: P;
```

Both alternatives of `InterfaceOccurrenceUsageElement` reach `PortUsage`, so `end p1: P;` and
`end port p1: P;` round-trip to the same metaclass and nothing records which the author wrote.

The spec settles the OPTIONALITY and one hard condition on it. SysML 2.0 §7.14.2 Interface
Definitions and Usages (p. 109, normative): "All the end features of an interface definition or
usage must be port usages, so the use of the `port` keyword is optional on such end features if no
owned cross feature is declared on the end."

`DefaultInterfaceEnd` has no notation for a cross feature — only `EndUsagePrefix` carries the
`( ownedRelationship += OwnedCrossFeatureMember )?` slot — so an end that owns one MUST take the
`port` form. `IsValidForDefaultInterfaceEnd` implements exactly that condition
(`IsEnd && OwnedCrossFeature() == null`); where both forms are open the writer takes the
keyword-less one, the production's first alternative. That choice is ours, not a requirement.

### `BinaryConnectorPart` vs `NaryConnectorPart` — a two-end connector

```
ConnectorPart : ConnectionUsage = BinaryConnectorPart | NaryConnectorPart
BinaryConnectorPart = ownedRelationship += ConnectorEndMember 'to' ownedRelationship += ConnectorEndMember
NaryConnectorPart   = '(' ownedRelationship += ConnectorEndMember ',' ownedRelationship += ConnectorEndMember
                      ( ',' ownedRelationship += ConnectorEndMember )* ')'
```

`NaryConnectorPart` admits exactly two ends, so for a two-end connector `connect a to b` and
`connect (a, b)` are both conformant and produce the same model. Three or more ends leave only the
n-ary form. The writer prefers the binary form at exactly two ends — a house convention, not a
requirement. `IsValidForBinaryConnectorPart`, `IsValidForBinaryConnectorDeclaration` and
`IsValidForBinaryInterfacePart` each count `EndFeatureMembership` children for it.

## Reader: the generated parser

The same KEBNF rule model that drives the writer also drives a reader. This section is about text →
syntax tree; everything above it is about model → text.

```
KEBNF grammar files (Resources/*.kebnf)
  loaded by GrammarLoader.LoadReaderTextualNotationSpecification   (writer errata + reader errata)
  analysed by Grammar/Analysis/GrammarAnalysis                     (FIRST / FOLLOW, decisions)
  turned into methods by Grammar/Parsing/ParserEmitter
  via Templates/Uml/core-textual-notation-parser-template.hbs
  emits SysML2.NET.Serializer.TextualNotation/Readers/Parsing/AutoGenParser/{KerMLParser,SysMLParser}.cs
```

The SysML parser is generated from the SysML rules plus every KerML rule SysML does not restate, the
same merge the builder generator uses. Hand-written code lives beside the generated files in
`SysML2.NET.Serializer.TextualNotation/Readers/Parsing/` as the base class `TextualNotationParser`.

### What a rule becomes

Every rule and every part of a rule is one method `bool Parse…(SyntaxNode node, Func<bool> next)`:

- It returns `true` only when the production matches **and** the continuation `next` succeeds. On
  `false` the cursor, the assignments of `node` and its metaclass are as they were on entry
  (`Mark` / `Reset`). A method that leaves state behind after a failure is a defect.
- Alternatives are tried in the order the grammar writes them. `Predict(FirstN)` skips an alternative
  whose first token cannot be the current one; an alternative that can match nothing has no guard.
- `x?` tries with `x`, then without. The attempt with `x` only counts when it consumed a token.
- `x*` is a `while` loop: an element is kept when it matches and an admissible token follows it.
  When `GrammarAnalysis` decides the repetition with one token, that is all. Otherwise the loop
  remembers the state after each element and, when what follows the repetition does not parse,
  gives elements back one at a time and tries again (`FeatureChainPrefix`: `a.b.c` in a flow end).
  It does not re-parse an element another way; no text in the test corpora needs that.
  `x+` is `x` followed by `x*`.
- No repetition recurses, so the call stack grows with the nesting of the text and not with the
  number of members of a body. `Mark` checks the remaining stack, and running out is reported as the
  diagnostic "The text is nested more deeply than can be parsed." — never as a stack overflow of the
  host. `SyntaxNode.Clone` and the hand-coded sequence expression are iterative for the same reason.
- The rule's target narrows the metaclass of `node` (`Refine`), never widens it. A rule called
  inline under `*` or `+` leaves the metaclass as the caller stated it (`ParseRepeated`):
  `RootNamespace : Namespace = PackageBodyElement*` stays a `Namespace`.

| grammar | generated call |
|---|---|
| `'keyword'` | `Match("keyword")` |
| `p = NAME`, `p += NAME` | `AssignToken(node, "p", isAddition, TokenKind.Name)` |
| `p ?= 'k'`, `p = 'k'` | `AssignTerminal(node, "p", isAddition, "k", isBoolean)` |
| `p = [QualifiedName]`, `p = ~[QualifiedName]` | `AssignReference(node, "p", isAddition, isConjugated, expectedMetaclass)` |
| `p += Rule` (Rule builds a metaclass) | `AssignRule(node, "p", isAddition, "Metaclass", …ParseRule…, next)` — a child `SyntaxNode` |
| `p = Rule` (Rule builds text, e.g. `VisibilityIndicator`) | `AssignText(node, "p", …)` — the matched text |
| `Rule` | `ParseRule(node, next)` — the same element |
| `{ p = value }`, `{ p += q }` | `AssignValue(node, "p", isAddition, value)` — consumes nothing |

The result is an untyped `SyntaxTree`: `SyntaxNode`s carrying a metaclass name and the assignments in
the order of the text. Property names are the grammar's, apart from the misspellings the reader errata
correct; mapping them onto the abstract syntax is the job of the synthesizer and resolving
`QualifiedNameSyntax` values that of the name resolver, not of the parser.

### Hand-coded rules

`ParserEmitter.HandCodedRuleNames` are written by hand because the grammar is left-recursive or
needs more than the rule model expresses:

| rule | why | where |
|---|---|---|
| `OwnedExpression` and the operator levels below it | left recursion; KerML §8.2.5.8.1 Table 6 fixes precedence and associativity | `TextualNotationParser.Expressions.cs` |
| `PrimaryExpression`, `NonFeatureChainPrimaryExpression`, `SequenceExpressionList` | left recursion through the postfix forms | same |
| `QualifiedName` | one token sequence, read by `ReadQualifiedName` | `TextualNotationParser.cs` |
| `ImportDeclaration`, `MembershipImport`, `NamespaceImport` | the alternatives share a prefix of unbounded length and a filter package is synthesized around the import | `TextualNotationParser.Imports.cs` |

The expression productions are flat (`ArgumentMember` derives any `OwnedExpression`) and Table 6 only
ranks the readings where there is more than one. An operand that has a single reading is therefore
accepted wherever an operand can start: an operator-first classification (`not @Safety`, SysML §7.26.2)
and a conditional (`a + if b ? 1 else 2`).

`ParserEmitter.BaseDeclaredRuleNames` are the generated rules the hand-written code calls; the base
class declares them `abstract` and the generator emits them as `protected override`. The emitter
throws when a rule it has to generate is left-recursive, or assigns properties of a target that is
not a metaclass — add the rule to the hand-coded set or record an erratum, never weaken the check.

### Regenerating

```bash
dotnet test SysML2.NET.CodeGenerator.Tests/SysML2.NET.CodeGenerator.Tests.csproj --filter UmlCoreTextualNotationParserGeneratorTestFixture
cp SysML2.NET.CodeGenerator.Tests/bin/Debug/net10.0/UML/_SysML2.NET.Core.UmlCoreTextualNotationParserGenerator/*.cs SysML2.NET.Serializer.TextualNotation/Readers/Parsing/AutoGenParser/
dotnet test SysML2.NET.Serializer.TextualNotation.Tests/SysML2.NET.Serializer.TextualNotation.Tests.csproj --filter "FullyQualifiedName~Tests.Readers"
```

`TextualNotationParserTestFixture` parses every `.kerml` / `.sysml` file of the standard libraries and
every writer baseline under `Expected/`. That measures acceptance of valid notation only.

### Reader errata

A writer may avoid notation the grammar cannot derive; a reader has to accept what the specification
and its normative libraries write. `GrammarErrata.ReaderProductionEntries` holds the corrections that
apply to the reader only — the writer's grammar and its generated builders are untouched by them.
Each entry carries its justification; the table is an index, `GrammarErrata.cs` is the record.

| rule | published production | reader reads | evidence |
|---|---|---|---|
| `Invariant` (KerML §8.2.5.7.4) | `FeatureDeclaration` mandatory | `FeatureDeclaration?` | Kernel Semantic Library: `inv { … }` |
| `ExpressionBody` (SysML, not stated) | falls back on KerML `'{' FunctionBodyPart '}'` | `'{' CalculationBodyPart '}'` | Systems Model Library, `TradeStudies`; the clause admits more than one reading |
| `SatisfyRequirementUsage` (SysML §8.2.2.21.2) | `'assert' ( isNegated ?= 'not' ) 'satisfy'` | `'assert'? ( isNegated ?= 'not' )? 'satisfy'` | SysML §7.21.4; #124 item 9 |
| `DefaultReferenceUsage` (SysML §8.2.2.6.3) | `RefPrefix Usage` | `( isEnd ?= 'end' \| RefPrefix ) Usage` | SysML §7.13.2; #124 item 7 |
| `FlowEndSubsetting` (SysML §8.2.2.16) | no `'.'` after the referenced feature | `[QualifiedName] '.'` | SysML §7.16.2; KerML `FlowEnd` §8.2.5.9.2 |
| `ForVariableDeclarationMember` (SysML §8.2.2.17.7) | owns a `UsageDeclaration` | owns a `ForVariableDeclaration` | `ForLoopActionUsage::loopVariable` is a `ReferenceUsage` (SysML §8.3.17); the production is declared and unused |
| `EntryTransitionMember` (SysML §8.2.2.18.1) | `'then'` before `TargetSuccession` | no `'then'` of its own | #124 item 8, as the writer |
| `LibraryPackage` (KerML §8.2.5.13, SysML §8.2.2.5.1) | `'standard'` mandatory | `'standard'?` | KerML §8.3.4.13.3: `isStandard` is true only for standard libraries |
| `SendNode` (SysML §8.2.2.17.4) | `ActionUsageDeclaration?` only | also `ActionNodeUsageDeclaration` | SysML §7.17.7: `action sendReading send …` |
| `EnumeratedValue` (SysML §8.2.2.8) | no prefix metadata | `UsageExtensionKeyword*` first | SysML §7.27.4; #124 item 11 |
| `TypeResultMember` (KerML §8.2.5.8.1) | target `ResultParameterMembership` | target `ReturnParameterMembership` | no such metaclass; KerML §8.3.4.7.3 |
| `FeatureSpecializationPart` (KerML §8.2.4.3.1, SysML §8.2.2.6.5) | `FeatureSpecialization+ MultiplicityPart? FeatureSpecialization*` | `FeatureSpecialization+ ( MultiplicityPart FeatureSpecialization* )?` | not a defect: the same texts, derived in one way where the published form has n |
| `OwnedSubclassification` (SysML §8.2.2.6.5) | `superClassifier` | `superclassifier` | no such property; KerML §8.3.3.2.3 |
| `OwnedReferenceSubsetting` (SysML §8.2.2.6.5) | `referenceFeature` | `referencedFeature` | no such property; KerML §8.3.3.3.9 |
| `OwnedExpressionMember` (KerML §8.2.5.8.1) | `ownedFeatureMember` | `ownedMemberFeature` | no such property; KerML §8.3.3.1.6 |
| `InitialNodeMember` (SysML §8.2.2.17.1) | `FeatureMembership` with `memberFeature` | `Membership` with `memberElement` | a FeatureMembership owns its feature (KerML §8.3.3.1.6), so it cannot refer to one; the clause admits more than one reading |
| `AnnotatingElement` (SysML §8.2.2.4.1) | `MetadataFeature` | `MetadataUsage` | the SysML grammar defines no `MetadataFeature`, which leaves `MetadataUsage` (§8.2.2.27) unreachable; SysML §7.27.2 |

Divergences that need no erratum:

- **`ESCAPE_SEQUENCE`.** The `.kebnf` lists `'\f' | '\n' | '\t' | '\r' | '\v'`; KerML §8.2.2.3 Table 4
  lists `\'`, `\"`, `\b`, `\f`, `\t`, `\n` and `\\`. The lexer follows Table 4.
- **Filter packages.** `import P::*[a][b]` is read as one filter `Package` with one member per
  bracket, and in SysML its inner import is given `visibility = 'public'` (`FilterPackageImport`).
- **Cast.** `ClassificationExpression` assigns `TypeResultMember` and then `EmptyResultMember`, so
  `a as B` is read with two `ReturnParameterMembership`s, as the production states. Whether the model
  builder keeps both is decided there.
- **Explicit import visibility.** The `Import` production of both grammars makes
  `VisibilityIndicator` mandatory, and KerML §7.2.5.4 / SysML §7.5.3 say the visibility of an import
  is always shown explicitly; `import P::*;` without one is rejected.

## Reader: synthesis (syntax tree → elements)

`ModelSynthesizer` (`SysML2.NET.Serializer.TextualNotation/Readers/Synthesis/`) turns a `SyntaxTree`
into POCOs: one element per `SyntaxNode`, of the metaclass the node names, with the ownership in the
order of the text. It resolves no name; every `QualifiedNameSyntax` becomes a `SyntaxReference`
(owner, property, name) in the resulting `SyntaxModel`.

The generated `SyntaxElementFactory` (`AutoGenSynthesis/`, generator
`UmlCoreTextualNotationElementFactoryGenerator`, template
`core-textual-notation-element-factory-template.hbs`) creates an element by metaclass name, classifies
a property (`Stored`, `OwnedRelatedElement`, `Derived`, `Undefined`) and assigns a stored property by
name. A property that the grammar assigns and the abstract syntax derives from ownership
(`ownedMemberElement`, `ownedMemberFeature`, …) is applied as ownership.

Values the notation has no place for, and where they come from:

| Value | Rule |
|---|---|
| `Usage::isComposite` | SysML §8.2.2.6.2 note 1, applied literally: a usage without `ref` is composite unless one of the listed cases holds. A non-port usage owned by a port definition or port usage is therefore read composite, and `validatePortDefinitionOwnedUsagesNotComposite` reports it. |
| a nested `ConjugatedPortDefinition` | SysML §8.2.2.12 note 1 |
| `~[QualifiedName]` | SysML §8.2.2.12 note 2: recorded against `conjugatedPortDefinition`, resolved to the conjugated port definition of the named port definition |
| `Feature::direction` of a parameter | `validateParameterMembershipParameterDirection` (KerML §8.3.4.6.4): `in`, or `out` for a return parameter |
| `Feature::isEnd` | `validateEndFeatureMembershipIsEnd` (KerML §8.3.3.3.3) |
| `isAbstract` of a variation | `validateDefinitionVariationIsAbstract`, `validateUsageVariationIsAbstract` (SysML §8.3.6.2, §8.3.6.4) |
| the source end of an owned relationship | the `owning…` end of each relationship subsets its source end (`Specialization::owningType` ⊂ `specific`, …), so the owner is the source when the notation states none; for an annotation that owns its annotating element the owner is the `annotatedElement` |
| comment and textual representation bodies | KerML §8.2.3.3.2 note 1, §8.2.3.3.3 |

Not done here: `isConstant` of an end usage that may vary in time (SysML §8.2.2.6.2 note 2), the
direction of a flow feature (KerML §8.2.5.9.2 note 1) and every implied relationship (KerML §8.4.2).
A `LiteralInteger` beyond the range of `int` is reported, because the POCO cannot hold it.

## Reader: name resolution

`NameResolver` (`Readers/Resolution/`) resolves the `SyntaxReference`s of a set of `SyntaxModel`s by
KerML §8.2.3.5 and assigns each property through `SyntaxElementFactory.TryAssign`, so that an element
of the wrong metaclass is a name resolution error. Root namespaces outside the set are reached through
`IGlobalNamespace` (`RootNamespaceIndex` is the implementation over a fixed set of root namespaces).

- **Order.** A name is resolved when it is first needed, and names that depend on each other are
  retried in rounds: first only results that leaned on no pending name are accepted, then those that
  resolved, then all (KerML §8.2.3.5.1, implementation note). A lookup that leaned on a pending name
  is not cached.
- **Local namespace.** `QueryLocalNamespace` follows KerML §8.2.3.5.2 per context relationship. For a
  relationship kind the clause does not list, the namespace that contains the relationship is used.
- **Inheritance.** Members are inherited through the stated specializations, the conjugation, the
  last chaining feature and, when an `IImpliedRelationshipProvider` is given, the implied
  specializations (KerML §8.4.2). Redefined features are removed as `Type::removeRedefinedFeatures`
  states, the implied redefinitions below included.
- **Implied relationships that names depend on.** Implied relationships are not added to the model
  (see the writer's name resolution, which asks the provider on demand). The resolver derives the
  ones a name can depend on itself, so that they hold while names are still pending: the redefinition
  of an end feature or result parameter without an owned redefinition by the feature at the same
  position of each general type, inherited ones counted (KerML checkFeatureEndRedefinition,
  checkFeatureResultRedefinition), which also names the feature; the instantiated type of an invocation or constructor expression; and
  the referent that the result of a feature reference or feature chain expression specializes.
- **Feature chain expressions.** The name after `.` is resolved relative to the result parameter of
  the argument (KerML §8.2.3.5.2): among its non-private members, then outward from it. For an index
  or select expression the result of its first argument is used.
- **Assignment referent.** The name after `assign <target>.` is resolved the same way relative to the
  target expression, and without a target as any other name of the action. SysML §7.17.9 states what
  the referent is; no clause states its local namespace, so this is a reading.
- **Filtered imports.** The inner import of a filter package is public in both languages. The KerML
  grammar is silent on it; with the default visibility `import A::*[c]` would bring in nothing.
- **Global namespace.** Two root namespaces that both have a public member of one name: the first is
  taken. KerML §8.2.3.5.4 leaves the choice undetermined.

Reading where the specification conflicts with itself: KerML §8.2.3.5.1 resolves the redefined feature
of a redefinition relative to the general types of the owning type only. The normative model libraries
(KerML Clause 9, SysML Clause 9) contain redefinitions that this rule cannot resolve: of a feature that
a general type already redefined under another name (`redefines source` under `SpaceLink` in
`Occurrences`), and of a feature of the enclosing package (`causes :>> causes` in
`CausationConnections`). The resolver applies the rule first; a name it leaves unresolved is looked
for among the features the general types redefine, then from the namespace that contains the owning
type. The clause admits more than one reading.

Known gaps:

- The implied redefinition of a parameter that is neither a result nor an end
  (KerML checkFeatureParameterRedefinition) is not derived, so an unnamed parameter takes no name and
  does not hide the parameter it redefines.
- A feature named through an implied redefinition is not found under the short name it takes.
- The first condition of `Type::removeRedefinedFeatures` is applied over every supertype, not only
  over the memberships that are inherited in the end.
- Filter conditions of an import are not evaluated, so a filtered import brings in every member.
- A redefinition inside an element declared with a user-defined keyword is resolved relative to the
  stated general types only; the base type that the semantic metadata implies is not used.

## Reader: identifiers

`ModelSynthesizer` gives each element the identifier its `Func<Guid>` supplies and sets `elementId` to
the same value. `NameBasedIdentifierAssigner` (`Readers/Identification/`) replaces them, after name
resolution, by the name-based version 5 UUIDs of KerML §9.1: a named top-level element by the URL
prefix plus its name, each element it contains by `path()` within that identifier. Reading the same
text again gives the same identifiers, which the clause allows for models other than the libraries.
Two elements can have one `path()` (the first owned related element and the first owned relationship
of a relationship; two members of one qualified name); the later one is identified by hashing its path
again within the identifier already given, which keeps identifiers unique and repeatable.

- KerML §9.1 does not say how the root namespace, or an element that no named top-level element
  contains, is identified. Their `path()` is taken within the identifier of the first named top-level
  element.
- `path()` uses `qualifiedName`, hence `name`. A feature whose name comes from an implied redefinition
  has no name in the model, because implied relationships are not added to it. `NameResolver` records
  the name it derives in `SyntaxModel.ImpliedNames`, and the assigner computes `path()` and
  `qualifiedName` itself with that name, so the identifier of such a feature is not the hash of what
  `Element.Path()` returns for it. An unnamed parameter that is neither a result nor an end has no
  recorded name and keeps a positional path.

## Reader: round trip (text → model → text → model)

`RoundTripTestFixture` reads a text, writes the model with the textual notation writer, reads the
written text and compares the two models element by element (`ModelOutline`: metaclass, every stored
property, references by position). It measures the reader and the writer together and proves neither
against the specification. A file that does not come back as the same model is listed in the ledger
of the fixture with its outcome; the test fails when a listed file starts to pass, or another to fail.

A comment body holds a line feed for each line terminator, whatever the text has
(KerML §8.2.2.1 leaves the character sequence of a line terminator to the implementation).

Systems and Domain Library files (58): 57 come back the same. `CausationConnections` does not, and
the cause is in the reader: `end theCauses [*] occurrence theCause :> causes :>> source` resolves
`source` to `Links::BinaryLink::source` when the libraries are read together and to
`Connections::BinaryConnection::source` when the file is read against the resolved libraries. The
owning type states one specialization, `Multicausation`, which has no member `source`, so the rule
of KerML §8.2.3.5.1 for a redefined feature finds nothing and the reader falls back on implied
generals, in an order that depends on what is resolved at that moment.

Writer baseline files (92): 79 come back the same. The other 13:

| Cause | Files |
|---|---|
| Imports a package of a file that is not among the baselines | `AHFNorwayTopics`, `BindingConnectorsExample`, `FlowUsageExample`, `InterfaceExample` |
| The baseline names a member that is not visible under that name | `AnalysisTest` (through a private membership), `9-Verification-simplified` |
| `accept … then …` is written back as `transition then … { accept …; }` | `5-State-based Behavior-2`, `AssignmentTest`, `StateTest` |
| `if … then …;` in an action body is written back as `first then …;` | `ActionTest`, `DecisionTest` |
| The type of `@ T` in a filter is dropped | both `13b-Safety and Security Features Element Group` files |

## Reader: comparison with the XMI of the examples

A measurement, not a test: for the 92 examples that have both an XMI file (`Validation/`) and a writer
baseline (`Expected/`), the model read from the baseline text was compared with the model
deserialized from the XMI, element by element, without the targets of references (the XMI
deserializer leaves references into the libraries unset in this comparison). The XMI comes from the
pilot implementation and is a question, not a verdict.

Two differences were reader defects and are fixed: the loop variable of a `for` loop (see the
erratum `ForVariableDeclarationMember`) and the direction of the feature of a flow end, which
`NameResolver` assigns after resolution as `owningType.directionOf(redefinedFeature)`
(KerML §8.2.5.9.2 note 1, SysML §8.2.2.16 note 1).

After leaving out the first five rows below, 26 of the 92 models are identical. Each remaining
difference is one of the others; none is settled against the specification yet.

| Difference | The XMI has | The reader has | Standing |
|---|---|---|---|
| Empty multiplicity | an `OwningMembership` with an empty `Multiplicity` on many usages | nothing | no production creates it |
| Result parameters | a result parameter on every expression, as `Feature` | those of `EmptyResultMember`, as `ReferenceUsage` | the reader follows the SysML productions |
| Expression parameters | `Feature` | `ReferenceUsage` where the SysML production says so | as above |
| Visibility of a parameter membership of an expression | `private` | `public`, the default | no production assigns it |
| `TransitionSuccession` | `SuccessionAsUsage` | `Succession` | SysML §8.2.2.18.3 declares `TransitionSuccession : Succession` |
| Feature chain expression | an extra feature under the first argument | nothing | no production creates it |
| Sequence expression `(a, b)` | operands as parameters with a feature value | operands owned through `FeatureMembership` | KerML §8.2.5.8.2 `SequenceOperatorExpression`; the operands are then no `argument` of the expression |
| `isComposite` of a `SuccessionAsUsage` or `BindingConnectorAsUsage` | `false` | `true` | SysML §8.2.2.6.2 note 1 read literally: a usage without `ref` is composite |
| `isComposite` of an assert constraint in an attribute usage | `true` | `false` | SysML §8.2.2.6.2 note 1: the owning type is an `AttributeUsage` |
| `isConstant` of an end usage | `true` | `false` | **gap**: SysML §8.2.2.6.2 note 2 requires it when `mayTimeVary`, which depends on implied specializations |
| Classification without operand, `@ T` | a first operand that refers to `self` | the type operand only | KerML §8.2.5.8.1 makes the operand optional and names no implicit one |
| Filter of a filtered import | `private` | `public`, the default | no production assigns it |
| Loop variable membership | `protected` | `public`, the default | no production assigns it |

