// -------------------------------------------------------------------------------------------------
// <copyright file="ElementIdentityCarrierTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Workspace
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;
    using SysML2.NET.Serializer.TextualNotation.Readers.Workspace;

    [TestFixture]
    public class ElementIdentityCarrierTestFixture
    {
        [Test]
        public void VerifyCarry()
        {
            var reader = new TextualNotationReader();

            var previous = reader.Read("package P { part def A { attribute x; attribute y; } part def B; part p : A; part p2 : A; }", TextualNotationLanguage.SysML);
            var current = reader.Read("package P { part def B; part def A { attribute y; attribute z; } part def C; part p : B; part p2 : A; }", TextualNotationLanguage.SysML);

            var freshIdentifiers = current.Elements.ToDictionary(element => element, element => element.Id);

            var carried = ElementIdentityCarrier.Carry(previous, current);

            var unnamedBefore = reader.Read("part def D { attribute a; attribute b; } part p : D { :>> a = 1; :>> b = 2; } part def X; part def Y; alias one for X; alias two for Y;", TextualNotationLanguage.SysML);
            var unnamedAfter = reader.Read("part def D { attribute a; attribute b; } part p : D { :>> b = 2; } part def X; part def Y; alias two for Y;", TextualNotationLanguage.SysML);

            ElementIdentityCarrier.Carry(unnamedBefore, unnamedAfter);

            var tree = TextualNotationReader.Parse("part def B :> Missing { part :>> engine { attribute m; } part :>> gone; }", TextualNotationLanguage.SysML);
            var sameTreeBefore = reader.Read([tree])[0];
            var sameTreeAfter = reader.Read([tree])[0];
            var unresolvedBefore = reader.Read("part def B :> Missing { part :>> engine { attribute m; } }", TextualNotationLanguage.SysML);
            var unresolvedAfter = reader.Read("part def A { part engine; } part def B :> A { part :>> engine { attribute m; } }", TextualNotationLanguage.SysML);
            var withoutRoot = reader.Read("package P {", TextualNotationLanguage.SysML);

            const string referring = "part def A :> G { perform run; exhibit on; part :>> w; perform a.b; } ";

            var referringBefore = reader.Read("package P { " + referring + "}", TextualNotationLanguage.SysML);
            var referringAfter = reader.Read("package P { " + referring + "action run; state on; action a { action b; } part def G { part <w> width; } }", TextualNotationLanguage.SysML);
            var freshReferringIdentifiers = QueryReferringIdentifiers(referringAfter);

            ElementIdentityCarrier.Carry(referringBefore, referringAfter);

            var carriedOverSameTree = ElementIdentityCarrier.Carry(sameTreeBefore, sameTreeAfter);
            ElementIdentityCarrier.Carry(unresolvedBefore, unresolvedAfter);
            var carriedWithoutRoot = ElementIdentityCarrier.Carry(withoutRoot, unresolvedAfter);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(QueryRedefining(unnamedAfter, "b").Id, Is.EqualTo(QueryRedefining(unnamedBefore, "b").Id));
                Assert.That(QueryRedefining(unnamedAfter, "b").Id, Is.Not.EqualTo(QueryRedefining(unnamedBefore, "a").Id));
                Assert.That(QueryAlias(unnamedAfter, "two").Id, Is.EqualTo(QueryAlias(unnamedBefore, "two").Id));
                Assert.That(QueryAlias(unnamedAfter, "two").Id, Is.Not.EqualTo(QueryAlias(unnamedBefore, "one").Id));
                Assert.That(sameTreeAfter.Elements, Is.Not.EqualTo(sameTreeBefore.Elements));
                Assert.That(carriedOverSameTree, Is.EqualTo(sameTreeAfter.Elements.Count));
                Assert.That(sameTreeAfter.Elements.Select(element => element.Id), Is.EqualTo(sameTreeBefore.Elements.Select(element => element.Id)));
                Assert.That(Find(unresolvedAfter, "m").Id, Is.EqualTo(Find(unresolvedBefore, "m").Id));
                Assert.That(Find(unresolvedAfter, "m").OwningRelationship.OwningRelatedElement.Id, Is.EqualTo(Find(unresolvedBefore, "m").OwningRelationship.OwningRelatedElement.Id));
                Assert.That(referringBefore.Diagnostics, Has.Count.EqualTo(6));
                Assert.That(referringAfter.Diagnostics, Is.Empty);
                Assert.That(QueryReferringIdentifiers(referringAfter), Has.Count.EqualTo(15));
                Assert.That(QueryReferringIdentifiers(referringAfter), Is.EqualTo(QueryReferringIdentifiers(referringBefore)));
                Assert.That(QueryReferringIdentifiers(referringAfter), Is.Not.EqualTo(freshReferringIdentifiers));
                Assert.That(carriedWithoutRoot, Is.Zero);
                Assert.That(carried, Is.GreaterThan(10));
                Assert.That(current.Root.Id, Is.EqualTo(previous.Root.Id));
                Assert.That(Find(current, "P").Id, Is.EqualTo(Find(previous, "P").Id));
                Assert.That(Find(current, "A").Id, Is.EqualTo(Find(previous, "A").Id));
                Assert.That(Find(current, "A").ElementId, Is.EqualTo(Find(previous, "A").ElementId));
                Assert.That(Find(current, "B").Id, Is.EqualTo(Find(previous, "B").Id));
                Assert.That(Find(current, "y").Id, Is.EqualTo(Find(previous, "y").Id));
                Assert.That(Find(current, "p").Id, Is.EqualTo(Find(previous, "p").Id));
                Assert.That(Find(current, "p2").OwnedRelationship[0].Id, Is.EqualTo(Find(previous, "p2").OwnedRelationship[0].Id));

                Assert.That(Find(current, "z").Id, Is.EqualTo(freshIdentifiers[Find(current, "z")]));
                Assert.That(Find(current, "C").Id, Is.EqualTo(freshIdentifiers[Find(current, "C")]));
                Assert.That(previous.Elements.Select(element => element.Id), Has.None.EqualTo(Find(current, "z").Id));
                Assert.That(current.Elements.Select(element => element.Id), Is.Unique);

                Assert.That(() => ElementIdentityCarrier.Carry(null, current), Throws.ArgumentNullException);
                Assert.That(() => ElementIdentityCarrier.Carry(previous, null), Throws.ArgumentNullException);
            }
        }

        private static List<Guid> QueryReferringIdentifiers(SyntaxModel model)
        {
            var definition = model.Elements.Where(element => element.DeclaredName == "A").ToList()[0];
            var memberships = definition.OwnedRelationship.OfType<IFeatureMembership>().Cast<IElement>().ToList();
            var members = memberships.Select(membership => ((IRelationship)membership).OwnedRelatedElement[0]).ToList();
            var specializations = members.SelectMany(member => member.OwnedRelationship.Cast<IElement>()).ToList();

            var chainings = specializations
                .OfType<IRelationship>()
                .SelectMany(specialization => specialization.OwnedRelatedElement)
                .SelectMany(chain => chain.OwnedRelationship.Cast<IElement>().Prepend(chain));

            return [..memberships.Concat(members).Concat(specializations).Concat(chainings).Select(element => element.Id)];
        }

        private static IFeature QueryRedefining(SyntaxModel model, string redefinedName)
        {
            return model.Elements.OfType<IRedefinition>().Single(redefinition => redefinition.RedefinedFeature?.DeclaredName == redefinedName).RedefiningFeature;
        }

        private static IMembership QueryAlias(SyntaxModel model, string name)
        {
            return model.Elements.OfType<IMembership>().Single(membership => membership.MemberName == name);
        }

        private static IElement Find(SyntaxModel model, string name)
        {
            return model.Elements.Single(element => element.DeclaredName == name);
        }
    }
}
