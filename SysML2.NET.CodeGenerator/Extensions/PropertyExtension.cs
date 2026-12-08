// ------------------------------------------------------------------------------------------------
// <copyright file="PropertyExtension.cs" company="Starion Group S.A.">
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
    using System.Text.RegularExpressions;

    using uml4net.Classification;
    using uml4net.CommonStructure;
    using uml4net.Extensions;
    using uml4net.SimpleClassifiers;
    using uml4net.StructuredClassifiers;
    using uml4net.Values;

    /// <summary>
    /// Extension class for the <see cref="IProperty"/> 
    /// </summary>
    public static class PropertyExtension
    {
        /// <summary>
        /// Matches the OCL filters and the whitespace that a derivation navigation path ignores
        /// </summary>
        private static readonly Regex NavigationNoise = new(@"->\s*(select|reject)\s*\([^()]*\)|\s+", RegexOptions.None, TimeSpan.FromSeconds(1));

        /// <summary>
        /// Matches a dot-separated sequence of property names
        /// </summary>
        private static readonly Regex NavigationPath = new(@"^[A-Za-z]\w*(\.[A-Za-z]\w*)*$", RegexOptions.None, TimeSpan.FromSeconds(1));

        /// <summary>
        /// The stored relationship property read by the derivation of a derived property whose derivation is not a navigation path, keyed by the qualified name of the derived property
        /// </summary>
        /// <remarks>
        /// KerML <c>deriveFeatureType</c>: <c>type = closure(typingFeatures()).typing.type</c>, minus redundant supertypes.
        /// </remarks>
        private static readonly Dictionary<string, (string Metaclass, string Property)> NonNavigationalDerivationSources = new()
        {
            ["Feature::type"] = ("FeatureTyping", "type")
        };

        /// <summary>
        /// Gets the name of the property.
        /// </summary>
        /// <param name="property">The <see cref="IProperty"/></param>
        /// <returns>The <see cref="IProperty.Name"/> with the first letter lowered case in case of derived property, in upper case otherwise</returns>
        public static string QueryPropertyNameBasedOnUmlProperties(this IProperty property)
        {
            ArgumentNullException.ThrowIfNull(property);

            return property.IsDerived || property.IsDerivedUnion ? property.Name.LowerCaseFirstLetter() : property.Name.CapitalizeFirstLetter();
        }

        /// <summary>
        /// Asserts that the property is one of the part of a Composite Aggregation that is not derived
        /// </summary>
        /// <param name="property">The property to check</param>
        /// <exception cref="ArgumentNullException">If the provided <see cref="IProperty"/> is null</exception>
        /// <returns>True if the property is composite and not derived or if the opposite property is Composite and not derived</returns>
        public static bool QueryPropertyIsPartOfNonDerivedCompositeAggregation(this IProperty property)
        {
            ArgumentNullException.ThrowIfNull(property);

            if (property.IsComposite && !property.IsDerived)
            {
                return true;
            }

            return property.Opposite is { IsComposite: true, IsDerived: false };
        }

        /// <summary>
        /// Queries the content of a IF statement for non-empty values
        /// </summary>
        /// <param name="property">The property that have to be used to produce the content</param>
        /// <param name="variableName">The name of the name</param>
        /// <returns>The If Statement content</returns>
        public static string QueryIfStatementContentForNonEmpty(this IProperty property, string variableName)
        {
            var propertyName = property.QueryPropertyNameBasedOnUmlProperties();

            if (property.QueryIsEnumerable())
            {
                return $"{variableName}.Current != null";
            }

            if (property.QueryIsReferenceType())
            {
                return $"{variableName}.{propertyName} != null";
            }

            if (property.QueryIsNullableAndNotString())
            {
                return  $"{variableName}.{propertyName}.HasValue";
            }

            if (property.QueryIsString())
            {
                return $"!string.IsNullOrWhiteSpace({variableName}.{propertyName})";
            }

            if (property.QueryIsBool())
            {
                return $"{variableName}.{propertyName}";
            }

            if (property.QueryIsEnum())
            {
                var defaultValue = property.QueryIsEnumPropertyWithDefaultValue() ? $"{property.Type.QueryFullyQualifiedTypeName()}.{property.QueryDefaultValueAsString().CapitalizeFirstLetter()}" : ((IEnumeration)property.Type).OwnedLiteral[0].Name;
                return $"{variableName}.{propertyName} != {defaultValue}";
            }

            return "THIS WILL PRODUCE COMPILE ERROR";
        }

        /// <summary>
        /// Finds the minimal set of subclasses of <paramref name="rootClass"/> (including <paramref name="rootClass"/>
        /// itself) that <b>directly</b> redefine <paramref name="property"/> with a <c>&lt;defaultValue&gt;</c>
        /// equal to <paramref name="literalTriggerValue"/>. Used by the textual-notation codegen to suppress
        /// emission of a <c>?= 'literal'</c> keyword when the property's runtime value matches the
        /// metamodel default for the concrete subtype.
        /// <para>"Minimal" means: if a class C is in the set and any of C's ancestors is also in the set, C
        /// is removed (the C# <c>is</c> check on the ancestor already matches C at runtime).</para>
        /// <para>Comparison of <paramref name="literalTriggerValue"/> to the property's <c>defaultValue</c> is
        /// done via <see cref="QueryDefaultValueAsString"/>, which already normalises booleans
        /// (<c>"true"</c> / <c>"false"</c>), enum literals, integers, and strings.</para>
        /// </summary>
        /// <param name="property">The base property whose redefinitions are being scanned (e.g. <c>Usage::isReference</c>).</param>
        /// <param name="rootClass">The metaclass under which to scan (typically the textual rule's effective target).</param>
        /// <param name="literalTriggerValue">The default-value string that should trigger inclusion in the exclusion set (e.g. <c>"true"</c>).</param>
        /// <returns>The minimal list of redefining classes; empty when no subclass redefines with the matching default.</returns>
        public static IReadOnlyList<IClass> QuerySubclassesWithMatchingDefault(this IProperty property, IClass rootClass, string literalTriggerValue)
        {
            ArgumentNullException.ThrowIfNull(property);
            ArgumentNullException.ThrowIfNull(rootClass);
            ArgumentException.ThrowIfNullOrWhiteSpace(literalTriggerValue);

            var allClasses = rootClass.Cache.Values.OfType<IClass>();
            var introducers = new List<IClass>();

            foreach (var candidateClass in allClasses)
            {
                if (candidateClass != rootClass && !candidateClass.QueryAllGeneralClassifiers().Contains(rootClass))
                {
                    continue;
                }

                foreach (var ownedAttribute in candidateClass.OwnedAttribute)
                {
                    if (!string.Equals(ownedAttribute.Name, property.Name, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var defaultValueAsString = ownedAttribute.QueryDefaultValueAsString();

                    if (string.Equals(defaultValueAsString, literalTriggerValue, StringComparison.OrdinalIgnoreCase))
                    {
                        introducers.Add(candidateClass);
                        break;
                    }
                }
            }

            // Reduce to the minimal set: drop any class whose ancestor is already present, because the
            // C# `poco is not IAncestor` check at runtime already covers the descendant.
            return introducers
                .Where(candidate => !introducers.Any(other => other != candidate && candidate.QueryAllGeneralClassifiers().Contains(other)))
                .ToList();
        }

        /// <summary>
        /// Returns every <see cref="IConstraint"/> from the owning class's <c>OwnedRule</c> that
        /// applies to the given derived <see cref="IProperty"/>. The XMI shipped with this
        /// project links derivation rules to the owning class (not the specific attribute) and uses
        /// the naming convention <c>derive{ClassName}{PropertyName}</c>; both signals are honoured.
        /// </summary>
        /// <param name="property">The property to query. Must not be <see langword="null"/>.</param>
        /// <returns>An enumerable of constraining <see cref="IConstraint"/>s; empty when none apply.</returns>
        public static IEnumerable<IConstraint> QueryOwnedConstraints(this IProperty property)
        {
            ArgumentNullException.ThrowIfNull(property);

            if (property.Owner is not IClass owningClass)
            {
                return [];
            }

            var explicitMatches = owningClass.OwnedRule
                .Where(rule => rule.ConstrainedElement.Contains(property))
                .ToList();

            if (explicitMatches.Count > 0)
            {
                return explicitMatches;
            }

            var expectedDeriveName = "derive" + owningClass.Name + property.Name.CapitalizeFirstLetter();

            return owningClass.OwnedRule
                .Where(rule => string.Equals(rule.Name, expectedDeriveName, StringComparison.Ordinal));
        }

        /// <summary>
        /// Returns every <see cref="IConstraint"/> directly owned by the given <see cref="IOperation"/>
        /// via its <c>OwnedRule</c> namespace facet. Used by the Extend code-generation template to
        /// surface the operation's constraint(s) as XML <c>&lt;remarks&gt;</c> blocks.
        /// </summary>
        /// <param name="operation">The operation to query. Must not be <see langword="null"/>.</param>
        /// <returns>An enumerable of <see cref="IConstraint"/>s; empty when none are declared.</returns>
        public static IEnumerable<IConstraint> QueryOwnedConstraints(this IOperation operation)
        {
            ArgumentNullException.ThrowIfNull(operation);

            return operation.OwnedRule;
        }

        /// <param name="property">The <see cref="IProperty"/> to inspect</param>
        extension(IProperty property)
        {
            /// <summary>
            /// Queries whether the <paramref name="property"/>, redefined in the <paramref name="classContext"/>, is still serialized under its own name.
            /// </summary>
            /// <param name="classContext">The <see cref="IClass"/> being generated</param>
            /// <returns><c>true</c> when the property is non-derived and is redefined in the context by a property of another name</returns>
            /// <remarks>
            /// KerML §10.4.5 serializes a redefined property when its name differs from the redefining one.
            /// </remarks>
            public bool QueryIsSerializedRedefinition(IClass classContext)
            {
                return !property.IsDerived && !property.IsDerivedUnion
                       && property.TryQueryRedefinedByProperty(classContext, out var redefinition)
                       && redefinition.Name != property.Name;
            }

            /// <summary>
            /// Queries the role the <paramref name="property"/> plays when an instance of the <paramref name="classContext"/> is serialized.
            /// </summary>
            /// <param name="classContext">The <see cref="IClass"/> being generated</param>
            /// <returns>The <see cref="SerializedPropertyKind"/>, or <c>null</c> when a redefinition of the same name carries the value</returns>
            public SerializedPropertyKind? QuerySerializedPropertyKind(IClass classContext)
            {
                var isDerived = property.IsDerived || property.IsDerivedUnion;

                if (!property.TryQueryRedefinedByProperty(classContext, out var redefinition))
                {
                    return isDerived ? SerializedPropertyKind.Derived : SerializedPropertyKind.Stored;
                }

                if (redefinition.Name == property.Name)
                {
                    return null;
                }

                if (isDerived)
                {
                    return SerializedPropertyKind.RedefinedDerived;
                }

                return property.QueryIsDerivedByRedefinition(classContext) ? SerializedPropertyKind.DerivedAlias : SerializedPropertyKind.StoredAlias;
            }

            /// <summary>
            /// Queries the C# expression that reads or assigns the <paramref name="property"/> on an instance of the <paramref name="classContext"/>.
            /// </summary>
            /// <param name="classContext">The <see cref="IClass"/> being generated</param>
            /// <param name="variable">The name of the variable that holds the instance</param>
            /// <param name="modelNamespace">The root namespace of the instance's interfaces, such as <c>SysML2.NET.Core.DTO</c></param>
            /// <returns>The member access, cast to the interface that owns the property when the class implements it explicitly</returns>
            public string QueryMemberAccessor(IClass classContext, string variable, string modelNamespace)
            {
                var memberName = property.QueryPropertyNameBasedOnUmlProperties();

                if (property.QuerySerializedPropertyKind(classContext) is not (SerializedPropertyKind.StoredAlias or SerializedPropertyKind.DerivedAlias or SerializedPropertyKind.RedefinedDerived))
                {
                    return $"{variable}.{memberName}";
                }

                var owner = (INamedElement)property.Owner;

                return $"(({modelNamespace}.{owner.QueryNamespace()}.I{owner.Name}){variable}).{memberName}";
            }

            /// <summary>
            /// Queries the properties that the <paramref name="property"/> redefines or subsets, directly or transitively.
            /// </summary>
            /// <returns>The redefined and subsetted properties, the <paramref name="property"/> itself excluded</returns>
            public IReadOnlyCollection<IProperty> QueryRedefinedAndSubsettedClosure()
            {
                var closure = new HashSet<IProperty>();
                var pending = new Queue<IProperty>([property]);

                while (pending.Count > 0)
                {
                    var current = pending.Dequeue();

                    foreach (var general in current.RedefinedProperty.Concat(current.SubsettedProperty).Where(closure.Add))
                    {
                        pending.Enqueue(general);
                    }
                }

                return closure;
            }

            /// <summary>
            /// Queries whether the <paramref name="property"/> is a relationship end, its redefinition and subsetting closure reaching <c>Relationship::relatedElement</c>.
            /// </summary>
            /// <returns><c>true</c> when the <paramref name="property"/> is a relationship end</returns>
            public bool QueryIsRelationshipEnd()
            {
                return property.QueryRedefinedAndSubsettedClosure()
                    .Any(general => general is { Name: "relatedElement", Owner: INamedElement { Name: "Relationship" } });
            }

            /// <summary>
            /// Queries the properties navigated by the derivation of the <paramref name="property"/>, each resolved to its redefinition in the type it is navigated from.
            /// </summary>
            /// <param name="classContext">The <see cref="IClass"/> the navigation starts from</param>
            /// <returns>The navigated properties, in navigation order</returns>
            /// <exception cref="InvalidOperationException">When the derivation is not a navigation path, or names a property its source type lacks</exception>
            public IReadOnlyList<IProperty> QueryDerivationPath(IClass classContext)
            {
                var qualifiedName = $"{((INamedElement)property.Owner).Name}::{property.Name}";

                var derivation = property.QueryOwnedConstraints()
                    .SelectMany(constraint => constraint.Specification.OfType<IOpaqueExpression>())
                    .SelectMany(expression => expression.Body)
                    .FirstOrDefault() ?? throw new InvalidOperationException($"{qualifiedName} has no derivation");

                var navigation = NavigationNoise.Replace(derivation[(derivation.IndexOf('=') + 1)..], string.Empty);

                if (!NavigationPath.IsMatch(navigation))
                {
                    throw new InvalidOperationException($"The derivation of {qualifiedName} is not a navigation path: {derivation}");
                }

                var path = new List<IProperty>();
                var sourceType = classContext;

                foreach (var segment in navigation.Split('.'))
                {
                    var step = sourceType?.QueryAllProperties().SingleOrDefault(candidate => candidate.Name == segment)
                               ?? throw new InvalidOperationException($"The derivation of {qualifiedName} navigates {segment}, which {sourceType?.Name ?? "a non-class type"} lacks");

                    if (step.TryQueryRedefinedByProperty(sourceType, out var redefinition))
                    {
                        step = redefinition;
                    }

                    path.Add(step);
                    sourceType = step.Type as IClass;
                }

                return path;
            }

            /// <summary>
            /// Queries the stored relationship properties that hold the values the <paramref name="property"/> reads, one per concrete relationship metaclass that stores them.
            /// </summary>
            /// <returns>The concrete relationship metaclasses with their storing property, ordered by metaclass name</returns>
            /// <exception cref="InvalidOperationException">When the values of the <paramref name="property"/> are not known to be stored by a relationship</exception>
            public IReadOnlyList<(IClass Metaclass, IProperty Property)> QueryStoringRelationshipProperties()
            {
                var source = property.QueryStoredSource();
                var sourceOwner = (IClass)source.Owner;

                return sourceOwner.Cache.Values.OfType<IClass>()
                    .Where(candidate => !candidate.IsAbstract && (candidate == sourceOwner || candidate.QueryAllGeneralClassifiers().Contains(sourceOwner)))
                    .Select(candidate => (Metaclass: candidate, Property: source.QueryStoringPropertyIn(candidate)))
                    .Where(storing => storing.Property != null)
                    .OrderBy(storing => storing.Metaclass.Name, StringComparer.Ordinal)
                    .ToList();
            }

            /// <summary>
            /// Queries the stored relationship property whose values the <paramref name="property"/> reads: itself when stored, otherwise the source of its derivation.
            /// </summary>
            /// <returns>The stored property, owned by a relationship metaclass</returns>
            /// <exception cref="InvalidOperationException">When no stored relationship property is known to hold the values of the <paramref name="property"/></exception>
            private IProperty QueryStoredSource()
            {
                var qualifiedName = $"{((INamedElement)property.Owner).Name}::{property.Name}";

                var source = property.IsDerived || property.IsDerivedUnion
                    ? QueryNonNavigationalDerivationSource(property) ?? throw new InvalidOperationException($"No stored property is known to hold the values of {qualifiedName}")
                    : property;

                return source.Owner is IClass owner && owner.QueryIsRelationship()
                    ? source
                    : throw new InvalidOperationException($"The values of {qualifiedName} are not stored by a relationship");
            }

            /// <summary>
            /// Queries the property that stores the value of the <paramref name="property"/> in the <paramref name="classContext"/>, following a redefinition under another stored name.
            /// </summary>
            /// <param name="classContext">The concrete <see cref="IClass"/> that stores the value</param>
            /// <returns>The storing property, or <c>null</c> when the <paramref name="classContext"/> does not store the value</returns>
            private IProperty QueryStoringPropertyIn(IClass classContext)
            {
                return property.QuerySerializedPropertyKind(classContext) switch
                {
                    SerializedPropertyKind.Stored => property,
                    SerializedPropertyKind.StoredAlias when property.TryQueryRedefinedByProperty(classContext, out var redefinition) => redefinition,
                    _ => null
                };
            }
        }

        /// <summary>
        /// Queries the stored property read by the derivation of the <paramref name="derivedProperty"/> or of a property it redefines, when that derivation is not a navigation path
        /// </summary>
        /// <param name="derivedProperty">The derived <see cref="IProperty"/></param>
        /// <returns>The stored property, or <c>null</c> when none is known</returns>
        private static IProperty QueryNonNavigationalDerivationSource(IProperty derivedProperty)
        {
            IEnumerable<IProperty> candidates = [derivedProperty, .. derivedProperty.QueryRedefinedAndSubsettedClosure()];

            var source = candidates
                .Select(candidate => NonNavigationalDerivationSources.GetValueOrDefault($"{((INamedElement)candidate.Owner).Name}::{candidate.Name}"))
                .FirstOrDefault(candidate => candidate.Metaclass != null);

            return source.Metaclass == null
                ? null
                : derivedProperty.Cache.Values.OfType<IClass>()
                    .Single(candidate => candidate.Name == source.Metaclass)
                    .OwnedAttribute.Single(candidate => candidate.Name == source.Property);
        }
    }
}
