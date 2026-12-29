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
    using System.Linq;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Semantics.Extensions;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;
    using SysML2.NET.Serializer.TextualNotation.Writers;

    [TestFixture]
    public class RoundTripTestFixture
    {
        private const string Same = "same model";
        private const string NotRead = "text is not read";
        private const string NotWritten = "writer throws";
        private const string NotParsed = "written text does not parse";
        private const string NotResolved = "written text does not resolve";
        private const string Differs = "model differs";

        private static readonly Dictionary<string, string> LibraryLedger = new()
        {
            ["CausationConnections.sysml"] = Differs
        };

        private static readonly Dictionary<string, string> BaselineLedger = new()
        {
            ["AHFNorwayTopics.sysml"] = NotRead,
            ["BindingConnectorsExample.sysml"] = NotRead,
            ["FlowUsageExample.sysml"] = NotRead,
            ["InterfaceExample.sysml"] = NotRead,
            ["9-Verification-simplified.sysml"] = NotRead,
            ["AnalysisTest.sysml"] = NotRead,
            ["13b-Safety and Security Features Element Group-1.sysml"] = NotParsed,
            ["13b-Safety and Security Features Element Group-2.sysml"] = NotParsed,
            ["ActionTest.sysml"] = NotParsed,
            ["DecisionTest.sysml"] = NotParsed,
            ["5-State-based Behavior-2.sysml"] = Differs,
            ["AssignmentTest.sysml"] = Differs,
            ["StateTest.sysml"] = Differs
        };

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
                    outcomes[this.libraryNames[index]] = this.QueryOutcome(this.libraryModels[index], this.libraryRoots);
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
        public void ReadWriteRead_OnWriterBaselines_GivesTheSameModelExceptForTheLedger()
        {
            var baselines = LibraryCorpus.QueryWriterBaselines().ToList();
            var models = baselines.Select(baseline => Synthesize((string)baseline.Arguments[0], TextualNotationLanguage.SysML)).ToList();

            new NameResolver(new RootNamespaceIndex(this.libraryRoots), this.impliedRelationshipProvider).Resolve(models);

            var roots = this.libraryRoots.Concat(models.Select(model => model.Root)).ToList();
            var outcomes = new Dictionary<string, string>();

            for (var index = 0; index < models.Count; index++)
            {
                var name = baselines[index].ArgDisplayNames[0].Split('/', '\\')[^1];

                outcomes[name] = models[index].Diagnostics.Count != 0 ? NotRead : this.QueryOutcome(models[index], roots);
            }

            var failures = outcomes.Where(outcome => outcome.Value != Same).ToDictionary(outcome => outcome.Key, outcome => outcome.Value);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outcomes, Has.Count.EqualTo(92));
                Assert.That(failures, Is.EquivalentTo(BaselineLedger));
            }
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
                    part def A { ref s; ref t; attribute x; attribute y; }
                    part def B :> A {
                        ref u :> s :>> t;
                        attribute z = x->f(y);
                        attribute v = x->f({ in c; c }, y);
                        in w default {true};
                    }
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
                Assert.That(written, Does.Contain("x->f(y)"));
                Assert.That(written, Does.Contain(", y)"));
                Assert.That(written, Does.Contain("default = { true}"));
                Assert.That(written, Does.Not.Contain("import E;").And.Not.Contain(":> s, t"));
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
                Assert.That(written, Does.Contain("private import R::E3;"));
                Assert.That(written, Does.Not.Contain("import d;").And.Not.Contain("import X;").And.Not.Contain("import kg;"));
                Assert.That(this.QueryOutcome(model, roots), Is.EqualTo(Same));
            }
        }

        private static SyntaxModel Synthesize(string text, TextualNotationLanguage language)
        {
            TextualNotationParser parser = language == TextualNotationLanguage.KerML ? new KerMLParser() : new SysMLParser();

            return new ModelSynthesizer().Synthesize(parser.Parse(text));
        }

        private string QueryOutcome(SyntaxModel model, List<INamespace> roots)
        {
            string written;

            try
            {
                using var writerContext = new TextualNotationWriterContext(model.Root, roots, this.impliedRelationshipProvider);

                var stringBuilder = new IndentedStringBuilder();
                NamespaceTextualNotationBuilder.BuildRootNamespace(model.Root, writerContext, stringBuilder);
                written = stringBuilder.ToString();
            }
            catch (Exception exception) when (exception is NotSupportedException or InvalidOperationException or NullReferenceException or ArgumentException)
            {
                return NotWritten;
            }

            var reread = Synthesize(written, TextualNotationLanguage.SysML);

            if (reread.Diagnostics.Count != 0)
            {
                return NotParsed;
            }

            new NameResolver(new RootNamespaceIndex(roots.Where(root => !ReferenceEquals(root, model.Root))), this.impliedRelationshipProvider).Resolve([reread]);

            if (reread.Diagnostics.Count != 0)
            {
                return NotResolved;
            }

            return ModelOutline.Write(model.Root).SequenceEqual(ModelOutline.Write(reread.Root)) ? Same : Differs;
        }
    }
}
