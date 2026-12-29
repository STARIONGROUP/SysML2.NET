// ------------------------------------------------------------------------------------------------
// <copyright file="IterativeOperationsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Tests.Extend
{
    using System.Linq;
    using System.Reflection;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Decorators;

    [TestFixture]
    public class IterativeOperationsTestFixture
    {
        [TestCase(typeof(IType), nameof(IType.Specializes))]
        [TestCase(typeof(IType), nameof(IType.InheritedMemberships))]
        [TestCase(typeof(IType), nameof(IType.InheritableMemberships))]
        [TestCase(typeof(IType), nameof(IType.NonPrivateMemberships))]
        [TestCase(typeof(IType), nameof(IType.DirectionOfExcluding))]
        [TestCase(typeof(IFeature), nameof(IFeature.EffectiveName))]
        [TestCase(typeof(IFeature), nameof(IFeature.EffectiveShortName))]
        [TestCase(typeof(IFeature), nameof(IFeature.IsCompatibleWith))]
        [TestCase(typeof(IFeature), nameof(IFeature.CanAccess))]
        [TestCase(typeof(IFeature), nameof(IFeature.IsFeaturedWithin))]
        [TestCase(typeof(IFeature), nameof(IFeature.AsCartesianProduct))]
        [TestCase(typeof(IFeature), nameof(IFeature.IsCartesianProduct))]
        [TestCase(typeof(INamespace), nameof(INamespace.Resolve))]
        [TestCase(typeof(INamespace), nameof(INamespace.ResolveLocal))]
        public void VerifyOperationHasSingleImplementation(System.Type metaclass, string operationName)
        {
            var implementations = typeof(IType).Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Where(method => method.GetCustomAttribute<OperationAttribute>()?.Name == operationName
                                 && metaclass.IsAssignableFrom(method.GetParameters()[0].ParameterType))
                .Select(method => $"{method.DeclaringType?.Name}.{method.Name}");

            Assert.That(implementations.ToList(), Has.Count.EqualTo(1));
        }
    }
}
