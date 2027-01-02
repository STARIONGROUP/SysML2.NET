// -------------------------------------------------------------------------------------------------
// <copyright file="RoundTripTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Behaviors;
    using SysML2.NET.Core.POCO.Kernel.Multiplicities;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Metadata;
    using SysML2.NET.Core.POCO.Systems.Occurrences;
    using SysML2.NET.Core.POCO.Systems.States;
    using SysML2.NET.Core.Root.Namespaces;
    using SysML2.NET.Extensions;
    using SysML2.NET.Semantics.Extensions;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;
    using SysML2.NET.Serializer.TextualNotation.Readers.Workspace;
    using SysML2.NET.Serializer.TextualNotation.Tests.Wrapper;
    using SysML2.NET.Serializer.TextualNotation.Writers;
    using SysML2.NET.Serializer.Xmi;

    [TestFixture]
    public class RoundTripTestFixture
    {
        private const string Same = "same model";
        private const string NotRead = "text is not read";
        private const string NotWritten = "writer throws";
        private const string NotParsed = "written text does not parse";
        private const string NotResolved = "written text does not resolve";
        private const string Differs = "model differs";
        private const string NotStable = "written text changes when written again";

        private static readonly Dictionary<string, string> LibraryLedger = [];

        private static readonly Dictionary<string, string> KernelLibraryLedger = [];

        private static readonly Dictionary<string, string> BaselineLedger = [];

        private const string SysMLDeclarations = "item def T; metadata def M { attribute mm; } port pa; port pb; part a { item x; } part b { item x; } part aa; attribute g; action act; constraint con; requirement rq; concern cn; package Z { part zz; }";

        private const string KerMLDeclarations = "classifier T; classifier T2; metaclass M { feature mm; } feature a { feature x; } feature b { feature x; } feature aa; package Z { feature zz; }";

        private static readonly string[] SysMLBodies =
        [
            "package K { % }", "part def K { % }", "part k : T [2] :> aa = 1 { % }", "ref k { % }", "view k { % }", "action def K { % }", "state def K { % }", "exhibit state k { % }", "calc def K { % }",
            "requirement k { % }", "satisfy requirement k { % }", "satisfy requirement k by a { % }", "use case k { % }", "interface def K { % }", "connection k connect a to b { % }", "flow k from a.x to b.x { % }", "succession k first a then b { % }",
            "requirement q { require constraint k { % } }", "requirement q { frame concern k { % } }", "case q { objective k { % } }", "view q { render rendering k { % } }", "verification q { objective { verify requirement k { % } } }",
            "state q { entry action k { % } }", "state q { state s1; state s2; transition k first s1 accept T if g do action z9 then s2 { % } }", "action q { accept k : T { % } }", "action q { if g { % } else { action z1; } }", "action q { merge k { % } }",
            "connection def Q { end part k { % } end part k2; }", "connection def Q { end cr part k { % } end part k2; }", "connection def Q { end view k { % } }"
        ];

        private static readonly string[] SysMLMembers =
        [
            "attribute z;", "ref;", "private ref;", "derived ref;", "ref ordered;", "in;", "ref = 1;", "ref r;", ":> aa;", "individual part i2;", "event occurrence e1;", "view v1;", "end ref;", "connection c1 connect a to b;", "bind a = b;", "first a then b;",
            "flow f1 of T from a.x to b.x;", "succession flow a.x to b.x;", "message m1 from a.x to b.x;", "action t1; then flow f7 from a.x to b.x;", "state s6;", "constraint c4 { true }", "perform act;", "satisfy rq by a;",
            "accept T;", "if g { action z2; }", "entry; then st2; state st2;", "state t1; state t2; transition t3 first t1 accept T if g then t2;", "part def D1;", "alias al for a;", "import Z::*;", "doc /* d */", "metadata md : M;", "@M { mm = 1; }", "#M part p5;", "private @M;",
            "subject sb;", "subject ordered = a;", "require con;", "return rt;", "filter true;", "variant part v4;"
        ];

        private static readonly string[] KerMLBodies =
        [
            "package K { % }", "namespace K { % }", "type K :> T { % }", "classifier K { % }", "struct K { % }", "assoc K { % }", "behavior K { % }", "function K { % }", "metaclass K { % }", "feature k : T [2] :> aa = 1 { % }", "#M feature k { % }",
            "step k { % }", "expr k { % }", "inv k { % }", "connector k from a to b { % }", "binding k of a = b { % }", "succession k first a then b { % }", "flow k from a.x to b.x { % }", "assoc Q { end feature k { % } end feature k2; }", "assoc Q { end cr [1] feature k { % } end feature k2; }",
            "type Q :> T { multiplicity k [2] { % } }", "type Q :> T { member feature k { % } }", "behavior Q { in k { % } }", "function Q { return k { % } }"
        ];

        private static readonly string[] KerMLMembers =
        [
            "feature z;", "feature;", "feature = 1;", "in feature;", "private feature;", "member feature m1;", "end feature;", "end [1] feature en3;", "feature ch chains a.x;", "feature inv1 inverse of a;", "step s1;", "expr e2 { 1 }", "inv { true }",
            "connector a to b;", "connector (a, b, aa);", "binding a = b;", "succession a then b;", "flow of T from a.x to b.x;", "succession flow a.x to b.x;", "type T3 :> T;", "classifier C3;", "assoc A3;", "function F3;", "package P4;", "multiplicity mu2 [3];",
            "subtype T :> T2;", "disjoint T from T2;", "inverse a of b;", "subset a :> b;", "alias al for a;", "private import Z::*;", "doc /* d */", "dependency from a to b;", "metadata md : M;", "@M { mm = 1; }", "#M feature hf;", "filter true;"
        ];

        private static readonly string[] FoldersWithImportedModels =
        [
            "Arrowhead Framework Example",
            "Binding Connectors Example",
            "Flow Usage Example",
            "Interface Example"
        ];

        private ServiceProvider serviceProvider;
        private IServiceScope scope;
        private IImpliedRelationshipProvider impliedRelationshipProvider;
        private List<string> libraryNames;
        private List<SyntaxModel> libraryModels;
        private List<INamespace> libraryRoots;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var files = LibraryCorpus.QueryFiles().ToList();

            this.libraryNames = [..files.Select(file => file.ArgDisplayNames[0])];
            this.libraryModels = [..files.Select(file => Synthesize((string)file.Arguments[0], (TextualNotationLanguage)file.Arguments[1]))];
            this.libraryRoots = [..this.libraryModels.Select(model => model.Root)];

            var services = new ServiceCollection();
            services.AddSysML2Semantics(options => options.EnableLibrarySpecializations = true);
            services.AddLibraryTypeIndex(this.libraryRoots);

            this.serviceProvider = services.BuildServiceProvider();
            this.scope = this.serviceProvider.CreateScope();
            this.impliedRelationshipProvider = this.scope.ServiceProvider.GetRequiredService<IImpliedRelationshipProvider>();

            new NameResolver(null, this.impliedRelationshipProvider).Resolve(this.libraryModels);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.scope.Dispose();
            this.serviceProvider.Dispose();
        }

        [Test]
        public void ReadWriteRead_OnSystemsModelLibraries_GivesTheSameModelExceptForTheLedger()
        {
            var outcomes = new Dictionary<string, string>();

            for (var index = 0; index < this.libraryModels.Count; index++)
            {
                if (this.libraryNames[index].EndsWith(".sysml", StringComparison.Ordinal))
                {
                    outcomes[this.libraryNames[index]] = this.QueryOutcome(this.libraryModels[index], this.libraryRoots, writesAgain: false);
                }
            }

            var failures = outcomes.Where(outcome => outcome.Value != Same).ToDictionary(outcome => outcome.Key, outcome => outcome.Value);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outcomes, Has.Count.EqualTo(58));
                Assert.That(failures, Is.EquivalentTo(LibraryLedger));
            }
        }

        [Test]
        public void ReadWriteRead_OnKernelModelLibraries_GivesTheSameModelExceptForTheLedger()
        {
            var outcomes = new Dictionary<string, string>();

            for (var index = 0; index < this.libraryModels.Count; index++)
            {
                if (this.libraryNames[index].EndsWith(".kerml", StringComparison.Ordinal))
                {
                    outcomes[this.libraryNames[index]] = this.QueryOutcome(this.libraryModels[index], this.libraryRoots, writesAgain: false, language: TextualNotationLanguage.KerML);
                }
            }

            var failures = outcomes.Where(outcome => outcome.Value != Same).ToDictionary(outcome => outcome.Key, outcome => outcome.Value);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outcomes, Has.Count.EqualTo(36));
                Assert.That(failures, Is.EquivalentTo(KernelLibraryLedger));
            }
        }

        [Test]
        public async Task ReadWriteRead_OnWriterBaselines_GivesTheSameModelExceptForTheLedger()
        {
            var baselines = LibraryCorpus.QueryWriterBaselines().ToLookup(baseline => FoldersWithImportedModels.Contains(QueryPathSegments(baseline)[0]));
            var outcomes = new Dictionary<string, string>();

            this.AddOutcomes(outcomes, baselines[false], []);

            foreach (var folder in baselines[true].GroupBy(baseline => QueryPathSegments(baseline)[0]))
            {
                this.AddOutcomes(outcomes, folder, await this.ReadImportedModels(folder.Key));
            }

            var failures = outcomes.Where(outcome => outcome.Value != Same).ToDictionary(outcome => outcome.Key, outcome => outcome.Value);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outcomes, Has.Count.EqualTo(92));
                Assert.That(failures, Is.EquivalentTo(BaselineLedger));
            }
        }

        [Test]
        public void ReadWriteRead_OnApollo11Model_GivesTheSameModel()
        {
            var files = LibraryCorpus.QueryApollo11Model().ToList();
            var models = files.Select(file => Synthesize((string)file.Arguments[0], TextualNotationLanguage.SysML)).ToList();

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve(models);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(files, Has.Count.EqualTo(33));
                Assert.That(models.SelectMany(model => model.Diagnostics), Is.Empty);
            }

            List<INamespace> roots = [..this.libraryRoots, ..models.Select(model => model.Root)];
            var failures = models
                .Select((model, index) => (Name: files[index].ArgDisplayNames[0], Outcome: this.QueryOutcome(model, roots)))
                .Where(result => result.Outcome != Same);

            Assert.That(failures, Is.Empty);
        }

        [Test]
        public void ReadWriteRead_OnNotationThatNeedsItsOwnProduction_WritesThatProduction()
        {
            const string text = """
                package Q { attribute def D; }
                package P {
                    private import Q::D;
                    alias E for D;
                    calc def f { in a; in b; }
                    part def A { ref s; ref t; ref r; ref q; attribute x; attribute y; }
                    part def B :> A {
                        ref u :> s :>> t;
                        ref v :> s ::> r;
                        ref w :> s => q;
                        attribute z = x->f(y);
                        attribute v = x->f({ in c; c }, y);
                        in w default {true};
                    }
                    action def Act { action m; action n; action o; first m; if true then n; else o; }
                    attribute def Sig;
                    state def St { state S1; accept s : Sig then S2; state S2 { state S3; } accept Sig if true then S1; transition S2.S3 then S1; }
                    metadata def Safety;
                    package G { private import Q::*; filter @Safety; }
                    package H { private import Q::**[@Safety]; }
                    part def C { attribute x; attribute k = x istype D; attribute j = x as D; attribute i = x @ D; }
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.SysML);
            var roots = this.libraryRoots.Append(model.Root).ToList();

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            using var writerContext = new TextualNotationWriterContext(model.Root, roots, this.impliedRelationshipProvider);

            var stringBuilder = new IndentedStringBuilder();
            NamespaceTextualNotationBuilder.BuildRootNamespace(model.Root, writerContext, stringBuilder);
            var written = stringBuilder.ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("private import Q::D;"));
                Assert.That(written, Does.Contain("ref u :> s :>> t;"));
                Assert.That(written, Does.Contain("ref v :> s ::> r;"));
                Assert.That(written, Does.Contain("ref w :> s => q;"));
                Assert.That(written, Does.Contain("x->f(y)"));
                Assert.That(written, Does.Contain(", y)"));
                Assert.That(written, Does.Contain("default = { true}"));
                Assert.That(written, Does.Contain("if true then n;").And.Contain("else o;"));
                Assert.That(written, Does.Contain("accept s: Sig then S2;").And.Contain("if true then S1;"));
                Assert.That(written, Does.Contain("filter @ Safety;").And.Contain("::**[@ "));
                Assert.That(written, Does.Contain("x istype D").And.Contain("x as D").And.Contain("x @ D"));
                Assert.That(written, Does.Contain("transition S2.S3 then S1;"));
                Assert.That(written, Does.Not.Contain("first then").And.Not.Contain("transition then").And.Not.Contain("@;"));
                Assert.That(written, Does.Not.Contain("import E;").And.Not.Contain(":> s, "));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnKerMLNotation_WritesTheProductionsAndKeywordsOfKerML()
        {
            const string text = """
                package 'member' {
                    classifier Thing { feature items[0..*] : Thing; }
                    classifier part :> Thing {
                        feature count[0..1] :>> items;
                        feature [1] ordered nonunique : Thing;
                    }
                    assoc Link {
                        end feature near : Thing;
                        end far[1] feature distant : Thing;
                    }
                    classifier Holder {
                        feature a : Thing { feature inner : Thing; }
                        feature b : Thing { feature inner : Thing; }
                        subset a.inner subsets b.inner;
                    }
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.KerML);
            var roots = this.libraryRoots.Append(model.Root).ToList();

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand, TextualNotationLanguage.KerML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("package 'member'"));
                Assert.That(written, Does.Contain("classifier part :> Thing"));
                Assert.That(written, Does.Contain("count[0..1] :>> items;"));
                Assert.That(written, Does.Contain("[1] ordered nonunique : Thing;"));
                Assert.That(written, Does.Contain("end far[1] feature distant : Thing;"));
                Assert.That(written, Does.Contain("subset a.inner :> b.inner;"));
                Assert.That(written, Does.Not.Contain("member expr").And.Not.Contain("{ ;"));
                Assert.That(this.QueryOutcome(model, roots, language: TextualNotationLanguage.KerML), Is.EqualTo(Same));
            }

            var packages = Synthesize("package 'part' { package 'member'; }", TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Write(packages.Root, [packages.Root], TransitionSourceNotation.PreferShorthand, TextualNotationLanguage.KerML), Does.Contain("package part").And.Contain("package 'member'"));
                Assert.That(this.Write(packages.Root, [packages.Root], TransitionSourceNotation.PreferShorthand), Does.Contain("package 'part'").And.Contain("package member"));
            }
        }

        [Test]
        public void ReadWriteRead_OnNonuniqueWithoutMultiplicity_KeepsNonunique()
        {
            const string text = """
                package P {
                    part def A;
                    part a : A;
                    part b : A;
                    connection nonunique connect a to b;
                    connection c1 nonunique connect a to b;
                    connection ordered nonunique connect a to b;
                    binding nonunique bind a = b;
                    interface nonunique connect a to b;
                    action g { perform action nonunique; }
                    connection connect a to b;
                    part c { event occurrence e1; event occurrence e2; attribute x; }
                    part d { attribute y; }
                    flow nonunique from c.x to d.y;
                    message nonunique from c.e1 to c.e2;
                    flow from c.x to d.y;
                    ref q : A;
                    state s {
                        state s1;
                        state s2;
                        transition first s1 accept p[1] :> q when true then s2;
                        transition first s1 accept p[1] nonunique :> q then s2;
                        transition first s1 accept : A nonunique then s2;
                    }
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.SysML);
            var roots = this.libraryRoots.Append(model.Root).ToList();
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written.Split("nonunique"), Has.Length.EqualTo(11));
                Assert.That(written, Does.Contain("    connect a to b;"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnNonuniqueReference_KeepsNonunique()
        {
            const string text = """
                package P {
                    item def S;
                    action a;
                    constraint c;
                    state st;
                    use case u;
                    requirement rq;
                    occurrence e;
                    part def D {
                        perform a nonunique;
                        event e nonunique;
                        assert c nonunique;
                        exhibit st nonunique;
                        include u nonunique;
                        satisfy rq nonunique;
                        view nonunique;
                        perform a;
                    }
                    action def F {
                        action a1;
                        action a2;
                        succession nonunique first a1 then a2;
                        action q nonunique accept S;
                    }
                }
                """;

            var (model, roots) = this.Read(text);
            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written.Split("nonunique"), Has.Length.EqualTo(10));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnDeclaredTransition_KeepsTheDeclaration()
        {
            const string text = """
                package P {
                    state z {
                        state s1;
                        transition nonunique first s1 then s2;
                        transition ordered first s1 if true then s2;
                        transition named first s1 then s2;
                        transition <short> first s1 then s2;
                        transition first s1 then s2;
                        state s2;
                    }
                    state w {
                        entry action e0;
                        transition named first e0 if true then t;
                        transition nonunique first e0 then t;
                        transition typed : T first other if true then t;
                        transition several[1] first other if true then t;
                        state t;
                        state other;
                    }
                    action def T;
                    action def g {
                        action m;
                        succession sized[1] first m if true then n;
                        succession nonunique first m if true then n;
                        succession ordered first m if true then n;
                        action n;
                    }
                }
                """;

            const string otherSource = "package P { state w { entry action e0; transition first other if true then t; state t; state other; } }";

            var (model, roots) = this.Read(text);
            var (otherSourceModel, otherSourceRoots) = this.Read(otherSource);
            var shorthand = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);
            var recorded = this.Write(model.Root, roots, TransitionSourceNotation.AsRecorded);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Concat(otherSourceModel.Diagnostics), Is.Empty);

                foreach (var notation in new[] { TransitionSourceNotation.PreferShorthand, TransitionSourceNotation.AsRecorded })
                {
                    Assert.That(this.Write(otherSourceModel.Root, otherSourceRoots, notation), Does.Contain("transition other if true then t;"));
                    Assert.That(this.QueryOutcome(otherSourceModel, otherSourceRoots, notation), Is.EqualTo(Same));
                }

                foreach (var written in new[] { shorthand, recorded })
                {
                    Assert.That(written.Split("nonunique"), Has.Length.EqualTo(4));
                    Assert.That(written.Split(" ordered"), Has.Length.EqualTo(3));
                    Assert.That(written.Split("transition named first"), Has.Length.EqualTo(3));
                    Assert.That(written, Does.Contain("transition typed: T first other if true then t;").And.Contain("transition several[1] first other if true then t;"));
                    Assert.That(written, Does.Contain("succession sized[1] first m if true then n;"));
                }

                Assert.That(recorded, Does.Contain("transition s1 then s2;"));
                Assert.That(this.QueryOutcome(model, roots, TransitionSourceNotation.AsRecorded), Is.EqualTo(Same));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnTransitionWithAnEffect_KeepsTheEffect()
        {
            const string text = """
                package P {
                    attribute def E;
                    state st;
                    state z {
                        state t;
                        transition first t do action x then st;
                        transition first t if true do action x then st;
                        transition first t accept E do action x then st;
                        transition first t then st;
                    }
                    state w {
                        entry action e0;
                        transition first e0 accept E if true do action y then t;
                        transition first e0 if true then t { doc /* text */ }
                        state t;
                    }
                }
                """;

            const string afterEntryAction = """
                package P {
                    attribute def E;
                    state guard { entry action e0; transition first e0 if true then t; state t; }
                    state trigger { entry action e0; transition first e0 accept E if true then t; state t; }
                    state effect { entry action e0; transition first e0 if true do action y then t; state t; }
                }
                """;

            var (model, roots) = this.Read(text);
            var (entryModel, entryRoots) = this.Read(afterEntryAction);
            var shorthand = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);
            var entryShorthand = this.Write(entryModel.Root, entryRoots, TransitionSourceNotation.PreferShorthand);
            var entryRecorded = this.Write(entryModel.Root, entryRoots, TransitionSourceNotation.AsRecorded);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Concat(entryModel.Diagnostics), Is.Empty);
                Assert.That(shorthand, Does.Contain("transition e0 accept E if true do action y then t;"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Differs));
                Assert.That(entryShorthand, Does.Contain("        if true then t;").And.Not.Contain("transition e0 if true then t;"));
                Assert.That(entryRecorded, Does.Contain("transition e0 if true then t;"));

                foreach (var written in new[] { entryShorthand, entryRecorded })
                {
                    Assert.That(written, Does.Contain("transition e0 accept E if true then t;").And.Contain("transition e0 if true do action y then t;"));
                }

                Assert.That(this.QueryOutcome(entryModel, entryRoots, TransitionSourceNotation.AsRecorded), Is.EqualTo(Same));
                Assert.That(shorthand, Does.Contain("transition do action x then st;").And.Contain("        then st;"));
                Assert.That(shorthand, Does.Contain("accept E if true do action y then t;").And.Contain("/* text */"));
                Assert.That(shorthand, Does.Not.Contain("then st {"));
                Assert.That(this.QueryOutcome(model, roots, TransitionSourceNotation.AsRecorded), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnReferenceWithADeclaration_KeepsTheDeclaration()
        {
            const string text = """
                package P {
                    package L { action run; }
                    action b;
                    constraint c;
                    state st;
                    use case u;
                    requirement rq;
                    occurrence e;
                    concern cc;
                    rendering rd;
                    requirement base;
                    metadata def M;
                    part p2;
                    part p3;
                    part p4;
                    part def D {
                        perform b;
                        perform action <r2> ::> b;
                        #M perform b;
                        perform action [1] ::> b;
                        perform action r ::> L::run;
                        event occurrence e1 ::> e;
                        exhibit state s1 ::> st;
                        include use case u1 ::> u;
                        assert constraint c1 ::> c;
                        assert constraint ::> c = true;
                        assert c;
                        satisfy rq = rq;
                        satisfy requirement r1 ::> rq;
                    }
                    requirement def R {
                        require c;
                        require constraint n1 ::> c;
                        assume constraint [1] ::> c;
                        frame concern n2 ::> cc;
                        require constraint ::> c = true;
                        frame concern ::> cc = cc;
                        require constraint <c2> ::> c;
                        require #M constraint ::> c;
                        frame #M concern ::> cc;
                    }
                    verification def V {
                        objective { verify requirement n3 ::> rq; verify requirement [1] ::> rq; verify requirement ::> rq = rq; }
                    }
                    verification def V2 {
                        objective { verify requirement ::> rq ordered; verify requirement ::> rq nonunique; verify rq :> base; }
                    }
                    view def W { render rendering n4 ::> rd; render rendering ::> rd = rd; render #M rendering ::> rd; }
                    variation part def Y {
                        variant p4;
                        variant p3 : D { doc /* text */ }
                        variant ref q ::> P::p2;
                        variant ref ::> P::p2 = P::p3;
                        variant ref <t> ::> P::p2 [2];
                        variant ref ::> P::p2 ordered;
                        variant ref ::> P::p2 nonunique;
                        variant in ref ::> P::p2;
                        variant derived ref ::> P::p2;
                        variant abstract ref ::> P::p2;
                        variant variation ref ::> P::p2;
                        variant in constant ref ::> P::p2;
                        variant end ref ::> P::p2;
                        variant ref : D ::> P::p2;
                        variant ref :> P::p3 ::> P::p2;
                    }
                }
                """;

            var (model, roots) = this.Read(text);
            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("perform action r ::>").And.Contain("event occurrence e1 ::>").And.Contain("exhibit state s1 ::>"));
                Assert.That(written, Does.Contain("include use case u1 ::>").And.Contain("assert constraint c1 ::>").And.Contain("satisfy requirement r1 ::>"));
                Assert.That(written, Does.Not.Contain("perform action b"));
                Assert.That(written, Does.Contain("perform action <r2> ::>").And.Contain("require constraint <c2> ::>").And.Match("#M perform (P::)?b;"));
                Assert.That(written, Does.Contain("#M constraint ::>").And.Contain("#M concern ::>").And.Contain("#M rendering ::>"));
                Assert.That(written.Split("verify requirement ::>"), Has.Length.EqualTo(4));
                Assert.That(written, Does.Match("verify (P::)?rq :> (P::)?base;"));
                Assert.That(written, Does.Match("variant [\\w:]*p4;").And.Match("variant [\\w:]*p3 ?: ").And.Contain("variant ref q ::>").And.Contain("variant end ref ::>"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnRequiredConstraintWithABody_KeepsTheKeywordForACalculationBody()
        {
            const string calculationBodies = """
                package P {
                    constraint c;
                    attribute def E;
                    requirement def R {
                        require constraint ::> c { true }
                        require constraint ::> c { return z : ScalarValues::Boolean; }
                        assume constraint ::> c { action a; first a; then fork f; }
                        assume constraint ::> c { action a; action b; first a if true then b; }
                        assume constraint ::> c { action a; then b; action b; }
                        assume constraint ::> c { accept x : E; }
                        require constraint ::> c { action a; first a; }
                    }
                }
                """;

            const string requirementBodies = """
                package P {
                    constraint c;
                    requirement def R {
                        require c { subject s; }
                        require constraint ::> c { doc /* text */ }
                        assume constraint ::> c { action a; action b; first a then b; }
                        require c { subject s; actor q; assume c; frame concern f; }
                        require c { action a; then action b; }
                        require c { alias z for P::c; }
                    }
                }
                """;

            var (calculationModel, calculationRoots) = this.Read(calculationBodies);
            var (requirementModel, requirementRoots) = this.Read(requirementBodies);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(calculationModel.Diagnostics.Concat(requirementModel.Diagnostics), Is.Empty);
                Assert.That(this.Write(calculationModel.Root, calculationRoots, TransitionSourceNotation.PreferShorthand).Split(" constraint ::> "), Has.Length.EqualTo(8));
                Assert.That(this.QueryOutcome(calculationModel, calculationRoots), Is.EqualTo(Same));
                Assert.That(this.Write(requirementModel.Root, requirementRoots, TransitionSourceNotation.PreferShorthand), Does.Not.Contain("constraint ::>"));
                Assert.That(this.QueryOutcome(requirementModel, requirementRoots), Is.EqualTo(Same));
            }
        }

        [TestCase("package P { action run; part def D { perform P::run; event run; } }")]
        [TestCase("package P { action run; part def D { perform P::run; ref ::> run; } }")]
        [TestCase("package P { package A { action run; } action run; part def D { perform A::run; perform run; } }")]
        [TestCase("package P { package A { action run; } action run; part def D { perform run; perform A::run; } }")]
        [TestCase("package P { package A { action run; } action run; part def D { perform A::run; perform run; perform run; } }")]
        [TestCase("package P { action run; action def X { action x; action y; } part def D :> X { perform action :>> x ::> run; perform action :>> y ::> run; } }")]
        [TestCase("package P { action run; action def X { action x; } part def D :> X { perform action :>> x ::> run; perform run; } }")]
        [TestCase("package P { action run; part def D { perform P::run; } part def E :> D { action :>> run; event run; } }")]
        [TestCase("package P { part engine; part def Car { part engine { action start; action stop; } } part car : Car { perform engine.start; perform engine.stop; } }")]
        public void ReadWriteRead_OnMembersNamedByReference_KeepsWhatTheyReferTo(string text)
        {
            var (model, roots) = this.Read(text);
            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("perform").And.Not.Contain("perform action run"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [TestCase("action run; part def D { perform P::run; event run; event P::run; ref ::> run; ref ::> P::run; }", new[] { "event run;", "event P::run;", "::> run;", "::> P::run;" }, "perform P::run")]
        [TestCase("constraint c; part def A { constraint c; } part def D :> A { assert constraint :>> c ::> c; assert c; }", new[] { "::> c;", "assert c;" }, "P::c")]
        [TestCase("constraint c; part def A { constraint c; } part def D :> A { assert constraint :>> c ::> P::c; }", new[] { "::> P::c;" }, "::> c;")]
        [TestCase("action x; package Q { action x; } part def D { private import Q::*; perform P::x; event x; }", new[] { "perform P::x;", "event x;" }, "perform x;")]
        [TestCase("package B { private part hidden; private package C { private part inner; } } part inner; view v { expose B::hidden; expose B::C::*; expose B::C::inner; }", new[] { "expose B::hidden;", "expose B::C::*;", "expose B::C::inner;" }, "expose inner;")]
        [TestCase("state x; part def B { state :>> A::x; state x; } part def A :> B; part def C { state y :>> P::x; }", new[] { "state :>> B::x;", "state y :>> x;" }, "state :>> x;")]
        [TestCase("package R { part x; part def G; } part def H { part x; } part def D :> R::G, H { part :>> x; } part def E :> R::G, H { part :>> R::x; }", new[] { "part :>> x;", "part :>> R::x;" }, "H::x")]
        [TestCase("part x; package Q { part x; } package R { part x; part def G; } part def D :> R::G { ref part y :>> P::x ::> Q::x; }", new[] { ":>> P::x ::> Q::x;" }, ":>> x")]
        [TestCase("part x; package R { part x; part def G; } part def D :> R::G { part x :>> P::x; } part def E :> R::G { part x :>> R::x; }", new[] { "part x :>> P::x;", "part x :>> R::x;" }, ":>> x")]
        [TestCase("package O { part def A { part x; } part def B :> A { part z :>> x; } } package Q { part x; part def D :> O::B { part y :>> Q::x; } }", new[] { "part z :>> x;", "part y :>> Q::x;" }, "y :>> x;")]
        [TestCase("package Q { part def A { part y; } part def H :> A { part w :>> y; } part def K; } package R { part def H { part y; } part def G :> Q::K { part z :>> R::H::y; } }", new[] { "part w :>> y;", "part z :>> R::H::y;" }, "z :>> H::y;")]
        [TestCase("part def L { part z; } part def E :> L { part z :>> L::z { part x; } part y :> z::x; }", new[] { "part z :>> L::z", "part y :> z::x;" }, "E::z")]
        [TestCase("part g; part def D { part g; part h : D; } part d : D; part v = d { part w :> P::g; part u :> g; } part c = d.h; part e :> c { part w :> P::g; part u :> g; part :>> g; }", new[] { "part w :> P::g;", "part u :> g;", "part :>> g;" }, "D::g")]
        [TestCase("part g; part def D { part g; } part d : D[*]; part v = d#(1) { part w :> P::g; part u :> g; }", new[] { "part w :> P::g;", "part u :> g;" }, "D::g")]
        [TestCase("part g; part def D { part g; } calc def F { return r : D; } part v = F() { part w :> P::g; part u :> g; } part n = new D() { part w :> P::g; part u :> g; }", new[] { "part w :> P::g;", "part u :> g;" }, "D::g")]
        [TestCase("part g; part def D { part g; } calc def E { return r : D; } calc def F :> E; part v = F() { part w :> P::g; part u :> g; }", new[] { "part w :> P::g;", "part u :> g;" }, "D::g")]
        [TestCase("part def A { part z; } part u = new A() { part w :>> z; } part v = u { part y :> P::A::z; }", new[] { "part w :>> z;", "part y :> A::z;" }, "y :> z;")]
        [TestCase("part y; part def B { part y; } part u = new B(); part s :> u; part v = s { part w :> P::y; part t :> y; }", new[] { "part w :> P::y;", "part t :> y;" }, "B::y")]
        [TestCase("part x { part z; } part def G { part x { part z; } } part def D :> G { part y :>> P::x::z; part :>> x; }", new[] { "part y :>> P::x::z;", "part :>> x;" }, "y :>> x::z;")]
        [TestCase("package Q { action x; } action x; part def D { private import Q::*; action a :>> Q::x; }", new[] { "action a :>> Q::x;" }, "a :>> x;")]
        [TestCase("attribute frames; item def Beat { attribute frames; } part def S { attribute frames; state def T { state s; accept t : Beat do assign frames := t.frames then s; } }", new[] { "assign frames := t.frames" }, "::frames")]
        [TestCase("part def D { part g : D; } part d : D; part v = d.g; part w = v.g; part x = new D().g.g; part y :> v.g;", new[] { "= v.g;", "= new D().g.g;", ":> v.g;" }, "D::g")]
        [TestCase("action x; package Q { action x; } part def D { private import Q::*; perform x; event P::x; }", new[] { "perform x;", "event P::x;" }, "perform P::x;")]
        [TestCase("action x; action s; package Q { action <s> x; } part def D { private import Q::*; action x; event P::s; }", new[] { "event P::s;" }, "event s;")]
        [TestCase("action x; package Q { action x; } package R { action x; } part def D { private import Q::*; private import R::*; event x; event P::x; }", new[] { "event Q::x;", "event P::x;" }, "event x;")]
        [TestCase("action y; package Q { action y; } package R { action y; } part def A { private import R::*; public import Q::*; } part def D :> A { event P::y; event y; }", new[] { "event P::y;", "event y;" }, "R::y;")]
        [TestCase("action x; package Q { action x; } part def D { private import Q::*; perform P::x; perform P::x; }", new[] { "perform P::x;" }, "Q::x")]
        [TestCase("action x; package Q { action y; } part def D { private import Q::*; perform P::x; }", new[] { "perform x;" }, "P::x")]
        [TestCase("action x; package Q { action x; } part def D { public import Q::*; private perform P::x; } part def E { perform Q::x; }", new[] { "private perform P::x;", "perform Q::x;" }, "D::x")]
        public void ReadWriteRead_OnReferenceToANameThatAnotherMemberHas_WritesThePathOnlyWhereItIsNeeded(string members, string[] expected, string unexpected)
        {
            var (model, roots) = this.Read($"package P {{ {members} }}");
            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);

                foreach (var statement in expected)
                {
                    Assert.That(written, Does.Contain(statement));
                }

                Assert.That(written, Does.Not.Contain(unexpected));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [TestCase("package P { part x; part def A { part x; } part def B :> A; package Q { private import P::B::*; part w :> P::x; part u :> x; } }", "private import B::*;", "part w :> P::x;", "part u :> x;")]
        [TestCase("package P { part x; metadata def M; package K { part x; part z; } package Q { private import K::*[@M]; part w :> P::x; part u :> x; } }", "part w :> P::x;", "part u :> K::x;")]
        [TestCase("package A { part x; } package B { part x; part y; } package P { public import A::*; public import B::*; part u :> x; part v :> B::x; part w :> y; }", "part u :> A::x;", "part v :> B::x;", "part w :> y;")]
        [TestCase("package A { part x; package B { part x; part y; } } package P { public import A::**; part u :> x; part w :> y; }", "part u :> A::x;", "part w :> y;")]
        [TestCase("package P { attribute mass; attribute def M { attribute mass; } part def U { attribute m : M = P::mass; attribute n : M = P::mass + 1; } }", "= P::mass;", "= P::mass + 1;")]
        [TestCase("package P { part a; part def D { part a; dependency P::a to P::D; alias a3 for P::a; } }", "dependency a3 to D;", "alias a3 for P::a;")]
        [TestCase("package Lib { part def Node { part next : Node; } } package U { part Node :> Lib::Node::next; }", ":> Lib::Node::next;")]
        [TestCase("package Lib { part def A; } package Facade { public import Lib::A; } public import Facade::A;", "public import Lib::A;")]
        [TestCase("package P { part def D { part r { part s; } } part q : D; part s; part probe :> q.r::s; }", ":> q.r::s;")]
        [TestCase("package P { part def A { part m; } part def B { part m; } part p : A, B; part q :> p.$::P::B::m; part r :> p.m; }", ":> p.$::P::B::m;", ":> p.m;")]
        [TestCase("package R { package b { public import R::**; } package a { } part def c { part d { public import c::a; public import b::**; } part a { } } }", "public import R::**;", "public import c::a;", "public import b::**;")]
        [TestCase("package R { package a { } package b { protected import R::a::*; part c { part a { } } public import b::**; } }", "protected import R::a::*;", "public import b::**;")]
        [TestCase("package a { part x; package a { part x; package b { ref y :> $::a::x; ref z :> x; } } }", "ref y :> $::a::x;", "ref z :> x;")]
        [TestCase("package P { part a; } alias b for P::a; public import b[true];", "alias b for P::a;", "public import b[true];")]
        [TestCase("package P { part def b; } part def b { private alias b for P::b; private import all b[true]; }", "private alias b for P::b;", "private import all b[true];")]
        [TestCase("package b { protected part def e { part def e; } calc def d { dependency b to b; public import all d::**; return : e; } }", "public import all d::**;", "return : e;")]
        [TestCase("package P { action a; package Q { action a; part def D { perform P::a; perform Q::a; } } }", "perform P::a;", "perform Q::a;")]
        [TestCase("package P { action run; package Q { action run; } part def D { perform Q::run; perform P::run; } }", "perform Q::run;", "perform P::run;")]
        [TestCase("package P { action run; part def D { perform P::run; perform run; } }", "perform P::run;", "perform run;")]
        [TestCase("package P { part def V { action run; } part v : V { perform V::run; perform run; } }", "perform V::run;", "perform run;")]
        [TestCase("package P { part def W { part p; } package Q { part p; } variation part v : W { variant Q::p; variant W::p; } }", "variant Q::p;", "variant W::p;")]
        [TestCase("package P { state s; package Q { state s; part def D { exhibit P::s; exhibit Q::s; } } }", "exhibit P::s;", "exhibit Q::s;")]
        [TestCase("package e { action <s> e; } variation part c { variant s; variant e::s; }", "variant s;", "variant e::s;")]
        [TestCase("package e { part c { action c; } } package b { part b { perform e::c.c; perform c; } }", "perform e::c.c;", "perform c;")]
        [TestCase("package P { part { part c { part e; } part e :> c::e; } }", "part e :> c::e;")]
        [TestCase("package P { part def T { part x; } part : T { part q { part x; } part y :> q::x; } }", "part y :> q::x;")]
        [TestCase("package P { part def T; part : T { part c { action run; } perform c::run; } }", "perform c::run;")]
        [TestCase("package P { package C { part { part e; } } package A { public import C::**; } package Q { part e :> A::e; } }", "part e :> A::e;")]
        [TestCase("package Lib { private package Impl { part def T { part m; } } public import Impl::T; } package M { part t : Lib::T; part u :> Lib::T::m; }", "part t: Lib::T;")]
        [TestCase("package Lib { private part def T { part z; } alias U for T; } package M { part w :> Lib::U::z; }", "part w :> $::Lib::U::z;")]
        [TestCase("package Lib { private package H { part def T { part z; } } alias U for H::T; } package M { part u : Lib::U; }", "part u: $::Lib::U;")]
        [TestCase("package C { private part def <V> Vehicle { part engine; } part def U { attribute V; part v :> Vehicle::engine; } }", "part v :> Vehicle::engine;")]
        [TestCase("package P { part def D { part <s> seat; attribute <m> mass; } part d : D; part x :> d.seat; attribute k = d.mass; }", "part x :> d.seat;", "= d.mass;")]
        [TestCase("package P { part c; part def A { part c; } calc def F { in q; return : A; } part x = F(c); }", "= F(c);")]
        public void ReadWriteRead_OnNameThatDependsOnOtherNames_WritesANameThatIsReadAsTheSameElement(string text, params string[] expected)
        {
            var (model, roots) = this.Read(text);
            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);

                foreach (var statement in expected)
                {
                    Assert.That(written, Does.Contain(statement));
                }

                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnTextsThatRedefineMembersOfEachOther_WritesNamesThatAreReadAsTheSameElements()
        {
            const string firstText = ":>> B::D::c;";
            var first = Synthesize(firstText, TextualNotationLanguage.SysML);
            var second = Synthesize("package B { part def D { part c { part d; } } part e :> D::c::d; }", TextualNotationLanguage.SysML);

            new NameResolver(null, this.impliedRelationshipProvider).Resolve([first, second]);

            var written = this.Write(second.Root, [first.Root, second.Root], TransitionSourceNotation.PreferShorthand);
            var firstAgain = Synthesize(firstText, TextualNotationLanguage.SysML);
            var secondAgain = Synthesize(written, TextualNotationLanguage.SysML);

            new NameResolver(null, this.impliedRelationshipProvider).Resolve([firstAgain, secondAgain]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(second.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("part e :> D::c::d;"));
                Assert.That(secondAgain.Diagnostics, Is.Empty);
                Assert.That(ModelOutline.Write(secondAgain.Root), Is.EqualTo(ModelOutline.Write(second.Root)));
            }
        }

        [Test]
        public void Write_AfterAChangeOfTheModel_WritesNamesThatAreRead()
        {
            var providers = new List<IServiceScope>();

            IImpliedRelationshipProvider CreateProvider()
            {
                providers.Add(this.serviceProvider.CreateScope());

                return providers[^1].ServiceProvider.GetRequiredService<IImpliedRelationshipProvider>();
            }

            var reader = new TextualNotationReader(new RootNamespaceIndex(this.libraryRoots), CreateProvider);
            var writer = new TextualNotationWriter(this.libraryRoots, CreateProvider);

            var model = reader.Read("package P { flow def C { end occurrence a; end occurrence b; event occurrence s :> sourceEvent; } }", TextualNotationLanguage.SysML);
            var before = writer.Write(model.Root);

            model.Elements.OfType<IDefinition>().Single().AssignOwnership(new FeatureMembership(), new OccurrenceUsage { DeclaredName = "c", IsEnd = true });
            var after = writer.Write(model.Root);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(before, Does.Contain(":> sourceEvent;"));
                Assert.That(after, Does.Contain("::sourceEvent;"));
                Assert.That(reader.Read(before, TextualNotationLanguage.SysML).Diagnostics, Is.Empty);
                Assert.That(reader.Read(after, TextualNotationLanguage.SysML).Diagnostics, Is.Empty);
                Assert.That(providers, Has.Count.EqualTo(5));
            }

            providers.ForEach(provider => provider.Dispose());
        }

        [Test]
        public async Task WriteAsync_SeveralModelsAtOnceWithOneProvider_WritesEachAsOnItsOwn()
        {
            using var scopeOfOne = this.serviceProvider.CreateScope();
            using var scopeOfAll = this.serviceProvider.CreateScope();
            var providerOfOne = scopeOfOne.ServiceProvider.GetRequiredService<IImpliedRelationshipProvider>();
            var providerOfAll = scopeOfAll.ServiceProvider.GetRequiredService<IImpliedRelationshipProvider>();
            var models = this.libraryModels.Where(model => model.Tree.Source.Text.Length < 20000).ToList();

            List<string> WriteEach(TextualNotationWriter writer) => [..models.Select(model => writer.Write(model.Root, new TextualNotationWriterOptions { Language = model.Tree.Language }))];

            var expected = WriteEach(new TextualNotationWriter(this.libraryRoots, () => providerOfOne));
            var sharing = new TextualNotationWriter(this.libraryRoots, () => providerOfAll);
            var texts = await Task.WhenAll(models.Select(model => sharing.WriteAsync(model.Root, new TextualNotationWriterOptions { Language = model.Tree.Language })));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(models, Has.Count.GreaterThan(50));
                Assert.That(texts, Is.EqualTo(expected));
                Assert.That(texts, Is.Not.EqualTo(WriteEach(new TextualNotationWriter(this.libraryRoots))));
            }
        }

        [Test]
        public void Write_OnImportOfAMembershipWithoutMemberElement_WritesTheOtherMembers()
        {
            var (model, roots) = this.Read("package P { part a; public import Q::b; } package Q { alias b for P::a; part c :> P::a; }");
            model.Elements.OfType<IMembershipImport>().ToList()[0].ImportedMembership = new Membership { Id = Guid.NewGuid() };

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(written, Does.Contain("part c :> b;"));
                Assert.That(written, Does.Contain("alias b for P::a;"));
                Assert.That(written, Does.Not.Contain("Q::b"));
            }
        }

        [TestCase("state def S { flow f from a.x to b.x; state s; }", "flow f from a.x to b.x;", "action f")]
        [TestCase("state s { state t; then flow f from a.x to b.x; }", "then flow f from a.x to b.x;", "action f")]
        [TestCase("exhibit state s { message m of T from a.x to b.x; }", "message m of T from a.x to b.x;", "action m")]
        [TestCase("state s parallel { }", "state s parallel { }", "state s;")]
        [TestCase("state def S parallel { @M; }", "state def S parallel { }", "state def S;")]
        [TestCase("state s { }", "state s;", "parallel")]
        [TestCase("part def D { ref; part p; }", "ref; part p;", "{ ;")]
        [TestCase("part def D { private ref; derived ref; part p; }", "private ref; derived ref; part p;", "private;")]
        [TestCase("part def D { ref = 1; :> a = 2; part r; }", "ref = 1; :> a = 2;", "ref :>")]
        [TestCase("connection def C { end part p { ref r; ref; part q; } end part t; }", "end part p { ref r; ref; part q; }", "end r")]
        [TestCase("connection def C { end r part p { part q; } end part t; }", "end r part p { part q; }", "ref r")]
        [TestCase("connection def C { end part p { variant part v; } end part t; }", "end part p { variant part v; }", "end v")]
        [TestCase("connection def C { end view v { filter true; } end part t; }", "filter true;", "end true")]
        [TestCase("requirement q { require constraint c { @M { mm = 1; } } }", "mm = 1;", "#M")]
        [TestCase("requirement q { require #M constraint c { true } }", "#M constraint c {", "@")]
        [TestCase("requirement q { frame concern c { metadata m : M; } }", "@ m: M;", "#M")]
        [TestCase("verification q { objective { verify requirement c { metadata m : M; } } }", "@ m: M;", "#M")]
        [TestCase("view q { render rendering c { metadata m : M; } }", "@ m: M;", "#M")]
        [TestCase("satisfy requirement q { subject s; }", "satisfy requirement q { subject s; }", " by ")]
        [TestCase("satisfy requirement q { attribute t; subject = a; }", "{ attribute t; subject = a; }", " by ")]
        [TestCase("requirement r; satisfy r { subject ordered = a; }", "satisfy r { subject ordered = a; }", " by ")]
        [TestCase("requirement r; satisfy r { @M; subject = a; }", "satisfy r { @ M; subject = a; }", " by ")]
        [TestCase("requirement q { require constraint c { private @M; } } part p { private @M; }", "part p { private @ M; }", "#M")]
        [TestCase("requirement r; #M satisfy r by a { attribute t; }", "satisfy r by a { attribute t; }", "@")]
        [TestCase("satisfy requirement q by a { attribute t; }", "satisfy requirement q by a { attribute t; }", "subject")]
        public void ReadWriteRead_OnMemberOfABody_WritesItAsAMemberOfThatBody(string text, string expected, string unexpected)
        {
            var (model, roots) = this.Read($"package P {{ part a {{ item x; }} part b {{ item x; }} item def T; metadata def M {{ attribute mm; }} {text} }}");
            var written = string.Join(" ", this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain(expected));
                Assert.That(written, Does.Not.Contain(unexpected));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void Write_OnEmptyReferenceInATransition_LeavesOutOnlyTheLastMember()
        {
            var (model, roots) = this.Read("state def S { state a; state b; transition t first a then b { ref; part p; } transition u first a then b { private ref; } transition w first a then b { ref ordered; } transition v first a then b; }");
            var closed = model.Elements.OfType<ITransitionUsage>().Single(transition => transition.DeclaredName == "v");
            closed.AssignOwnership(new FeatureMembership(), new ReferenceUsage());
            closed.AssignOwnership(new FeatureMembership { IsImplied = true }, new ReferenceUsage { DeclaredName = "implied" });

            var written = string.Join(" ", this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("transition t first a then b { ref; part p; }"));
                Assert.That(written, Does.Contain("transition u first a then b { private ref; }"));
                Assert.That(written, Does.Contain("transition w first a then b { ref ordered; }"));
                Assert.That(written, Does.Contain("transition v first a then b; }"));
            }
        }

        [TestCase(TextualNotationLanguage.SysML)]
        [TestCase(TextualNotationLanguage.KerML)]
        public void ReadWriteRead_OnEveryMemberInEveryBody_GivesTheSameModel(TextualNotationLanguage language)
        {
            var (declarations, bodies, members) = language == TextualNotationLanguage.SysML
                ? (SysMLDeclarations, SysMLBodies, SysMLMembers)
                : (KerMLDeclarations, KerMLBodies, KerMLMembers);

            var outcomes = new List<string>();
            string[] closingReferenceOfTransition = language == TextualNotationLanguage.SysML ? [$"then s2 {{ {members[0]} ref; }} }}"] : [];

            foreach (var text in bodies.SelectMany(body => members.SelectMany(member => new[] { $"{member} {members[0]}", $"{members[0]} {member}" }, (_, content) => body.Replace("%", content, StringComparison.Ordinal))))
            {
                var model = Synthesize($"{declarations} {text}", language);
                new NameResolver(null, this.impliedRelationshipProvider).Resolve([model]);

                if (model.Diagnostics.Count == 0)
                {
                    outcomes.Add($"{text} {this.QueryOutcome(model, [model.Root], writesAgain: false, language: language)}");
                }
            }

            var differences = outcomes.Where(outcome => !outcome.EndsWith(Same, StringComparison.Ordinal)).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outcomes, Has.Count.GreaterThan(bodies.Length * members.Length));
                Assert.That(differences.Where(outcome => !closingReferenceOfTransition.Any(outcome.Contains)), Is.Empty);
                Assert.That(differences, Has.Count.EqualTo(closingReferenceOfTransition.Length));
            }
        }

        [TestCase(TextualNotationLanguage.SysML, 1)]
        [TestCase(TextualNotationLanguage.SysML, 100001)]
        [TestCase(TextualNotationLanguage.KerML, 1)]
        [TestCase(TextualNotationLanguage.KerML, 100001)]
        public void ReadWriteRead_OnGeneratedModels_GivesTheSameModel(TextualNotationLanguage language, int firstSeed)
        {
            const int modelCount = 100;
            var outcomes = new List<string>();

            foreach (var seed in Enumerable.Range(firstSeed, modelCount))
            {
                var generator = new ModelTextGenerator(seed, language, 0.04);
                var model = Synthesize(generator.Write(), language);
                new NameResolver(null, this.impliedRelationshipProvider).Resolve([model]);

                for (var attempt = 0; attempt < 8 && model.Diagnostics.Count != 0; attempt++)
                {
                    model = Synthesize(generator.WriteWithoutNamesAt(model.Diagnostics.Select(diagnostic => diagnostic.Start)), language);
                    new NameResolver(null, this.impliedRelationshipProvider).Resolve([model]);
                }

                if (model.Diagnostics.Count == 0)
                {
                    outcomes.Add($"{seed} {this.QueryOutcome(model, [model.Root], writesAgain: false, language: language)}");
                }
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outcomes, Has.Count.GreaterThan(modelCount / 2));
                Assert.That(outcomes.Where(outcome => !outcome.EndsWith(Same, StringComparison.Ordinal)), Is.Empty);
            }
        }

        [TestCase("part def G { protected part x; }", "part x; part def D :> L::G { part y :>> P::x; } part def E :> L::G { part y :>> x; }", "D::y P::x E::y L::G::x")]
        [TestCase("part def G { private part x; }", "part x; part def D :> L::G { part y :>> P::x; }", "D::y P::x")]
        [TestCase("package Q { part x; } private import Q::*; part def G;", "part x; part def D :> L::G { part y :>> P::x; }", "D::y P::x")]
        [TestCase("part def G { protected part x; } part def H :> G;", "part def D :> L::H { part :>> x; }", "D::x L::G::x")]
        [TestCase("part def G { part g; }", "part g; part d : L::G; part v = d { part w :>> P::g; }", "v::w P::g")]
        [TestCase("part def G { part g; }", "part g; part d : L::G; part v = d { part w :>> g; }", "v::w L::G::g")]
        public void ReadWriteRead_OnRedefinedFeatureOfAnotherRootNamespace_KeepsTheFeature(string libraryMembers, string members, string redefinitions)
        {
            var (library, _) = this.Read($"package L {{ {libraryMembers} }}");
            var written = $"package P {{ {members} }}";

            for (var pass = 0; pass < 2; pass++)
            {
                var model = Synthesize(written, TextualNotationLanguage.SysML);
                new NameResolver(new RootNamespaceIndex([..this.libraryRoots, library.Root]), this.impliedRelationshipProvider).Resolve([model]);

                var names = model.Elements.OfType<IRedefinition>()
                    .Select(redefinition => $"{redefinition.RedefiningFeature.qualifiedName["P::".Length..]} {redefinition.RedefinedFeature?.qualifiedName}");

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(model.Diagnostics, Is.Empty);
                    Assert.That(string.Join(" ", names), Is.EqualTo(redefinitions));
                }

                written = this.Write(model.Root, [..this.libraryRoots, library.Root, model.Root], TransitionSourceNotation.PreferShorthand);
            }
        }

        [Test]
        public void Write_OnFeaturesThatTakeTheirNamesFromEachOther_WritesTheModel()
        {
            var (model, roots) = this.Read("package P { part def X { part u; part v; } part def A :> X { part :>> u; part :>> v; } }");
            var redefinitions = model.Elements.OfType<IRedefinition>().ToList();

            Assert.That(this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand), Does.Contain(":>> u;").And.Contain(":>> v;"));

            redefinitions[0].RedefinedFeature = redefinitions[1].RedefiningFeature;
            redefinitions[1].RedefinedFeature = redefinitions[0].RedefiningFeature;

            Assert.That(() => this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand), Throws.Nothing);
        }

        [Test]
        public void ReadWriteRead_OnPathThroughAnUnnamedFeature_NamesItByWhatItRedefines()
        {
            const string functions = """
                package P {
                    classifier X;
                    function F { return <r> result : X; }
                    function G specializes F { return : X { feature inner; } }
                    feature a subsets G::r::inner;
                    feature b subsets G::result::inner;
                }
                """;

            const string ends = "package P { assoc A { end feature a1; end feature a2; } assoc B specializes A { end feature { feature deep; } end feature; } feature z subsets B::a1::deep; }";
            const string shortName = "package P { classifier X; function F { return <r> : X; } function G specializes F { return : X { feature inner; } } feature a subsets G::r::inner; }";
            const string ownShortName = "package P { classifier X; function F { return <r> result : X; } function G specializes F { return <own> : X { feature inner; } } feature a subsets G::own::inner; feature b subsets G::result::inner; }";
            const string unknown = "package P { classifier X; function F { return <r> result : X; } function G specializes F { return : X { feature inner; } } feature a subsets G::other::inner; }";

            var (functionModel, functionRoots) = this.Read(functions, TextualNotationLanguage.KerML);
            var (endModel, endRoots) = this.Read(ends, TextualNotationLanguage.KerML);
            var (shortNameModel, shortNameRoots) = this.Read(shortName, TextualNotationLanguage.KerML);
            var (ownShortNameModel, _) = this.Read(ownShortName, TextualNotationLanguage.KerML);
            var (unknownModel, _) = this.Read(unknown, TextualNotationLanguage.KerML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(functionModel.Diagnostics.Concat(endModel.Diagnostics).Concat(shortNameModel.Diagnostics), Is.Empty);
                Assert.That(this.QueryOutcome(shortNameModel, shortNameRoots, language: TextualNotationLanguage.KerML), Is.EqualTo(Same));
                Assert.That(ownShortNameModel.Diagnostics, Has.Count.EqualTo(1).And.One.Property("Message").Contains("G::result"));
                Assert.That(this.QueryOutcome(functionModel, functionRoots, language: TextualNotationLanguage.KerML), Is.EqualTo(Same));
                Assert.That(this.QueryOutcome(endModel, endRoots, language: TextualNotationLanguage.KerML), Is.EqualTo(Same));
                Assert.That(unknownModel.Diagnostics, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void ReadWriteRead_OnMultiplicityDeclaration_KeepsItsNameAndBody()
        {
            const string text = """
                package P {
                    classifier A { multiplicity m [1] { doc /* text */ } }
                    classifier B :> A { multiplicity n [1]; }
                    classifier C [2] :> A { multiplicity o [1..3]; }
                    classifier D { multiplicity [1..2] { feature x; } }
                    feature f { multiplicity <s> [6]; }
                    feature g { multiplicity z [0..*] { doc /* text */ feature y; } }
                    multiplicity top [1] { feature w; }
                    multiplicity e subsets top { feature v; }
                    feature h [1..4];
                    feature i { multiplicity t [1] { member expr u; } }
                    feature j { feature x; feature y; flow nonunique from x to y; }
                    type T :> B { multiplicity m [1]; }
                    type U [2] :> B { multiplicity p [1..3]; }
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.KerML);
            var roots = this.libraryRoots.Append(model.Root).ToList();
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand, TextualNotationLanguage.KerML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("classifier B :> A").And.Contain("classifier C[2] :> A").And.Contain(" h[1..4];"));
                Assert.That(written, Does.Not.Contain("1..]"));
                Assert.That(this.QueryOutcome(model, roots, language: TextualNotationLanguage.KerML), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnFlowPayload_KeepsEverythingAfterTheTyping()
        {
            const string text = """
                package P {
                    part def A;
                    ref b : A;
                    part c { attribute x; }
                    part d { attribute y; }
                    flow of A from c.x to d.y;
                    flow of A[1] from c.x to d.y;
                    flow of [2] A from c.x to d.y;
                    flow of [3] : A :> b from c.x to d.y;
                    flow of [4] :> b from c.x to d.y;
                    flow of : A[5] = b from c.x to d.y;
                    flow of [6] : A = b from c.x to d.y;
                    flow of : A nonunique from c.x to d.y;
                    flow of p : A[7] :> b from c.x to d.y;
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.SysML);
            var roots = this.libraryRoots.Append(model.Root).ToList();
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("flow of A from").And.Contain("flow of A[1] from").And.Contain("flow of[2] A from"));
                Assert.That(written, Does.Not.Contain("flow of : A from"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }

            var kermlModel = Synthesize("package P { classifier A; feature b : A; feature c { feature x; } feature d { feature y; } flow f1 of = b from c.x to d.y; flow f2 of p = b from c.x to d.y; flow f3 of [1] : A = b from c.x to d.y; flow f4 of A from c.x to d.y; }", TextualNotationLanguage.KerML);
            var kermlRoots = this.libraryRoots.Append(kermlModel.Root).ToList();
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([kermlModel]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(kermlModel.Diagnostics, Is.Empty);
                Assert.That(this.QueryOutcome(kermlModel, kermlRoots, language: TextualNotationLanguage.KerML), Is.EqualTo(Same));
            }
        }

        [Test]
        public void Write_OnNamedMultiplicityInSysML_WritesTheRestOfTheDeclaration()
        {
            var model = Synthesize("package P { part def A; part a[2] : A { part inner; } }", TextualNotationLanguage.SysML);
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);
            model.Elements.OfType<IMultiplicityRange>().Single().DeclaredName = "m";

            var written = this.Write(model.Root, [..this.libraryRoots, model.Root], TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(written, Does.Contain("part a[2] : A {").And.Contain("part inner;"));
                Assert.That(written, Does.Not.Contain("multiplicity"));
            }
        }

        [Test]
        public void Write_OnInheritedMemberOfAPrivateType_NamesItThroughATypeThatInheritsIt()
        {
            const string library = "package Lib { private part def Hidden { attribute x; } part def Shown :> Hidden; part def Other; }";
            const string text = "package P { part def C :> Lib::Shown { part inner { attribute x; attribute y = Lib::Shown::x; attribute z = x; } } part def D :> Lib::Other; }";

            var libraryModel = Synthesize(library, TextualNotationLanguage.SysML);
            var model = Synthesize(text, TextualNotationLanguage.SysML);
            List<INamespace> roots = [..this.libraryRoots, libraryModel.Root, model.Root];

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([libraryModel, model]);

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            var hiding = Synthesize("package L { private part def H { part x; } part def S :> H; }", TextualNotationLanguage.SysML);
            var referring = Synthesize("package M { ref b :> L::S::x; }", TextualNotationLanguage.SysML);
            List<INamespace> documentRoots = [..this.libraryRoots, hiding.Root, referring.Root];

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([hiding, referring]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(hiding.Diagnostics.Concat(referring.Diagnostics), Is.Empty);
                Assert.That(this.Write(referring.Root, documentRoots, TransitionSourceNotation.PreferShorthand), Does.Contain("ref b :> L::S::x;"));
                Assert.That(this.QueryOutcome(referring, documentRoots), Is.EqualTo(Same));
                Assert.That(libraryModel.Diagnostics.Concat(model.Diagnostics), Is.Empty);
                Assert.That(written, Does.Contain("attribute y = Lib::Shown::x;").And.Contain("attribute z = x;"));
                Assert.That(written, Does.Not.Contain("Hidden"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnKerMLNotationOfRelationshipsAndMetadata_GivesTheSameModel()
        {
            const string text = """
                package Q { feature q; }
                package P {
                    metaclass M { feature v; }
                    classifier B;
                    #M classifier C :> B;
                    @M;
                    assoc A { end #M feature f : B; end feature g : B; }
                    assoc L { end e = x; end [1] feature c : B; }
                    type T :> B;
                    type all U :> B;
                    classifier 'type';
                    feature x : 'type';
                    alias X for B { doc /* d */ }
                    specialization subtype C :> B { doc /* e */ }
                    public import Q::*[true];
                    classifier K {
                        @M { public import Q::*; feature :>> v; }
                        feature a;
                        feature b;
                        binding [1] of a = b;
                        succession [1] first a then b;
                        connector [1] from a to b;
                        feature = 1;
                        feature;
                        feature w { @M { :>> v = 1; } }
                        feature u { @M about a; }
                        feature n { multiplicity m [1]; }
                        feature o : B { multiplicity m [1]; }
                    }
                    classifier c1; classifier c2; classifier c3; classifier s1; classifier s2;
                    dependency c1, c2, c3 to s1, s2;
                    dependency c1 to s1 { doc /* dd */ }
                    dependency c2 to s1 { @M { :>> v = 1; } }
                    dependency c3 to s1 { @m1 : M; }
                    #M dependency c1 to s2;
                    feature h featured by B;
                    feature h2 featured by B, C;
                    feature h3 featured by B disjoint from h;
                    feature ia { feature ic; }
                    feature ib;
                    inverse ib of ia.ic;
                    inverse ia.ic of ib;
                    feature ix inverse of ia.ic;
                    function Fn { return : Base::Anything; }
                    expr fx : Fn;
                    feature fs = fx.result;
                    package Outer { package Inner { feature iz; } public import Inner::iz; alias iy for Inner::iz; }
                    feature tf : B;
                    feature tg : B;
                    typing tf : B;
                    redefinition tg :>> tf;
                    featuring F1 of tf by B;
                    inverting I1 inverse tf of tg;
                    conjugate c1 ~ c2 { doc /* cj */ }
                    struct S { out feature o : B; in feature i : B; out feature oq; in feature ip; }
                    feature sa : S;
                    feature sb : S;
                    flow f1 of p : B from sa.o to sb.i;
                    flow f3 of [1] B from sa.o to sb.i;
                    flow f5 of p[1] : B from sa.o to sb.i;
                    succession flow sa.oq to sb.ip;
                    inv false k { true }
                    filter @M;
                    private import Q::**[@M and true];
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.KerML);
            var roots = this.libraryRoots.Append(model.Root).ToList();

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand, TextualNotationLanguage.KerML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("#M classifier C :> B;"));
                Assert.That(written, Does.Contain("@ M;"));
                Assert.That(written, Does.Contain("#M feature f : B;"));
                Assert.That(written, Does.Contain("type T :> B;").And.Contain("type all U :> B;"));
                Assert.That(written, Does.Contain("x : 'type';"));
                Assert.That(written, Does.Contain("alias X for B {").And.Contain("/* d */"));
                Assert.That(written, Does.Contain("subtype C :> B {").And.Contain("/* e */"));
                Assert.That(written, Does.Contain("public import Q::*[true];"));
                Assert.That(written, Does.Contain("public import Q::*;").And.Contain("feature :>> v;"));
                Assert.That(written, Does.Contain("binding[1] of a = b;"));
                Assert.That(written, Does.Contain("succession[1] first a then b;"));
                Assert.That(written, Does.Contain("connector[1] from a to b;"));
                Assert.That(written, Does.Contain("feature = 1;").And.Contain("feature;"));
                Assert.That(written, Does.Contain("dependency c1, c2, c3 to s1, s2;"));
                Assert.That(written, Does.Contain("end e = x;").And.Contain("end[1] feature c : B;"));
                Assert.That(written, Does.Contain("@ M about a;").And.Not.Contain("#M w").And.Not.Contain("#M u"));
                Assert.That(written, Does.Contain("multiplicity m[1];").And.Not.Contain(" n[1]").And.Not.Contain("o : B[1]"));
                Assert.That(written, Does.Not.Contain("T T").And.Not.Contain("member :").And.Not.Contain("package;"));
                Assert.That(written, Does.Contain("dependency c1 to s1 {").And.Contain("/* dd */").And.Contain("#M dependency c1 to s2;"));
                Assert.That(written, Does.Contain("dependency c2 to s1 {").And.Contain("dependency c3 to s1 {").And.Not.Contain("#M dependency c2").And.Not.Contain("#M dependency c3"));
                Assert.That(written, Does.Contain("h featured by B;").And.Contain("h2 featured by B, C;").And.Contain("h3 featured by B disjoint from h;"));
                Assert.That(model.Elements.Where(element => element.DeclaredName == "h2").ToList()[0].OwnedRelationship.OfType<ITypeFeaturing>().ToList(), Has.Count.EqualTo(2));
                Assert.That(model.Elements.OfType<IFeatureInverting>().ToList(), Has.Count.EqualTo(4));
                Assert.That(model.Elements.OfType<IFeatureInverting>().Select(inverting => inverting.InvertingFeature), Has.None.Null);
                Assert.That(written, Does.Contain("fs = fx.result;").And.Not.Contain("fx.;"));
                Assert.That(written, Does.Contain("public import Inner::iz;").And.Not.Contain("import P::Outer::iz;"));
                Assert.That(written, Does.Contain("typing tf : B;").And.Contain("redefinition tg :>> tf;").And.Contain("featuring F1 of tf by B;").And.Contain("inverting I1 inverse tf of tg;"));
                Assert.That(written, Does.Contain("/* cj */").And.Contain("succession flow sa.oq to sb.ip;").And.Contain("flow f1 of p").And.Contain("inv false k"));
                Assert.That(this.QueryOutcome(model, roots, language: TextualNotationLanguage.KerML), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnSysMLNotationOfRelationshipsAndMetadata_GivesTheSameModel()
        {
            const string text = """
                package F {
                    metadata def M { attribute v : ScalarValues::Integer; }
                    part def A; part def B; port def Q; connection def C; interface def I; allocation def L;
                    part p : A; part q : A; port r : Q; port s : Q;
                    dependency A to B { doc /* x */ }
                    dependency d2 from A to B { comment /* c */ }
                    #M dependency A to B { doc /* y */ }
                    dependency d4 from A to B { @M; }
                    dependency d5 from A to B { @M { :>> v = 1; } }
                    dependency d6 from A to B { @m1 : M; }
                    connection [1] connect p to q { doc /* z */ }
                    connection [1] : C connect p to q;
                    connection ordered connect p to q;
                    connection;
                    connection [2];
                    interface [1] connect r to s;
                    interface [1] : I connect r to s;
                    interface;
                    interface [3];
                    allocation [1] allocate p to q;
                    allocation [1] : L allocate p to q;
                    allocation;
                    allocation [2];
                    @M about p;
                    metadata m : M;
                    @M { :>> v = 2; }
                    constraint c; concern cn; rendering rd; requirement rq; action a; state st; use case u;
                    requirement def R { require c[1]; frame cn[1]; assert c[1]; satisfy rq[1]; }
                    view def VD { render rd[1]; }
                    part def X { perform a[1]; exhibit st[1]; }
                    use case def U { include u[1]; }
                    calc def Cd { return : ScalarValues::Real; }
                    calc cc : Cd;
                    attribute rs = cc.result;
                    calc def Ce :> Cd { return : ScalarValues::Real; }
                    calc ce : Ce;
                    attribute rt = ce.result;
                    package Outer { package Inner { part iz; } public import Inner::iz; alias iy for Inner::iz; }
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.SysML);
            var roots = this.libraryRoots.Append(model.Root).ToList();

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("dependency A to B {").And.Contain("/* x */").And.Contain("/* c */").And.Not.Contain("#dependency"));
                Assert.That(written, Does.Contain("#M dependency A to B {").And.Contain("#M dependency d4 from A to B;"));
                Assert.That(written, Does.Contain("dependency d5 from A to B {").And.Contain("dependency d6 from A to B {").And.Contain("@ m1: M;"));
                Assert.That(written, Does.Contain("connection[1] connect p to q {").And.Contain("/* z */").And.Contain("connection[1] : C connect p to q;"));
                Assert.That(written, Does.Contain("connection ordered connect p to q;").And.Contain("connection;").And.Contain("connection[2];"));
                Assert.That(written, Does.Contain("interface[1] connect r to s;").And.Contain("interface[1] : I connect r to s;").And.Contain("interface;").And.Contain("interface[3];"));
                Assert.That(written, Does.Contain("allocation[1] allocate p to q;").And.Contain("allocation[1] : L allocate p to q;").And.Contain("allocation;").And.Contain("allocation[2];"));
                Assert.That(written, Does.Not.Contain("(,)"));
                Assert.That(written, Does.Contain("@ M about p;").And.Contain("@ m: M;").And.Not.Contain("item"));
                Assert.That(model.Elements.OfType<IMetadataUsage>().ToList(), Has.Count.EqualTo(7));
                Assert.That(written, Does.Contain("require c[1];").And.Contain("frame cn[1];").And.Contain("render rd[1];"));
                Assert.That(written, Does.Contain("perform a[1];").And.Contain("exhibit st[1];").And.Contain("include u[1];"));
                Assert.That(written, Does.Contain("rs = cc.result;").And.Not.Contain("cc.;"));
                Assert.That(written, Does.Contain("rt = ce.result;").And.Not.Contain("ce.;"));
                Assert.That(written, Does.Contain("public import Inner::iz;").And.Not.Contain("import F::Outer::iz;"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnMembershipImport_NamesTheImportedMembership()
        {
            const string text = """
                package Q { attribute def <d> D; attribute def X; alias E2 for X; }
                package F { alias X for Q::X; }
                package P1 { private import Q::D; alias E for D; }
                package P2 { private import Q::X; private import F::*; attribute a : X; }
                package P3 { private import Q::E2; }
                package P4 { private import SI::kg; alias kilo for kg; }
                package Lib { package R { attribute def Y; alias E3 for Y; } }
                package P5 { private import Lib::R; private import R::E3; attribute b : E3; }
                """;

            var model = Synthesize(text, TextualNotationLanguage.SysML);
            var roots = this.libraryRoots.Append(model.Root).ToList();

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            using var writerContext = new TextualNotationWriterContext(model.Root, roots, this.impliedRelationshipProvider);

            var stringBuilder = new IndentedStringBuilder();
            NamespaceTextualNotationBuilder.BuildRootNamespace(model.Root, writerContext, stringBuilder);
            var written = stringBuilder.ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("private import Q::d;"));
                Assert.That(written, Does.Contain("private import Q::X;"));
                Assert.That(written, Does.Contain("private import Q::E2;"));
                Assert.That(written, Does.Contain("private import SI::kg;"));
                Assert.That(written, Does.Contain("private import Lib::R::E3;"));
                Assert.That(written, Does.Not.Contain("import d;").And.Not.Contain("import X;").And.Not.Contain("import kg;"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void Write_OnImportOfAHiddenPackageNamedByAKeyword_QuotesTheKeyword()
        {
            var (model, roots) = this.Read("package 'part' { package 'state' { part def X; } } package N { private import 'part'::'state'::*; }");
            var visible = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            model.Elements.OfType<IOwningMembership>().Single(membership => membership.ownedMemberElement.DeclaredName == "state").Visibility = VisibilityKind.Private;

            var hidden = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(visible, Does.Contain("import 'part'::'state'::*;"));
                Assert.That(hidden, Does.Contain("private package 'state'").And.Contain("import 'part'::'state'::*;"));
                Assert.That(hidden, Does.Not.Contain("import part").And.Not.Contain("::state::"));
            }
        }

        private static SyntaxModel Synthesize(string text, TextualNotationLanguage language)
        {
            TextualNotationParser parser = language == TextualNotationLanguage.KerML ? new KerMLParser() : new SysMLParser();

            return new ModelSynthesizer().Synthesize(parser.Parse(text));
        }

        [Test]
        public void ReadWriteRead_OnInheritedMemberOfAPrivateType_WritesAReadableName()
        {
            const string text = """
                package M { part def D { ref b :> L::S::x; ref c :> L::S::x::z; ref d :> L::Open::y; } }
                package L {
                    private part def H { part x { part z; } }
                    part def S :> H;
                    part def Open { part y; }
                    part def Narrow :> Open;
                }
                """;

            var (model, roots) = this.Read(text);
            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain("ref b :> L::S::x;").And.Contain("ref c :> L::S::x::z;").And.Contain("ref d :> L::Open::y;"));
                Assert.That(written, Does.Not.Contain("L::H::").And.Not.Contain("Narrow::"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [TestCase("private part def H { part x; } private part def H2 :> H; part def S :> H2;", "L::S::x")]
        [TestCase("part def O { protected part def H { part x; } part def S :> H; }", "L::O::S::x")]
        [TestCase("private package I { part def H { part x; } } part def S :> I::H;", "L::S::x")]
        public void ReadWriteRead_OnMemberInheritedFromAHiddenType_WritesTheReadableName(string body, string expectedName)
        {
            var (model, roots) = this.Read($"package L {{ {body} }} package M {{ ref b :> {expectedName}; }}");
            var written = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(written, Does.Contain($"ref b :> {expectedName};").And.Not.Contain("H::x"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        [Test]
        public void ReadWriteRead_OnTransitionWithStatedSource_FollowsTheSourceNotation()
        {
            const string text = """
                package P {
                    attribute def Sig;
                    state def St {
                        state S1; transition S1 then S2; transition S1 accept Sig then S2;
                        state S2 { state S3; } accept Sig then S1;
                        state S4; transition S4 then S1; transition S2.S3 then S1;
                    }
                    action def A {
                        action m; first m if true then n;
                        action n; succession S first n if true then m;
                        action q; if true then m; else n;
                        action r; if true then m; first r if true then n; first S2.S3 if true then q;
                        action t; if true then m; succession T first t if true then n;
                        action S2 { action S3; }
                    }
                    action def B :> A {
                        action :>> m; succession U first m if true then n;
                        action :>> q; first q if true then n;
                    }
                }
                """;

            var model = Synthesize(text, TextualNotationLanguage.SysML);
            var roots = this.libraryRoots.Append(model.Root).ToList();
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            var shorthand = this.Write(model.Root, roots, TransitionSourceNotation.PreferShorthand);
            var recorded = this.Write(model.Root, roots, TransitionSourceNotation.AsRecorded);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);

                Assert.That(recorded, Does.Contain("transition S1 then S2;").And.Contain("transition S1 accept Sig then S2;").And.Contain("first m if true then n;"));
                Assert.That(recorded, Does.Contain("}\n        accept Sig then S1;".ReplaceLineEndings()));
                Assert.That(recorded, Does.Contain("transition S4 then S1;\n        transition S2.S3 then S1;".ReplaceLineEndings()));
                Assert.That(recorded, Does.Contain("action r;\n        if true then m;\n        first r if true then n;\n        first S2.S3 if true then q;".ReplaceLineEndings()));
                Assert.That(recorded, Does.Contain("action q;\n        if true then m;\n        else n;".ReplaceLineEndings()));
                Assert.That(this.QueryOutcome(model, roots, TransitionSourceNotation.AsRecorded), Is.EqualTo(Same));

                Assert.That(shorthand, Does.Contain("state S1;\n        then S2;\n        accept Sig then S2;".ReplaceLineEndings()));
                Assert.That(shorthand, Does.Contain("action m;\n        if true then n;".ReplaceLineEndings()));
                Assert.That(shorthand, Does.Not.Contain("transition S1").And.Not.Contain(";\n        first m ".ReplaceLineEndings()));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Differs));

                Assert.That(shorthand, Does.Contain("succession S first n if true then m;"));
                Assert.That(recorded, Does.Contain("succession S first n if true then m;"));
                Assert.That(shorthand, Does.Contain("succession U first m if true then n;").And.Not.Contain("first q"));
                Assert.That(recorded, Does.Contain("succession U first m if true then n;").And.Contain("first q if true then n;"));
                Assert.That(shorthand, Does.Contain("action t;\n        if true then m;\n        succession T first t if true then n;".ReplaceLineEndings()));
                Assert.That(shorthand, Does.Contain("state S4;\n        then S1;\n        transition S2.S3 then S1;".ReplaceLineEndings()));
            }
        }

        [Test]
        public void Write_OnGuardedSuccessionWithAnEmptyParameterAfterTheSource_WritesFirstIfThen()
        {
            var typedWithParameter = Synthesize("package P { action def A { action m; action n; action k; succession t : A first m if true then n { doc /* text */ } } }", TextualNotationLanguage.SysML);
            var withParameter = Synthesize("package P { action def A { action m; action n; action k; first m if true then n; } }", TextualNotationLanguage.SysML);
            var withoutSourceName = Synthesize("package P { action def A { action m; first m if true then n; action n; } }", TextualNotationLanguage.SysML);

            foreach (var model in new[] { typedWithParameter, withParameter, withoutSourceName })
            {
                new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);
            }

            var transition = withParameter.Elements.OfType<ITransitionUsage>().ToList()[0];
            var emptyParameter = new ParameterMembership();
            transition.AssignOwnership(emptyParameter, new ReferenceUsage());
            transition.MoveOwnedRelationship(emptyParameter, 1);

            var typedTransition = typedWithParameter.Elements.OfType<ITransitionUsage>().ToList()[0];
            var typedEmptyParameter = new ParameterMembership();
            typedTransition.AssignOwnership(typedEmptyParameter, new ReferenceUsage());
            typedTransition.MoveOwnedRelationship(typedEmptyParameter, 2);

            withoutSourceName.Elements.Where(element => element.DeclaredName == "m").ToList()[0].DeclaredName = null;

            var written = this.Write(withParameter.Root, [..this.libraryRoots, withParameter.Root], TransitionSourceNotation.AsRecorded);
            var writtenTyped = this.Write(typedWithParameter.Root, [..this.libraryRoots, typedWithParameter.Root], TransitionSourceNotation.AsRecorded);
            var writtenWithoutSourceName = this.Write(withoutSourceName.Root, [..this.libraryRoots, withoutSourceName.Root], TransitionSourceNotation.AsRecorded);
            var readAgain = Synthesize(written, TextualNotationLanguage.SysML);
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([readAgain]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(transition.OwnedRelationship, Has.Count.EqualTo(4));
                Assert.That(transition.OwnedRelationship[1], Is.SameAs(emptyParameter));
                Assert.That(written, Does.Contain("action k;\n        first m if true then n;".ReplaceLineEndings()));
                Assert.That(written, Does.Not.Contain("in;").And.Not.Contain("ref;"));
                Assert.That(writtenTyped, Does.Contain("succession t: A first m if true then n {").And.Contain("/* text */"));
                Assert.That(writtenTyped, Does.Not.Contain("in;").And.Not.Contain("ref;"));
                Assert.That(readAgain.Diagnostics, Is.Empty);
                Assert.That(readAgain.Elements.OfType<ITransitionUsage>().ToList()[0].OwnedRelationship, Has.Count.EqualTo(3));
                Assert.That(writtenWithoutSourceName, Does.Contain("action;\n        if true then n;".ReplaceLineEndings()));
                Assert.That(writtenWithoutSourceName, Does.Not.Contain("first"));
            }
        }

        [Test]
        public void Resolve_OnEndUsageThatMayVaryInTime_MakesItConstant()
        {
            const string text = "package P { part def A; connection def C { end a : A; end b : A; } attribute def D { attribute x; } part def Q { part p : A; } connection def E { end snapshot part s : A; end t : A; } }";

            var withImplied = Synthesize(text, TextualNotationLanguage.SysML);
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([withImplied]);

            var withoutImplied = Synthesize(text, TextualNotationLanguage.SysML);
            new NameResolver(new RootNamespaceIndex(this.libraryRoots), null).Resolve([withoutImplied]);

            var withoutLibraries = Synthesize(text, TextualNotationLanguage.SysML);
            new NameResolver(null, null).Resolve([withoutLibraries]);

            var workspace = this.ReadInWorkspace([text]);
            var constantBefore = workspace.Documents[0].Model.Elements.OfType<IUsage>().Count(usage => usage.IsConstant);
            var hiding = workspace.Add("hiding", "package Occurrences { part def Mine; }", TextualNotationLanguage.SysML);
            var constantWhileHidden = workspace.Documents[0].Model.Elements.OfType<IUsage>().Select(usage => usage.IsConstant).ToList();
            var isRemoved = workspace.Remove(hiding);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(withImplied.Diagnostics, Is.Empty);
                Assert.That(withImplied.Elements.OfType<IUsage>().Where(usage => usage.IsEnd).Select(usage => usage.IsConstant), Is.EqualTo([true, true, false, true]));
                Assert.That(withImplied.Elements.OfType<IUsage>().Where(usage => !usage.IsEnd).Select(usage => usage.IsConstant), Has.None.True);
                Assert.That(withoutImplied.Elements.OfType<IUsage>().Select(usage => usage.IsConstant), Has.None.True);
                Assert.That(withoutLibraries.Elements.OfType<IUsage>().Select(usage => usage.IsConstant), Has.None.True);
                Assert.That(constantBefore, Is.EqualTo(3));
                Assert.That(constantWhileHidden, Has.None.True);
                Assert.That(isRemoved, Is.True);
                Assert.That(workspace.Documents[0].Model.Elements.OfType<IUsage>().Count(usage => usage.IsConstant), Is.EqualTo(3));
                Assert.That(QueryOutlines(workspace), Is.EqualTo(QueryOutlines(this.ReadInWorkspace([text]))));
                Assert.That(this.QueryOutcome(withImplied, [..this.libraryRoots, withImplied.Root]), Is.EqualTo(Same));
            }
        }

        [Test]
        public void Submit_OnWriterBaselines_GivesTheModelOfAFullRead()
        {
            var baselines = LibraryCorpus.QueryWriterBaselines().Select(baseline => (string)baseline.Arguments[0]).ToList();
            var workspace = this.ReadInWorkspace(baselines);
            var texts = workspace.Documents.Select(document => document.Text).ToList();
            var unequalAfter = new List<string>();
            var keptModels = 0;

            for (var edit = 0; edit < 12; edit++)
            {
                var edited = workspace.Documents[edit * 7];
                var before = workspace.Documents.Select(document => document.Model).ToList();

                var text = (edit % 3) switch
                {
                    0 => edited.Text + $" package Extra{edit} {{ part def Added; }}",
                    1 => texts[(edit * 7) + 1],
                    _ => "package Emptied;"
                };

                workspace.Submit(edited, text);
                keptModels += workspace.Documents.Select(document => document.Model).Zip(before, ReferenceEquals).Count(isKept => isKept);

                if (edit % 4 == 3 && !QueryOutlines(workspace).SequenceEqual(QueryOutlines(this.ReadInWorkspace([..workspace.Documents.Select(document => document.Text)]))))
                {
                    unequalAfter.Add($"edit {edit}");
                }
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(workspace.Documents, Has.Count.EqualTo(92));
                Assert.That(unequalAfter, Is.Empty);
                Assert.That(keptModels, Is.GreaterThan(12 * 80));
            }
        }

        private static string[] QueryPathSegments(TestCaseData baseline)
        {
            return baseline.ArgDisplayNames[0].Split('/', '\\');
        }

        private void AddOutcomes(Dictionary<string, string> outcomes, IEnumerable<TestCaseData> baselines, IReadOnlyList<SyntaxModel> importedModels)
        {
            var models = baselines.ToDictionary(baseline => QueryPathSegments(baseline)[^1], baseline => Synthesize((string)baseline.Arguments[0], TextualNotationLanguage.SysML));

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([..importedModels, ..models.Values]);

            Assert.That(importedModels.SelectMany(model => model.Diagnostics), Is.Empty);

            List<INamespace> roots = [..this.libraryRoots, ..importedModels.Concat(models.Values).Select(model => model.Root)];

            foreach (var (name, model) in models)
            {
                outcomes[name] = model.Diagnostics.Count != 0 ? NotRead : this.QueryOutcome(model, roots);
            }
        }

        private async Task<List<SyntaxModel>> ReadImportedModels(string folder)
        {
            var testDirectory = TestContext.CurrentContext.TestDirectory;
            var models = new List<SyntaxModel>();

            var paths = Directory.GetFiles(Path.Combine(testDirectory, "Validation", folder), "*.sysmlx")
                .Where(path => !File.Exists(Path.Combine(testDirectory, "Expected", folder, Path.GetFileNameWithoutExtension(path) + ".sysml")));

            foreach (var path in paths)
            {
                var referenceService = new LibraryRedirectingExternalReferenceService(Path.Combine(testDirectory, "Resources"), NullLogger<LibraryRedirectingExternalReferenceService>.Instance);
                var readResult = await new DeSerializer(NullLoggerFactory.Instance, referenceService).DeSerializeAsync(new Uri(path));

                models.Add(Synthesize(this.Write(readResult.RootNamespace, [..readResult.ReferencedNamespaces], TransitionSourceNotation.PreferShorthand), TextualNotationLanguage.SysML));
            }

            return models;
        }

        private TextualNotationWorkspace ReadInWorkspace(IReadOnlyList<string> texts)
        {
            var workspace = new TextualNotationWorkspace(
                new RootNamespaceIndex(this.libraryRoots),
                () => this.serviceProvider.CreateScope().ServiceProvider.GetRequiredService<IImpliedRelationshipProvider>());

            workspace.AddRange(texts.Select((text, index) => ($"document{index}", text, TextualNotationLanguage.SysML)));

            return workspace;
        }

        private static List<string> QueryOutlines(TextualNotationWorkspace workspace)
        {
            return
            [
                ..workspace.Documents.SelectMany(document => (document.Model.Root == null ? [] : ModelOutline.Write(document.Model.Root))
                    .Concat(document.Model.Diagnostics.Select(diagnostic => diagnostic.ToString()))
                    .Prepend(document.Name))
            ];
        }

        private (SyntaxModel Model, List<INamespace> Roots) Read(string text, TextualNotationLanguage language = TextualNotationLanguage.SysML)
        {
            var model = Synthesize(text, language);

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve([model]);

            return (model, [..this.libraryRoots, model.Root]);
        }

        private string Write(INamespace root, List<INamespace> roots, TransitionSourceNotation transitionSourceNotation, TextualNotationLanguage language = TextualNotationLanguage.SysML)
        {
            return new TextualNotationWriter(roots, () => this.impliedRelationshipProvider).Write(root, new TextualNotationWriterOptions { Language = language, TransitionSourceNotation = transitionSourceNotation });
        }

        private string QueryOutcome(SyntaxModel model, List<INamespace> roots, TransitionSourceNotation transitionSourceNotation = TransitionSourceNotation.PreferShorthand, bool writesAgain = true, TextualNotationLanguage language = TextualNotationLanguage.SysML)
        {
            string written;

            try
            {
                written = this.Write(model.Root, roots, transitionSourceNotation, language);
            }
            catch (Exception exception) when (exception is NotSupportedException or InvalidOperationException or NullReferenceException or ArgumentException)
            {
                return NotWritten;
            }

            var reread = Synthesize(written, language);

            if (reread.Diagnostics.Count != 0)
            {
                return NotParsed;
            }

            new NameResolver(new RootNamespaceIndex(roots.Where(root => !ReferenceEquals(root, model.Root))), this.impliedRelationshipProvider).Resolve([reread]);

            if (reread.Diagnostics.Count != 0)
            {
                return NotResolved;
            }

            if (!ModelOutline.Write(model.Root).SequenceEqual(ModelOutline.Write(reread.Root)))
            {
                return Differs;
            }

            if (!writesAgain)
            {
                return Same;
            }

            var rereadRoots = roots.Select(root => ReferenceEquals(root, model.Root) ? reread.Root : root).ToList();

            return this.Write(reread.Root, rereadRoots, transitionSourceNotation, language) == written ? Same : NotStable;
        }
    }
}
