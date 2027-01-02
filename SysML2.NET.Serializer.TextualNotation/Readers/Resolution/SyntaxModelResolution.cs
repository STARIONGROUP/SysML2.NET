// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxModelResolution.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Resolution
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Interactions;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.NameResolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    /// <summary>
    /// One run of the resolution over models read from texts: sets the property each name stands for, reports the names without a
    /// resolution and assigns what the notation leaves to the resolved names.
    /// </summary>
    internal sealed class SyntaxModelResolution : QualifiedNameResolution
    {
        /// <summary>
        /// The property of a dependency that holds its clients, of which a dependency has several.
        /// </summary>
        private const string Client = "client";

        /// <summary>
        /// The property of a dependency that holds its suppliers, of which a dependency has several.
        /// </summary>
        private const string Supplier = "supplier";

        /// <summary>
        /// The models being resolved.
        /// </summary>
        private readonly IReadOnlyCollection<SyntaxModel> models;

        /// <summary>
        /// The root namespace of each element asked for so far.
        /// </summary>
        private readonly Dictionary<IElement, IElement> rootElements = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxModelResolution" /> class.
        /// </summary>
        /// <param name="models">The models being resolved.</param>
        /// <param name="globalNamespace">The memberships of the other available root namespaces, or <c>null</c>.</param>
        /// <param name="impliedRelationshipProvider">The provider of implied specializations, or <c>null</c>.</param>
        /// <param name="cancellationToken">The token that cancels the resolution.</param>
        public SyntaxModelResolution(IReadOnlyCollection<SyntaxModel> models, IGlobalNamespace globalNamespace, IImpliedRelationshipProvider impliedRelationshipProvider, CancellationToken cancellationToken)
            : base(globalNamespace, impliedRelationshipProvider, false, cancellationToken)
        {
            this.models = models;
        }

        /// <summary>
        /// Gets the model whose name is being resolved, or <c>null</c> when none is.
        /// </summary>
        private SyntaxModel CurrentModel => (this.CurrentReference as SyntaxModelReference)?.Model;

        /// <summary>
        /// Resolves every reference of the models.
        /// </summary>
        public void Run()
        {
            var references = this.models
                .SelectMany(model => model.References.Select(reference => new SyntaxModelReference(model, reference)))
                .ToList();

            var reported = this.models.Distinct().ToDictionary(model => model, model => model.Diagnostics.Count);

            this.ResolveReferences(references, this.models.Where(model => model.Root != null).Select(model => model.Root));

            foreach (var reference in references.Where(reference => reference.Failure != null))
            {
                Report(reference, reference.Failure);
            }

            this.OrderDependencyEnds();

            foreach (var model in this.models)
            {
                this.RecordImpliedNames(model);
                AssignFlowFeatureDirections(model);
                this.AssignEndUsageConstancy(model);
            }

            foreach (var (model, count) in reported)
            {
                var ordered = model.Diagnostics.Skip(count).OrderBy(diagnostic => diagnostic.Start).ToList();

                model.Diagnostics.RemoveRange(count, ordered.Count);
                model.Diagnostics.AddRange(ordered);
            }
        }

        /// <summary>
        /// Queries what a relationship refers to, which is nothing while the name that gives it is being resolved (KerML
        /// §8.2.3.5.1: a name already pending resolution is not resolved again).
        /// </summary>
        /// <param name="owner">The relationship.</param>
        /// <param name="held">The element its property holds.</param>
        /// <returns>The element, or <c>null</c>.</returns>
        protected override IElement QueryReferredElement(IElement owner, IElement held)
        {
            return ReferenceEquals(this.CurrentReference?.Owner, owner) ? null : held;
        }

        /// <summary>
        /// Records that the model being resolved asked the global namespace for a name.
        /// </summary>
        /// <param name="name">The simple name.</param>
        protected override void RecordGlobalName(string name)
        {
            this.CurrentModel?.UsedGlobalNames.Add(name);
        }

        /// <summary>
        /// Records that the model being resolved looked into the root namespace of an element.
        /// </summary>
        /// <param name="element">The element, or <c>null</c>.</param>
        protected override void RecordUse(IElement element)
        {
            var model = this.CurrentModel;

            if (element == null || model == null)
            {
                return;
            }

            if (!this.rootElements.TryGetValue(element, out var root))
            {
                root = element;

                for (var owner = QueryOwner(root); owner != null; owner = QueryOwner(owner))
                {
                    root = owner;
                }

                this.rootElements[element] = root;
            }

            if (root is INamespace rootNamespace && !ReferenceEquals(rootNamespace, model.Root))
            {
                model.UsedRootNamespaces.Add(rootNamespace);
            }
        }

        /// <summary>
        /// Sets a property to the element that a name is resolved to.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="property">The name of the property.</param>
        /// <param name="target">The element, or <c>null</c>.</param>
        /// <returns><c>true</c> when the property can hold the element.</returns>
        protected override bool TryAssign(PendingReference reference, string property, IElement target)
        {
            return SyntaxElementFactory.TryAssign(reference.Owner, property, target);
        }

        /// <summary>
        /// Gives the feature of each flow end the direction that the feature it redefines has relative to the flow end
        /// (KerML §8.2.5.9.2, note 1; SysML §8.2.2.16, note 1), which the notation does not state.
        /// </summary>
        /// <param name="model">The model, with its names resolved.</param>
        private static void AssignFlowFeatureDirections(SyntaxModel model)
        {
            var flowFeatures = model.Elements
                .OfType<IFlowEnd>()
                .SelectMany(flowEnd => flowEnd.OwnedRelationship
                    .OfType<IFeatureMembership>()
                    .SelectMany(featureMembership => featureMembership.OwnedRelatedElement.OfType<IFeature>())
                    .Where(flowFeature => flowFeature.Direction == null)
                    .Select(flowFeature => (FlowEnd: flowEnd, Feature: flowFeature)));

            foreach (var (flowEnd, flowFeature) in flowFeatures)
            {
                var redefinedFeature = flowFeature.OwnedRelationship.OfType<IRedefinition>().FirstOrDefault()?.RedefinedFeature;

                if (redefinedFeature != null)
                {
                    flowFeature.Direction = flowEnd.DirectionOf(redefinedFeature);
                }
            }
        }

        /// <summary>
        /// Reports an error at the tokens of a qualified name.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="message">The message.</param>
        private static void Report(SyntaxModelReference reference, string message)
        {
            var tree = reference.Model.Tree;
            var name = reference.Name;
            var start = tree.Tokens[name.StartToken].Start;
            var end = name.EndToken > name.StartToken ? tree.Tokens[name.EndToken - 1].End : start;

            reference.Model.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, message, tree.Source, start, end - start));
        }

        /// <summary>
        /// Makes each end usage that may vary in time constant (SysML §8.2.2.6.2 note 2, deriveUsageMayTimeVary).
        /// </summary>
        /// <param name="model">The model.</param>
        private void AssignEndUsageConstancy(SyntaxModel model)
        {
            var endUsages = model.Elements
                .OfType<IUsage>()
                .Where(usage => usage is { IsEnd: true, IsConstant: false, IsPortion: false })
                .ToList();

            if (endUsages.Count == 0)
            {
                return;
            }

            model.UsedGlobalNames.UnionWith(["Occurrences", "Links", "Actions"]);

            var occurrence = this.QueryLibraryType("Occurrences", "Occurrence");

            if (occurrence == null)
            {
                return;
            }

            IType[] invariantLinks = [this.QueryLibraryType("Links", "SelfLink"), this.QueryLibraryType("Occurrences", "HappensLink")];
            var action = this.QueryLibraryType("Actions", "Action");

            var varying = endUsages
                .Where(usage => (usage.OwningRelationship as IFeatureMembership)?.OwningRelatedElement is IType owningType && this.QueryAllGeneralTypes(owningType).Contains(occurrence));

            foreach (var usage in varying)
            {
                var generals = this.QueryAllGeneralTypes(usage);

                usage.IsConstant = !invariantLinks.Any(generals.Contains) && !(usage.IsComposite && generals.Contains(action));
            }
        }

        /// <summary>
        /// Gives each dependency its clients and its suppliers in the order of the text, whichever name was resolved first.
        /// </summary>
        private void OrderDependencyEnds()
        {
            foreach (var (owner, ownerReferences) in this.ReferencesByOwner)
            {
                if (owner is IDependency dependency)
                {
                    Order(dependency.Client, Client, ownerReferences);
                    Order(dependency.Supplier, Supplier, ownerReferences);
                }
            }

            static void Order(List<IElement> ends, string property, List<PendingReference> references)
            {
                ends.Clear();
                ends.AddRange(references.Where(reference => reference.Property == property && reference.Target != null).Select(reference => reference.Target));
            }
        }

        /// <summary>
        /// Queries a type of a model library by the name of its package and its own name.
        /// </summary>
        /// <param name="packageName">The name of the library package.</param>
        /// <param name="typeName">The name of the type.</param>
        /// <returns>The type, or <c>null</c> when the library is not available.</returns>
        private IType QueryLibraryType(string packageName, string typeName)
        {
            var package = this.ResolveGlobal(packageName);
            var membership = package != null && this.QueryMemberElement(package) is INamespace library ? this.LookupOwned(library, typeName, Reach.Public) : null;

            return membership == null ? null : this.QueryMemberElement(membership) as IType;
        }

        /// <summary>
        /// Records, beside a model, the name each feature without one takes from the feature it redefines by position.
        /// </summary>
        /// <param name="model">The model.</param>
        private void RecordImpliedNames(SyntaxModel model)
        {
            model.ImpliedNames.Clear();

            var unnamedFeatures = model.Elements
                .OfType<IFeature>()
                .Where(feature => feature is { DeclaredName: null, DeclaredShortName: null }
                    && (feature.IsEnd || feature.OwningRelationship is IReturnParameterMembership)
                    && feature.OwnedRelationship.OfType<IRedefinition>().FirstOrDefault() == null);

            foreach (var feature in unnamedFeatures)
            {
                var (name, shortName) = this.TryQueryImpliedNames(feature);

                if ((name ?? shortName) is { } impliedName)
                {
                    model.ImpliedNames[feature] = impliedName;
                }
            }
        }
    }
}
