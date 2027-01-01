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
5. **Shared subclass exclusion** — a class can specialize both the class of a case and an unrelated class that a later case reaches. When the rule of the first case does not reach that class, the case leaves it to the later one: `case IUsage usage when usage is not IMetadataUsage:` (`ResolveSharedSubclassExclusion`). `PackageMember` is the one rule with this shape: a `MetadataUsage` is an `ItemUsage`, hence a `Usage`, but `UsageElement` does not hold it; `DefinitionElement` does, through `AnnotatingElement` (SysML §8.2.2.4.1).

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

## The two languages: SysML rules and KerML variants

The builders are generated from one specification that `Grammar/GrammarCombiner.Combine` makes of the
two grammars:

- every SysML rule, under its own name;
- every KerML rule whose name SysML does not use, under its own name (most are reached from the SysML
  root as well, through expressions);
- a **variant** named `KerML{Rule}` of every KerML rule that differs from the SysML rule of its name in
  target or text, and of every KerML rule that leads to such a rule. Inside a variant each reference to
  a rule that has a variant is a reference to that variant, so a variant only ever calls KerML rules.
  A grammar rule whose own name starts with `KerML` is refused.

`TextualNotationWriterOptions.Language` selects the language (SysML unless stated), which the
`TextualNotationWriter` hands to the `TextualNotationWriterContext` of the write. The name of a
generated method states what it does:

| Method | For | What it does |
|---|---|---|
| `BuildSysML{Rule}` | a rule that has a KerML variant | writes the rule when SysML is written, and never calls a KerML method |
| `BuildKerML{Rule}` | a KerML variant | writes the rule when KerML is written, and never calls a SysML method |
| `Build{Rule}`, beside those two | a rule that has a KerML variant | writes nothing itself: it calls one of the two by the language of the write |
| `Build{Rule}`, alone | a rule without a KerML variant | writes the rule: SysML alone has it, or both languages write it the same way |

So the entry point is `NamespaceTextualNotationBuilder.BuildRootNamespace` for both languages, and
hand-coded code that calls `Build{Rule}` follows the language without knowing it. The methods for the
two languages are in different classes when the two rules have different targets (`ConnectorEnd` is a
`ReferenceUsage` in SysML and a `Feature` in KerML); there is no `Build{Rule}` then, and none is
needed, since the element decides.

Everything the generator decides by the name of a rule it decides by the name the rule has in its
grammar (`GrammarCombiner.QuerySourceRuleName`): the `IsValidFor{Rule}` guards, which are shared by a
rule and its variant, the class of a rule without a target, and the rules treated by name. Where both
methods of a rule need hand-coded code they call the same `Build{Rule}HandCoded`, which follows the
language through the methods it calls.

The reserved keywords that make a name an unrestricted name are those of the language written
(`Keywords` or `KerMLKeywords`, KerML §8.2.2.6, SysML §8.2.2.1.2): `part` is a basic name in KerML and
`member` is one in SysML. The language is a property of each write: `TextualNotationWriterContext.Language`
selects the productions and, through its `NameResolutionCache` and `SharedTextualNotationBuilder.AppendName`,
the keywords that decide how a name is quoted, so contexts of both languages can be in use at once, on
one thread or several. `IndentedStringBuilder` takes the language as well, for one thing only: whether
a word before `(` is a keyword and keeps its space. Give both the same language.

A rule is reported unreachable only when neither `RootNamespace` nor `KerMLRootNamespace` reaches it.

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
- **Optional member before a one-member group**: in `( prop += X )? ( … prop += Y | … prop += Z ) …` the type of the element at the cursor cannot tell whether `X` is there, since the group consumes one element of a type that `X` may share. The generator then emits `poco.IsValidFor{Rule}{X}(writerContext)` beside the type test and a hand-coded guard decides from the content (`IsValidForClassificationExpressionArgumentMember`: the argument is there when the second relationship is the type member). Only `ClassificationExpression` has this shape.
- **Transitions without a recorded source**: `TargetTransitionUsage`, `GuardedTargetSuccession` and `DefaultTargetSuccession` assign no `FeatureChainMember` (SysML §8.2.2.17.8, §8.2.2.18.3), so a model synthesized from them holds no source membership, while a model from another tool may record the preceding state or action there. `EmitTargetTransitionRun` and `EmitActionTargetSuccessionRun` write the shorthand for both and step past the membership only when it is there.
- **Owned vs referenced elements**: To distinguish `type=OwnedChain{ownedRelatedElement+=type}` from `type=[QualifiedName]`, check at runtime: `poco.OwnedRelatedElement.Contains(poco.Type)` owned (call chain builder), else cross-reference (emit `qualifiedName`). The owned chain is an element of `ownedRelatedElement`: after writing it the builder moves that cursor past it when it is the current element, so that a relationship body that follows (`RelationshipBody`, KerML §8.2.3.1) does not write it again.
- **A multiplicity or a metadata feature is no feature member**: both are a `Feature`, but `FeatureElement` (KerML §8.2.3.4.3) holds neither. The `OwningMembership` of a multiplicity is written by `OwnedMultiplicity`, or by `NonFeatureMember` for `multiplicity m [1];` (`Multiplicity` is a `NonFeatureElement`); that of `@M;` by `NonFeatureMember` through `AnnotatingElement`. The guards `IsValidForFeatureMember` and `IsValidForNonFeatureMember` decide accordingly.
- **A feature declaration that starts with its multiplicity**: `FeatureDeclaration` takes `FeatureSpecializationPart` when that starts with a `MultiplicityPart` (`feature x[0..1] :>> y`, `feature [1] ordered : T`, `binding [1] of a = b`); `HasFeatureDeclaration` answers whether there is a declaration at all. `Feature` takes its first alternative, with the `feature` keyword, when there is none (`feature = 1;`), since its second alternative needs one. The hand-written usages follow the same test: `connection [1] connect a to b`, `interface [1] : I connect a to b` and `allocation [1] allocate a to b` write their declaration before the keyword of the ends, a connector usage without ends writes the declaration alone (`interface [3];`), and a reference followed by a multiplicity keeps it (`require c[1]`, `frame cn[1]`, `render rd[1]`).
- **Prefix metadata in KerML is a `MetadataFeature`** (`PrefixMetadataFeature`, KerML §8.2.5.12), of which the SysML `MetadataUsage` is a subclass: the checks for prefix metadata test `IMetadataFeature`. `Feature` counts as prefix metadata only a member that `IsValidForPrefixMetadataMember` accepts (public, no name, nothing but its typing) and that comes first, after the cross feature of an end; `@M { … }` or `@M about x;` in the body stays in the body. `feature f { @M; }` and `#M feature f;` are one model, and the second is written. A repetition of `PrefixMetadataAnnotation` asks the same of an annotation (`IsValidForPrefixMetadataAnnotation`), since every annotation of a `Dependency` is in the one list that its body also writes (KerML §8.2.3.2, SysML §8.2.2.3): `dependency a to b { doc /* … */ }` and `dependency a to b { @M { … } }` keep their body, and `dependency a to b { @M; }` is written `#M dependency a to b;`.
- **The declared multiplicity** is, in KerML, a multiplicity range with bounds only, no declared name and no body, and in SysML, which has no `multiplicity` declaration, any multiplicity range, in an `OwningMembership` that is no `FeatureMembership` (`IsOwnedMultiplicity`): `OwnedMultiplicity` writes bounds only, so `multiplicity m [1];` and `multiplicity [1] { doc /* … */ }` in a body are members of the body. Where a production refers to `OwnedMultiplicity` or `MultiplicityExpressionMember`, the generator asks a hand-coded guard and not the type alone (`QueryMembershipGuard`): `IsOwnedMultiplicity`, and `IsMultiplicityBound` for the bounds, since a member of the body of a `multiplicity` declaration is held by an `OwningMembership` too.
- **The cross feature member of an end** is told as `Feature::ownedCrossFeature()` tells it (KerML §8.3.3.3.4): an `OwningMembership` that is neither a `FeatureMembership` nor a `FeatureValue`, with a feature that is no multiplicity, metadata feature or binding connector (`IsOwnedCrossFeatureMember`). A `VariantMembership` and an `ElementFilterMembership` have a notation of their own in the body, so they are none either. The check holds for the ends of both languages.
- **The subject after `by`** (`SatisfactionSubjectMember`, SysML §8.2.2.21.2) is a public subject right after the declaration whose parameter has only a reference as its value, and no name, `ordered` or `nonunique` (`IsSatisfactionSubjectMember`). Any other subject of a `satisfy` is written in the body. `satisfy r { subject = a; }` is written `satisfy r by a;`, which leaves out only the unnamed result parameter of the value.
- **A body with a keyword before its braces**: `StateDefBody` and `StateUsageBody` (SysML §8.2.2.18.1, §8.2.2.18.2) can only say `parallel` before `{`, so a parallel state without members is written `state s parallel { }`. The generator adds each `?=` property that comes before the items of a body to the test for `;` (`QueryBodyKeywordProperties`).
- **An empty reference** (`ref;`) is a member like any other. The one exception is an empty public reference that is the last member of a transition: the example XMI files close every transition with one, for which the transition rules (SysML §8.2.2.18.3) have no notation, so it is not written (`IsClosingReferenceOfTransition`). An empty `ref;` at the end of the body of a transition cannot be told from it and is left out too.
- **A body whose elements come from two collections**: KerML `RelationshipBody` holds `RelationshipOwnedElement*`, which takes an owned related element or an owned annotation (KerML §8.2.3.1). The generator leaves a body of that shape to hand-written code (`BuildRelationshipBodyHandCoded`, which only KerML needs), which writes `;` only when both collections are done.
- **A list of references**: in `( ',' prop += [QualifiedName] )*` the reference moves the cursor itself, so the loop adds no move of its own.
- **The name of an import** is found without the import itself and, where there is such a name, without the other imports beside it: `package P { package Q { part x; } public import Q::x; }` keeps `Q::x` and never becomes `P::x`, which only that import gives (KerML §8.2.3.5.1). An import that names an alias keeps the name of the alias.
- **A reference to an unnamed result parameter**: the result parameter of a function or expression takes the name of the result of the first general type that names one, the implied general types included (KerML checkFeatureResultRedefinition, §8.4.2), so `cc.result` is written with that name. A general type whose result has no name either is asked in turn. A path goes through such a feature by the same name (`CartesianVectorOf::result::dimension`), and of several results a type inherits the one of the most specific type stands for the name (`FinishedModel.QueryImpliedNames`).
- **An inherited member of a type that is not visible** is named through a type that inherits it: a general type of a namespace that encloses the reference, the nearest first, else a type that specializes the hidden one: `Lib::Shown::x` for the `x` that `Shown` inherits from a private type, and `Lib::Shown::x::z` for what `x` contains (KerML §8.2.3.5.3).
- **A usage that is its own declaration or a reference**: `PerformActionUsageDeclaration` and the productions like it (`event`, `exhibit`, `include`, `assert`, `satisfy`, `require`, `frame`, `verify`, `render`) start with an `OwnedReferenceSubsetting` or with a keyword and a `UsageDeclaration`. The first is written only when the usage declares no name or short name and the reference is its first specialization (`IsDeclaredByReference`); `perform action r ::> run;` and `perform action [1] ::> b;` keep the keyword. `assert constraint`, `require`, `frame`, `verify` and `render` have no `ValuePart` in their reference alternative, so one with a value takes the second as well (`IsDeclaredByReferenceWithoutValue`). The reference alternative of `verify` and the `VariantReference` of `variant` have `FeatureSpecialization*`, so `ordered`, `nonunique` and a multiplicity take the second there (`IsDeclaredByReferenceAndSpecializations`); `variant` also has no prefix in it, so `variant in ref ::> p;` keeps `ref`. `require` has a `RequirementBody` in its reference alternative and a `CalculationBody` in the other (SysML §8.2.2.21.1), so `require constraint ::> c { true }` keeps `constraint` (`HoldsCalculationBodyItem`).
- **A property that a keyword sets to `false`** (`{ isUnique = false } 'nonunique'`): the condition of an optional reference to a rule that holds one, directly or through the rules it refers to, also asks whether the property is `false` (`TextualNotationRule.QueryPropertyNamesPinnedToFalse`), so `connection nonunique connect a to b` keeps `nonunique`.
- **Known gap of the declarations above.** `FeatureDeclaration` holds a generated `FeatureRelationshipPart*` loop after the hand-written one in `FeatureTextualNotationBuilder.cs`, which has written every part by then.
- **Derived properties in a production**: two KerML productions assign a property that cannot be assigned, and `GrammarErrata.ProductionEntries` corrects them for the writer and the reader. `TypeFeaturingPart` adds its second and later featurings to `ownedTypeFeaturing`, which is derived and subsets `ownedRelationship` (KerML §8.3.3.3.4): they are added to `ownedRelationship`. `FeatureInverting` adds an owned chain to `ownedRelatedElement` and then names `invertingFeature`, which nothing assigned: the chain is assigned to `invertingFeature` (KerML §8.2.4.3.6, §8.3.3.3.6), as the production does for `featureInverted`.
- **The cross feature of an end**: `end [1] feature f` (KerML §8.2.4.3.1 `FeaturePrefix`) holds the feature after `end` through an `OwningMembership` that is no `FeatureMembership`, first in the list. `Feature` then takes its first alternative, with the `feature` keyword, since the second has no place for it.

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
| #3 | `MetadataUsage` not wired into any dispatch point | 14-Language Extensions — as a package member it is reached through `DefinitionElement` → `AnnotatingElement` → `MetadataFeature`; see guard mechanism 5 |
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

`state off; accept X then Y;` and `transition off accept X then Y;` are **both normative**. By the
grammar they give different models: `TargetTransitionUsage` assigns no source, `TransitionUsage` assigns
a `FeatureChainMember`. A model that comes from the pilot holds the source in both cases (a non-owning
`Membership` cross-referencing the state), so there the shorthand is not recoverable.

SysML §7.17.5 and §7.18.3 allow both forms and rank neither, so `TextualNotationWriterOptions.TransitionSourceNotation`
decides what is written for a transition whose recorded source is the anchor feature of the preceding member:

| Value | Written | Reads back |
|---|---|---|
| `PreferShorthand` (default) | the shorthand | without the source membership |
| `AsRecorded` | the explicit form (`transition s … then t;`, `first a if g then t;`) | as the same model |

Whatever the value, the shorthand is written only when all three hold, each required for correctness, with the exceptions the next paragraph gives for the first:

- the transition has **no declaration** (name, short name, `ordered` or `nonunique`; `IsDeclared`) — neither `TargetTransitionUsage` nor `GuardedTargetSuccession` has a
  `UsageDeclaration`, and both clauses limit the shorthand to an empty declaration part. An `else t;` is the
  exception, as is any declared transition without a guard in an action body: no production gives it a name;
- it records **no source**, or its source **is** the anchor feature — any other source re-parses against the
  preceding element and denotes a different one;
- it is positioned in the `( … )*` run following that member.

A transition with an effect but no trigger or guard is written `transition do action x then t;`, the first
alternative of `TargetTransitionUsage`, since the form that starts with `then` has no place for the effect.
After the entry action of a state, `EntryTransitionMember` holds a guard and a target only, so a transition
that has a trigger, an effect, a body, a declaration or another source is written as a `TransitionUsageMember`
under the same conditions (`CanLeaveSourceImplicit`).

A member that takes the explicit form ends the run, and a shorthand member is only valid directly after its
anchor or another member of the run. So the explicit form is written, for `AsRecorded` and for a declared
guarded succession alike, only when the member and every member after it in the run can take it: each
records a source that has a notation (an element with an effective name, or a feature chain) and, in an action body, a guard.
A run that goes on with a transition without a source, a source without an effective name, a `then t;`
succession or an `else t;` stays in the shorthand from that member on, and a declared guarded succession
in it is then written without its name.

A model may record an empty parameter right after the source of a guarded succession. `GuardedSuccession`
has no notation for it, so `TakeEmptyParameterAfterSource` takes it before the generated builder runs.

Consequence, in `EmitTargetTransitionRun` and `EmitActionTargetSuccessionRun`: when a source is recorded
and the shorthand is written, the transition's own `ownedRelationship` cursor is advanced once **past the
source with no emission**. That is a deliberate exception to the `Move()` ↔ `+=` Golden Rule, valid because
the elected production has no notation for that element. It only runs after `QueryImpliedSourceTransition`
has confirmed position 0 is the source membership, so it cannot consume a real element.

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

> omit `ref` when the usage is unnamed AND `RefPrefix` is empty AND it specializes a feature — there is no
> declaration for the keyword to qualify. Otherwise write it.

The third condition is for a usage that would otherwise start with its value or its body, or be a bare `;`: it is
written `ref = 1;`, `ref { … }` or `ref;`.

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

## Name resolution

`QualifiedNameResolution` (`NameResolution/`) resolves qualified names by KerML §8.2.3.5, for the writer and the
reader alike. `FinishedModel` and `FinishedModelResolution` apply it to a model whose references all refer to an
element, which they leave as it is, to find out how a name is read before the writer writes it. Root namespaces outside
the model are reached through `IGlobalNamespace` (`RootNamespaceIndex` is the implementation over a fixed set of root
namespaces).

- **Order.** A name is resolved when it is first needed, and names that depend on each other are
  retried in rounds: first only results that leaned on no pending name are accepted, then those that
  resolved, then all (KerML §8.2.3.5.1, implementation note). A lookup that leaned on a pending name
  is not cached. A name that was answered, or left unresolved, while a name it leaned on had no answer
  is resolved once more when every name has one, and takes the new answer when that differs. When one
  of these answers changes, every name is resolved again, since any of them can have used it, until no
  answer changes, at most 8 times. A name that has no resolution in the end loses the target it had and
  is reported. In a property that holds several values (`client`, `supplier`) the new answer takes the
  place of the earlier one.
- **Pending names.** KerML §8.2.3.5.1 requires that a name pending resolution is not resolved again. A
  member whose own name is pending is therefore left out of a lookup, and nothing else of its namespace is:
  the declared names, the names derived so far and the inherited and imported members still count. Leaving
  out the whole namespace would find an outer element of the same name, as `P::engine` for the second step
  of `event engine.start; event engine.stop;`.
- **Members without a declared name.** A member that takes its name from the feature it redefines or
  references is found under that name once the name of that feature is resolved. Three rules keep the
  result independent of which name is resolved first: the member is no candidate for the name that
  gives it its own name; that name is looked for, in the namespace of the member, among the declared
  names and, for a member that refers to the feature (`perform run;`), among the members whose name does
  not depend on the one looked for: a member named by a redefinition (`action :>> run;`), which KerML
  §8.2.3.5.1 resolves against the general types, and one named by a qualified name or a chain
  (`perform A::run;`) that does not start with that name; and of several members that derive the
  same name the first one owned stands for it. So in `part def B :> A { action :>> run; perform run; }`
  the performed action is the redefining member of `B`, and in `part def P { perform A::run; perform run; }`
  the second one performs the first, in either order of the two (KerML §8.2.3.5.4 step 1). When a member
  both redefines and refers, `Feature::namingFeature` and its redefinitions decide which of the two names it: the
  reference for a perform, exhibit or include usage, a variant, a constraint of a requirement and a rendering of a
  view, and the first redefinition for any other feature (KerML §8.3.3.3.4). When the reference of such a usage has no
  resolution, its first redefinition names it (SysML §8.3.17.14). Only the relationship that names a member is pending
  for its name (`EffectiveNaming`, which the writer uses as well). A reference that names no member, as that
  of `event run;`, `ref ::> run;` and `assert c;`, follows none of these rules: in `perform P::run; event run;` the event
  is the performed action of the same namespace, and in `assert constraint :>> c ::> c;` the redefinition gives the
  member the name `c`, so the reference finds the member itself, as `:> c` would. An outer `c` is written with its path
  (`::> P::c`). In `perform action :>> c ::> c;` the reference gives the name, so there it finds the outer one.
  Features that take their names from each other have no name, and a
  reference that would make a member take its name from itself is not resolved. Neither does a member help to find the
  name it takes its own name from, also not through a second member: in `require s; require b::s; require s;` the second
  statement refers to the `s` of `b`, and the other two refer to the second one. Two members
  that would name each other (`perform run; perform run;`) are both looked for outside the namespace:
  KerML §8.2.3.5.1 only requires that a name pending resolution is not resolved again, so which of the
  two would come first is left open by the clause.
- **Imports that lean on each other.** An import resolved while a name it leaned on had no answer is
  resolved once more when no resolution is under way, and takes the new target when that differs, so
  that a name an import of the same namespace brings in wins over an outer one whatever the order of
  the imports (KerML §8.2.3.5.4 step 1). A name resolved in between through the first target is
  resolved again at the end (see "Order").
- **Local namespace.** `QueryLocalNamespace` follows KerML §8.2.3.5.2 per context relationship. For a
  relationship kind the clause does not list, the namespace that contains the relationship is used.
- **Imports of all members.** The segments of the name after `import all`, and of the name an `expose`
  states, are resolved among all memberships of the namespace each segment is looked for in, private ones
  included: with `isImportAll` every membership is considered visible (KerML §8.3.2.4.2), and an expose
  always ignores visibility (SysML §8.3.26.2). For any other import only the first segment is.
- **Two imports of one name.** When two imports bring in different members of the same name, the first
  import counts. KerML §8.3.2.4.5 excludes both in its text and takes the first in its OCL. The writer
  writes a path for such a member, which has the same meaning under both readings (see "Writer: the choice of a name").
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
  the referent that the result of a feature reference or feature chain expression specializes. The
  payload parameter of a transition takes the type of the payload of its trigger (SysML
  checkTransitionUsagePayloadSpecialization), and a feature without a direction and a stated
  specialization the type of its value (KerML checkFeatureValuationSpecialization).
- **Names in a value.** While a name inside the value of a feature is looked for, that feature takes no type from its
  value: in `attribute x = n;` the `n` is not one of the features that `x` has because of `n`. KerML §8.2.3.5.1 says
  that a name that is pending is not resolved again and that implied relationships count; which of the two goes first
  when the type of a feature depends on the name itself is left open, so this is a reading. A type that the feature
  states counts (`attribute m : M = mass;` finds the `mass` of `M`), and from outside the value the feature has the
  members of the type of its value.
- **`via this`.** The name is a feature reference expression, whose local namespace is the namespace that is no
  invocation around it (KerML §8.2.3.5.2). That is the parameter of the send action, which inherits `this` from
  `Occurrences::Occurrence`, so `this` there is that of the parameter.
- **Names that need each other.** When two names can each be found only through the other, as with
  `public import a::**; private import all a::*::**;` where `a` contains an `a`, the one that comes first in the text is
  resolved first. KerML §8.2.3.5.1 allows circular imports and specializations and states no order for them. The same
  text always gives the same model; another order of the names can give another one.
- **What a provider returns.** An `IImpliedRelationshipProvider` returns every relationship the
  constraints on an element require, also those of which a member of the element is the specific one, such
  as its result parameter. A type inherits only through those of which it is the specific one itself.
- **Later steps of a feature chain.** Each name after the first is looked for among the visible members of
  the feature before it, inherited ones included, and nowhere else. KerML §7.3.4.6 and §7.4.9.3 state this
  ("considering only visible memberships"); §8.2.3.5.2 makes that feature the local namespace, and by its
  letter would go on outward from it and accept a private member. Clause 7 is informative, so this is a
  reading: the outward search gives a misspelled step the meaning of an unrelated outer element, which is
  no feature of the one before it (`validateFeatureChainingFeatureConformance`).
- **Feature chain expressions.** The name after `.` is resolved in the same way relative to the result
  parameter of the argument (KerML §8.2.3.5.2). For an index or select expression the result of its first
  argument is used.
- **Assignment referent.** The name after `assign <target>.` is resolved the same way, as a visible member of
  the result of the target expression, and without a target as any other name of the action. SysML §7.17.9 states what
  the referent is; no clause states its local namespace, so this is a reading.
- **Filtered imports.** The inner import of a filter package is public in both languages. The KerML
  grammar is silent on it; with the default visibility `import A::*[c]` would bring in nothing.
- **Global namespace.** Two root namespaces that both have a public member of one name: the first is
  taken. KerML §8.2.3.5.4 leaves the choice undetermined.

Reading where the specification conflicts with itself: KerML §8.2.3.5.1 resolves the redefined feature
of a redefinition by the basic resolution relative to each general type of the owning type in turn, which
goes on outward from the first general type before it looks at the second one. §7.3.4.5 (informative) states
that a redefined feature is one "that would otherwise be inherited from supertypes of its owning type", one
of which "must contain" it. The resolver therefore looks among the members of all general types first, and
outward from them only when none has the feature: in `attribute :>> elements : Set { ref part :>> elements; }`
(example 15_11) the inner one redefines the `elements` that `Set` has, not the one of the namespace that
contains the first general type. The writer keeps the simple name for a member of a general type. It writes a
path when a feature that no general type has can be read in more than one way, or when the redefining
feature declares, or refers to, the name of the redefined feature itself.

The same clause looks at the general types of the owning type only. The normative model libraries
(KerML Clause 9, SysML Clause 9) contain redefinitions that this rule cannot resolve: of a feature that
a general type already redefined under another name (`redefines source` under `SpaceLink` in
`Occurrences`), and of a feature of the enclosing package (`causes :>> causes` in
`CausationConnections`). The resolver applies the rule first; a name it leaves unresolved is looked
for among the features the general types redefine, then from the namespace that contains the owning
type. The clause admits more than one reading.

The same clause takes the general types of the owned specializations in turn. The resolver does that
for the stated general types; when none resolves the name, it looks among the other general types
(the implied ones of KerML §8.4.2, the conjugated type, the last chaining feature), which have no
order, and takes the feature that no other candidate redefines
(`:>> source` in `CausationConnections` is `Connections::BinaryConnection::source`, which redefines
`Links::BinaryLink::source`).

Known gaps:

- The implied redefinition of a parameter that is neither a result nor an end
  (KerML checkFeatureParameterRedefinition) is not derived, so an unnamed parameter takes no name and
  does not hide the parameter it redefines.
- The first condition of `Type::removeRedefinedFeatures` is applied over every supertype, not only
  over the memberships that are inherited in the end.
- Filter conditions of an import are not evaluated, so a filtered import brings in every member.
- A redefinition inside an element declared with a user-defined keyword is resolved relative to the
  stated general types only; the base type that the semantic metadata implies is not used.
- The direction of a flow feature stays unset when the redefined feature is reached through implied
  specializations only, since `Type::directionOf` follows the specializations the model holds.
- `IImpliedRelationshipProvider` keeps the implied specializations of a type from the first time it
  is asked, which can be while stated specializations of that type are still unresolved.
- An implied specialization is asked of the type itself. One that is returned only for an element that contains the
  type is not found.
- A name that two unrelated general types of the second tier both resolve takes the first.
- A member of a root namespace is found in the global namespace by its declared name only, and the
  first membership of a name hides a later one whatever its visibility. KerML §8.2.3.5.4 resolves by
  `memberName`, which for an owned member is its effective name, so a root member that takes its name
  from a redefinition is not found from another document. `RootNamespaceIndex`, for models read from
  elsewhere, does index by `memberName`.

## Writer: the choice of a name

The writer has no name resolution of its own. `NameResolutionCache` puts the names an element can have, the preferred
one first, to the name resolution described above (`FinishedModel`) at the place of the reference, and writes the
first one that is resolved to the element. In a finished model every other reference has the answer the model holds.

- **Order of the names**: the short name, the name (after a dot the name first), an alias, a path through the owner or
  a namespace that imports it, longer paths, the path from the global namespace (`$::`), a path through a type that inherits
  the element, a path through an alias of the element, the same paths with the names in place of the short names, and last a
  path through any namespace that brings the element or one around it in, or through an alias of one around it. In a path an
  element has the name by which its owner gives it. The specification ranks none of them, so this is a house convention.
- **Names that hold in every reading.** Among these the writer prefers one that is found when the name is read strictly
  as well (`IsReadStrictly`): without a name that two imports share (KerML §8.3.2.4.5) or that a filter covers, without
  the other imports beside an import, without the implied general types for a path to a redefined feature, and without
  the features in whose values the name is (up to two segments; a longer one is not preferred).
- **All names together.** A name can be right by itself and wrong beside the others, as when two names are found only
  through each other. Before the first name is written, all chosen names are resolved together from nothing, as the reader does,
  and each one that is not resolved to its element gets another name of the list. This is repeated until all are right, no
  other name is left, or eight rounds have passed; the writer then writes the names it has. When the element takes its own name
  from a reference, that reference gets a path that does not start with that name first, so that it is found without the
  element: `perform P::run; perform run;`, where the second one performs the first.
- **Members of another text.** A member of another root namespace is written by its declared name only, because the reader
  finds it by no other (see the known gaps above).
- **No readable name.** Some elements have none, such as a member of a private type that nothing inherits. The writer then
  writes the path through the owners. The reader refuses that path, or, when
  an owner in it has no name, can read it as another element.
  Two kinds of text that read without errors can come to this. In the one, two members of a namespace have the same name,
  which `validateNamespaceDistinguishibility` (KerML §8.3.2.4.5) forbids, and a reference means the second one. In the
  other, names need each other (see "Names that need each other" above).
