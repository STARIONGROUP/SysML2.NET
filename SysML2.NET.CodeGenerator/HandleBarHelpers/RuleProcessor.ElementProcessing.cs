// ------------------------------------------------------------------------------------------------
// <copyright file="RuleProcessor.ElementProcessing.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.HandleBarHelpers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using HandlebarsDotNet;

    using SysML2.NET.CodeGenerator.Extensions;
    using SysML2.NET.CodeGenerator.Grammar.Model;

    using uml4net.Extensions;
    using uml4net.StructuredClassifiers;

    /// <summary>
    /// Element-level processing methods for the rule processor
    /// </summary>
    internal sealed partial class RuleProcessor
    {
        /// <summary>
        /// Processes a <see cref="RuleElement" />
        /// </summary>
        /// <param name="writer">The <see cref="EncodedTextWriter" /> used to write into output content</param>
        /// <param name="umlClass">The related <see cref="IClass" /></param>
        /// <param name="textualRuleElement">The <see cref="RuleElement" /> to process</param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" /></param>
        /// <param name="isPartOfMultipleAlternative">Whether the element is part of a multiple alternative</param>
        /// <exception cref="ArgumentException">If the type of the <see cref="RuleElement" /> is not supported</exception>
        internal void ProcessRuleElement(EncodedTextWriter writer, IClass umlClass, RuleElement textualRuleElement, RuleGenerationContext ruleGenerationContext, bool isPartOfMultipleAlternative = false)
        {
            switch (textualRuleElement)
            {
                case TerminalElement terminalElement:
                    TerminalWriter.WriteTerminalAppend(writer, terminalElement.Value);
                    break;
                case NonTerminalElement nonTerminalElement:
                    if (ruleGenerationContext.CallerRule is NonTerminalElement { Container: AssignmentElement assignmentElementContainer })
                    {
                        var textualBuilderClass = ruleGenerationContext.NamedElementToGenerate as IClass;
                        var assignedProperty = textualBuilderClass.QueryAllProperties().SingleOrDefault(x => x.Name == assignmentElementContainer.Property);
                        ruleGenerationContext.CurrentVariableName = assignedProperty == null ? "poco" : $"poco.{assignedProperty.QueryPropertyNameBasedOnUmlProperties()}";
                    }
                    else
                    {
                        ruleGenerationContext.CurrentVariableName = "poco";
                    }

                    this.ProcessNonTerminalElement(writer, umlClass, nonTerminalElement, ruleGenerationContext, isPartOfMultipleAlternative);

                    break;
                case GroupElement groupElement:
                    ruleGenerationContext.CallerRule = groupElement;

                    if (groupElement.IsCollection && groupElement.Alternatives.Count == 1)
                    {
                        var assignmentRule = groupElement.Alternatives.SelectMany(x => x.Elements).FirstOrDefault(x => x is AssignmentElement { Value: NonTerminalElement } || x is AssignmentElement { Value: ValueLiteralElement });

                        if (assignmentRule is AssignmentElement assignmentElement)
                        {
                            var cursorToUse = ruleGenerationContext.DefinedCursors.Single(x => x.ApplicableRuleElements.Contains(assignmentElement));

                            var groupTypeGuard = "";

                            if (assignmentElement.Value is NonTerminalElement valueNonTerminal)
                            {
                                var referencedRule = ruleGenerationContext.FindRule(valueNonTerminal.Name);
                                var typeTarget = referencedRule != null ? referencedRule.EffectiveTarget : null;

                                if (typeTarget != null)
                                {
                                    var targetClass = RuleQueryUtilities.FindClass(umlClass.Cache, typeTarget);

                                    if (targetClass != null)
                                    {
                                        var contentGuard = this.ResolveContentTypeGuard(cursorToUse.CursorVariableName, referencedRule, assignmentElement.Property, umlClass, ruleGenerationContext);

                                        if (!string.IsNullOrWhiteSpace(contentGuard))
                                        {
                                            groupTypeGuard = $"__FULL_GUARD__{contentGuard}";
                                        }
                                        else
                                        {
                                            groupTypeGuard = $" && {cursorToUse.CursorVariableName}.Current is {targetClass.QueryFullyQualifiedTypeName()}{ResolveResultMemberExclusion(cursorToUse, targetClass, umlClass)}{ResolveSiblingAlternativeExclusion(cursorToUse, assignmentElement, referencedRule, targetClass, umlClass, ruleGenerationContext)}";
                                        }
                                    }
                                }
                            }

                            // A `( X )+ X` shape must leave one element for the mandatory tail.
                            var reservationGuard = ResolveTrailingConsumptionReservation(cursorToUse, umlClass, ruleGenerationContext);

                            if (groupTypeGuard.StartsWith("__FULL_GUARD__"))
                            {
                                var fullGuard = groupTypeGuard.Substring("__FULL_GUARD__".Length);
                                writer.WriteSafeString($"{Environment.NewLine}while({fullGuard}{reservationGuard}){Environment.NewLine}");
                            }
                            else
                            {
                                writer.WriteSafeString($"{Environment.NewLine}while({cursorToUse.CursorVariableName}.Current != null{groupTypeGuard}{reservationGuard}){Environment.NewLine}");
                            }
                        }

                        writer.WriteSafeString($"{{{Environment.NewLine}");
                        this.ProcessAlternatives(writer, umlClass, groupElement.Alternatives, ruleGenerationContext);

                        if (assignmentRule is AssignmentElement assignmentElementForMove && !(assignmentElementForMove.Value is ValueLiteralElement reference && reference.QueryIsQualifiedName()))
                        {
                            var cursorToUse = ruleGenerationContext.DefinedCursors.Single(x => x.ApplicableRuleElements.Contains(assignmentElementForMove));
                            writer.WriteSafeString($"{cursorToUse.CursorVariableName}.Move();{Environment.NewLine}");
                        }

                        writer.WriteSafeString($"{Environment.NewLine}}}");
                    }
                    else if (groupElement.IsCollection)
                    {
                        var groupAssignments = groupElement.Alternatives
                            .SelectMany(alternative => alternative.Elements)
                            .OfType<AssignmentElement>()
                            .Where(assignment => assignment.Operator == "+=")
                            .ToList();

                        var groupNonTerminals = groupAssignments
                            .Select(assignment => assignment.Value)
                            .OfType<NonTerminalElement>()
                            .ToList();

                        // A bare non-terminal alternative is a per-item dispatcher that advances the cursor itself, so
                        // it becomes the loop's fall-through arm.
                        var groupDispatcherNonTerminals = groupElement.Alternatives
                            .SelectMany(alternative => alternative.Elements)
                            .OfType<NonTerminalElement>()
                            .Where(nonTerminal => nonTerminal.Container is not AssignmentElement)
                            .ToList();

                        if (groupAssignments.Count > 0 && groupNonTerminals.Count == groupAssignments.Count)
                        {
                            var groupPropertyName = groupAssignments[0].Property;
                            var groupTargetProperty = umlClass.QueryAllProperties().SingleOrDefault(x => string.Equals(x.Name, groupPropertyName, StringComparison.OrdinalIgnoreCase));

                            if (groupTargetProperty != null)
                            {
                                var groupCursorVarName = $"{groupTargetProperty.Name.LowerCaseFirstLetter()}Cursor";
                                var existingGroupCursor = ruleGenerationContext.DefinedCursors.FirstOrDefault(x => x.IsCursorValidForProperty(groupTargetProperty));

                                if (existingGroupCursor == null)
                                {
                                    var groupPropertyAccessName = groupTargetProperty.QueryPropertyNameBasedOnUmlProperties();
                                    writer.WriteSafeString($"var {groupCursorVarName} = writerContext.CursorCache.GetOrCreateCursor(poco.Id, \"{groupTargetProperty.Name}\", poco.{groupPropertyAccessName});{Environment.NewLine}");
                                    var groupCursorDef = new CursorDefinition { DefinedForProperty = groupTargetProperty };

                                    foreach (var groupAssignment in groupAssignments)
                                    {
                                        groupCursorDef.ApplicableRuleElements.Add(groupAssignment);
                                    }

                                    ruleGenerationContext.DefinedCursors.Add(groupCursorDef);
                                }
                                else
                                {
                                    groupCursorVarName = existingGroupCursor.CursorVariableName;
                                }

                                var groupOrderedElements = RuleQueryUtilities.OrderElementsByInheritance(groupNonTerminals, umlClass.Cache, ruleGenerationContext);

                                // Exclude the next sibling's target type, or the group swallows the element it consumes.
                                var groupWhileCondition = this.ResolveCollectionWhileTypeCondition(groupCursorVarName, umlClass, null, groupPropertyName, ruleGenerationContext);

                                if (string.IsNullOrWhiteSpace(groupWhileCondition))
                                {
                                    groupWhileCondition = $"{groupCursorVarName}.Current != null";
                                }

                                writer.WriteSafeString($"while ({groupWhileCondition}){Environment.NewLine}");
                                writer.WriteSafeString($"{{{Environment.NewLine}");

                                var groupPositionVariableName = EmitLoopProgressCapture(writer, groupCursorVarName, ruleGenerationContext);

                                writer.WriteSafeString($"switch ({groupCursorVarName}.Current){Environment.NewLine}");
                                writer.WriteSafeString($"{{{Environment.NewLine}");

                                foreach (var groupOrderedElement in groupOrderedElements)
                                {
                                    var groupCaseVarName = groupOrderedElement.UmlClass.Name.LowerCaseFirstLetter();
                                    writer.WriteSafeString($"case {groupOrderedElement.UmlClass.QueryFullyQualifiedTypeName()} {groupCaseVarName}:{Environment.NewLine}");

                                    var previousVariableName = ruleGenerationContext.CurrentVariableName;
                                    var previousCaller = ruleGenerationContext.CallerRule;
                                    ruleGenerationContext.CurrentVariableName = groupCaseVarName;
                                    ruleGenerationContext.CallerRule = groupOrderedElement.RuleElement;
                                    this.ProcessNonTerminalElement(writer, groupOrderedElement.UmlClass, groupOrderedElement.RuleElement, ruleGenerationContext);
                                    ruleGenerationContext.CurrentVariableName = previousVariableName;
                                    ruleGenerationContext.CallerRule = previousCaller;

                                    // The case body built the element itself, so this `+=` consumption owns the
                                    // cursor advance (Golden Rule) — the fall-through arm below must NOT repeat it.
                                    writer.WriteSafeString($"{Environment.NewLine}{groupCursorVarName}.Move();{Environment.NewLine}break;{Environment.NewLine}");
                                }

                                writer.WriteSafeString($"default:{Environment.NewLine}");
                                if (!EmitCollectionGroupFallThrough(writer, umlClass, groupDispatcherNonTerminals, groupCursorVarName, ruleGenerationContext))
                                {
                                    writer.WriteSafeString($"break;{Environment.NewLine}");
                                }

                                writer.WriteSafeString($"}}{Environment.NewLine}");
                                EmitLoopProgressAssertion(writer, groupCursorVarName, groupPositionVariableName, groupElement.TextualNotationRule?.RuleName ?? groupPropertyName);
                                writer.WriteSafeString($"}}{Environment.NewLine}");
                            }
                            else
                            {
                                var handCodedRuleName = groupElement.TextualNotationRule?.RuleName ?? "Unknown";
                                EmitHandCodedFallback(writer, handCodedRuleName, ruleGenerationContext);
                            }
                        }
                        else
                        {
                            var handCodedRuleName = groupElement.TextualNotationRule?.RuleName ?? "Unknown";
                            EmitHandCodedFallback(writer, handCodedRuleName, ruleGenerationContext);
                        }
                    }
                    else
                    {
                        this.ProcessAlternatives(writer, umlClass, groupElement.Alternatives, ruleGenerationContext);
                    }

                    if (!groupElement.IsOptional && !ruleGenerationContext.IsNextElementNewLineTerminal() && !ruleGenerationContext.IsLastElement())
                    {
                        writer.WriteSafeString($"{Environment.NewLine}stringBuilder.Append(' ');");
                    }

                    break;
                case AssignmentElement assignmentElement:
                    this.ProcessAssignmentElement(writer, umlClass, ruleGenerationContext, assignmentElement, isPartOfMultipleAlternative);
                    break;
                case NonParsingAssignmentElement nonParsingAssignmentElement:
                    writer.WriteSafeString($"// NonParsing Assignment Element : {nonParsingAssignmentElement.PropertyName} {nonParsingAssignmentElement.Operator} {nonParsingAssignmentElement.Value} => Does not have to be process");
                    break;
                case ValueLiteralElement valueLiteralElement:
                    if (valueLiteralElement.QueryIsQualifiedName())
                    {
                        writer.WriteSafeString($"SharedTextualNotationBuilder.AppendQualifiedName(stringBuilder,{ruleGenerationContext.CurrentVariableName}, writerContext, poco);{Environment.NewLine}");

                        if (!ruleGenerationContext.IsNextElementNewLineTerminal())
                        {
                            writer.WriteSafeString("stringBuilder.Append(' ');");
                        }
                    }
                    else
                    {
                        var handCodedRuleName = textualRuleElement.TextualNotationRule?.RuleName ?? "Unknown";
                        EmitHandCodedFallback(writer, handCodedRuleName, ruleGenerationContext);
                    }

                    break;
                default:
                    throw new ArgumentException("Unknown element type");
            }

            writer.WriteSafeString(Environment.NewLine);
        }

        /// <summary>
        /// Builds the extra <c>while</c> clause reserving one element for a MANDATORY trailing consumption
        /// after a repeated group (the <c>( prop += X )+ prop += X</c> shape, e.g.
        /// <c>FeatureChainPrefix</c>) — without it the greedy loop exhausts the cursor and the tail
        /// duplicates its terminals. Empty when the successor is not a same-cursor <c>+=</c> assignment.
        /// </summary>
        /// <param name="cursorDefinition">The cursor the group consumes from.</param>
        /// <param name="umlClass">The class hosting the current rule (provides the UML cache).</param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" />.</param>
        /// <returns>The additional guard clause, or an empty string.</returns>
        private static string ResolveTrailingConsumptionReservation(CursorDefinition cursorDefinition, IClass umlClass, RuleGenerationContext ruleGenerationContext)
        {
            var siblings = ruleGenerationContext.CurrentSiblingElements;

            if (siblings == null || ruleGenerationContext.CurrentElementIndex + 1 >= siblings.Count)
            {
                return string.Empty;
            }

            if (siblings[ruleGenerationContext.CurrentElementIndex + 1] is not AssignmentElement { Operator: "+=", IsOptional: false, IsCollection: false } trailingAssignment
                || !cursorDefinition.IsCursorValidForProperty(cursorDefinition.DefinedForProperty)
                || !string.Equals(trailingAssignment.Property, cursorDefinition.DefinedForProperty.Name, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            var trailingTypeName = ResolveAssignmentTargetTypeName(trailingAssignment, umlClass, ruleGenerationContext);

            return trailingTypeName == null
                ? string.Empty
                : $" && {cursorDefinition.CursorVariableName}.GetNext(1) is {trailingTypeName}";
        }

        /// <summary>
        /// Builds the extra <c>while</c> clause keeping a repeated <c>+=</c> member from consuming a
        /// <c>ReturnParameterMembership</c>.
        /// </summary>
        /// <param name="cursorDefinition">The cursor the repeated group consumes from.</param>
        /// <param name="itemTargetClass">The class the repetition's own type guard tests for.</param>
        /// <param name="umlClass">The class hosting the current rule (provides the UML cache).</param>
        /// <returns>The additional guard clause, or an empty string when the repetition cannot match one.</returns>
        /// <remarks>
        /// The grammar never repeats a result member — it always gives one its own slot in the enclosing rule
        /// — so a repetition sharing that cursor swallows it whenever the repetition's guard type is one of
        /// its supertypes. Gated on subtype overlap, which leaves repetitions it cannot affect untouched.
        /// </remarks>
        private static string ResolveResultMemberExclusion(CursorDefinition cursorDefinition, IClass itemTargetClass, IClass umlClass)
        {
            var resultMemberClass = NotationInvariants.QueryMetaclass(NotationInvariants.ResultMemberMetaclass, umlClass);

            if (resultMemberClass == null || itemTargetClass == null)
            {
                return string.Empty;
            }

            var repetitionAdmitsResultMember = string.Equals(resultMemberClass.Name, itemTargetClass.Name, StringComparison.Ordinal)
                                               || resultMemberClass.QueryAllGeneralClassifiers().Any(general => string.Equals(general.Name, itemTargetClass.Name, StringComparison.Ordinal));

            return repetitionAdmitsResultMember
                ? $" && {cursorDefinition.CursorVariableName}.Current is not {resultMemberClass.QueryFullyQualifiedTypeName()}"
                : string.Empty;
        }

        /// <summary>
        /// Builds the extra <c>while</c> clauses keeping a repeated <c>+=</c> member from consuming an element of a
        /// subclass that a sibling alternative of a repeated dispatcher writes.
        /// </summary>
        /// <param name="cursorDefinition">The cursor the repeated group consumes from.</param>
        /// <param name="repeatedAssignment">The assignment the group repeats.</param>
        /// <param name="itemRule">The rule of the repeated member.</param>
        /// <param name="itemTargetClass">The class the repetition's own type guard tests for.</param>
        /// <param name="umlClass">The class hosting the current rule (provides the UML cache).</param>
        /// <param name="ruleGenerationContext">The context that holds every rule of the grammar.</param>
        /// <returns>The additional guard clauses, or an empty string when no sibling alternative writes a subclass.</returns>
        /// <remarks>
        /// Only a dispatcher that some rule repeats is considered: its next iteration consumes what the repetition
        /// leaves. A dispatcher that is also used once elsewhere would leave such an element unwritten there.
        /// </remarks>
        private static string ResolveSiblingAlternativeExclusion(CursorDefinition cursorDefinition, AssignmentElement repeatedAssignment, TextualNotationRule itemRule, IClass itemTargetClass, IClass umlClass, RuleGenerationContext ruleGenerationContext)
        {
            var hostRule = repeatedAssignment.TextualNotationRule;

            if (hostRule == null)
            {
                return string.Empty;
            }

            var resultMemberClass = NotationInvariants.QueryMetaclass(NotationInvariants.ResultMemberMetaclass, umlClass);
            var producedTargets = QueryProducedTargets(itemRule, ruleGenerationContext);

            var repeatedRuleNames = ruleGenerationContext.AllRules
                .SelectMany(rule => rule.Alternatives)
                .SelectMany(alternative => QueryDelegatedNonTerminals(alternative.Elements))
                .Where(nonTerminal => nonTerminal.IsCollection)
                .Select(nonTerminal => nonTerminal.Name)
                .ToHashSet(StringComparer.Ordinal);

            var siblingRules = ruleGenerationContext.AllRules
                .Where(dispatcher => repeatedRuleNames.Contains(dispatcher.RuleName)
                                     && dispatcher.Alternatives.Count > 1
                                     && dispatcher.Alternatives.All(alternative => alternative.Elements is [NonTerminalElement])
                                     && dispatcher.Alternatives.Any(alternative => ((NonTerminalElement)alternative.Elements[0]).Name == hostRule.RuleName))
                .SelectMany(dispatcher => dispatcher.Alternatives.Select(alternative => ((NonTerminalElement)alternative.Elements[0]).Name))
                .Where(siblingName => siblingName != hostRule.RuleName)
                .Distinct(StringComparer.Ordinal)
                .Select(ruleGenerationContext.FindRule)
                .Where(siblingRule => siblingRule != null);

            var siblingTargets = siblingRules
                .SelectMany(siblingRule => QueryAssignedMemberRules(siblingRule, repeatedAssignment.Property, ruleGenerationContext))
                .SelectMany(memberRule => QueryProducedTargets(memberRule, ruleGenerationContext))
                .Distinct(StringComparer.Ordinal)
                .Where(targetName => !producedTargets.Contains(targetName) && !string.Equals(targetName, resultMemberClass?.Name, StringComparison.Ordinal))
                .Select(targetName => RuleQueryUtilities.FindClass(umlClass.Cache, targetName))
                .Where(targetClass => targetClass != null
                                      && targetClass.QueryAllGeneralClassifiers().Any(general => string.Equals(general.Name, itemTargetClass.Name, StringComparison.Ordinal)))
                .OrderBy(targetClass => targetClass.Name, StringComparer.Ordinal);

            return string.Concat(siblingTargets.Select(subclass => $" && {cursorDefinition.CursorVariableName}.Current is not {subclass.QueryFullyQualifiedTypeName()}"));
        }

        /// <summary>
        /// Queries the member rules that a rule, and the rules it delegates to, assign to a property with <c>+=</c>.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <param name="propertyName">The name of the property.</param>
        /// <param name="ruleGenerationContext">The context that holds every rule of the grammar.</param>
        /// <returns>The member rules.</returns>
        private static IEnumerable<TextualNotationRule> QueryAssignedMemberRules(TextualNotationRule rule, string propertyName, RuleGenerationContext ruleGenerationContext)
        {
            return QueryDelegatedRules(rule, ruleGenerationContext)
                .SelectMany(delegatedRule => delegatedRule.Alternatives)
                .SelectMany(alternative => QueryAssignments(alternative.Elements))
                .Where(assignment => assignment.Operator == "+=" && assignment.Property == propertyName)
                .Select(assignment => assignment.Value)
                .OfType<NonTerminalElement>()
                .Select(nonTerminal => ruleGenerationContext.FindRule(nonTerminal.Name))
                .Where(memberRule => memberRule != null);
        }

        /// <summary>
        /// Queries the metaclasses a rule can build itself: its own target and those of the rules it delegates to
        /// without an assignment.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <param name="ruleGenerationContext">The context that holds every rule of the grammar.</param>
        /// <returns>The names of the metaclasses.</returns>
        private static HashSet<string> QueryProducedTargets(TextualNotationRule rule, RuleGenerationContext ruleGenerationContext)
        {
            return QueryDelegatedRules(rule, ruleGenerationContext)
                .Select(delegatedRule => delegatedRule.EffectiveTarget)
                .ToHashSet(StringComparer.Ordinal);
        }

        /// <summary>
        /// Queries a rule together with the rules it delegates to without an assignment, transitively.
        /// </summary>
        /// <param name="rule">The rule.</param>
        /// <param name="ruleGenerationContext">The context that holds every rule of the grammar.</param>
        /// <returns>The rules, each once.</returns>
        private static List<TextualNotationRule> QueryDelegatedRules(TextualNotationRule rule, RuleGenerationContext ruleGenerationContext)
        {
            var delegatedRules = new List<TextualNotationRule>();
            var visitedRuleNames = new HashSet<string>(StringComparer.Ordinal);
            var pendingRules = new Stack<TextualNotationRule>();
            pendingRules.Push(rule);

            while (pendingRules.Count != 0)
            {
                var currentRule = pendingRules.Pop();

                if (!visitedRuleNames.Add(currentRule.RuleName))
                {
                    continue;
                }

                delegatedRules.Add(currentRule);

                var nextRules = currentRule.Alternatives
                    .SelectMany(alternative => QueryDelegatedNonTerminals(alternative.Elements))
                    .Select(nonTerminal => ruleGenerationContext.FindRule(nonTerminal.Name))
                    .Where(nextRule => nextRule != null);

                foreach (var nextRule in nextRules)
                {
                    pendingRules.Push(nextRule);
                }
            }

            return delegatedRules;
        }

        /// <summary>
        /// Queries the non-terminals that rule elements delegate to without an assignment, through groups as well.
        /// </summary>
        /// <param name="elements">The rule elements.</param>
        /// <returns>The non-terminals.</returns>
        private static IEnumerable<NonTerminalElement> QueryDelegatedNonTerminals(IEnumerable<RuleElement> elements)
        {
            return elements.SelectMany(element => element switch
            {
                NonTerminalElement nonTerminal => [nonTerminal],
                GroupElement group => group.Alternatives.SelectMany(alternative => QueryDelegatedNonTerminals(alternative.Elements)),
                _ => Enumerable.Empty<NonTerminalElement>()
            });
        }

        /// <summary>
        /// Queries the assignments among rule elements, through groups as well.
        /// </summary>
        /// <param name="elements">The rule elements.</param>
        /// <returns>The assignments.</returns>
        private static IEnumerable<AssignmentElement> QueryAssignments(IEnumerable<RuleElement> elements)
        {
            return elements.SelectMany(element => element switch
            {
                AssignmentElement assignment => [assignment],
                GroupElement group => group.Alternatives.SelectMany(alternative => QueryAssignments(alternative.Elements)),
                _ => Enumerable.Empty<AssignmentElement>()
            });
        }

        /// <summary>
        /// Processes an <see cref="AssignmentElement" />
        /// </summary>
        /// <param name="writer">The <see cref="EncodedTextWriter" /> used to write into output content</param>
        /// <param name="umlClass">The related <see cref="IClass" /></param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" /></param>
        /// <param name="assignmentElement">The <see cref="AssignmentElement" /> to process</param>
        /// <param name="isPartOfMultipleAlternative">Whether this is part of a multiple alternative</param>
        internal void ProcessAssignmentElement(EncodedTextWriter writer, IClass umlClass, RuleGenerationContext ruleGenerationContext, AssignmentElement assignmentElement, bool isPartOfMultipleAlternative = false)
        {
            var properties = umlClass.QueryAllProperties();
            var targetProperty = properties.SingleOrDefault(x => string.Equals(x.Name, assignmentElement.Property, StringComparison.OrdinalIgnoreCase));

            if (targetProperty != null)
            {
                if (targetProperty.QueryIsEnumerable())
                {
                    if (assignmentElement.Value is NonTerminalElement nonTerminalElement)
                    {
                        var cursorToUse = ruleGenerationContext.DefinedCursors.Single(x => x.ApplicableRuleElements.Contains(assignmentElement));

                        // PendingCursorMove lands the Move() inside the type-discrimination block, so the cursor
                        // advances only on real `+=` consumption.
                        var shouldEmitCursorMove = !isPartOfMultipleAlternative
                            && assignmentElement.Container is not GroupElement { IsCollection: true };

                        if (shouldEmitCursorMove
                            && TryEmitPinnedRuleConsumption(writer, umlClass, nonTerminalElement, cursorToUse, ruleGenerationContext))
                        {
                            return;
                        }

                        var usedVariable = $"{cursorToUse.CursorVariableName}.Current";

                        var previousVariableName = ruleGenerationContext.CurrentVariableName;
                        ruleGenerationContext.CurrentVariableName = usedVariable;
                        var previousCaller = ruleGenerationContext.CallerRule;
                        ruleGenerationContext.CallerRule = assignmentElement;

                        if (shouldEmitCursorMove)
                        {
                            ruleGenerationContext.PendingCursorMove = $"{Environment.NewLine}{cursorToUse.CursorVariableName}.Move();{Environment.NewLine}";
                        }

                        this.ProcessNonTerminalElement(writer, umlClass, nonTerminalElement, ruleGenerationContext);
                        ruleGenerationContext.CurrentVariableName = previousVariableName;
                        ruleGenerationContext.CallerRule = previousCaller;
                    }
                    else if (assignmentElement.Value is GroupElement groupElement)
                    {
                        var previousCaller = ruleGenerationContext.CallerRule;
                        ruleGenerationContext.CallerRule = assignmentElement;
                        this.ProcessAlternatives(writer, umlClass, groupElement.Alternatives, ruleGenerationContext);
                        ruleGenerationContext.CallerRule = previousCaller;
                    }
                    else if (assignmentElement.Value is ValueLiteralElement valueLiteralElement && valueLiteralElement.QueryIsQualifiedName())
                    {
                        var cursorToUse = ruleGenerationContext.DefinedCursors.Single(x => x.ApplicableRuleElements.Contains(assignmentElement));

                        writer.WriteSafeString($"{Environment.NewLine}if({cursorToUse.CursorVariableName}.Current != null){Environment.NewLine}");
                        writer.WriteSafeString($"{{{Environment.NewLine}");
                        writer.WriteSafeString($"SharedTextualNotationBuilder.AppendQualifiedName(stringBuilder,{cursorToUse.CursorVariableName}.Current, writerContext, poco);{Environment.NewLine}");
                        writer.WriteSafeString($"{cursorToUse.CursorVariableName}.Move();{Environment.NewLine}");
                        writer.WriteSafeString("}");
                    }
                    else
                    {
                        var handCodedRuleName = assignmentElement.TextualNotationRule?.RuleName ?? "Unknown";
                        EmitHandCodedFallback(writer, handCodedRuleName, ruleGenerationContext);
                    }
                }
                else
                {
                    if (assignmentElement.IsOptional)
                    {
                        writer.WriteSafeString($"{Environment.NewLine}if({targetProperty.QueryIfStatementContentForNonEmpty("poco")}){Environment.NewLine}");
                        writer.WriteSafeString($"{{{Environment.NewLine}");

                        if (assignmentElement.Value is NonTerminalElement { Name: "NAME" })
                        {
                            writer.WriteSafeString($"SharedTextualNotationBuilder.AppendName(stringBuilder, poco.{targetProperty.Name.CapitalizeFirstLetter()}, writerContext);{Environment.NewLine}");
                        }
                        else
                        {
                            writer.WriteSafeString($"stringBuilder.Append(poco.{targetProperty.Name.CapitalizeFirstLetter()});{Environment.NewLine}");
                        }

                        writer.WriteSafeString("}");
                    }
                    else
                    {
                        var targetPropertyName = targetProperty.QueryPropertyNameBasedOnUmlProperties();

                        if (targetProperty.QueryIsString())
                        {
                            if (assignmentElement.Value is NonTerminalElement { Name: "REGULAR_COMMENT" })
                            {
                                // Only the Documentation rule separates its comment with blank lines;
                                // Comment renders adjacent per the SST convention.
                                var surroundWithBlankLines = string.Equals(ruleGenerationContext.NamedElementToGenerate?.Name, "Documentation", StringComparison.Ordinal);
                                writer.WriteSafeString($"SharedTextualNotationBuilder.AppendRegularComment(stringBuilder, poco.{targetPropertyName}, surroundWithBlankLines: {(surroundWithBlankLines ? "true" : "false")});");
                            }
                            else if (assignmentElement.Value is NonTerminalElement { Name: "NAME" })
                            {
                                writer.WriteSafeString($"SharedTextualNotationBuilder.AppendName(stringBuilder, poco.{targetPropertyName}, writerContext);");
                            }
                            else if (assignmentElement.Value is NonTerminalElement { Name: "STRING_VALUE" })
                            {
                                // STRING_VALUE carries its own quotes and the model holds the DECODED string, so the writer owns
                                // re-encoding it. Keyed on the TERMINAL, not the property type, which would also quote every
                                // string the grammar writes bare.
                                writer.WriteSafeString($"SharedTextualNotationBuilder.AppendStringValue(stringBuilder, poco.{targetPropertyName});");
                            }
                            else if (string.Equals(targetPropertyName, "Operator", StringComparison.Ordinal))
                            {
                                // Operator tokens need a trailing space before the next operand, matching
                                // the operator-switch dispatch path in RuleProcessor.PatternHandlers.cs.
                                writer.WriteSafeString($"stringBuilder.Append(poco.{targetPropertyName});{Environment.NewLine}");
                                writer.WriteSafeString("stringBuilder.Append(' ');");
                            }
                            else
                            {
                                writer.WriteSafeString($"stringBuilder.Append(poco.{targetPropertyName});");
                            }
                        }
                        else if (targetProperty.QueryIsBool())
                        {
                            if (assignmentElement.Value is TerminalElement terminalElement)
                            {
                                if (!isPartOfMultipleAlternative && assignmentElement.Container is not GroupElement { IsOptional: true })
                                {
                                    // `Prop ?= 'literal'` — suppress the keyword for subtypes whose metamodel
                                    // default already equals the trigger value (e.g. `attribute X`, not
                                    // `ref attribute X`).
                                    var exclusionTypes = targetProperty.QuerySubclassesWithMatchingDefault(umlClass, "true");
                                    var exclusionClause = exclusionTypes.Count == 0
                                        ? string.Empty
                                        : $" && poco is not ({string.Join(" or ", exclusionTypes.Select(c => c.QueryFullyQualifiedTypeName()))})";

                                    writer.WriteSafeString($"if({targetProperty.QueryIfStatementContentForNonEmpty("poco")}{exclusionClause}){Environment.NewLine}");
                                    writer.WriteSafeString($"{{{Environment.NewLine}");
                                    writer.WriteSafeString($"stringBuilder.Append(\" {terminalElement.Value} \");{Environment.NewLine}");
                                    writer.WriteSafeString('}');
                                }
                                else
                                {
                                    writer.WriteSafeString($"stringBuilder.Append(\" {terminalElement.Value} \");");
                                }
                            }
                            else
                            {
                                writer.WriteSafeString($"stringBuilder.Append(poco.{targetPropertyName}.ToString().ToLower());");
                            }
                        }
                        else if (targetProperty.QueryIsEnum())
                        {
                            // A result member's own keyword already conveys the direction.
                            var impliedDirectionProperty = NotationInvariants.QueryMetamodelName(NotationInvariants.ImpliedDirectionProperty);
                            var isImpliedDirectionProperty = string.Equals(targetProperty.Name, impliedDirectionProperty, StringComparison.Ordinal);

                            if (isImpliedDirectionProperty)
                            {
                                // Marked on the NAME matching, independently of the metaclass below, so a
                                // report names only the anchor that actually went missing.
                                NotationInvariants.MarkResolved(NotationInvariants.ImpliedDirectionProperty);
                            }

                            var resultMemberClass = NotationInvariants.QueryMetaclass(NotationInvariants.ResultMemberMetaclass, umlClass);
                            var suppressForResultParameter = isImpliedDirectionProperty && resultMemberClass != null;

                            if (suppressForResultParameter)
                            {
                                writer.WriteSafeString($"if (poco.owningMembership is not {resultMemberClass.QueryFullyQualifiedTypeName()}){Environment.NewLine}");
                                writer.WriteSafeString($"{{{Environment.NewLine}");
                            }

                            writer.WriteSafeString($"stringBuilder.Append(poco.{targetPropertyName}.ToString().ToLower());{Environment.NewLine}");
                            writer.WriteSafeString("stringBuilder.Append(' ');");

                            if (suppressForResultParameter)
                            {
                                writer.WriteSafeString($"{Environment.NewLine}}}");
                            }
                        }
                        else if (targetProperty.QueryIsReferenceType())
                        {
                            switch (assignmentElement.Value)
                            {
                                case NonTerminalElement nonTerminalElement:
                                {
                                    var previousCaller = ruleGenerationContext.CallerRule;
                                    ruleGenerationContext.CallerRule = nonTerminalElement;

                                    // Thin `[QualifiedName]` wrappers are inlined with the OUTER `poco` as the
                                    // resolution source — the generated Build{Wrapper} would lose the reference
                                    // site (see IsThinQualifiedNameWrapperRule).
                                    var referencedRule = ruleGenerationContext.FindRule(nonTerminalElement.Name);

                                    if (IsThinQualifiedNameWrapperRule(referencedRule))
                                    {
                                        writer.WriteSafeString($"{Environment.NewLine}if (poco.{targetPropertyName} != null){Environment.NewLine}{{{Environment.NewLine}");
                                        writer.WriteSafeString($"SharedTextualNotationBuilder.AppendQualifiedName(stringBuilder, poco.{targetPropertyName}, writerContext, poco);{Environment.NewLine}");
                                        writer.WriteSafeString($"stringBuilder.Append(' ');{Environment.NewLine}");
                                        writer.WriteSafeString($"}}{Environment.NewLine}");
                                        ruleGenerationContext.CallerRule = previousCaller;
                                        break;
                                    }

                                    // On an IParameterMembership the operand lives under ownedMemberFeature →
                                    // FeatureValue → value (KerML §8.2.5.8.2 Notes 1-2), so route the access
                                    // through QueryEffectiveOwnedMemberFeature, which normalises both shapes.
                                    if (string.Equals(targetProperty.Name, "ownedMemberFeature", StringComparison.Ordinal)
                                        && QueryIsAssignableToFeatureMembership(umlClass))
                                    {
                                        const string effectiveVariableName = "effectiveOwnedMemberFeature";
                                        writer.WriteSafeString($"var {effectiveVariableName} = SysML2.NET.Serializer.TextualNotation.Writers.SharedTextualNotationBuilder.QueryEffectiveOwnedMemberFeature(poco);{Environment.NewLine}");
                                        ruleGenerationContext.CurrentVariableName = effectiveVariableName;
                                    }
                                    else
                                    {
                                        ruleGenerationContext.CurrentVariableName = $"poco.{targetPropertyName}";
                                    }

                                    this.ProcessNonTerminalElement(writer, targetProperty.Type as IClass, nonTerminalElement, ruleGenerationContext, isPartOfMultipleAlternative);
                                    ruleGenerationContext.CurrentVariableName = "poco";
                                    ruleGenerationContext.CallerRule = previousCaller;
                                    break;
                                }
                                case ValueLiteralElement valueLiteralElement when valueLiteralElement.QueryIsQualifiedName():
                                    if (isPartOfMultipleAlternative)
                                    {
                                        writer.WriteSafeString($"SharedTextualNotationBuilder.AppendQualifiedName(stringBuilder,poco.{targetPropertyName}, writerContext, poco);{Environment.NewLine}");

                                        if (!ruleGenerationContext.IsNextElementNewLineTerminal())
                                        {
                                            writer.WriteSafeString("stringBuilder.Append(' ');");
                                        }
                                    }
                                    else
                                    {
                                        writer.WriteSafeString($"{Environment.NewLine}if (poco.{targetPropertyName} != null){Environment.NewLine}");
                                        writer.WriteSafeString($"{{{Environment.NewLine}");
                                        writer.WriteSafeString($"SharedTextualNotationBuilder.AppendQualifiedName(stringBuilder,poco.{targetPropertyName}, writerContext, poco);{Environment.NewLine}");

                                        if (!ruleGenerationContext.IsNextElementNewLineTerminal())
                                        {
                                            writer.WriteSafeString("stringBuilder.Append(' ');");
                                        }

                                        writer.WriteSafeString($"{Environment.NewLine}}}");
                                    }

                                    break;
                                default:
                                    var handCodedRuleName = assignmentElement.TextualNotationRule?.RuleName ?? "Unknown";
                                    EmitHandCodedFallback(writer, handCodedRuleName, ruleGenerationContext);
                                    break;
                            }
                        }
                        else if (string.Equals(targetProperty.Type?.Name, "Real", StringComparison.Ordinal))
                        {
                            // A Real maps to double, whose default ToString() is culture-sensitive and drops
                            // the '.' that every RealValue alternative requires — see AppendRealValue.
                            writer.WriteSafeString($"SharedTextualNotationBuilder.AppendRealValue(stringBuilder, poco.{targetPropertyName});");
                        }
                        else
                        {
                            writer.WriteSafeString($"stringBuilder.Append(poco.{targetPropertyName}.ToString());");
                        }
                    }
                }
            }
            else
            {
                // The grammar's property does not resolve against the metamodel class.
                var handCodedRuleName = assignmentElement.TextualNotationRule?.RuleName ?? "Unknown";
                EmitHandCodedFallback(writer, handCodedRuleName, ruleGenerationContext);
            }
        }

        /// <summary>
        /// Emits the role-based consumption for a <c>+=</c> assignment whose referenced rule carries a
        /// role discriminator (a pinned enum constant like <c>{ kind = 'guard' }</c>, or a structural
        /// signature) — <c>TryTake</c> with the rule's predicate — locating the element by ROLE instead
        /// of by cursor position. The matching guard condition is emitted by
        /// <see cref="TryResolveRoleBasedContainsCondition" /> with the IDENTICAL predicate, so condition
        /// and consumption agree on the element they select.
        /// </summary>
        /// <param name="writer">The <see cref="EncodedTextWriter" /> used to write output.</param>
        /// <param name="umlClass">The class hosting the current rule (provides the UML cache).</param>
        /// <param name="nonTerminalElement">The referenced rule's <see cref="NonTerminalElement" />.</param>
        /// <param name="cursorDefinition">The cursor the assignment consumes from.</param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" />.</param>
        /// <returns><c>true</c> when the consumption was emitted; <c>false</c> when the rule is not discriminating and the positional path must run.</returns>
        private static bool TryEmitPinnedRuleConsumption(EncodedTextWriter writer, IClass umlClass, NonTerminalElement nonTerminalElement, CursorDefinition cursorDefinition, RuleGenerationContext ruleGenerationContext)
        {
            var referencedRule = ruleGenerationContext.FindRule(nonTerminalElement.Name);
            var typeTarget = referencedRule?.EffectiveTarget;

            if (typeTarget == null)
            {
                return false;
            }

            var targetClass = RuleQueryUtilities.FindClass(umlClass.Cache, typeTarget);
            var targetTypeName = targetClass?.QueryFullyQualifiedTypeName();

            if (targetTypeName == null)
            {
                return false;
            }

            var predicate = ResolveRoleBasedPredicate(referencedRule, targetClass, ruleGenerationContext);

            if (predicate == null)
            {
                return false;
            }

            var takenVariableName = $"elementAs{targetClass.Name}{ruleGenerationContext.TakenElementCounter++}";

            var builderCall = string.Equals(typeTarget, ruleGenerationContext.NamedElementToGenerate.Name, StringComparison.Ordinal)
                ? $"{ruleGenerationContext.QueryBuilderMethodName(nonTerminalElement.Name)}({takenVariableName}, writerContext, stringBuilder);"
                : $"{typeTarget}TextualNotationBuilder.{ruleGenerationContext.QueryBuilderMethodName(nonTerminalElement.Name)}({takenVariableName}, writerContext, stringBuilder);";

            writer.WriteSafeString($"{Environment.NewLine}if ({cursorDefinition.CursorVariableName}.TryTake<{targetTypeName}>({predicate}, out var {takenVariableName})){Environment.NewLine}");
            writer.WriteSafeString($"{{{Environment.NewLine}");
            writer.WriteSafeString(builderCall);
            writer.WriteSafeString($"{Environment.NewLine}}}");

            return true;
        }

        /// <summary>
        /// Process a <see cref="NonTerminalElement" />
        /// </summary>
        /// <param name="writer">The <see cref="EncodedTextWriter" /> used to write into output content</param>
        /// <param name="umlClass">The related <see cref="IClass" /></param>
        /// <param name="nonTerminalElement">The <see cref="NonTerminalElement" /> to process</param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" /></param>
        /// <param name="isPartOfMultipleAlternative">Whether this is part of a multiple alternative</param>
        internal void ProcessNonTerminalElement(EncodedTextWriter writer, IClass umlClass, NonTerminalElement nonTerminalElement, RuleGenerationContext ruleGenerationContext, bool isPartOfMultipleAlternative = false)
        {
            var referencedRule = ruleGenerationContext.FindRule(nonTerminalElement.Name);

            string typeTarget;

            if (referencedRule == null)
            {
                typeTarget = umlClass.Name;
            }
            else
            {
                typeTarget = referencedRule.EffectiveTarget;
            }

            var isForProperty = ruleGenerationContext.CurrentVariableName.Contains('.');

            var emitPropertyNullGuard = isForProperty && !isPartOfMultipleAlternative;

            if (emitPropertyNullGuard)
            {
                writer.WriteSafeString($"{Environment.NewLine}if ({ruleGenerationContext.CurrentVariableName} != null){Environment.NewLine}");
                writer.WriteSafeString($"{{{Environment.NewLine}");
            }

            if (nonTerminalElement.IsCollection)
            {
                this.EmitCollectionNonTerminalLoop(writer, umlClass, nonTerminalElement, referencedRule, typeTarget, ruleGenerationContext);

                if (emitPropertyNullGuard)
                {
                    writer.WriteSafeString($"{Environment.NewLine}}}");
                }

                return;
            }

            if (typeTarget != ruleGenerationContext.NamedElementToGenerate.Name)
            {
                var targetType = RuleQueryUtilities.FindNamedElement(umlClass.Cache, typeTarget);

                if (targetType != null)
                {
                    if (targetType is IClass targetClass && (
                            umlClass.QueryAllGeneralClassifiers().Contains(targetClass)
                            || (targetClass.QueryAllGeneralClassifiers().Contains(umlClass)
                                && ruleGenerationContext.CurrentVariableName.Contains('.'))
                            || targetClass == umlClass
                            || !ruleGenerationContext.CurrentVariableName.Contains("poco")))
                    {
                        var needsDownwardCast = targetClass != umlClass && !umlClass.QueryAllGeneralClassifiers().Contains(targetClass);
                        var emitCast = ruleGenerationContext.CallerRule is AssignmentElement || needsDownwardCast;

                        if (emitCast)
                        {
                            var castedVariableName = $"elementAs{targetClass.Name}";
                            writer.WriteSafeString($"{Environment.NewLine}if ({ruleGenerationContext.CurrentVariableName} is {targetClass.QueryFullyQualifiedTypeName()} {castedVariableName}){Environment.NewLine}");
                            ruleGenerationContext.CurrentVariableName = castedVariableName;
                            writer.WriteSafeString($"{{{Environment.NewLine}");
                        }

                        var emittedCondition = TryEmitOptionalCondition(writer, nonTerminalElement, referencedRule, targetClass, ruleGenerationContext, ruleGenerationContext.CurrentVariableName);

                        writer.WriteSafeString($"{targetType.Name}TextualNotationBuilder.{ruleGenerationContext.QueryBuilderMethodName(nonTerminalElement.Name)}({ruleGenerationContext.CurrentVariableName}, writerContext, stringBuilder);");

                        if (emittedCondition)
                        {
                            writer.WriteSafeString($"{Environment.NewLine}}}");
                        }

                        if (!string.IsNullOrEmpty(ruleGenerationContext.PendingCursorMove))
                        {
                            writer.WriteSafeString(ruleGenerationContext.PendingCursorMove);
                            ruleGenerationContext.PendingCursorMove = null;
                        }

                        if (emitCast)
                        {
                            writer.WriteSafeString($"{Environment.NewLine}}}");
                        }
                    }
                    else
                    {
                        this.ProcessReferencedRuleAlternatives(writer, umlClass, nonTerminalElement, referencedRule, ruleGenerationContext, isPartOfMultipleAlternative);
                    }
                }
                else
                {
                    if (NoTargetRuleResolver.IsSharedRule(referencedRule, umlClass))
                    {
                        EmitSharedNoTargetRuleCall(writer, umlClass, nonTerminalElement, referencedRule, ruleGenerationContext);
                    }
                    else
                    {
                        this.ProcessReferencedRuleAlternatives(writer, umlClass, nonTerminalElement, referencedRule, ruleGenerationContext, isPartOfMultipleAlternative);
                    }
                }
            }
            else
            {
                var variableToUse = referencedRule != null ? ruleGenerationContext.CurrentVariableName : "poco";

                var emittedSameClassCondition = TryEmitOptionalCondition(writer, nonTerminalElement, referencedRule, umlClass, ruleGenerationContext, variableToUse);

                writer.WriteSafeString($"{ruleGenerationContext.QueryBuilderMethodName(nonTerminalElement.Name)}({variableToUse}, writerContext, stringBuilder);");

                if (emittedSameClassCondition)
                {
                    writer.WriteSafeString($"{Environment.NewLine}}}");
                }
            }

            if (!string.IsNullOrEmpty(ruleGenerationContext.PendingCursorMove))
            {
                writer.WriteSafeString(ruleGenerationContext.PendingCursorMove);
                ruleGenerationContext.PendingCursorMove = null;
            }

            if (emitPropertyNullGuard)
            {
                writer.WriteSafeString($"{Environment.NewLine}}}");
            }
        }

        /// <summary>
        /// Recurses into <paramref name="referencedRule" />'s alternatives with
        /// <paramref name="callerElement" /> as the caller rule, restoring the caller rule and current
        /// variable name afterwards.
        /// </summary>
        /// <param name="writer">The <see cref="EncodedTextWriter" /> used to write output</param>
        /// <param name="umlClass">The related <see cref="IClass" /></param>
        /// <param name="callerElement">The <see cref="NonTerminalElement" /> referencing the rule</param>
        /// <param name="referencedRule">The referenced <see cref="TextualNotationRule" />; may be <see langword="null" /></param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" /></param>
        /// <param name="isPartOfMultipleAlternative">Whether this is part of a multi-alternative context</param>
        private void ProcessReferencedRuleAlternatives(EncodedTextWriter writer, IClass umlClass, NonTerminalElement callerElement, TextualNotationRule referencedRule, RuleGenerationContext ruleGenerationContext, bool isPartOfMultipleAlternative = false)
        {
            var previousCaller = ruleGenerationContext.CallerRule;
            var previousName = ruleGenerationContext.CurrentVariableName;
            ruleGenerationContext.CallerRule = callerElement;
            this.ProcessAlternatives(writer, umlClass, referencedRule?.Alternatives, ruleGenerationContext, isPartOfMultipleAlternative);
            ruleGenerationContext.CallerRule = previousCaller;
            ruleGenerationContext.CurrentVariableName = previousName;
        }

        /// <summary>
        /// Declares a single cursor for an enumerable assignment property if not already declared.
        /// </summary>
        /// <param name="writer">The <see cref="EncodedTextWriter" /> used to write output</param>
        /// <param name="umlClass">The related <see cref="IClass" /></param>
        /// <param name="assignmentElement">The <see cref="AssignmentElement" /> requiring a cursor</param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" /></param>
        internal void DeclareCursorIfRequired(EncodedTextWriter writer, IClass umlClass, AssignmentElement assignmentElement, RuleGenerationContext ruleGenerationContext)
        {
            var allProperties = umlClass.QueryAllProperties();
            var targetProperty = allProperties.SingleOrDefault(x => string.Equals(x.Name, assignmentElement.Property, StringComparison.OrdinalIgnoreCase));

            if (targetProperty == null || !targetProperty.QueryIsEnumerable())
            {
                return;
            }

            if (ruleGenerationContext.DefinedCursors.SingleOrDefault(x => x.IsCursorValidForProperty(targetProperty) || x.ApplicableRuleElements.Contains(assignmentElement)) is { } alreadyDefinedCursor)
            {
                alreadyDefinedCursor.ApplicableRuleElements.Add(assignmentElement);
                return;
            }

            switch (assignmentElement.Value)
            {
                case NonTerminalElement:
                case ValueLiteralElement:
                case GroupElement:
                {
                    var cursorToUse = new CursorDefinition
                    {
                        DefinedForProperty = targetProperty
                    };

                    cursorToUse.ApplicableRuleElements.Add(assignmentElement);

                    var propertyAccessName = targetProperty.QueryPropertyNameBasedOnUmlProperties();
                    writer.WriteSafeString($"var {cursorToUse.CursorVariableName} = writerContext.CursorCache.GetOrCreateCursor(poco.Id, \"{targetProperty.Name}\", poco.{propertyAccessName});");
                    writer.WriteSafeString(Environment.NewLine);
                    ruleGenerationContext.DefinedCursors.Add(cursorToUse);
                    break;
                }
                case AssignmentElement containedAssignment:
                    this.DeclareCursorIfRequired(writer, umlClass, containedAssignment, ruleGenerationContext);
                    break;
            }
        }

        /// <summary>
        /// Emits a call to the shared no-target rule builder.
        /// </summary>
        /// <param name="writer">The <see cref="EncodedTextWriter" /> used to write output</param>
        /// <param name="umlClass">The caller's <see cref="IClass" /></param>
        /// <param name="nonTerminalElement">The <see cref="NonTerminalElement" /> being processed</param>
        /// <param name="referencedRule">The referenced shared no-target <see cref="TextualNotationRule" /></param>
        /// <param name="ruleGenerationContext">The current <see cref="RuleGenerationContext" /></param>
        private static void EmitSharedNoTargetRuleCall(EncodedTextWriter writer, IClass umlClass, NonTerminalElement nonTerminalElement, TextualNotationRule referencedRule, RuleGenerationContext ruleGenerationContext)
        {
            var effectiveTarget = NoTargetRuleResolver.ResolveEffectiveTarget(referencedRule, ruleGenerationContext.AllRules, umlClass);

            string variableExpression;

            if (effectiveTarget == null || effectiveTarget == umlClass || umlClass.QueryAllGeneralClassifiers().Contains(effectiveTarget))
            {
                variableExpression = ruleGenerationContext.CurrentVariableName;
            }
            else
            {
                variableExpression = $"({effectiveTarget.QueryFullyQualifiedTypeName()}){ruleGenerationContext.CurrentVariableName}";
            }

            var emittedCondition = effectiveTarget != null
                                   && TryEmitOptionalCondition(writer, nonTerminalElement, referencedRule, effectiveTarget, ruleGenerationContext, ruleGenerationContext.CurrentVariableName);

            writer.WriteSafeString($"{RulesHelper.SharedBuilderClassName}.{ruleGenerationContext.QueryBuilderMethodName(nonTerminalElement.Name)}({variableExpression}, writerContext, stringBuilder);");

            if (emittedCondition)
            {
                writer.WriteSafeString($"{Environment.NewLine}}}");
            }
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="umlClass"/> IS-A
        /// <c>FeatureMembership</c> — gates the polymorphic <c>ownedMemberFeature</c> access path.
        /// </summary>
        /// <param name="umlClass">The <see cref="IClass"/> under test.</param>
        /// <returns><see langword="true"/> if the class IS-A FeatureMembership.</returns>
        private static bool QueryIsAssignableToFeatureMembership(IClass umlClass)
        {
            if (umlClass == null)
            {
                return false;
            }

            return string.Equals(umlClass.Name, "FeatureMembership", StringComparison.Ordinal)
                   || umlClass.QueryAllGeneralClassifiers().Any(c => string.Equals(c.Name, "FeatureMembership", StringComparison.Ordinal));
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="rule"/>'s body is a single
        /// <c>[QualifiedName]</c> resolution (e.g. <c>FeatureReference</c>,
        /// <c>InstantiatedTypeReference</c>). Such wrappers are inlined at the caller so the OUTER
        /// <c>poco</c> serves as the name-resolution source — the generated <c>Build{Wrapper}</c> would
        /// receive the target as both target and source, losing the reference site.
        /// </summary>
        /// <param name="rule">The <see cref="TextualNotationRule"/> under test; may be <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the rule is a thin <c>[QualifiedName]</c> wrapper.</returns>
        private static bool IsThinQualifiedNameWrapperRule(TextualNotationRule rule)
        {
            if (rule == null || rule.Alternatives.Count != 1)
            {
                return false;
            }

            var alternative = rule.Alternatives[0];

            if (alternative.Elements.Count != 1)
            {
                return false;
            }

            return alternative.Elements[0] is ValueLiteralElement valueLiteralElement
                   && valueLiteralElement.QueryIsQualifiedName();
        }
    }
}
