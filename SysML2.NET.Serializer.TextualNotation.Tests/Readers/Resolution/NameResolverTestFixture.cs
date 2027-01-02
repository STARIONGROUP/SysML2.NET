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
    using System.Threading;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using NUnit.Framework;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.Functions;
    using SysML2.NET.Core.POCO.Kernel.Interactions;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Actions;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Occurrences;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Core.POCO.Systems.States;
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
        public void Resolve_WhenCancelled_LeavesTheNamesThatFollowWithoutATarget()
        {
            using var cancellation = new CancellationTokenSource();
            var cancellingNamespace = new Mock<IGlobalNamespace>();
            cancellingNamespace.Setup(available => available.Resolve(It.IsAny<string>())).Callback(cancellation.Cancel).Returns((IMembership)null);
            var model = new ModelSynthesizer().Synthesize(new SysMLParser().Parse("package P { part def A; part a : A; part b : Outside; part c : A; }"));
            var resolver = new NameResolver(cancellingNamespace.Object, null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => resolver.Resolve([model], cancellation.Token), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(model.Elements.OfType<IFeatureTyping>().Count(typing => typing.Type == null), Is.GreaterThan(1));
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(() => resolver.Resolve([], cancellation.Token), Throws.Nothing);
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
        public void Resolve_OnImportsThatLeanOnEachOther_DoesNotDependOnTheirOrder()
        {
            const string declarations = "package Types { attribute def Mass; } package Common { package Types { attribute def Mass; } } package C { package D { part def E; } } package D { part def E; } ";

            var membershipFirst = Synthesize(declarations + "package P { private import Common::Types; private import Types::Mass; attribute m : Mass; }");
            var membershipSwapped = Synthesize(declarations + "package P { private import Types::Mass; private import Common::Types; attribute m : Mass; }");
            var namespaceFirst = Synthesize(declarations + "package P { private import C::*; private import D::*; part e : E; }");
            var namespaceSwapped = Synthesize(declarations + "package P { private import D::*; private import C::*; part e : E; }");

            foreach (var model in new[] { membershipFirst, membershipSwapped, namespaceFirst, namespaceSwapped })
            {
                new NameResolver(null, null).Resolve([model]);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(membershipFirst.Diagnostics, Is.Empty);
                Assert.That(membershipSwapped.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(QueryNamedElements(membershipFirst)["m"]).qualifiedName, Is.EqualTo("Common::Types::Mass"));
                Assert.That(QueryGeneral(QueryNamedElements(membershipSwapped)["m"]).qualifiedName, Is.EqualTo("Common::Types::Mass"));
                Assert.That(QueryGeneral(QueryNamedElements(namespaceFirst)["e"]).qualifiedName, Is.EqualTo("C::D::E"));
                Assert.That(QueryGeneral(QueryNamedElements(namespaceSwapped)["e"]).qualifiedName, Is.EqualTo("C::D::E"));
                Assert.That(QueryGeneral(QueryNamedElements(namespaceSwapped)["e"]).qualifiedName, Is.Not.EqualTo("D::E"));
            }
        }

        [Test]
        public void Resolve_OnMembersWithoutADeclaredName_DoesNotDependOnTheOrderOfTheModels()
        {
            const string importing = "package K1a { part v2 :> w; private import K3a::*; } package K1b { part w; }";
            const string redefining = "package K3a { part :>> w; public import K1b::*; }";

            var importingFirst = new List<SyntaxModel> { Synthesize(importing), Synthesize(redefining) };
            var redefiningFirst = new List<SyntaxModel> { Synthesize(redefining), Synthesize(importing) };
            var performed = Synthesize("package A { action run; part def Q { perform P::run; } part def P { perform run; } }");
            var siblings = Synthesize("package P { part def A { part w; } part def B :> A { part :>> w; part :>> w; part z :> w; } }");
            var chained = Synthesize("package P { part def S { attribute c; } part holder { part s : S; part t : S { attribute :>> c; attribute d = (s as S).c; } } }");
            var shared = Synthesize("package U { perform K::run; } package K { perform L::run; perform M::run; } package L { action run; } package M { action run; }");

            new NameResolver(null, null).Resolve(importingFirst);
            new NameResolver(null, null).Resolve(redefiningFirst);

            foreach (var model in new[] { performed, siblings, chained, shared })
            {
                new NameResolver(null, null).Resolve([model]);
            }

            var performs = performed.Elements.OfType<IPerformActionUsage>().ToList();
            var redefinitions = siblings.Elements.OfType<IRedefinition>().ToList();
            var inherited = siblings.Elements.OfType<IPartUsage>().ToList()[0];
            var sharing = shared.Elements.OfType<IPerformActionUsage>().ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(importingFirst.SelectMany(model => model.Diagnostics), Is.Empty);
                Assert.That(redefiningFirst.SelectMany(model => model.Diagnostics), Is.Empty);
                Assert.That(QueryGeneral(QueryNamedElements(importingFirst[0])["v2"]), Is.SameAs(importingFirst[1].Elements.OfType<IPartUsage>().Single()));
                Assert.That(QueryGeneral(QueryNamedElements(redefiningFirst[1])["v2"]), Is.SameAs(redefiningFirst[0].Elements.OfType<IPartUsage>().Single()));
                Assert.That(QueryGeneral(QueryNamedElements(importingFirst[0])["v2"]), Is.Not.SameAs(QueryNamedElements(importingFirst[0])["w"]));
                Assert.That(performed.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(performs[0]), Is.SameAs(performs[1]));
                Assert.That(QueryGeneral(performs[1]), Is.SameAs(QueryNamedElements(performed)["run"]));
                Assert.That(redefinitions.Select(redefinition => redefinition.RedefinedFeature), Is.All.SameAs(inherited));
                Assert.That(QueryGeneral(QueryNamedElements(siblings)["z"]), Is.SameAs(redefinitions[0].RedefiningFeature));
                Assert.That(QueryChainTarget(QueryNamedElements(chained)["d"]), Is.SameAs(QueryNamedElements(chained)["c"]));
                Assert.That(QueryGeneral(sharing[0]), Is.SameAs(sharing[1]));
                Assert.That(QueryGeneral(sharing[0]), Is.Not.SameAs(sharing[2]));
            }
        }

        [TestCase("perform A::run; /*first*/ perform run; /*second*/", true, TestName = "Resolve_OnMemberNamedByAQualifiedName_FindsItInItsOwnNamespace")]
        [TestCase("perform run; /*second*/ perform A::run; /*first*/", true, TestName = "Resolve_OnMemberNamedByAQualifiedNameFurtherOn_FindsItInItsOwnNamespace")]
        [TestCase("perform $::Q::A::run; /*first*/ perform run; /*second*/", true, TestName = "Resolve_OnMemberNamedByAGlobalName_FindsItInItsOwnNamespace")]
        [TestCase("perform run; /*second*/ perform A::go.run; /*first*/", true, TestName = "Resolve_OnMemberNamedByAChain_FindsItInItsOwnNamespace")]
        [TestCase("perform run; /*second*/ perform run; /*first*/", false, TestName = "Resolve_OnMembersThatWouldNameEachOther_LooksOutsideTheirNamespace")]
        [TestCase("perform run::sub::run; /*first*/ perform run; /*second*/", false, TestName = "Resolve_OnMemberWhoseNameStartsWithTheNameLookedFor_LooksOutsideItsNamespace")]
        public void Resolve_OnMembersNamedByReference(string body, bool isFoundInNamespace)
        {
            const string outer = "action run { action sub { action run; } }";
            var before = $"package Q {{ package A {{ action run; action go {{ action run; }} }} {outer} part def P {{ {body} }} }}";
            var after = $"package Q {{ part def P {{ {body} }} {outer} package A {{ action run; action go {{ action run; }} }} }}";
            var isFirstWrittenFirst = body.IndexOf("/*first*/", StringComparison.Ordinal) < body.IndexOf("/*second*/", StringComparison.Ordinal);

            foreach (var model in new[] { Synthesize(before), Synthesize(after) })
            {
                new NameResolver(null, null).Resolve([model]);

                var performs = model.Elements.OfType<IPerformActionUsage>().ToList();
                var first = performs[isFirstWrittenFirst ? 0 : 1];
                var second = performs[isFirstWrittenFirst ? 1 : 0];
                var outerRun = model.Elements.OfType<IActionUsage>().Single(action => action.qualifiedName == "Q::run");

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(model.Diagnostics, Is.Empty);
                    Assert.That(QueryGeneral(second), Is.SameAs(isFoundInNamespace ? first : outerRun));
                    Assert.That(QueryGeneral(first), Is.Not.SameAs(second));
                }
            }
        }

        [Test]
        public void Resolve_OnMembersThatRedefineAndRefer_FindsTheReferencedFeatureOutsideTheOwner()
        {
            const string general = "package P { action run; action def X { action x; action y; } part def B :> X { ";

            var both = Synthesize(general + "perform action :>> x ::> run; perform action :>> y ::> run; } }");
            var redefiningFirst = Synthesize(general + "perform action :>> x ::> run; perform run; } }");
            var redefiningLast = Synthesize(general + "perform run; perform action :>> x ::> run; } }");
            var unresolvable = Synthesize(general + "perform action :>> x ::> missing; perform missing; } }");
            var circular = Synthesize("package P { part def B :> A { perform action :>> run ::> x; } part def A { perform action :>> run ::> B::run; action :>> A::x ::> run; } action run; }");
            var variants = Synthesize("package P { part run; part def X { part x; } variation part def B :> X { variant part :>> x ::> run; variant run; } }");
            var constraints = Synthesize("package P { constraint run; requirement def X { constraint x; } requirement def B :> X { require constraint :>> x ::> run; require run; } }");
            var renderings = Synthesize("package P { rendering run; view def X { rendering x; } view def B :> X { render rendering :>> x ::> run; render run; } }");
            var events = Synthesize("package P { occurrence run; part def X { occurrence x; } part def B :> X { event occurrence :>> x ::> run; event run; event x; } }");

            foreach (var model in new[] { both, redefiningFirst, redefiningLast, unresolvable, circular, variants, constraints, renderings, events })
            {
                new NameResolver(null, null).Resolve([model]);
            }

            var eventReferences = QueryReferencedFeatures(events);

            using (Assert.EnterMultipleScope())
            {
                foreach (var model in new[] { both, redefiningFirst, redefiningLast, variants, constraints, renderings })
                {
                    var outerRun = model.Elements.Single(element => element.DeclaredName == "run");

                    Assert.That(model.Diagnostics, Is.Empty);
                    Assert.That(QueryReferencedFeatures(model), Has.Count.EqualTo(2).And.All.SameAs(outerRun));
                }

                Assert.That(both.Elements.OfType<IRedefinition>().Select(redefinition => redefinition.RedefinedFeature.DeclaredName), Is.EqualTo(["x", "y"]));
                Assert.That(unresolvable.Diagnostics, Has.Count.EqualTo(2));
                Assert.That(circular.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EquivalentTo(["The name 'x' cannot be resolved.", "The name 'B::run' cannot be resolved.", "The name 'A::x' cannot be resolved."]));
                Assert.That(events.Diagnostics, Is.Empty);
                Assert.That(eventReferences[..2], Is.All.SameAs(events.Elements.Single(element => element.DeclaredName == "run")));
                Assert.That(eventReferences[2], Is.SameAs(events.Elements.OfType<IEventOccurrenceUsage>().First()));
            }
        }

        [TestCase("package P { action run; part def D { perform P::run; event run; } }", 0)]
        [TestCase("package P { action run; part def D { event run; perform P::run; } }", 1)]
        [TestCase("package P { action run; part def D { perform P::run; ref ::> run; } }", 0)]
        [TestCase("package P { use case run; part def D { include P::run; ref ::> run; } }", 0)]
        [TestCase("package P { constraint run; requirement def D { require P::run; assert run; } }", 0)]
        [TestCase("package P { package A { action run; } action run; action def X { action x; } part def D :> X { perform run; perform action :>> x ::> A::run; } }", 1)]
        [TestCase("package P { package A { action run; } action run; action def X { action x; } part def D :> X { perform action :>> x ::> A::run; perform run; } }", 0)]
        [TestCase("package P { action run; part def D { perform run; event run; } }", 0)]
        [TestCase("package P { action run; part def D { event run; perform run; } }", 1)]
        [TestCase("package P { constraint run; requirement def D { require run; assert run; } }", 0)]
        public void Resolve_OnReferenceThatGivesItsOwnerNoOtherName_TakesTheMemberNamedByReference(string text, int namedMember)
        {
            var model = Synthesize(text);

            new NameResolver(null, null).Resolve([model]);

            var references = model.Elements.OfType<IReferenceSubsetting>().ToList();
            var referencedOutside = references[namedMember].ReferencedFeature;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(references, Has.Count.EqualTo(2));
                Assert.That(referencedOutside.DeclaredName, Is.EqualTo("run"));
                Assert.That(references[1 - namedMember].ReferencedFeature, Is.SameAs(references[namedMember].OwningRelatedElement).And.Not.SameAs(referencedOutside));
            }
        }

        [TestCase("constraint c; part def A { constraint c; }", "assert constraint :>> c ::> c;", "assert c;", "P::B::c", "P::B::c")]
        [TestCase("constraint c; part def A { constraint c; }", "assert constraint :>> c ::> P::c;", "assert c;", "P::c", "P::B::c")]
        [TestCase("constraint c; part def A { constraint c; }", "assert constraint :>> c ::> B::c;", "assert c;", "P::B::c", "P::B::c")]
        [TestCase("occurrence x; part def A { occurrence x; }", "event occurrence :>> x ::> x;", "ref ::> x;", "P::B::x", "P::B::x")]
        [TestCase("part x; part def A { part x; }", "part :>> x { part z; } ref ::> x;", "ref ::> x.z;", "P::B::x", "P::B::x::z")]
        [TestCase("part engine; part def A { part engine { action start; action stop; } }", "event engine.start;", "event engine.stop;", "P::A::engine::start", "P::A::engine::stop")]
        [TestCase("part engine; part def A { part engine { action start; action stop; } }", "perform engine.start;", "perform engine.stop;", "P::A::engine::start", "P::A::engine::stop")]
        [TestCase("action x; part def A;", "event x.go;", "perform x { action go; }", "P::B::x::go", "P::x")]
        [TestCase("action x; part def A;", "event x.go;", "perform P::x { action go; }", "P::B::x::go", "P::x")]
        [TestCase("action run; part def A { action run; }", "perform action :>> run ::> run;", "event run;", "P::run", "P::B::run")]
        [TestCase("action run; part def A { perform P::run; }", "action :>> run;", "event run;", "P::B::run", null)]
        [TestCase("action x { action go; } part def A;", "ref ::> x;", "perform x.go;", "P::x", "P::x::go")]
        [TestCase("action x; package Q { action x; } part def A;", "private import Q::*; perform x;", "event x;", "P::Q::x", "P::B::x")]
        [TestCase("action w { action t; } package Q { action w { action t; } } part def A;", "private import Q::*;", "perform w.t;", "P::Q::w::t", null)]
        [TestCase("action x { action x; } part def A;", "ref ::> x;", "perform x.x;", "P::B::x", "P::x::x")]
        [TestCase("package Q { action x; } package R { action x; } part def A;", "private import Q::*; private import R::*;", "event x;", "P::Q::x", null)]
        public void Resolve_OnMembersThatShareAName_DoesNotDependOnTheOrderOfTheStatements(string declarations, string firstStatement, string secondStatement, string firstTarget, string secondTarget)
        {
            var written = Synthesize($"package P {{ {declarations} part def B :> A {{ {firstStatement} {secondStatement} }} }}");
            var swapped = Synthesize($"package P {{ {declarations} part def B :> A {{ {secondStatement} {firstStatement} }} }}");
            var generalLast = Synthesize($"package P {{ part def B :> A {{ {firstStatement} {secondStatement} }} {declarations} }}");

            foreach (var model in new[] { written, swapped, generalLast })
            {
                new NameResolver(null, null).Resolve([model]);

                var targets = model.Elements
                    .OfType<IReferenceSubsetting>()
                    .Where(reference => reference.referencingFeature.owningNamespace.DeclaredName == "B")
                    .Select(reference => reference.ReferencedFeature.OwnedRelationship.OfType<IFeatureChaining>().LastOrDefault()?.ChainingFeature ?? reference.ReferencedFeature)
                    .Select(feature => feature.qualifiedName);

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(model.Diagnostics, Is.Empty);
                    Assert.That(targets, Is.EquivalentTo(new[] { firstTarget, secondTarget }.Where(target => target != null)));
                }
            }
        }

        [Test]
        public void Resolve_OnNamesThatLeanOnAnUnresolvedName_ReportsEachNameOnce()
        {
            var circular = Synthesize("package P { part def D { part d : E; perform d.run; } part def E { part e : D; perform e.run; } }");
            var throughItself = Synthesize("package P { part def D { part d : D; perform d.run; } }");
            var namedByRedefinition = Synthesize("package P { part def A { action x; } part def B :> A { event x; perform action :>> x ::> missing; } }");
            var answeredAgain = Synthesize("package P { action x { action go; } action y { action x; } part def A { perform y.x; perform x.go; } }");

            foreach (var model in new[] { circular, throughItself, namedByRedefinition, answeredAgain })
            {
                new NameResolver(null, null).Resolve([model]);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(circular.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'run' cannot be resolved.", "The name 'run' cannot be resolved."]));
                Assert.That(throughItself.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'run' cannot be resolved."]));
                Assert.That(namedByRedefinition.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'missing' cannot be resolved."]));
                Assert.That(QueryReferencedFeatures(namedByRedefinition), Is.EqualTo(new IFeature[] { namedByRedefinition.Elements.OfType<IPerformActionUsage>().Single(), null }));
                Assert.That(answeredAgain.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'go' cannot be resolved."]));
                Assert.That(answeredAgain.Elements.OfType<IFeatureChaining>().Select(chaining => chaining.ChainingFeature?.DeclaredName), Is.EqualTo(["y", "x", null, null]));
            }
        }

        [TestCase("action run; part def P { perform $::run; perform run; }")]
        [TestCase("action run { action run; } part def P { perform $::run::run; perform run; }")]
        [TestCase("part def P { action go { action run; } perform go.run; perform run; }")]
        [TestCase("part def P { perform go.run; perform run; action go { action run; } }")]
        [TestCase("action go { action run; } part def P { perform go; perform go.run; perform run; }")]
        public void Resolve_OnReferenceToAMemberNamedByAPath_TakesThatMember(string text)
        {
            var model = Synthesize(text);
            var reversed = Synthesize("action run; part def P { perform run; perform run; }");

            new NameResolver(null, null).Resolve([model]);
            new NameResolver(null, null).Resolve([reversed]);

            var performs = model.Elements.OfType<IPerformActionUsage>().ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(performs[^1]), Is.SameAs(performs[^2]));
                Assert.That(QueryGeneral(performs[^2]), Is.Not.SameAs(performs[^1]));
                Assert.That(QueryReferencedFeatures(reversed), Has.Count.EqualTo(2).And.None.InstanceOf<IPerformActionUsage>());
            }
        }

        [Test]
        public void Resolve_OnNameThatTwoMembersTake_LeavesOutOnlyTheMemberItGivesAName()
        {
            var model = Synthesize("""
                package P {
                    state w { state x; }
                    package Q { state w; }
                    package R;
                    part def B :> A {
                        private import R::*;
                        private import Q::*;
                        exhibit state :>> w ::> w.x;
                        exhibit P::w;
                    }
                    part def A { private import Q::*; }
                }
                """);

            new NameResolver(null, null).Resolve([model]);

            var chain = model.Elements.OfType<IFeatureChaining>().ToList();
            var exhibited = model.Elements.OfType<IExhibitStateUsage>().ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(chain, Has.Count.EqualTo(2));
                Assert.That(chain[0].ChainingFeature, Is.SameAs(exhibited[1]));
                Assert.That(chain[1].ChainingFeature?.qualifiedName, Is.EqualTo("P::w::x"));
                Assert.That(exhibited[0].name, Is.EqualTo("x"));
            }
        }

        [Test]
        public void Resolve_OnReferenceToAFeatureTheOwnerRedefines_TakesTheRedefiningMember()
        {
            const string general = "package P { action run; part def A { action run; constraint c; state on; part engine; } ";

            var redefiningFirst = Synthesize(general + "part def B :> A { action :>> run; perform run; constraint :>> c { true } assert c; state :>> on; exhibit on; part :>> engine; event engine; } }");
            var referringFirst = Synthesize(general + "part def B :> A { perform run; action :>> run; assert c; constraint :>> c { true } exhibit on; state :>> on; event engine; part :>> engine; } }");
            var withoutRedefinition = Synthesize(general + "part def B :> A { perform run; } }");

            foreach (var model in new[] { redefiningFirst, referringFirst, withoutRedefinition })
            {
                new NameResolver(null, null).Resolve([model]);
            }

            using (Assert.EnterMultipleScope())
            {
                foreach (var model in new[] { redefiningFirst, referringFirst })
                {
                    var redefining = model.Elements.OfType<IRedefinition>().Select(redefinition => redefinition.RedefiningFeature).ToList();
                    var referenced = model.Elements.OfType<IReferenceSubsetting>().Select(referenceSubsetting => referenceSubsetting.ReferencedFeature).ToList();
                    var declaredRuns = model.Elements.Where(element => element.DeclaredName == "run").ToList();

                    Assert.That(model.Diagnostics, Is.Empty);
                    Assert.That(redefining, Has.Count.EqualTo(4));
                    Assert.That(referenced, Is.EquivalentTo(redefining));
                    Assert.That(referenced, Has.None.SameAs(declaredRuns[0]).And.None.SameAs(declaredRuns[1]));
                    Assert.That(model.Elements.OfType<IRedefinition>().Select(redefinition => redefinition.RedefinedFeature), Has.Some.SameAs(declaredRuns[1]).And.None.SameAs(declaredRuns[0]));
                }

                var inheritedRuns = withoutRedefinition.Elements.Where(element => element.DeclaredName == "run").ToList();

                Assert.That(withoutRedefinition.Diagnostics, Is.Empty);
                Assert.That(withoutRedefinition.Elements.OfType<IReferenceSubsetting>().ToList()[0].ReferencedFeature, Is.SameAs(inheritedRuns[1]));
            }
        }

        [Test]
        public void Resolve_OnNameThatIsAnsweredAgain_KeepsOneValueForEachWrittenName()
        {
            var model = Synthesize("package B { package C { part B; } } package B { alias D for B; dependency D to B; public import D::C::*; }");
            var plain = Synthesize("package S { part a; part b; part c; dependency a, b to c; }");

            new NameResolver(null, null).Resolve([model]);
            new NameResolver(null, null).Resolve([plain]);

            var dependency = model.Elements.OfType<IDependency>().ToList()[0];
            var plainDependency = plain.Elements.OfType<IDependency>().ToList()[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Client, Has.Count.EqualTo(1));
                Assert.That(dependency.Supplier, Has.Count.EqualTo(1));
                Assert.That(dependency.Client, Has.None.Null);
                Assert.That(dependency.Supplier, Has.None.Null);
                Assert.That(plain.Diagnostics, Is.Empty);
                Assert.That(plainDependency.Client, Is.EqualTo(new[] { QueryNamedElements(plain)["a"], QueryNamedElements(plain)["b"] }));
                Assert.That(plainDependency.Supplier, Is.EqualTo(new[] { QueryNamedElements(plain)["c"] }));
            }
        }

        [Test]
        public void Resolve_OnSpecialization_StartsAtTheNamespaceOfTheOwningType()
        {
            var typed = Synthesize("package P { part def T; part a : T { part def T; } part b { part def T; part c : T; } }");
            var connected = Synthesize("package P { connection def C { end part a; end part b; } part a; part b; connection c : C connect a to b; }");

            new NameResolver(null, null).Resolve([typed]);
            new NameResolver(null, null).Resolve([connected]);

            var connectedEnds = connected.Elements.OfType<IReferenceSubsetting>().Select(subsetting => subsetting.ReferencedFeature?.qualifiedName).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(typed.Diagnostics, Is.Empty);
                Assert.That(QueryGeneral(QueryNamedElements(typed)["a"]).qualifiedName, Is.EqualTo("P::T"));
                Assert.That(QueryGeneral(QueryNamedElements(typed)["c"]).qualifiedName, Is.EqualTo("P::b::T"));
                Assert.That(connected.Diagnostics, Is.Empty);
                Assert.That(connectedEnds, Is.EqualTo(new[] { "P::a", "P::b" }));
                Assert.That(connectedEnds, Has.None.StartsWith("P::C"));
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
                Assert.That(chainModel.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'y' cannot be resolved.", "The name 's' cannot be resolved."]));
                Assert.That(QueryChainTarget(chainElements["z"].ToList()[0]), Is.Null);
                Assert.That(QueryChainTarget(chainElements["hidden"].ToList()[0]), Is.Null);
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

            var redefinedThroughImpliedGenerals = models
                .SelectMany(model => model.Elements)
                .OfType<IFeature>()
                .Where(feature => feature.DeclaredName is "theCause" or "theEffect")
                .SelectMany(feature => feature.OwnedRelationship.OfType<IRedefinition>())
                .Select(redefinition => redefinition.RedefinedFeature?.qualifiedName)
                .ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(models, Has.Count.GreaterThan(90));
                Assert.That(models.Sum(model => model.References.Count), Is.GreaterThan(18000));
                Assert.That(models.SelectMany(model => model.Diagnostics).Select(diagnostic => diagnostic.ToString()), Is.Empty);
                Assert.That(redefinedThroughImpliedGenerals, Is.EqualTo(new[] { "Connections::BinaryConnection::source", "Connections::BinaryConnection::target" }));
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
                        in part sim { attribute position; part def T; private attribute hidden; }
                        assign sim.position := 1 { alias U for T; }
                        assign sim.missing := 1;
                        assign sim.hidden := 1;
                    }
                    attribute missing;
                    attribute hidden;
                }
                """;

            var model = Synthesize(text);

            new NameResolver(null, null).Resolve([model]);

            var alias = model.Elements.OfType<IMembership>().ToList().Find(membership => membership.MemberName == "U");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'missing' cannot be resolved.", "The name 'hidden' cannot be resolved."]));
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

        [TestCase("part q { part r; } part r; part probe :> q.r;", "P::q::r")]
        [TestCase("part q; part r; part probe :> q.r;", null)]
        [TestCase("part q { protected part r; } part probe :> q.r;", null)]
        [TestCase("part q { private part r; } part r; part probe :> q.r;", null)]
        [TestCase("part def D { part r; } part q : D; part probe :> q.r;", "P::D::r")]
        public void Resolve_OnLaterStepOfAChain_TakesAVisibleMemberOfTheStepBefore(string members, string target)
        {
            var model = Synthesize($"package P {{ {members} }}");

            new NameResolver(null, null).Resolve([model]);

            var step = model.Elements.OfType<IFeatureChaining>().ToList()[^1];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(step.ChainingFeature?.qualifiedName, Is.EqualTo(target));
                Assert.That(model.Diagnostics, Has.Count.EqualTo(target == null ? 1 : 0));
            }
        }

        [TestCase("attribute frames; item def Beat { attribute frames; } state def S { attribute frames; state s; transition first s accept t : Beat do assign frames := t.frames then s; }", "P::Beat::frames")]
        [TestCase("item def Beat { attribute code; } item def Call { attribute code; } state def S { state s; transition first s accept t : Beat do send new Call(t.code) to s then s; }", "P::Beat::code")]
        [TestCase("part def D { part g : D; } part probe = new D().g.g;", "P::D::g")]
        [TestCase("action def D { out g; } attribute probe = D().g;", "P::D::g")]
        [TestCase("calc def F { return r : D; } part def D { part g; } part probe = F().g;", "P::D::g")]
        [TestCase("part def D { part g : D; } part d : D; part v = d.g; part probe = v.g;", "P::D::g")]
        [TestCase("part def D { part g : D; } part d : D; part v : E = d.g; part def E; part probe = v.g;", null)]
        public void Resolve_OnFeatureTypedByItsPlaceOrItsValue_FindsTheMembersOfThatType(string members, string target)
        {
            var model = Synthesize($"package P {{ {members} }}");

            new NameResolver(null, null).Resolve([model]);

            var lastStep = model.References.Last(reference => reference.Owner is IFeatureChaining or IMembership { OwningRelatedElement: IFeatureChainExpression } or IMembership { OwningRelatedElement: IFeature { OwningRelationship: IMembership { OwningRelatedElement: IFeatureChainExpression } } });
            var found = lastStep.Owner is IFeatureChaining chaining ? chaining.ChainingFeature : ((IMembership)lastStep.Owner).MemberElement;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(found?.qualifiedName, Is.EqualTo(target));
                Assert.That(model.Diagnostics, Has.Count.EqualTo(target == null ? 1 : 0));
            }
        }

        [TestCase("package R { part x; part def G; } part def H { part x; } part def D :> R::G, H { part :>> x; }", "P::H::x")]
        [TestCase("package R { part x; part def G; } part def H { part x; } part def D :> R::G, H { part :>> R::x; }", "P::R::x")]
        [TestCase("part def G { part def x; } part def H { part x; } part def D :> G, H { part :>> x; }", "P::H::x")]
        [TestCase("part def G { part x; } part def H { part x; } part def D :> G, H { part :>> x; }", "P::G::x")]
        [TestCase("package R { part x; part def G; } part x; part def D :> R::G { part y :>> x; }", "P::R::x")]
        [TestCase("package R { part def G; } part x; part def D :> R::G { part y :>> x; }", "P::x")]
        [TestCase("part def C { part x; } part def S { part x; } part d :> C::x : S { part :>> x; }", "P::S::x")]
        [TestCase("part def D { part x; part y :>> x; }", null)]
        public void Resolve_OnRedefinedFeature_TakesAMemberOfAGeneralTypeBeforeAnyOther(string members, string target)
        {
            var model = Synthesize($"package P {{ {members} }}");

            new NameResolver(null, null).Resolve([model]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Elements.OfType<IRedefinition>().Single().RedefinedFeature?.qualifiedName, Is.EqualTo(target));
                Assert.That(model.Diagnostics, Has.Count.EqualTo(target == null ? 1 : 0));
            }
        }

        [Test]
        public void Resolve_OnKerMLRedefinitionThatLosesItsTarget_LeavesNoTargetBehind()
        {
            const string text = """
                package P {
                    classifier C :> B { feature :>> w; }
                    feature w { feature :>> B; }
                    classifier B :> C { feature :>> w; }
                }
                """;

            var model = new ModelSynthesizer().Synthesize(new KerMLParser().Parse(text));

            Assert.That(() => new NameResolver(null, null).Resolve([model]), Throws.Nothing);

            var targets = model.Elements.OfType<IRedefinition>().Select(redefinition => redefinition.RedefinedFeature?.name);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(targets, Is.EqualTo(["w", null, "w"]));
                Assert.That(model.Diagnostics, Has.Count.EqualTo(1));
            }
        }

        [TestCase("private import all B::hidden; part probe :> hidden;", 0)]
        [TestCase("private import all B::C::*; part probe :> inner;", 0)]
        [TestCase("private import B::hidden; part probe :> hidden;", 2)]
        [TestCase("private import B::C::*; part probe :> inner;", 2)]
        [TestCase("view v { expose B::hidden; expose B::C::*; expose B::C::inner; }", 0)]
        [TestCase("view v { expose B::missing; }", 1)]
        public void Resolve_OnImportOfAPrivateMember_ResolvesItOnlyWhenAllIsImported(string members, int unresolved)
        {
            var model = Synthesize($"package P {{ package B {{ private part hidden; private package C {{ private part inner; }} }} {members} }}");

            new NameResolver(null, null).Resolve([model]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Has.Count.EqualTo(unresolved));
                Assert.That(model.Elements.OfType<IMembershipImport>().Where(import => import.ImportedMembership == null).ToList(), Has.Count.LessThanOrEqualTo(unresolved));
            }
        }

        [TestCase("part def Tree { part child : Tree; } part child : Tree; part x = child;", new[] { "P::child" })]
        [TestCase("part def Vehicle { part engine : Engine; } part def Engine { part vehicle : Vehicle; } part vehicle : Vehicle; part engine = vehicle.engine;", new[] { "P::vehicle", "P::Vehicle::engine" })]
        [TestCase("part def A { part k; } part def B { private part k : A; part g = k; }", new[] { "P::B::k" })]
        [TestCase("attribute def N { attribute n : N; attribute i; } attribute n : N; attribute y = x.i; attribute x = n;", new[] { "P::x", "P::N::i", "P::n" })]
        [TestCase("attribute def N { attribute n : N; attribute i; } attribute n : N; attribute x = n; attribute y = x.i;", new[] { "P::n", "P::x", "P::N::i" })]
        [TestCase("attribute def V { attribute a; attribute b; } attribute a; attribute b; attribute v = new V(a, b);", new[] { "P::V", "P::a", "P::b" })]
        [TestCase("attribute w = v.a; attribute def V { attribute a; } attribute a; attribute v = new V(a);", new[] { "P::v", "P::V::a", "P::V", "P::a" })]
        [TestCase("calc def F { in q; return : V; } attribute def V { attribute a; } attribute a; attribute w = v.a; attribute v = F(a);", new[] { "P::v", "P::V::a", "P::F", "P::a" })]
        [TestCase("part def M { attribute mass; } attribute mass; attribute m : M = mass;", new[] { "P::M::mass" })]
        [TestCase("attribute mass; attribute m = mass { attribute mass; }", new[] { "P::m::mass" })]
        public void Resolve_OnNameInAValue_FindsNoMemberOfTheTypeThatTheValueGives(string members, string[] targets)
        {
            var model = Synthesize($"package P {{ {members} }}");

            new NameResolver(null, null).Resolve([model]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(model.Elements.OfType<IMembership>().Where(membership => membership is not IOwningMembership).Select(membership => membership.MemberElement.qualifiedName), Is.EquivalentTo(targets));
            }
        }

        [TestCase("attribute v = other;", 0)]
        [TestCase("in attribute v = other;", 1)]
        [TestCase("attribute v :> plain = other;", 1)]
        public void Resolve_OnMemberOfAValue_FindsItOnlyWhenTheValueGivesTheType(string valued, int unresolved)
        {
            var model = Synthesize($"package P {{ attribute def T {{ attribute k; }} attribute other : T; attribute plain; action def A {{ {valued} attribute w = v.k; }} }}");

            new NameResolver(null, null).Resolve([model]);

            Assert.That(model.Diagnostics, Has.Count.EqualTo(unresolved));
        }

        [TestCase("attribute x = x();", 0)]
        [TestCase("attribute x default = x(1);", 0)]
        [TestCase("attribute x = x()#(1);", 0)]
        [TestCase("attribute x = y(); attribute y = x();", 0)]
        [TestCase("action a = a() { action b; }", 0)]
        [TestCase("part def D { attribute a; attribute max = max(a); } attribute y = D::max.missing;", 1)]
        public void Resolve_OnValueThatInvokesItsOwnFeature_ResolvesTheOtherNames(string members, int unresolved)
        {
            var model = Synthesize($"package P {{ {members} }}");

            new NameResolver(null, null).Resolve([model]);

            Assert.That(model.Diagnostics, Has.Count.EqualTo(unresolved));
        }

        [Test]
        public void Resolve_OnDependencyWithNamesThatWaitForOthers_KeepsTheOrderOfTheText()
        {
            var model = Synthesize("package P { part def A :> B; part def B :> A { part c; dependency P, c to c, A, missing, B; } }");

            new NameResolver(null, null).Resolve([model]);

            var dependency = model.Elements.OfType<IDependency>().ToList()[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dependency.Client.Select(client => client.DeclaredName), Is.EqualTo(["P", "c"]));
                Assert.That(dependency.Supplier.Select(supplier => supplier.DeclaredName), Is.EqualTo(["c", "A", "B"]));
                Assert.That(model.Diagnostics, Has.Count.EqualTo(1));
            }
        }

        [TestCase(TextualNotationLanguage.SysML, new[] { 77, 146 })]
        [TestCase(TextualNotationLanguage.KerML, new[] { 39, 194 })]
        public void Resolve_OnGeneratedModels_DependsOnTheOrderOfTheReferencesOnlyInACircle(TextualNotationLanguage language, int[] seedsWithACircle)
        {
            const int modelCount = 200;
            var differing = new List<int>();
            var resolvedCount = 0;

            foreach (var seed in Enumerable.Range(1, modelCount))
            {
                var text = new ModelTextGenerator(seed, language, 0.5).Write();
                var model = Synthesize(text, language);
                var reordered = Synthesize(text, language);
                var references = reordered.References.ToList();

                reordered.References.Clear();
                reordered.References.AddRange(references.Where(reference => reference.Owner is IDependency));
                reordered.References.AddRange(references.Where(reference => reference.Owner is not IDependency).Reverse());

                new NameResolver(null, null).Resolve([model]);
                new NameResolver(null, null).Resolve([reordered]);

                resolvedCount += references.Count - model.Diagnostics.Count;

                if (!ModelOutline.Write(model.Root).SequenceEqual(ModelOutline.Write(reordered.Root)))
                {
                    differing.Add(seed);
                }
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resolvedCount, Is.GreaterThan(modelCount));
                Assert.That(differing, Is.EqualTo(seedsWithACircle));
            }
        }

        [Test]
        public void Resolve_OnChainOfNamesThatIsTooLong_ReportsIt()
        {
            const int length = 20000;
            var packages = Enumerable.Range(0, length).Select(position => $"package P{position} {{ public import P{position + 1}::*; }}");
            var model = Synthesize($"{string.Join('\n', packages)} package P{length} {{ part x; }} part far :> P0::x; part near :> P{length - 1}::x;");

            new NameResolver(null, null).Resolve([model]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'P0::x' depends on a chain of names that is too long to resolve."]));
                Assert.That(QueryNamedElements(model)["near"].OwnedRelationship.OfType<ISubsetting>().Select(subsetting => subsetting.SubsettedFeature?.DeclaredName), Is.EqualTo(["x"]));
            }
        }

        [TestCase(500, true)]
        [TestCase(3000, false)]
        public void Resolve_OnChainOfUnnamedResults_NeverThrows(int length, bool isNamed)
        {
            var definitions = Enumerable.Range(0, length).Select(position => $"calc def F{position} :> F{position + 1} {{ return; }}");
            var model = Synthesize($"{string.Join('\n', definitions)} calc def F{length} {{ return r; }}");

            Assert.That(() => new NameResolver(null, null).Resolve([model]), Throws.Nothing);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(model.ImpliedNames, Has.Count.EqualTo(length).Or.Count.LessThan(isNamed ? 0 : length));
                Assert.That(model.ImpliedNames.Values.Distinct(), Is.EqualTo(["r"]));
            }
        }

        [TestCase("package e { action <s> e; } ref c default c { variant s; variant e::s; }", "e::e", false)]
        [TestCase("package e { action <s> e; } ref c default c { variant s; variant e::s; }", "e::e", true)]
        [TestCase("package b { ref <s> b; } part def a { requirement w { require s; require b::s; require s; } }", "b::b", false)]
        [TestCase("package b { ref <s> b; } part def a { requirement w { require s; require b::s; require s; } }", "b::b", true)]
        public void Resolve_OnNameFoundThroughTheMemberItNames_LeavesThatMemberOut(string text, string expected, bool isReversed)
        {
            var model = Synthesize(text);

            if (isReversed)
            {
                model.References.Reverse();
            }

            new NameResolver(null, null).Resolve([model]);

            var references = QueryReferencedFeatures(model);
            var others = references.Where((_, position) => position != 1).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(others, Is.Not.Empty);
                Assert.That(references[1]?.qualifiedName, Is.EqualTo(expected));
                Assert.That(others.SelectMany(other => other.OwnedRelationship.OfType<IReferenceSubsetting>()).Select(subsetting => subsetting.ReferencedFeature), Is.All.SameAs(references[1]));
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

        private static SyntaxModel Synthesize(string text, TextualNotationLanguage language = TextualNotationLanguage.SysML)
        {
            return new ModelSynthesizer().Synthesize(language == TextualNotationLanguage.KerML ? new KerMLParser().Parse(text) : new SysMLParser().Parse(text));
        }

        private static Dictionary<string, IElement> QueryNamedElements(SyntaxModel model)
        {
            return model.Elements
                .Where(element => element.DeclaredName != null)
                .GroupBy(element => element.DeclaredName)
                .ToDictionary(group => group.Key, group => group.ToList()[0]);
        }

        private static List<IFeature> QueryReferencedFeatures(SyntaxModel model)
        {
            return [..model.Elements.OfType<IReferenceSubsetting>().Select(referenceSubsetting => referenceSubsetting.ReferencedFeature)];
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
