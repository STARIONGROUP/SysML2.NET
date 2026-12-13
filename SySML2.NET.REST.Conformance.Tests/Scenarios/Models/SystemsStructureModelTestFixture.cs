// ------------------------------------------------------------------------------------------------
// <copyright file="SystemsStructureModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    using NUnit.Framework;

    using SysML2.NET.Core.DTO.Core.Features;
    using SysML2.NET.Core.DTO.Root.Elements;
    using SysML2.NET.Core.DTO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.DTO.Systems.Occurrences;
    using SysML2.NET.Core.DTO.Systems.Parts;
    using SysML2.NET.Core.DTO.Systems.Ports;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Serializer.Json;

    [TestFixture]
    public class SystemsStructureModelTestFixture
    {
        private static readonly string[] StructureMetaclasses =
        [
            "Definition", "Usage", "ReferenceUsage", "VariantMembership", "AttributeDefinition", "AttributeUsage", "EnumerationDefinition",
            "EnumerationUsage", "OccurrenceDefinition", "OccurrenceUsage", "EventOccurrenceUsage", "ItemDefinition", "ItemUsage",
            "PartDefinition", "PartUsage", "PortDefinition", "PortUsage", "ConjugatedPortDefinition", "ConjugatedPortTyping",
            "PortConjugation", "ConnectionDefinition", "ConnectionUsage", "BindingConnectorAsUsage", "SuccessionAsUsage",
            "InterfaceDefinition", "InterfaceUsage", "AllocationDefinition", "AllocationUsage", "FlowDefinition", "FlowUsage",
            "SuccessionFlowUsage"
        ];

        [Test]
        public void VerifySystemsStructureModel()
        {
            Assert.That(() => new SystemsStructureModel(null), Throws.ArgumentNullException);

            var root = new RootModel();
            var core = new CoreModel(root);
            var kernel = new KernelModel(root, core);
            _ = new KerMLUpdateModel(root, core, kernel);

            var atKerMLUpdate = root.Builder.ToDtos();
            var model = new SystemsStructureModel(root);

            var dtos = model.Builder.ToDtos();
            var changed = ModelBuilder.Changed(atKerMLUpdate, dtos);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dtos.Select(dto => dto.Id), Is.Unique);
                Assert.That(dtos.Select(dto => dto.GetType().Name).Distinct(), Is.SupersetOf(StructureMetaclasses));
                Assert.That(changed.Select(dto => dto.Id), Does.Contain(root.Root.Id), "the root package owns the new package");
                Assert.That(changed.Where(dto => atKerMLUpdate.Any(before => before.Id == dto.Id)).Select(dto => dto.Id), Is.EqualTo((Guid[])[root.Root.Id]), "only the root package");
            }

            var variation = dtos.OfType<PartUsage>().Single(part => part.DeclaredName == "vu");
            var variant = dtos.OfType<PartUsage>().Single(part => part.DeclaredName == "vu1");
            var ownedByVariation = dtos.OfType<IRelationship>().Where(relationship => relationship.OwningRelatedElement == variation.Id).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(variation.IsVariation, Is.True);
                Assert.That(variation.IsAbstract, Is.True, "a variation usage must be abstract");
                Assert.That(ownedByVariation, Has.Count.EqualTo(1).And.All.TypeOf<VariantMembership>(), "a variation usage owns only variant memberships");
                Assert.That(ownedByVariation[0].OwnedRelatedElement, Is.EqualTo((Guid[])[variant.Id]));
                Assert.That(variant.IsVariation, Is.False);
                Assert.That(dtos.OfType<Subsetting>().Where(subsetting => subsetting.OwningRelatedElement == variant.Id).Select(subsetting => subsetting.SubsettedFeature), Is.EqualTo((Guid[])[variation.Id]), "a variant specializes its variation usage");
            }

            var byId = dtos.ToDictionary(dto => dto.Id);
            var individualUsage = (OccurrenceUsage)byId[model.IndividualUsage.Id];
            var spareTyping = dtos.OfType<ConjugatedPortTyping>().Single(typing => typing.OwningRelatedElement == model.SparePort.Id);
            var otherConjugation = dtos.OfType<PortConjugation>().Single(conjugation => conjugation.OwningRelatedElement == model.OtherConjugatedPortDefinition.Id);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((OccurrenceDefinition)byId[model.IndividualDefinition.Id]).IsIndividual, Is.True);
                Assert.That(individualUsage.IsIndividual, Is.True);
                Assert.That(dtos.OfType<FeatureTyping>().Where(typing => typing.OwningRelatedElement == individualUsage.Id).Select(typing => typing.Type), Is.EqualTo((Guid[])[model.IndividualDefinition.Id]), "an individual usage is typed by an individual definition");
                Assert.That(byId[model.PlainDefinition.Id].OwnedRelationship, Is.Empty, "a definition that may become a variation owns no feature membership");
                Assert.That(byId[model.PlainUsage.Id].OwnedRelationship, Is.Empty, "a usage that may become a variation owns no feature membership");
                Assert.That(spareTyping.ConjugatedPortDefinition, Is.EqualTo(model.ConjugatedPortDefinition.Id));
                Assert.That(otherConjugation.OriginalPortDefinition, Is.EqualTo(byId[model.OtherConjugatedPortDefinition.Id].OwningRelationship is { } membership ? ((IRelationship)byId[membership]).OwningRelatedElement : null), "a conjugated port definition conjugates the port definition that owns it");
            }
        }
    }
}
