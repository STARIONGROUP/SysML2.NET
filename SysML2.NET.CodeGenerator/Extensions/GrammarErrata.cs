// ------------------------------------------------------------------------------------------------
// <copyright file="GrammarErrata.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Corrects known defects in the KEBNF grammar carried under <c>Resources/</c>, at generation time.
    /// </summary>
    /// <remarks>
    /// The KEBNF files are OMG source and are never edited, and the generated output is never hand-edited
    /// either — so a defect can only be corrected here, on the way from the one to the other. The files are
    /// mechanically extracted from the specification document, while the pilot implementation's parser is a
    /// separately hand-maintained Xtext grammar; the two drift, and a defect here is a SPECIFICATION defect.
    /// OMG has confirmed this class of finding and routes the fix through the Revision Task Forces
    /// (Systems-Modeling/SysML-v2-Release issue 124).
    /// <para>Two kinds of correction, because the defects differ in kind:</para>
    /// <para><see cref="Entries" /> — a rule whose name does not match the metaclass it builds and which
    /// omits the explicit target the grammar normally writes in that case
    /// (<c>RequirementKind : RequirementConstraintMembership</c>). Without it the rule name resolves to no
    /// metaclass, and the generator falls back to inferring one from the assigned property names, silently
    /// selecting an unrelated class that happens to declare the same property.</para>
    /// <para><see cref="ProductionEntries" /> — a production whose token sequence cannot derive notation the
    /// metamodel and the specification's own normative examples require. Applied to the grammar TEXT before
    /// it is parsed, so the corrected production flows through the normal pipeline and nothing downstream
    /// needs to special-case the rule.</para>
    /// <para>Scope is deliberately narrow, and the bar for both kinds is the same: the generator would
    /// otherwise produce output that is WRONG, not merely different. A production that admits more than one
    /// valid spelling is NOT an erratum — choosing between admissible spellings is the writer's business.
    /// The reference test is whether the pilot's Xtext grammar accepts what we emit: where it does, any
    /// difference is a style choice; where it cannot, the grammar is genuinely deficient.</para>
    /// <para>These corrections are expected to become unnecessary as OMG publishes fixes. On a new KEBNF
    /// release, run the generator and prune whatever <see cref="QueryUnappliedErrata" /> reports — an entry
    /// that no longer matches has been fixed upstream.</para>
    /// </remarks>
    public static class GrammarErrata
    {
        /// <summary>
        /// The targets supplied to rules that omit them, keyed by the exact rule name.
        /// </summary>
        private static readonly GrammarErratum[] Entries =
        [
            new("LiteralReal", "LiteralRational",
                "KerML 8.2.2.24 writes 'LiteralReal = value = RealValue' with no target, but no metaclass named 'LiteralReal' exists — KerML 8.3.4.9 names it 'LiteralRational'. Its sibling literal rules (LiteralBoolean, LiteralString, LiteralInteger, LiteralInfinity) all match a metaclass by name, so only this one is left unresolved.")
        ];

        /// <summary>
        /// The production-text corrections applied to the grammar before it is parsed.
        /// </summary>
        /// <remarks>
        /// An entry belongs here only when the grammar cannot derive the notation at all. A production that
        /// merely admits a spelling we do not emit is NOT an erratum — see the class remarks.
        /// </remarks>
        private static readonly GrammarProductionErratum[] ProductionEntries =
        [
            new("CaseBodyItem",
                "CaseBodyItem : Type =\n      ActionBodyItem",
                "CaseBodyItem : Type =\n      CalculationBodyItem",
                "SysML 8.2.2.22.1 gives CaseBodyItem the alternative 'ActionBodyItem', which reaches no " +
                "ReturnParameterMember, so 'return' cannot be written in a case body. Three independent " +
                "sources say it must be: (1) the pilot implementation's own grammar uses " +
                "'CalculationBodyItem' here (org.omg.sysml.xtext SysML.xtext, rule CaseBodyItem), and " +
                "CalculationBodyItem = ActionBodyItem | ReturnParameterMember; (2) the metamodel permits it " +
                "— constraint validateReturnParameterMembershipOwningType requires the owningType of a " +
                "ReturnParameterMembership to be a Function or Expression, and VerificationCaseUsage " +
                "specializes CaseUsage specializes CalculationUsage specializes Expression; (3) the " +
                "normative example in SysML 7.24.2 writes 'return verdict : VerdictKind = " +
                "evaluateData.verdict;' inside a 'verification def' body. There is no admissible " +
                "alternative spelling: rendering the ReturnParameterMembership through the generic " +
                "parameter path emits 'out verdict', which re-parses as a plain FeatureMembership with " +
                "direction out and so loses the metaclass. CalculationBodyItem is already declared in the " +
                "same file, so the replacement resolves without any further correction."),
            new("OccurrenceUsagePrefix",
                "OccurrenceUsagePrefix : OccurrenceUsage =\n    BasicUsagePrefix",
                "OccurrenceUsagePrefix : OccurrenceUsage =\n    UnextendedUsagePrefix",
                "SysML 8.2.2.9.2 builds OccurrenceUsagePrefix on 'BasicUsagePrefix', which contains no " +
                "'EndUsagePrefix', so 'isEnd' is UNREACHABLE for every occurrence usage — 'end port p1: P;' " +
                "and 'end item a;' cannot be written at all. This is issue #124 item 7, already recorded as " +
                "an accepted divergence in SysML2.NET.CodeGenerator/GRAMMAR.md. Three sources say the " +
                "notation is real: (1) the pilot's own grammar reaches the end prefix here (org.omg.sysml.xtext " +
                "SysML.xtext, OccurrenceUsagePrefix); (2) the corpus writes it — 'end port p1: P;' in the " +
                "Simple Tests ConjugationTest and 'end [1] item a : A' in ConnectionTest; (3) the metamodel " +
                "sets isEnd on exactly those elements. There is no admissible alternative spelling: " +
                "'BasicUsagePrefix' reaches 'RefPrefix', whose 'isConstant ?= constant' then renders the " +
                "pilot's transform-set isConstant as 'constant port p1: P' — which drops isEnd AND asserts a " +
                "constant the source never wrote. 'UnextendedUsagePrefix = EndUsagePrefix | BasicUsagePrefix' " +
                "is declared in the same file and dispatches on isEnd, so a non-end usage keeps the exact " +
                "BasicUsagePrefix behaviour and only an end usage changes."),
            new("MetadataBodyElement",
                "MetadataBodyElement : Membership =",
                "MetadataBodyElement : Relationship =",
                "KerML 8.2.5.12 gives MetadataBodyElement the target Membership and the alternative Import. " +
                "An Import is a Relationship that is no Membership (KerML 8.3.2.4.2), so a builder typed on " +
                "Membership cannot be given the Import the production derives, and the import of a metadata " +
                "body is left out. Relationship is the nearest metaclass the four alternatives share."),
            new("TypeFeaturingPart",
                "( ',' ownedTypeFeaturing += OwnedTypeFeaturing )*",
                "( ',' ownedRelationship += OwnedTypeFeaturing )*",
                "KerML 8.2.4.3.1 gives the first featuring type of TypeFeaturingPart to ownedRelationship and " +
                "each later one to ownedTypeFeaturing. Feature::ownedTypeFeaturing is derived and subsets " +
                "ownedRelationship (KerML 8.3.3.3.4), so it cannot be given an element: the later type " +
                "featurings get no owner, and a writer that walks the derived property writes the first one again."),
            new("FeatureInverting",
                "    | ownedRelatedElement += OwnedFeatureChain\n      { ownedRelatedElement += invertingFeature }",
                "    | invertingFeature = OwnedFeatureChain\n      { ownedRelatedElement += invertingFeature }",
                "KerML 8.2.4.3.6 gives the feature chain after 'of' to ownedRelatedElement and then adds " +
                "invertingFeature, which the alternative has not given a value, to ownedRelatedElement. " +
                "FeatureInverting::invertingFeature is [1..1] (KerML 8.3.3.3.6); the alternative for " +
                "featureInverted in the same production and OwnedFeatureInverting both assign the chain to the property first."),
            new("DefinitionElement",
                "    | InterfaceDefinition\n    | PortDefinition",
                "    | InterfaceDefinition\n    | AllocationDefinition\n    | PortDefinition",
                "SysML 8.2.2.5.2 declares 'AllocationDefinition = OccurrenceDefinitionPrefix 'allocation' " +
                "'def' Definition' but no production references it: DefinitionElement lists " +
                "ConnectionDefinition, FlowDefinition, InterfaceDefinition and PortDefinition, and omits " +
                "AllocationDefinition, so there is no path to it from RootNamespace. OMG has CONFIRMED this " +
                "as a specification error — Systems-Modeling/SysML-v2-Release issue 124 item 1, answered " +
                "2026-07-29: 'I can confirm that all your items are specification errors, except for item " +
                "5'; the correction is routed to a Revision Task Force, so it is not expected in the KEBNF " +
                "for some time. The issue's own suggested fix is the one applied here. The pilot " +
                "implementation already wires it exactly this way (org.omg.sysml.xtext SysML.xtext, rule " +
                "DefinitionElement, AllocationDefinition listed directly after InterfaceDefinition), which " +
                "is why the alternative is inserted at that position. There is no admissible alternative " +
                "spelling: AllocationDefinition specializes ConnectionDefinition, so without the " +
                "alternative the generator emits no dispatch arm and an AllocationDefinition renders " +
                "through the ConnectionDefinition arm as 'connection def'. That re-parses to a DIFFERENT " +
                "metaclass — AllocationUsage::allocationDefinition (which redefines " +
                "ConnectionUsage::connectionDefinition) derives to empty, and the library grounding shifts " +
                "from Allocations::Allocation to Connections::Connection. No OCL constraint flags the " +
                "downgrade, so nothing but the validation corpus catches it.")
        ];

        /// <summary>
        /// The production-text corrections applied only when the grammar is loaded to generate a reader.
        /// </summary>
        /// <remarks>
        /// An entry belongs here when the grammar cannot derive notation that the specification states or
        /// that its normative model libraries write: a writer is free to avoid such notation, a reader has to accept it.
        /// An entry may also restate a production that derives one text in many ways as one that derives
        /// the same texts in one way, which its justification then says.
        /// </remarks>
        private static readonly GrammarProductionErratum[] ReaderProductionEntries =
        [
            new("Invariant",
                "    'inv' ( 'true' | isNegated ?= 'false' )?\n    FeatureDeclaration ValuePart?",
                "    'inv' ( 'true' | isNegated ?= 'false' )?\n    FeatureDeclaration? ValuePart?",
                "KerML 8.2.5.7.4 makes the FeatureDeclaration of an Invariant mandatory, so an invariant without a " +
                "name or specialization cannot be derived. The normative Kernel Semantic Library (KerML Clause 9) " +
                "declares its invariants that way throughout, as in 'inv { flattenedSize == size(elements) }' of " +
                "Collections. The sibling production Feature (KerML 8.2.4.3.1) writes 'FeatureDeclaration?' after its keyword."),
            new("ExpressionBody",
                "CalculationBody : Type =\n      ';' | '{' CalculationBodyPart '}'",
                "CalculationBody : Type =\n      ';' | '{' CalculationBodyPart '}'\n\nExpressionBody : Expression =\n      '{' CalculationBodyPart '}'",
                "The SysML grammar states no ExpressionBody and so falls back on KerML 8.2.5.8.3, whose body " +
                "holds KerML feature declarations that SysML does not have. The normative Systems Model Library " +
                "(SysML Clause 9) writes SysML usages in the body of a body expression, as in " +
                "'studyAlternatives->selectOne {in ref a { ... } ... }' of TradeStudies. The body of a SysML " +
                "calculation (SysML 8.2.2.19) is the production with the same structure; the specification names " +
                "no production for this body, so the clause admits more than one reading."),
            new("SatisfyRequirementUsage",
                "OccurrenceUsagePrefix 'assert' ( isNegated ?= 'not' ) 'satisfy'",
                "OccurrenceUsagePrefix 'assert'? ( isNegated ?= 'not' )? 'satisfy'",
                "SysML 8.2.2.21.2 requires both 'assert' and 'not' before 'satisfy'. SysML 7.21.4 declares a " +
                "satisfy requirement usage with 'satisfy requirement braking : BrakingRequirement by vehicle1', " +
                "'satisfy vehicleMaximumMass by vehicle1;' and, negated, 'not satisfy vehicleMaximumMass by vehicle2;'. " +
                "Systems-Modeling/SysML-v2-Release issue 124 item 9."),
            new("DefaultReferenceUsage",
                "DefaultReferenceUsage : ReferenceUsage =\n    RefPrefix Usage",
                "DefaultReferenceUsage : ReferenceUsage =\n    ( isEnd ?= 'end' | RefPrefix ) Usage",
                "SysML 8.2.2.6.3 gives DefaultReferenceUsage no 'end' prefix, so an end feature needs a kind keyword. " +
                "SysML 7.13.2 states that 'the kind keyword may be omitted from an end declaration unless it has an " +
                "owned cross feature', the end feature then being a reference usage, and the Systems Model Library " +
                "writes 'end source: Anything :>> BinaryLinkObject::source;' in Connections. " +
                "Systems-Modeling/SysML-v2-Release issue 124 item 7."),
            new("FlowEndSubsetting",
                "      referencedFeature = [QualifiedName]\n    | referencedFeature = FeatureChainPrefix",
                "      referencedFeature = [QualifiedName] '.'\n    | referencedFeature = FeatureChainPrefix",
                "SysML 8.2.2.16 writes no '.' between the feature a flow end references and the flow feature " +
                "that follows it, so 'fuelTank.fuelOut' cannot be derived as a FlowEnd. SysML 7.16.2 declares " +
                "'flow fuelFlow : FuelFlow of flowingFuel : Fuel from fuelTank.fuelOut to engine.fuelIn;', and " +
                "the KerML production FlowEnd (KerML 8.2.5.9.2) writes the '.' after the reference subsetting."),
            new("ForVariableDeclarationMember",
                "ForVariableDeclarationMember : FeatureMembership =\n    ownedRelatedElement += UsageDeclaration",
                "ForVariableDeclarationMember : FeatureMembership =\n    ownedRelatedElement += ForVariableDeclaration",
                "SysML 8.2.2.17.7 lets ForVariableDeclarationMember own a UsageDeclaration, a production of the " +
                "metaclass Usage, and leaves the production ForVariableDeclaration : ReferenceUsage, declared " +
                "directly below it, unused. ForLoopActionUsage::loopVariable is a ReferenceUsage in the abstract syntax (SysML 8.3.17, ForLoopActionUsage)."),
            new("EntryTransitionMember",
                "    | 'then' ownedRelatedElement += TargetSuccession\n    ) ';'",
                "    | ownedRelatedElement += TargetSuccession\n    ) ';'",
                "SysML 8.2.2.18.1 writes 'then' before TargetSuccession, which SysML 8.2.2.17.8 starts with a " +
                "source end that takes no input followed by its own 'then', so only 'then then S1;' is derived. " +
                "Systems-Modeling/SysML-v2-Release issue 124 item 8."),
            new("LibraryPackage",
                "    ( isStandard ?= 'standard' ) 'library'",
                "    ( isStandard ?= 'standard' )? 'library'",
                "KerML 8.2.5.13 and SysML 8.2.2.5.1 require 'standard' before 'library', so a LibraryPackage whose " +
                "isStandard is false cannot be derived. KerML 8.3.4.13.3 reserves isStandard = true for the " +
                "standard model libraries, which leaves 'library package' as the notation of every other one."),
            new("SendNode",
                "    OccurrenceUsagePrefix ActionUsageDeclaration? 'send'",
                "    OccurrenceUsagePrefix ( ActionNodeUsageDeclaration | ActionUsageDeclaration )? 'send'",
                "SysML 8.2.2.17.4 declares a SendNode with ActionUsageDeclaration, which has no 'action' keyword, " +
                "so 'action sendReading send getReading.reading via monitor to destination;' of SysML 7.17.7 cannot " +
                "be derived. The sibling production SendNodeDeclaration writes ActionNodeUsageDeclaration, which is " +
                "added here beside the declaration the production states."),
            new("EnumeratedValue",
                "EnumeratedValue : EnumerationUsage =\n    'enum'? Usage",
                "EnumeratedValue : EnumerationUsage =\n    UsageExtensionKeyword* 'enum'? Usage",
                "SysML 8.2.2.8 gives EnumeratedValue no place for prefix metadata. SysML 7.27.4 states that a " +
                "user-defined keyword 'can be used in package, dependency, definition and usage declarations', " +
                "placed immediately before the language-defined keyword. " +
                "Systems-Modeling/SysML-v2-Release issue 124 item 11."),
            new("TypeResultMember",
                "TypeResultMember : ResultParameterMembership =",
                "TypeResultMember : ReturnParameterMembership =",
                "KerML 8.2.5.8.1 targets TypeResultMember at 'ResultParameterMembership', which the abstract syntax " +
                "does not define. KerML 8.3.4.7.3 relates an Expression to its result parameter by a ReturnParameterMembership."),
            new("FeatureSpecializationPart",
                "      FeatureSpecialization+ MultiplicityPart? FeatureSpecialization*\n    | MultiplicityPart FeatureSpecialization*",
                "      FeatureSpecialization+ ( MultiplicityPart FeatureSpecialization* )?\n    | MultiplicityPart FeatureSpecialization*",
                "Not a defect: KerML 8.2.4.3.1 and SysML 8.2.2.6.5 derive n specializations without a multiplicity " +
                "in n ways, by dividing them over the two repetitions, all with the same result. The restated " +
                "production derives the same texts in one way, so that a reader does not try every division."),
            new("OwnedSubclassification",
                "superClassifier = [QualifiedName]",
                "superclassifier = [QualifiedName]",
                "SysML 8.2.2.6.5 assigns 'superClassifier', a property the abstract syntax does not define. " +
                "KerML 8.3.3.2.3 names the property of a Subclassification 'superclassifier'."),
            new("OwnedReferenceSubsetting",
                "{ ownedRelatedElement += referenceFeature }",
                "{ ownedRelatedElement += referencedFeature }",
                "SysML 8.2.2.6.5 refers to 'referenceFeature', a property the abstract syntax does not define. " +
                "The production assigns 'referencedFeature', which KerML 8.3.3.3.9 defines for a ReferenceSubsetting."),
            new("OwnedExpressionMember",
                "ownedFeatureMember = OwnedExpression",
                "ownedMemberFeature = OwnedExpression",
                "KerML 8.2.5.8.1 assigns 'ownedFeatureMember', a property the abstract syntax does not define. " +
                "KerML 8.3.3.1.6 names the property of a FeatureMembership 'ownedMemberFeature'."),
            new("InitialNodeMember",
                "InitialNodeMember : FeatureMembership =\n    MemberPrefix 'first' memberFeature = [QualifiedName]",
                "InitialNodeMember : Membership =\n    MemberPrefix 'first' memberElement = [QualifiedName]",
                "SysML 8.2.2.17.1 gives a FeatureMembership the property 'memberFeature', which the abstract syntax does " +
                "not define, for a feature that the membership does not own. KerML 8.3.3.1.6 derives the member of a " +
                "FeatureMembership from the feature it owns, so only a Membership (KerML 8.3.2.4.3) can refer to the " +
                "feature. The clause admits more than one reading."),
            new("AnnotatingElement",
                "    | MetadataFeature\n\n// Clause 8.2.2.4.2 Comments and Documentation",
                "    | MetadataUsage\n\n// Clause 8.2.2.4.2 Comments and Documentation",
                "SysML 8.2.2.4.1 lists 'MetadataFeature', which the SysML grammar does not define, so that the " +
                "production MetadataUsage of 8.2.2.27 is unreachable. SysML 7.27.2 declares a metadata usage " +
                "with the keyword 'metadata' or the symbol '@'.")
        ];

        /// <summary>
        /// The corrections that have matched at least one rule during this generator run.
        /// </summary>
        private static readonly HashSet<string> AppliedRuleNames = [];

        /// <summary>
        /// The reader corrections that have matched at least one rule during this generator run.
        /// </summary>
        private static readonly HashSet<string> AppliedReaderRuleNames = [];

        /// <summary>
        /// Supplies the target metaclass for a rule when the grammar omits one and an erratum covers it.
        /// </summary>
        /// <param name="ruleName">The rule name read from the grammar.</param>
        /// <param name="targetElementName">The target the grammar declares, which may be null.</param>
        /// <returns>
        /// The corrected target, or <paramref name="targetElementName" /> unchanged when nothing applies.
        /// </returns>
        /// <remarks>
        /// A target the grammar states itself always wins: an erratum only fills a gap, so a rule that OMG
        /// later annotates upstream stops being corrected here and surfaces via
        /// <see cref="QueryUnappliedErrata" />.
        /// </remarks>
        public static string ApplyTarget(string ruleName, string targetElementName)
        {
            if (!string.IsNullOrWhiteSpace(targetElementName) || string.IsNullOrWhiteSpace(ruleName))
            {
                return targetElementName;
            }

            var erratum = Entries.SingleOrDefault(entry => string.Equals(entry.RuleName, ruleName, StringComparison.Ordinal));

            if (erratum == null)
            {
                return targetElementName;
            }

            AppliedRuleNames.Add(erratum.RuleName);

            return erratum.TargetElementName;
        }

        /// <summary>
        /// Applies every known production correction to the raw text of a KEBNF file.
        /// </summary>
        /// <param name="kebnfSource">The grammar text as read from disk.</param>
        /// <returns>
        /// The corrected grammar text, or <paramref name="kebnfSource" /> unchanged when nothing applies.
        /// </returns>
        /// <remarks>
        /// Correcting the text rather than the parsed rule keeps the correction in the grammar's own
        /// language: the entry reads as the production OMG should have written, and every consumer parses
        /// it exactly as it parses the rest of the file. Each <c>Original</c> is matched verbatim, so a
        /// correction cannot partially match, and re-applying it to already-corrected text is a no-op.
        /// Both KEBNF files are passed through this, so an entry only fires against the file that carries
        /// its production.
        /// <para>Line endings are normalised to <c>\n</c> FIRST, and every <c>Original</c> / <c>Replacement</c>
        /// is written with <c>\n</c>. A multi-line correction is otherwise silently inert on whichever
        /// platform disagrees with the checked-out line endings: the entries used to carry <c>\r\n</c>, which
        /// matched on Windows (<c>core.autocrlf=true</c> yields a CRLF working tree) and matched NOTHING on
        /// Linux CI, so the same commit generated different builders on the two platforms and the mismatch
        /// surfaced only as a downstream test failure. Normalising also makes the text handed to the parser
        /// byte-identical across platforms, so the whole generation pipeline is deterministic.</para>
        /// </remarks>
        public static string ApplyProductions(string kebnfSource)
        {
            if (string.IsNullOrWhiteSpace(kebnfSource))
            {
                return kebnfSource;
            }

            return Apply(ProductionEntries, AppliedRuleNames, NormaliseLineEndings(kebnfSource));
        }

        /// <summary>
        /// Applies every known production correction, and the corrections a reader needs on top of
        /// them, to the raw text of a KEBNF file.
        /// </summary>
        /// <param name="kebnfSource">The grammar text as read from disk.</param>
        /// <returns>
        /// The corrected grammar text, or <paramref name="kebnfSource" /> unchanged when nothing applies.
        /// </returns>
        public static string ApplyReaderProductions(string kebnfSource)
        {
            if (string.IsNullOrWhiteSpace(kebnfSource))
            {
                return kebnfSource;
            }

            return Apply(ReaderProductionEntries, AppliedReaderRuleNames, ApplyProductions(kebnfSource));
        }

        /// <summary>
        /// Returns the reader corrections that matched nothing during this generator run.
        /// </summary>
        /// <returns>The stale entries, which should be pruned.</returns>
        public static IReadOnlyList<(string RuleName, string Justification)> QueryUnappliedReaderErrata()
        {
            return
            [
                ..ReaderProductionEntries
                    .Where(erratum => !AppliedReaderRuleNames.Contains(erratum.RuleName))
                    .Select(erratum => (erratum.RuleName, erratum.Justification))
            ];
        }

        /// <summary>
        /// Applies production corrections to grammar text whose line endings are <c>\n</c>.
        /// </summary>
        /// <param name="entries">The corrections.</param>
        /// <param name="appliedRuleNames">The set that records which corrections matched.</param>
        /// <param name="normalisedSource">The grammar text.</param>
        /// <returns>The corrected grammar text.</returns>
        private static string Apply(GrammarProductionErratum[] entries, HashSet<string> appliedRuleNames, string normalisedSource)
        {
            return entries
                .Where(erratum => normalisedSource.Contains(erratum.Original, StringComparison.Ordinal))
                .Aggregate(normalisedSource, (corrected, erratum) =>
                {
                    appliedRuleNames.Add(erratum.RuleName);

                    return corrected.Replace(erratum.Original, erratum.Replacement);
                });
        }

        /// <summary>
        /// Normalises CRLF and lone CR line endings to <c>\n</c> so a multi-line correction matches
        /// regardless of how the grammar file was checked out.
        /// </summary>
        /// <param name="source">The grammar text as read from disk.</param>
        /// <returns>The text with every line ending expressed as <c>\n</c>.</returns>
        private static string NormaliseLineEndings(string source)
        {
            return source.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        /// <summary>
        /// Returns the corrections that matched nothing during this generator run.
        /// </summary>
        /// <returns>The stale entries, which should be pruned.</returns>
        /// <remarks>
        /// Only meaningful once every grammar file has been loaded and every rule read. A stale entry means
        /// the grammar no longer carries the defect — either OMG corrected it, or the rule was renamed or
        /// removed.
        /// </remarks>
        public static IReadOnlyList<(string RuleName, string Justification)> QueryUnappliedErrata()
        {
            return
            [
                ..Entries
                    .Where(erratum => !AppliedRuleNames.Contains(erratum.RuleName))
                    .Select(erratum => (erratum.RuleName, erratum.Justification)),
                ..ProductionEntries
                    .Where(erratum => !AppliedRuleNames.Contains(erratum.RuleName))
                    .Select(erratum => (erratum.RuleName, erratum.Justification))
            ];
        }
    }
}
