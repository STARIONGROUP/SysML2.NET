// -------------------------------------------------------------------------------------------------
// <copyright file="ModelSynthesizer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Synthesis
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Attributes;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Occurrences;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Extensions;
    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    /// <summary>
    /// Synthesizes the model elements that a syntax tree describes: one element per node, with the
    /// values and the ownership the productions assign. Qualified names are left to be resolved.
    /// </summary>
    public class ModelSynthesizer
    {
        /// <summary>
        /// The property through which an element owns its relationships.
        /// </summary>
        private const string OwnedRelationship = "ownedRelationship";

        /// <summary>
        /// The property through which a relationship owns its related elements.
        /// </summary>
        private const string OwnedRelatedElement = "ownedRelatedElement";

        /// <summary>
        /// The path by which the production of a port definition reaches the conjugation of its conjugated port definition (SysML §8.2.2.12).
        /// </summary>
        private const string OriginalPortDefinitionPath = "conjugatedPortDefinition.ownedPortConjugator.originalPortDefinition";

        /// <summary>
        /// The derived property that the keyword <c>ref</c> of a usage is assigned to (SysML §8.2.2.6.2).
        /// </summary>
        private const string IsReference = "isReference";

        /// <summary>
        /// The stored property that types a conjugated port typing.
        /// </summary>
        private const string ConjugatedPortDefinition = "conjugatedPortDefinition";

        /// <summary>
        /// The function that supplies the identifier of a new element.
        /// </summary>
        private readonly Func<Guid> createIdentifier;

        /// <summary>
        /// Initializes a new instance of the <see cref="ModelSynthesizer" /> class that gives elements random identifiers.
        /// </summary>
        public ModelSynthesizer() : this(Guid.NewGuid)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ModelSynthesizer" /> class.
        /// </summary>
        /// <param name="createIdentifier">The function that supplies the identifier of a new element.</param>
        /// <exception cref="ArgumentNullException"><paramref name="createIdentifier" /> is <c>null</c>.</exception>
        public ModelSynthesizer(Func<Guid> createIdentifier)
        {
            this.createIdentifier = createIdentifier ?? throw new ArgumentNullException(nameof(createIdentifier));
        }

        /// <summary>
        /// Synthesizes the model elements of a syntax tree.
        /// </summary>
        /// <param name="tree">The syntax tree.</param>
        /// <param name="cancellationToken">The token that cancels the synthesis.</param>
        /// <returns>The model, without a root namespace when the tree has no root.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="tree" /> is <c>null</c>.</exception>
        /// <exception cref="OperationCanceledException">The synthesis is cancelled.</exception>
        public SyntaxModel Synthesize(SyntaxTree tree, CancellationToken cancellationToken = default)
        {
            if (tree == null)
            {
                throw new ArgumentNullException(nameof(tree));
            }

            var synthesis = new Synthesis(new SyntaxModel(tree));

            if (tree.Root == null)
            {
                return synthesis.Model;
            }

            var root = this.Create(synthesis, tree.Root);

            if (root == null)
            {
                return synthesis.Model;
            }

            synthesis.Model.Root = root as INamespace;

            var pending = new Stack<(SyntaxNode Node, IElement Element)>();
            pending.Push((tree.Root, root));

            while (pending.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var (node, element) = pending.Pop();
                var children = new List<(SyntaxNode Node, IElement Element)>();

                foreach (var assignment in node.Assignments)
                {
                    this.Apply(synthesis, element, assignment, children);
                }

                for (var index = children.Count - 1; index >= 0; index--)
                {
                    pending.Push(children[index]);
                }
            }

            ApplyOwnership(synthesis);

            foreach (var portDefinition in synthesis.PortDefinitions)
            {
                AssignOriginalPortDefinition(synthesis, portDefinition);
            }

            foreach (var element in synthesis.Model.Elements)
            {
                AssignRequiredValues(element);
            }

            foreach (var usage in synthesis.Model.Elements.OfType<IUsage>())
            {
                usage.IsComposite = !IsReferential(synthesis, usage);
            }

            return synthesis.Model;
        }

        /// <summary>
        /// Reports an error at the tokens of a node.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="element">The element whose node the error is reported at.</param>
        /// <param name="message">The message.</param>
        private static void Report(Synthesis synthesis, IElement element, string message)
        {
            var tree = synthesis.Model.Tree;
            var (start, length) = tree.QuerySpan(synthesis.Model.Origins[element]);

            synthesis.Model.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, message, tree.Source, start, length));
        }

        /// <summary>
        /// Reports an error at the token of an assignment.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="assignment">The assignment.</param>
        /// <param name="message">The message.</param>
        private static void Report(Synthesis synthesis, SyntaxAssignment assignment, string message)
        {
            var tree = synthesis.Model.Tree;
            var token = tree.Tokens[Math.Min(assignment.TokenIndex, tree.Tokens.Count - 1)];

            synthesis.Model.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, message, tree.Source, token.Start, token.Length));
        }

        /// <summary>
        /// Hands the collected ownership to the elements, an owner after what it owns, which keeps the owner chains that are checked short.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        private static void ApplyOwnership(Synthesis synthesis)
        {
            foreach (var element in Enumerable.Reverse(synthesis.Model.Elements))
            {
                try
                {
                    if (synthesis.OwnedRelationships.TryGetValue(element, out var relationships))
                    {
                        element.SetOwnedRelationships(relationships);

                        foreach (var ownedRelationship in relationships)
                        {
                            AssignOwnerEnd(synthesis, element, ownedRelationship);
                        }
                    }

                    if (element is IRelationship relationship && synthesis.OwnedRelatedElements.TryGetValue(relationship, out var relatedElements))
                    {
                        relationship.SetOwnedRelatedElements(relatedElements);
                    }
                }
                catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
                {
                    Report(synthesis, element, exception.Message);
                }
            }
        }

        /// <summary>
        /// Makes the owner of a relationship the end that the notation of an owned relationship leaves out:
        /// the abstract syntax has the owning end subset the annotated element of an annotation that owns
        /// its annotating element (KerML §8.3.2.3.1), and the source of every other relationship.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="owner">The element that owns the relationship.</param>
        /// <param name="relationship">The relationship.</param>
        private static void AssignOwnerEnd(Synthesis synthesis, IElement owner, IRelationship relationship)
        {
            switch (relationship)
            {
                case IMembership or IImport:
                    break;
                case IAnnotation annotation:
                    if (synthesis.OwnedRelatedElements.ContainsKey(annotation))
                    {
                        annotation.AnnotatedElement = owner;
                    }

                    break;
                default:
                    if (relationship.Source.Count == 0)
                    {
                        relationship.Source = [owner];
                    }

                    break;
            }
        }

        /// <summary>
        /// Makes a port definition the original port definition of the conjugation that its conjugated port definition owns (SysML §8.2.2.12).
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="portDefinition">The port definition.</param>
        private static void AssignOriginalPortDefinition(Synthesis synthesis, IPortDefinition portDefinition)
        {
            var conjugation = portDefinition.OwnedRelationship
                .OfType<IOwningMembership>()
                .SelectMany(membership => membership.OwnedRelatedElement.OfType<IConjugatedPortDefinition>())
                .SelectMany(conjugated => conjugated.OwnedRelationship.OfType<IPortConjugation>())
                .FirstOrDefault();

            if (conjugation == null)
            {
                Report(synthesis, portDefinition, "The port definition has no conjugated port definition.");
                return;
            }

            conjugation.OriginalPortDefinition = portDefinition;
        }

        /// <summary>
        /// Gives an element the values that the notation has no place for and the abstract syntax requires: the direction
        /// of a parameter (KerML §8.3.4.6.4, validateParameterMembershipParameterDirection), the end feature of an end
        /// feature membership (KerML §8.3.3.3.3, validateEndFeatureMembershipIsEnd) and an abstract variation
        /// (SysML §8.3.6.2 and §8.3.6.4, validateDefinitionVariationIsAbstract and validateUsageVariationIsAbstract).
        /// </summary>
        /// <param name="element">The element, with its ownership in place.</param>
        private static void AssignRequiredValues(IElement element)
        {
            switch (element)
            {
                case IParameterMembership parameterMembership:
                    foreach (var parameter in parameterMembership.OwnedRelatedElement.OfType<IFeature>().Where(parameter => parameter.Direction == null))
                    {
                        parameter.Direction = parameterMembership.ParameterDirection();
                    }

                    break;
                case IEndFeatureMembership endFeatureMembership:
                    foreach (var end in endFeatureMembership.OwnedRelatedElement.OfType<IFeature>())
                    {
                        end.IsEnd = true;
                    }

                    break;
                case IDefinition { IsVariation: true } definition:
                    definition.IsAbstract = true;
                    break;
                case IUsage { IsVariation: true } usage:
                    usage.IsAbstract = true;
                    break;
            }
        }

        /// <summary>
        /// Queries whether a usage is parsed as referential, by the cases of SysML §8.2.2.6.2, note 1.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="usage">The usage, with its ownership in place.</param>
        /// <returns><c>true</c> when the usage is not composite.</returns>
        private static bool IsReferential(Synthesis synthesis, IUsage usage)
        {
            if (synthesis.ReferentialUsages.Contains(usage) || usage is IReferenceUsage or IAttributeUsage or IEventOccurrenceUsage || usage.Direction != null || usage.IsEnd)
            {
                return true;
            }

            return ((usage.OwningRelationship as IFeatureMembership)?.OwningRelatedElement as IType) switch
            {
                null or IAttributeDefinition or IAttributeUsage => true,
                IPortDefinition or IPortUsage => false,
                _ => usage is IPortUsage
            };
        }

        /// <summary>
        /// Converts the text a production assigns to the value of the property it is assigned to.
        /// </summary>
        /// <param name="tree">The syntax tree.</param>
        /// <param name="element">The element that holds the property.</param>
        /// <param name="assignment">The assignment.</param>
        /// <param name="text">The assigned text.</param>
        /// <returns>The value, <c>null</c> when the text does not denote a value of the property.</returns>
        private static object Convert(SyntaxTree tree, IElement element, SyntaxAssignment assignment, string text)
        {
            var token = tree.Tokens[assignment.TokenIndex];
            var represented = token.Text == text ? token.Value : text;

            return assignment.Property switch
            {
                "declaredName" or "declaredShortName" or "memberName" or "memberShortName" or "locale" or "language" => represented,
                "body" => TokenText.QueryCommentBody(text),
                "value" => element switch
                {
                    ILiteralString => represented,
                    ILiteralBoolean => bool.TryParse(text, out var flag) ? flag : null,
                    ILiteralInteger => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var integer) ? integer : null,
                    ILiteralRational => double.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var rational) && !double.IsInfinity(rational) ? rational : null,
                    _ => text
                },
                _ => text
            };
        }

        /// <summary>
        /// Creates the element of a node and records where it comes from.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="node">The node.</param>
        /// <returns>The element, <c>null</c> when the node names no concrete metaclass.</returns>
        private IElement Create(Synthesis synthesis, SyntaxNode node)
        {
            var element = SyntaxElementFactory.Create(node.Metaclass);

            if (element == null)
            {
                var tree = synthesis.Model.Tree;
                var (start, length) = tree.QuerySpan(node);

                synthesis.Model.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, $"The notation describes an element of '{node.Metaclass}', which is not a concrete metaclass.", tree.Source, start, length));

                return null;
            }

            element.Id = this.createIdentifier();
            element.ElementId = element.Id.ToString();

            synthesis.Model.Elements.Add(element);
            synthesis.Model.Origins[element] = node;

            if (element is IPortDefinition portDefinition and not IConjugatedPortDefinition)
            {
                synthesis.PortDefinitions.Add(portDefinition);
            }

            return element;
        }

        /// <summary>
        /// Applies one assignment of a production to the element it synthesizes.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="element">The element.</param>
        /// <param name="assignment">The assignment.</param>
        /// <param name="children">The elements created for nodes, to be synthesized next.</param>
        private void Apply(Synthesis synthesis, IElement element, SyntaxAssignment assignment, List<(SyntaxNode Node, IElement Element)> children)
        {
            switch (assignment.Value)
            {
                case SyntaxNode childNode:
                    var child = this.Create(synthesis, childNode);

                    if (child != null)
                    {
                        children.Add((childNode, child));
                        synthesis.Held[(element, assignment.Property)] = child;
                        Relate(synthesis, element, assignment, child);
                    }

                    break;
                case SyntaxPropertyReference { Property: SyntaxPropertyReference.This } when assignment.Property == OriginalPortDefinitionPath:
                    break;
                case SyntaxPropertyReference reference:
                    if (synthesis.Held.TryGetValue((element, reference.Property), out var held))
                    {
                        Relate(synthesis, element, assignment, held);
                    }
                    else
                    {
                        Report(synthesis, assignment, $"The production refers to the property '{reference.Property}', which it has not given an element.");
                    }

                    break;
                case QualifiedNameSyntax { IsConjugated: true } conjugatedName when element is IConjugatedPortTyping:
                    synthesis.Model.References.Add(new SyntaxReference(element, ConjugatedPortDefinition, conjugatedName));
                    break;
                case QualifiedNameSyntax name:
                    if (SyntaxElementFactory.Classify(element, assignment.Property) == SyntaxPropertyKind.Stored)
                    {
                        synthesis.Model.References.Add(new SyntaxReference(element, assignment.Property, name));
                    }
                    else
                    {
                        Report(synthesis, assignment, $"The property '{assignment.Property}' of {element.GetType().Name} does not hold a reference.");
                    }

                    break;
                case true when assignment.Property == IsReference && element is IUsage usage:
                    synthesis.ReferentialUsages.Add(usage);
                    break;
                case string text:
                    if (!SyntaxElementFactory.TryAssign(element, assignment.Property, Convert(synthesis.Model.Tree, element, assignment, text)))
                    {
                        var message = element is ILiteralInteger && text.All(char.IsDigit)
                            ? $"The integer '{text}' is larger than {int.MaxValue}, the largest a LiteralInteger of this model holds."
                            : $"'{text}' is not a value of the property '{assignment.Property}' of {element.GetType().Name}.";

                        Report(synthesis, assignment, message);
                    }

                    break;
                default:
                    if (!SyntaxElementFactory.TryAssign(element, assignment.Property, assignment.Value))
                    {
                        Report(synthesis, assignment, $"The property '{assignment.Property}' of {element.GetType().Name} cannot be set to '{assignment.Value}'.");
                    }

                    break;
            }
        }

        /// <summary>
        /// Relates an element to the element a production assigns to one of its properties: as owned, or as referenced.
        /// </summary>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="element">The element that holds the property.</param>
        /// <param name="assignment">The assignment.</param>
        /// <param name="value">The assigned element.</param>
        private static void Relate(Synthesis synthesis, IElement element, SyntaxAssignment assignment, IElement value)
        {
            var kind = assignment.Property switch
            {
                OwnedRelationship or OwnedRelatedElement => SyntaxPropertyKind.Stored,
                _ => SyntaxElementFactory.Classify(element, assignment.Property)
            };

            switch (kind)
            {
                case SyntaxPropertyKind.Stored when assignment.Property == OwnedRelationship && value is IRelationship ownedRelationship:
                    Own(synthesis, synthesis.OwnedRelationships, element, ownedRelationship);
                    break;
                case SyntaxPropertyKind.Stored when assignment.Property == OwnedRelatedElement && element is IRelationship:
                case SyntaxPropertyKind.OwnedRelatedElement when element is IRelationship:
                    Own(synthesis, synthesis.OwnedRelatedElements, (IRelationship)element, value);
                    break;
                case SyntaxPropertyKind.Stored when assignment.Property != OwnedRelationship && assignment.Property != OwnedRelatedElement && SyntaxElementFactory.TryAssign(element, assignment.Property, value):
                case SyntaxPropertyKind.Derived:
                    break;
                default:
                    Report(synthesis, assignment, $"The property '{assignment.Property}' of {element.GetType().Name} cannot hold an element of {value.GetType().Name}.");
                    break;
            }
        }

        /// <summary>
        /// Records that an owner owns an element, once.
        /// </summary>
        /// <typeparam name="TOwner">The type of the owner.</typeparam>
        /// <typeparam name="TOwned">The type of what is owned.</typeparam>
        /// <param name="synthesis">The synthesis in progress.</param>
        /// <param name="ownership">The owned elements by owner.</param>
        /// <param name="owner">The owner.</param>
        /// <param name="owned">The element.</param>
        private static void Own<TOwner, TOwned>(Synthesis synthesis, Dictionary<TOwner, List<TOwned>> ownership, TOwner owner, TOwned owned)
            where TOwned : IElement
        {
            if (!synthesis.Owned.Add(owned))
            {
                return;
            }

            if (!ownership.TryGetValue(owner, out var ownedElements))
            {
                ownedElements = [];
                ownership[owner] = ownedElements;
            }

            ownedElements.Add(owned);
        }

        /// <summary>
        /// The state of one synthesis.
        /// </summary>
        private sealed class Synthesis
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="Synthesis" /> class.
            /// </summary>
            /// <param name="model">The model being synthesized.</param>
            public Synthesis(SyntaxModel model)
            {
                this.Model = model;
            }

            /// <summary>
            /// Gets the model being synthesized.
            /// </summary>
            public SyntaxModel Model { get; }

            /// <summary>
            /// Gets the relationships each element owns, in the order of the notation.
            /// </summary>
            public Dictionary<IElement, List<IRelationship>> OwnedRelationships { get; } = [];

            /// <summary>
            /// Gets the related elements each relationship owns, in the order of the notation.
            /// </summary>
            public Dictionary<IRelationship, List<IElement>> OwnedRelatedElements { get; } = [];

            /// <summary>
            /// Gets the elements that have an owner.
            /// </summary>
            public HashSet<IElement> Owned { get; } = [];

            /// <summary>
            /// Gets the element a production assigned to a property of an element, for a later part of the production to refer to.
            /// </summary>
            public Dictionary<(IElement Element, string Property), IElement> Held { get; } = [];

            /// <summary>
            /// Gets the usages declared with the keyword <c>ref</c>.
            /// </summary>
            public HashSet<IUsage> ReferentialUsages { get; } = [];

            /// <summary>
            /// Gets the port definitions, whose conjugated port definition refers back to them.
            /// </summary>
            public List<IPortDefinition> PortDefinitions { get; } = [];
        }
    }
}
