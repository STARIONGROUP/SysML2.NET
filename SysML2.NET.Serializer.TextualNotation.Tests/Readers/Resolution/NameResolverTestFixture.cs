// -------------------------------------------------------------------------------------------------
// <copyright file="NameResolverTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Resolution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Interactions;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Actions;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Semantics.Extensions;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    [TestFixture]
    public class NameResolverTestFixture
    {
        [Test]
        public void VerifyResolve()
        {
            const string library = """
                package Base {
                    part def Vehicle { part engine; part wheels; }
                    private part def Hidden;
                    alias Car for Vehicle;
                    port def FuelPort;
                    package Deep { part def Axle; }
                }
                """;

            const string text = """
                package Use {
                    private import Base::*;
                    private import Base::Deep::Axle;
                    part def Truck :> Vehicle {
                        part :>> engine;
                        part rear : Axle :> wheels;
                        port fuel : ~FuelPort;
                    }
                    part truck : Truck;
                    part car : Base::Car;
                    part global : $::Base::Vehicle;
                    part missing : Missing;
                    part hidden : Base::Hidden;
                    part def Wrong :> truck;
                    part late : Later;
                    part def Later :> Truck;
                    part chained :> truck.engine;
                }
                """;

            var libraryModel = Synthesize(library);
            var model = Synthesize(text);

            Assert.That(() => new NameResolver(null, null).Resolve(null), Throws.TypeOf<ArgumentNullException>());

            new NameResolver(null, null).Resolve([libraryModel, model]);

            var libraryElements = QueryNamedElements(libraryModel);
            var elements = QueryNamedElements(model);
            var redefinition = model.Elements.OfType<IRedefinition>().ToList()[0];
            var chainings = elements["chained"].OwnedRelationship.OfType<ISubsetting>().ToList()[0].OwnedRelatedElement.OfType<IFeature>().ToList()[0].OwnedRelationship.OfType<IFeatureChaining>().ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(libraryModel.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(elements["Truck"]), Is.SameAs(libraryElements["Vehicle"]));
                Assert.That(redefinition.RedefinedFeature, Is.SameAs(libraryElements["engine"]));
                Assert.That(QueryGenerals(elements["rear"]), Is.EqualTo(new[] { libraryElements["Axle"], libraryElements["wheels"] }));
                Assert.That(QueryGeneral(elements["fuel"]), Is.InstanceOf<IConjugatedPortDefinition>());
                Assert.That(((IConjugatedPortDefinition)QueryGeneral(elements["fuel"])).OwningRelationship.OwningRelatedElement, Is.SameAs(libraryElements["FuelPort"]));
                Assert.That(QueryGeneral(elements["truck"]), Is.SameAs(elements["Truck"]));
                Assert.That(QueryGeneral(elements["car"]), Is.SameAs(libraryElements["Vehicle"]));
                Assert.That(QueryGeneral(elements["global"]), Is.SameAs(libraryElements["Vehicle"]));
                Assert.That(QueryGeneral(elements["late"]), Is.SameAs(elements["Later"]));
                Assert.That(chainings.Select(chaining => chaining.ChainingFeature), Is.EqualTo(new[] { elements["truck"], redefinition.OwningRelatedElement }));
                Assert.That(QueryGeneral(elements["missing"]), Is.Null);
                Assert.That(QueryGeneral(elements["hidden"]), Is.Null);
                Assert.That(QueryGeneral(elements["Wrong"]), Is.Null);
                Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EquivalentTo(new[]
                {
                    "The name 'Missing' cannot be resolved.",
                    "The name 'Base::Hidden' cannot be resolved.",
                    "'truck' names an element of PartUsage, which the property 'superclassifier' of Subclassification cannot refer to."
                }));
                Assert.That(model.IsValid, Is.False);
            }
        }

        [Test]
        public void Resolve_WithGlobalNamespace_ResolvesNamesOfOtherRootNamespaces()
        {
            var libraryModel = Synthesize("package Base { part def Vehicle; }");
            var model = Synthesize("part car : Base::Vehicle; part other : Elsewhere::Thing;");
            var isolatedModel = Synthesize("part car : Base::Vehicle;");

            new NameResolver(null, null).Resolve([libraryModel]);
            new NameResolver(new RootNamespaceIndex([libraryModel.Root]), null).Resolve([model]);
            new NameResolver(null, null).Resolve([isolatedModel]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(QueryGeneral(QueryNamedElements(model)["car"]), Is.SameAs(QueryNamedElements(libraryModel)["Vehicle"]));
                Assert.That(model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(model.Diagnostics[0].Message, Is.EqualTo("The name 'Elsewhere::Thing' cannot be resolved."));
                Assert.That(isolatedModel.Diagnostics, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void Resolve_OnRedefinition_ResolvesRelativeToTheGeneralTypes()
        {
            const string text = """
                package Links {
                    assoc BinaryLink { end feature source; end feature target; }
                    assoc SpaceLink specializes BinaryLink {
                        end feature sourceOccurrence redefines BinaryLink::source;
                        end feature targetOccurrence redefines BinaryLink::target;
                    }
                    assoc InsideOf specializes SpaceLink {
                        end feature smallerSpace redefines source;
                        end feature largerSpace redefines target;
                    }
                    feature causes;
                    classifier Causation {
                        feature causes redefines causes;
                        feature unknown redefines nothing;
                    }
                    classifier Shadow specializes Causation {
                        feature redefines causes;
                        feature user subsets causes;
                    }
                }
                """;

            var model = new ModelSynthesizer().Synthesize(new KerMLParser().Parse(text));

            new NameResolver(null, null).Resolve([model]);

            var features = model.Elements.OfType<IFeature>().Where(feature => feature.DeclaredName != null).ToList();
            var source = features.Find(feature => feature.DeclaredName == "source");
            var causes = features.FindAll(feature => feature.DeclaredName == "causes");
            var shadow = model.Elements.OfType<IFeature>().ToList().Find(feature => feature.DeclaredName == null && feature.OwnedRelationship.OfType<IRedefinition>().Any());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(QueryGeneral(features.Find(feature => feature.DeclaredName == "smallerSpace")), Is.SameAs(source));
                Assert.That(causes, Has.Count.EqualTo(2));
                Assert.That(QueryGeneral(causes[1]), Is.SameAs(causes[0]));
                Assert.That(QueryGeneral(shadow), Is.SameAs(causes[1]));
                Assert.That(QueryGeneral(features.Find(feature => feature.DeclaredName == "user")), Is.SameAs(shadow));
                Assert.That(model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(model.Diagnostics[0].Message, Is.EqualTo("The name 'nothing' cannot be resolved."));
            }
        }

        [Test]
        public void Resolve_OnNamesThatDependOnEachOther_Terminates()
        {
            const string chained = "package P { action a { action b; } part def D { perform a.b; action c :> b; } }";

            var packages = Enumerable.Range(0, 12).ToList();
            var imports = string.Concat(packages.Select(package => $"package P{package} {{ {string.Concat(packages.Where(other => other != package).Select(other => $"public import P{other}::*; "))}}} "));

            var chainedModel = Synthesize(chained);
            var circularModel = Synthesize(imports + "package Use { part a :> P0::nosuch; part def Thing; part b : P3::Thing; } package P13 { }");

            new NameResolver(null, null).Resolve([chainedModel]);
            new NameResolver(null, null).Resolve([circularModel]);

            var named = QueryNamedElements(chainedModel);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(chainedModel.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(named["c"]).OwningRelationship.OwningRelatedElement, Is.SameAs(named["D"]));
                Assert.That(circularModel.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(new[] { "The name 'P0::nosuch' cannot be resolved.", "The name 'P3::Thing' cannot be resolved." }));
            }
        }

        [Test]
        public void Resolve_OnShadowedNames_TakesTheMemberTheNamespaceHas()
        {
            const string chain = """
                package A { part def X; part y; part x : X; part p { private attribute s; attribute t; } }
                package B {
                    private import A::x;
                    private import A::p;
                    attribute y;
                    attribute s;
                    attribute z = x.y;
                    attribute hidden = p.s;
                    attribute shown = p.t;
                }
                """;

            const string redefined = """
                package P {
                    part x;
                    part def A { part x; }
                    part def B :> A { part y :>> x; }
                    part def D :> A;
                    part def E :> B, D { ref r :> x; }
                    part def F :> D { ref q :> x; }
                }
                """;

            const string filtered = "package A { feature f; } package B { private import A::*[true]; feature g subsets f; }";

            var chainModel = Synthesize(chain);
            var redefinedModel = Synthesize(redefined);
            var filteredModel = new ModelSynthesizer().Synthesize(new KerMLParser().Parse(filtered));

            new NameResolver(null, null).Resolve([chainModel]);
            new NameResolver(null, null).Resolve([redefinedModel]);
            new NameResolver(null, null).Resolve([filteredModel]);

            var chainElements = chainModel.Elements.Where(element => element.DeclaredName != null).ToLookup(element => element.DeclaredName);
            var redefinedElements = redefinedModel.Elements.Where(element => element.DeclaredName != null).ToLookup(element => element.DeclaredName);
            var filteredElements = QueryNamedElements(filteredModel);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(chainModel.Diagnostics, Is.Empty);
                Assert.That(QueryChainTarget(chainElements["z"].ToList()[0]), Is.SameAs(chainElements["y"].ToList()[1]));
                Assert.That(QueryChainTarget(chainElements["hidden"].ToList()[0]), Is.SameAs(chainElements["s"].ToList()[1]));
                Assert.That(QueryChainTarget(chainElements["shown"].ToList()[0]), Is.SameAs(chainElements["t"].ToList()[0]));
                Assert.That(redefinedModel.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(redefinedElements["r"].ToList()[0]), Is.SameAs(redefinedElements["x"].ToList()[0]));
                Assert.That(QueryGeneral(redefinedElements["q"].ToList()[0]), Is.SameAs(redefinedElements["x"].ToList()[1]));
                Assert.That(filteredModel.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(filteredElements["g"]), Is.SameAs(filteredElements["f"]));
            }
        }

        [Test]
        public void Resolve_OnModelLibraries_ResolvesEveryName()
        {
            var models = LibraryCorpus.QueryFiles()
                .Select(testCase => (Text: (string)testCase.Arguments[0], Language: (TextualNotationLanguage)testCase.Arguments[1]))
                .Select(file => new ModelSynthesizer().Synthesize((file.Language == TextualNotationLanguage.KerML ? (TextualNotationParser)new KerMLParser() : new SysMLParser()).Parse(file.Text)))
                .ToList();

            var services = new ServiceCollection();
            services.AddSysML2Semantics(options => options.EnableLibrarySpecializations = true);
            services.AddLibraryTypeIndex(models.Select(model => model.Root));

            using var serviceProvider = services.BuildServiceProvider();
            using var scope = serviceProvider.CreateScope();

            new NameResolver(null, scope.ServiceProvider.GetRequiredService<IImpliedRelationshipProvider>()).Resolve(models);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(models, Has.Count.GreaterThan(90));
                Assert.That(models.Sum(model => model.References.Count), Is.GreaterThan(18000));
                Assert.That(models.SelectMany(model => model.Diagnostics).Select(diagnostic => diagnostic.ToString()), Is.Empty);
            }
        }

        [Test]
        public void Resolve_OnImpliedRelationships_ResolvesTheNamesThatDependOnThem()
        {
            const string kernel = """
                package T {
                    classifier X { feature d; }
                    function F { return result : X; }
                    function G specializes F { return : X; }
                    feature viaResult subsets G::result;
                    interaction Transfer {
                        end feature source { feature sourceOutput; }
                        end feature target { feature targetInput; }
                    }
                    interaction TransferBefore specializes Transfer { feature self; }
                    behavior B {
                        feature signal;
                        step transfer : TransferBefore[1] {
                            end feature source { feature redefines sourceOutput = signal; }
                            end feature target { feature redefines targetInput; }
                        }
                    }
                }
                """;

            const string systems = """
                package S {
                    part def D {
                        part edges[*] { part vertices; }
                        attribute vertices;
                        attribute indexed = edges#(1).vertices;
                    }
                    action def Update {
                        in part sim { attribute position; }
                        attribute position;
                        assign sim.position := 1;
                        assign position := 2;
                    }
                }
                """;

            var kernelModel = new ModelSynthesizer().Synthesize(new KerMLParser().Parse(kernel));
            var systemsModel = Synthesize(systems);

            new NameResolver(null, null).Resolve([kernelModel]);
            new NameResolver(null, null).Resolve([systemsModel]);

            var kernelElements = kernelModel.Elements.Where(element => element.DeclaredName != null).ToLookup(element => element.DeclaredName);
            var systemsElements = systemsModel.Elements.Where(element => element.DeclaredName != null).ToLookup(element => element.DeclaredName);
            var redefined = kernelModel.Elements.OfType<IRedefinition>().Select(redefinition => redefinition.RedefinedFeature).ToList();

            var referents = systemsModel.Elements
                .OfType<IAssignmentActionUsage>()
                .Select(assignment => assignment.OwnedRelationship.OfType<IMembership>().ToList().Find(membership => membership is not IFeatureMembership).MemberElement)
                .ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(kernelModel.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(kernelElements["viaResult"].ToList()[0]).OwningRelationship.OwningRelatedElement, Is.SameAs(kernelElements["G"].ToList()[0]));
                Assert.That(redefined, Is.EqualTo(new[] { kernelElements["sourceOutput"].ToList()[0], kernelElements["targetInput"].ToList()[0] }));
                Assert.That(systemsModel.Diagnostics, Is.Empty);
                Assert.That(QueryChainTarget(systemsElements["indexed"].ToList()[0]), Is.SameAs(systemsElements["vertices"].ToList()[0]));
                Assert.That(referents, Is.EqualTo(new[] { systemsElements["position"].ToList()[0], systemsElements["position"].ToList()[1] }));
            }
        }

        [Test]
        public void Resolve_OnImpliedRedefinitions_HidesAndNamesByPosition()
        {
            const string text = """
                package T {
                    classifier X;
                    classifier K { feature q; }
                    feature early subsets G::q;
                    function F specializes K { return redefines q : X; }
                    function G specializes F { return : X; }
                    assoc L { end feature source; end feature target; }
                    assoc M specializes L { end feature a; end feature b; }
                    feature hidden subsets M::source;
                    assoc A { end feature a1; end feature a2 { feature inner; } }
                    assoc B specializes A { end feature b1; }
                    assoc C specializes B { end feature c1; end feature c2 { feature viaPosition subsets inner; } }
                    feature cycle subsets cycle::e {
                        end feature e;
                        feature lost subsets nosuch;
                    }
                }
                """;

            var model = new ModelSynthesizer().Synthesize(new KerMLParser().Parse(text));

            new NameResolver(null, null).Resolve([model]);

            var elements = model.Elements.Where(element => element.DeclaredName != null).ToLookup(element => element.DeclaredName);
            var resultOfG = elements["G"].ToList()[0].OwnedRelationship.OfType<IReturnParameterMembership>().ToList()[0].OwnedRelatedElement[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EquivalentTo(new[]
                {
                    "The name 'M::source' cannot be resolved.",
                    "The name 'nosuch' cannot be resolved."
                }));

                Assert.That(QueryGeneral(elements["early"].ToList()[0]), Is.SameAs(resultOfG));
                Assert.That(QueryGeneral(elements["viaPosition"].ToList()[0]), Is.SameAs(elements["inner"].ToList()[0]));
            }
        }

        [Test]
        public void Resolve_OnAssignmentBody_ResolvesOnlyTheReferentRelativeToTheTarget()
        {
            const string text = """
                package S {
                    part def T;
                    action def Update {
                        in part sim { attribute position; part def T; }
                        assign sim.position := 1 { alias U for T; }
                    }
                }
                """;

            var model = Synthesize(text);

            new NameResolver(null, null).Resolve([model]);

            var alias = model.Elements.OfType<IMembership>().ToList().Find(membership => membership.MemberName == "U");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(alias.MemberElement.OwningRelationship.OwningRelatedElement.DeclaredName, Is.EqualTo("S"));
            }
        }

        [Test]
        public void Resolve_OnFlowEnds_GivesTheFlowFeatureTheDirectionOfTheFeatureItRedefines()
        {
            const string text = """
                package P {
                    part def Tank { out item fuelOut; item plain; }
                    part def Engine { in item fuelIn; }
                    part def Vehicle {
                        part tank : Tank;
                        part engine : Engine;
                        flow from tank.fuelOut to engine.fuelIn;
                        flow from tank.plain to engine.missing;
                    }
                }
                """;

            var model = Synthesize(text);

            new NameResolver(null, null).Resolve([model]);

            var directions = model.Elements
                .OfType<IFlowEnd>()
                .Select(flowEnd => flowEnd.OwnedRelationship.OfType<IFeatureMembership>().ToList()[0].OwnedRelatedElement.OfType<IFeature>().ToList()[0].Direction)
                .ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(new[] { "The name 'missing' cannot be resolved." }));
                Assert.That(directions, Is.EqualTo(new FeatureDirectionKind?[] { FeatureDirectionKind.Out, FeatureDirectionKind.In, null, null }));
            }
        }

        private static IElement QueryChainTarget(IElement valued)
        {
            return valued.OwnedRelationship
                .SelectMany(featureValue => featureValue.OwnedRelatedElement.OfType<IFeatureChainExpression>())
                .SelectMany(expression => expression.OwnedRelationship.OfType<IMembership>().Where(membership => membership is not IFeatureMembership))
                .Select(membership => membership.MemberElement)
                .ToList()[0];
        }

        private static SyntaxModel Synthesize(string text)
        {
            return new ModelSynthesizer().Synthesize(new SysMLParser().Parse(text));
        }

        private static Dictionary<string, IElement> QueryNamedElements(SyntaxModel model)
        {
            return model.Elements
                .Where(element => element.DeclaredName != null)
                .GroupBy(element => element.DeclaredName)
                .ToDictionary(group => group.Key, group => group.ToList()[0]);
        }

        private static IType QueryGeneral(IElement element)
        {
            var generals = QueryGenerals(element);

            return generals.Count == 0 ? null : generals[0];
        }

        private static List<IType> QueryGenerals(IElement element)
        {
            return [..element.OwnedRelationship.OfType<ISpecialization>().Select(specialization => specialization.General)];
        }
    }
}
