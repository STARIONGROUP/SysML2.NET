// ------------------------------------------------------------------------------------------------
// <copyright file="KernelModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    using NUnit.Framework;

    using SysML2.NET.Serializer.Json;

    [TestFixture]
    public class KernelModelTestFixture
    {
        private static readonly string[] KernelMetaclasses =
        [
            "Association", "AssociationStructure", "Behavior", "ParameterMembership", "Step", "Class", "BindingConnector", "Connector",
            "Succession", "DataType", "CollectExpression", "ConstructorExpression", "FeatureChainExpression", "FeatureReferenceExpression",
            "IndexExpression", "InvocationExpression", "LiteralBoolean", "LiteralExpression", "LiteralInfinity", "LiteralInteger",
            "LiteralRational", "LiteralString", "MetadataAccessExpression", "NullExpression", "OperatorExpression", "SelectExpression",
            "FeatureValue", "BooleanExpression", "Expression", "Function", "Invariant", "Predicate", "ResultExpressionMembership",
            "ReturnParameterMembership", "Flow", "FlowEnd", "Interaction", "PayloadFeature", "SuccessionFlow", "Metaclass",
            "MetadataFeature", "MultiplicityRange", "Structure"
        ];

        [Test]
        public void VerifyKernelModel()
        {
            var root = new RootModel();
            var core = new CoreModel(root);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new KernelModel(null, core), Throws.ArgumentNullException);
                Assert.That(() => new KernelModel(root, null), Throws.ArgumentNullException);
            }

            root = new RootModel();
            core = new CoreModel(root);
            var atCore = core.Builder.ToDtos();
            var model = new KernelModel(root, core);

            var dtos = model.Builder.ToDtos();
            var changed = ModelBuilder.Changed(atCore, dtos);
            var changedIds = changed.Select(dto => dto.Id).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dtos.Select(dto => dto.Id), Is.Unique);
                Assert.That(dtos.Select(dto => dto.GetType().Name).Distinct(), Is.SupersetOf(KernelMetaclasses));
                Assert.That(changedIds, Does.Contain(root.Root.Id).And.Contain(core.FirstEnd.Id).And.Contain(core.SecondEnd.Id));
                Assert.That(changedIds, Does.Not.Contain(core.A.Id));
                Assert.That(changed, Has.Count.EqualTo(dtos.Count - atCore.Count + 3));
            }

            var again = new RootModel();
            Assert.That(new KernelModel(again, new CoreModel(again)).Builder.ToDtos().Select(dto => dto.Id), Is.EqualTo(dtos.Select(dto => dto.Id)));
        }
    }
}
