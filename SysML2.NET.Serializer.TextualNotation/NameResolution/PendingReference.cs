// -------------------------------------------------------------------------------------------------
// <copyright file="PendingReference.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.NameResolution
{
    using System.Collections.Generic;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.FeatureValues;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    /// <summary>
    /// A qualified name that a relationship holds, with the state of its resolution.
    /// </summary>
    internal class PendingReference
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PendingReference" /> class.
        /// </summary>
        /// <param name="owner">The relationship that holds the property.</param>
        /// <param name="property">The name of the property in the abstract syntax.</param>
        /// <param name="name">The qualified name.</param>
        public PendingReference(IElement owner, string property, QualifiedNameSyntax name)
        {
            this.Owner = owner;
            this.Property = property;
            this.Name = name;
            this.ValuedFeatures = QueryValuedFeatures(owner);
        }

        /// <summary>
        /// Gets the relationship that holds the property.
        /// </summary>
        public IElement Owner { get; }

        /// <summary>
        /// Gets the name of the property in the abstract syntax.
        /// </summary>
        public string Property { get; }

        /// <summary>
        /// Gets the qualified name.
        /// </summary>
        public QualifiedNameSyntax Name { get; }

        /// <summary>
        /// Gets the features in whose values the name is, the innermost first.
        /// </summary>
        public IReadOnlyList<IFeature> ValuedFeatures { get; }

        /// <summary>
        /// Gets or sets a value indicating whether the name is resolved only by what every reading of KerML §8.2.3.5 and
        /// §8.3.2.4.5 finds and a reader of the text sees: without the features in whose values it is, a name that two imports
        /// share or a filter covers, the other imports beside it and, for a redefined feature, the implied general types.
        /// </summary>
        public bool IsReadStrictly { get; set; }

        /// <summary>
        /// Gets or sets the state of the resolution.
        /// </summary>
        public ReferenceState State { get; set; }

        /// <summary>
        /// Gets or sets the element the name of an import was resolved to while another name it leaned on had no answer.
        /// </summary>
        public IElement ProvisionalTarget { get; set; }

        /// <summary>
        /// Gets or sets the element the name is resolved to, <c>null</c> while it has none.
        /// </summary>
        public IElement Target { get; set; }

        /// <summary>
        /// Gets or sets what is reported when the name stays without a resolution, <c>null</c> when it has one.
        /// </summary>
        public string Failure { get; set; }

        /// <summary>
        /// Queries the features in whose values an element is.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The features, the innermost first.</returns>
        private static List<IFeature> QueryValuedFeatures(IElement element)
        {
            var valuedFeatures = new List<IFeature>();

            for (var current = element; current != null; current = QualifiedNameResolution.QueryOwner(current))
            {
                if (current is IFeatureValue { OwningRelatedElement: IFeature valuedFeature })
                {
                    valuedFeatures.Add(valuedFeature);
                }
            }

            return valuedFeatures;
        }
    }
}
