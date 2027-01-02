// ------------------------------------------------------------------------------------------------
// <copyright file="ServiceCollectionExtensions.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Semantics.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;

    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Semantics.Implied.Guards;
    using SysML2.NET.Semantics.Implied.Rules;

    /// <summary>
    /// Registers the semantics layer with a dependency-injection container.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Gets the hand-written <see cref="IImpliedRuleGuard" /> implementations declared by the semantics assembly.
        /// </summary>
        /// <remarks>
        /// The parameterless-constructor filter is what excludes <see cref="GeneratedRuleGuard" />, whose
        /// instances carry a constraint name and predicate supplied by the generated table.
        /// </remarks>
        private static IEnumerable<Type> HandWrittenGuardTypes =>
            typeof(IImpliedRuleGuard).Assembly
                .GetTypes()
                .Where(type => type.IsClass
                               && !type.IsAbstract
                               && typeof(IImpliedRuleGuard).IsAssignableFrom(type)
                               && type.GetConstructor(Type.EmptyTypes) != null);

        /// <summary>
        /// Registers the implied-relationship services with their default configuration.
        /// </summary>
        /// <param name="services">The service collection to register with.</param>
        /// <returns>The same service collection, to allow chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="services" /> is null.</exception>
        /// <remarks>
        /// An <see cref="ILibraryTypeIndex" /> is NOT registered here: only the caller knows where the model
        /// libraries were loaded from, so it must register one built from its own loaded Namespaces.
        /// </remarks>
        public static IServiceCollection AddSysML2Semantics(this IServiceCollection services) => services.AddSysML2Semantics(_ => { });

        /// <summary>
        /// Registers the implied-relationship services with a caller-supplied configuration.
        /// </summary>
        /// <param name="services">The service collection to register with.</param>
        /// <param name="configure">The delegate configuring the options.</param>
        /// <returns>The same service collection, to allow chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when either argument is null.</exception>
        public static IServiceCollection AddSysML2Semantics(this IServiceCollection services, Action<ImpliedRelationshipOptions> configure)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (configure == null)
            {
                throw new ArgumentNullException(nameof(configure));
            }

            var options = new ImpliedRelationshipOptions();
            configure(options);

            services.AddSingleton(options);
            services.AddScoped<IImpliedRelationshipFactory, ImpliedRelationshipFactory>();
            services.AddScoped(CreateTypeQueries);
            services.AddScoped<IImpliedSpecializationReducer, ImpliedSpecializationReducer>();
            services.AddScoped<IImpliedRuleGuardRegistry>(serviceProvider => new ImpliedRuleGuardRegistry(serviceProvider.GetServices<IImpliedRuleGuard>()));
            services.AddScoped<ImpliedRelationshipProvider>();
            services.AddScoped(CreateProvider);
            services.AddScoped(serviceProvider => new Lazy<IImpliedRelationshipProvider>(serviceProvider.GetRequiredService<IImpliedRelationshipProvider>));
            services.AddSingleton<IImpliedRelationshipProviderFactory, ImpliedRelationshipProviderFactory>();

            services.AddImpliedRelationshipRule<VariationUsageSpecializationRule>();
            services.AddImpliedRelationshipRule<VariationDefinitionSpecializationRule>();
            services.AddImpliedRelationshipRule<FeatureEndRedefinitionRule>();
            services.AddImpliedRelationshipRule<FeatureResultRedefinitionRule>();
            services.AddImpliedRelationshipRule<PayloadFeatureRedefinitionRule>();
            services.AddImpliedRelationshipRule<RenderingUsageRedefinitionRule>();
            services.AddImpliedRelationshipRule<ActionUsageStateActionRedefinitionRule>();
            services.AddImpliedRelationshipRule<ForLoopActionUsageVarRedefinitionRule>();
            services.AddImpliedRelationshipRule<AssignmentActionUsageStartingAtRedefinitionRule>();
            services.AddImpliedRelationshipRule<AssignmentActionUsageAccessedFeatureRedefinitionRule>();
            services.AddImpliedRelationshipRule<AssignmentActionUsageReferentRedefinitionRule>();
            services.AddImpliedRelationshipRule<FeatureChainExpressionTargetRedefinitionRule>();
            services.AddImpliedRelationshipRule<FeatureChainExpressionSourceTargetRedefinitionRule>();
            services.AddImpliedRelationshipRule<FeatureFlowFeatureRedefinitionRule>();
            services.AddImpliedRelationshipRule<FeatureParameterRedefinitionRule>();
            services.AddImpliedRelationshipRule<RequirementUsageObjectiveRedefinitionRule>();

            // Constraints whose OCL selects BETWEEN two library Features by a condition, which the
            // single-target generated table cannot express.
            services.AddImpliedRelationshipRule<AssertConstraintUsageSpecializationRule>();
            services.AddImpliedRelationshipRule<SatisfyRequirementUsageSpecializationRule>();
            services.AddImpliedRelationshipRule<IfActionUsageSpecializationRule>();
            services.AddImpliedRelationshipRule<InvariantSpecializationRule>();

            // Constraints whose OCL calls specializes(…) rather than specializesFromLibrary(…), or whose
            // Relationship KIND the OCL leaves to the specification prose.
            services.AddImpliedRelationshipRule<ConstructorExpressionSpecializationRule>();
            services.AddImpliedRelationshipRule<ConstructorExpressionResultSpecializationRule>();
            services.AddImpliedRelationshipRule<InvocationExpressionSpecializationRule>();
            services.AddImpliedRelationshipRule<FeatureReferenceExpressionResultSpecializationRule>();
            services.AddImpliedRelationshipRule<InvocationExpressionBehaviorResultSpecializationRule>();
            services.AddImpliedRelationshipRule<SelectExpressionResultSpecializationRule>();
            services.AddImpliedRelationshipRule<IndexExpressionResultSpecializationRule>();
            services.AddImpliedRelationshipRule<FeatureValuationSpecializationRule>();
            services.AddImpliedRelationshipRule<ConstraintUsageRequirementConstraintSpecializationRule>();
            services.AddImpliedRelationshipRule<PartUsageActorSpecializationRule>();
            services.AddImpliedRelationshipRule<OccurrenceDefinitionMultiplicitySpecializationRule>();
            services.AddImpliedRelationshipRule<TransitionUsageTransitionFeatureSpecializationRule>();
            services.AddImpliedRelationshipRule<FeatureOwnedCrossFeatureSpecializationRule>();
            services.AddImpliedRelationshipRule<FeatureOwnedCrossFeatureRedefinitionSpecializationRule>();

            // Chain-subsetting constraints: the Subsetting's general is a SYNTHESIZED feature chain.
            services.AddImpliedRelationshipRule<DecisionNodeOutgoingSuccessionSpecializationRule>();
            services.AddImpliedRelationshipRule<MergeNodeIncomingSuccessionSpecializationRule>();
            services.AddImpliedRelationshipRule<FeatureChainExpressionResultSpecializationRule>();
            services.AddImpliedRelationshipRule<TransitionUsagePayloadSpecializationRule>();

            // The mechanically translatable guards come from the generator; only the shapes its parser
            // deliberately declines are hand-written.
            foreach (var generatedGuard in GeneratedImpliedRuleGuards.All)
            {
                services.AddSingleton(generatedGuard);
            }

            foreach (var guardType in HandWrittenGuardTypes)
            {
                services.AddScoped(typeof(IImpliedRuleGuard), guardType);
            }

            return services;
        }

        /// <summary>
        /// Registers model libraries that do not change, with an <see cref="ILibraryTypeIndex" /> of their Types unless one is
        /// registered already.
        /// </summary>
        /// <param name="services">The service collection to register with.</param>
        /// <param name="fixedLibraries">The libraries.</param>
        /// <returns>The same service collection, to allow chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when either argument is null.</exception>
        /// <exception cref="InvalidOperationException">Thrown when fixed libraries are registered already.</exception>
        /// <remarks>
        /// What is computed about the libraries is kept by the container and lives as long as it does. An application whose user
        /// sessions share nothing therefore builds a container with its own copy of the libraries for each session.
        /// </remarks>
        public static IServiceCollection AddFixedLibraries(this IServiceCollection services, FixedLibraries fixedLibraries)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (fixedLibraries == null)
            {
                throw new ArgumentNullException(nameof(fixedLibraries));
            }

            if (services.Any(descriptor => descriptor.ServiceType == typeof(FixedLibraries)))
            {
                throw new InvalidOperationException("The fixed libraries are registered once, all together.");
            }

            services.TryAddSingleton(fixedLibraries.TypeIndex);
            services.AddSingleton(fixedLibraries);
            services.AddSingleton(_ => new ImpliedSpecializationCache(fixedLibraries.Contains));
            services.AddSingleton(_ => new TypeQueryCache(fixedLibraries.Contains));

            return services;
        }

        /// <summary>
        /// Registers a hand-coded rule for a semantic constraint the generated table cannot express.
        /// </summary>
        /// <typeparam name="TRule">The rule to register.</typeparam>
        /// <param name="services">The service collection to register with.</param>
        /// <returns>The same service collection, to allow chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="services" /> is null.</exception>
        public static IServiceCollection AddImpliedRelationshipRule<TRule>(this IServiceCollection services)
            where TRule : class, IImpliedRelationshipRule
        {
            return services == null
                ? throw new ArgumentNullException(nameof(services))
                : services.AddScoped<IImpliedRelationshipRule, TRule>();
        }

        /// <summary>
        /// Registers an <see cref="ILibraryTypeIndex" /> built from the supplied library root Namespaces.
        /// </summary>
        /// <param name="services">The service collection to register with.</param>
        /// <param name="libraryNamespaces">The library root Namespaces to index.</param>
        /// <returns>The same service collection, to allow chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when either argument is null.</exception>
        /// <remarks>
        /// The semantic constraint set resolves library Types a model need not import, so the Namespaces
        /// must come from a complete library load; an incomplete set indexes without error and surfaces as
        /// an <see cref="UnresolvedLibraryTypeException" /> when a rule resolves its target.
        /// </remarks>
        public static IServiceCollection AddLibraryTypeIndex(this IServiceCollection services, IEnumerable<Core.POCO.Root.Namespaces.INamespace> libraryNamespaces)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (libraryNamespaces == null)
            {
                throw new ArgumentNullException(nameof(libraryNamespaces));
            }

            var index = OwnershipTreeLibraryTypeIndex.Build(libraryNamespaces);

            return services.AddSingleton<ILibraryTypeIndex>(index);
        }

        /// <summary>
        /// Creates the provider of the implied Relationships, which answers for the Types of registered fixed libraries from what
        /// is known of them.
        /// </summary>
        /// <param name="serviceProvider">The services of the scope.</param>
        /// <returns>The provider.</returns>
        private static IImpliedRelationshipProvider CreateProvider(IServiceProvider serviceProvider)
        {
            var provider = serviceProvider.GetRequiredService<ImpliedRelationshipProvider>();

            return serviceProvider.GetService<ImpliedSpecializationCache>()?.Over(provider) ?? provider;
        }

        /// <summary>
        /// Creates the service that answers the questions about Types, for those of registered fixed libraries from what is known
        /// of them.
        /// </summary>
        /// <param name="serviceProvider">The services of the scope.</param>
        /// <returns>The service.</returns>
        private static ITypeQueries CreateTypeQueries(IServiceProvider serviceProvider)
        {
            var typeQueries = new TypeQueries();

            return serviceProvider.GetService<TypeQueryCache>()?.Over(typeQueries) ?? typeQueries;
        }
    }
}
