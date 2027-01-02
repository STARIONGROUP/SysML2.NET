// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxModel.cs" company="Starion Group S.A.">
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
    using System.Linq;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    /// <summary>
    /// The model elements synthesized from a syntax tree, with the names that still have to be resolved.
    /// </summary>
    public class SyntaxModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SyntaxModel" /> class.
        /// </summary>
        /// <param name="tree">The syntax tree the model is synthesized from.</param>
        public SyntaxModel(SyntaxTree tree)
        {
            this.Tree = tree;
            this.Diagnostics.AddRange(tree.Diagnostics);
        }

        /// <summary>
        /// Gets the syntax tree the model is synthesized from.
        /// </summary>
        public SyntaxTree Tree { get; }

        /// <summary>
        /// Gets or sets the root namespace, <c>null</c> when the text does not parse.
        /// </summary>
        public INamespace Root { get; set; }

        /// <summary>
        /// Gets the synthesized elements, an owner before what it owns.
        /// </summary>
        public List<IElement> Elements { get; } = [];

        /// <summary>
        /// Gets the syntax node each element is synthesized from.
        /// </summary>
        public Dictionary<IElement, SyntaxNode> Origins { get; } = [];

        /// <summary>
        /// Gets the properties that the notation gives as a qualified name.
        /// </summary>
        public List<SyntaxReference> References { get; } = [];

        /// <summary>
        /// Gets the name that name resolution derives for a feature without one from the feature it redefines by position (KerML §8.4.2).
        /// </summary>
        public Dictionary<IElement, string> ImpliedNames { get; } = [];

        /// <summary>
        /// Gets the other root namespaces in which name resolution looked for the names of this model.
        /// </summary>
        public HashSet<INamespace> UsedRootNamespaces { get; } = [];

        /// <summary>
        /// Gets the names that name resolution looked for in the global namespace, found or not.
        /// </summary>
        public HashSet<string> UsedGlobalNames { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// Gets what is wrong with the text, the diagnostics of the syntax tree first.
        /// </summary>
        public List<TextualNotationDiagnostic> Diagnostics { get; } = [];

        /// <summary>
        /// Gets a value indicating whether the model has a root namespace and no error is reported.
        /// </summary>
        public bool IsValid => this.Root != null && this.Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error);
    }
}
