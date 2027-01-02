// -------------------------------------------------------------------------------------------------
// <copyright file="ModelSynthesizerTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Synthesis
{
    using System;
    using System.Linq;
    using System.Threading;

    using NUnit.Framework;

    using SysML2.NET.Core.Core.Types;
    using SysML2.NET.Core.POCO.Core.Classifiers;
    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.Expressions;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;
    using SysML2.NET.Core.POCO.Systems.Metadata;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Ports;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;
    using SysML2.NET.Serializer.TextualNotation.Readers;

    [TestFixture]
    public class ModelSynthesizerTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new ModelSynthesizer(), Throws.Nothing);
                Assert.That(() => new ModelSynthesizer(Guid.NewGuid), Throws.Nothing);
                Assert.That(() => new ModelSynthesizer(null), Throws.ArgumentNullException);
            }
        }

        [Test]
        public void VerifySynthesize()
        {
            const string text = """
                package Vehicles {
                    doc /* The vehicles. */
                    part def Engine;
                    abstract part def 'Power Train' :> Engine;
                    part engine : Engine;
                    attribute mass = 1500;
                    attribute ratio = 2.5;
                    attribute label = "a \"b\"";
                    attribute isOn = true;
                    alias E for Engine;
                    comment <'c 1'> 'it\'s' locale "en-US" /* A remark. */
                    rep language "ocl" /* true */
                }
                """;

            var identifierCount = 0;
            var tree = new SysMLParser().Parse(text);

            var model = new ModelSynthesizer(() => new Guid(++identifierCount, 0, 0, new byte[8])).Synthesize(tree);

            var rootMembership = model.Root.OwnedRelationship[0];
            var package = model.Elements.OfType<IPackage>().ToList()[0];
            var definitions = model.Elements.OfType<IPartDefinition>().ToList();
            var subclassification = model.Elements.OfType<ISubclassification>().ToList()[0];
            var alias = package.OwnedRelationship[8];
            var comment = model.Elements.OfType<IComment>().ToList()[1];
            var representation = model.Elements.OfType<ITextualRepresentation>().ToList()[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(model.IsValid, Is.True);
                Assert.That(model.Tree, Is.SameAs(tree));
                Assert.That(model.Root, Is.TypeOf<Namespace>());
                Assert.That(model.Elements[0], Is.SameAs(model.Root));
                Assert.That(model.Elements, Has.Count.EqualTo(identifierCount));
                Assert.That(model.Elements.Select(element => element.Id), Is.Unique);
                Assert.That(model.Root.Id, Is.EqualTo(new Guid(1, 0, 0, new byte[8])));
                Assert.That(model.Origins[model.Root], Is.SameAs(tree.Root));
                Assert.That(model.Origins, Has.Count.EqualTo(model.Elements.Count));

                Assert.That(model.Root.OwnedRelationship, Has.Count.EqualTo(1));
                Assert.That(rootMembership, Is.TypeOf<OwningMembership>());
                Assert.That(rootMembership.OwningRelatedElement, Is.SameAs(model.Root));
                Assert.That(rootMembership.OwnedRelatedElement, Is.EqualTo(new IElement[] { package }));
                Assert.That(package.OwningRelationship, Is.SameAs(rootMembership));
                Assert.That(package.DeclaredName, Is.EqualTo("Vehicles"));
                Assert.That(package.OwnedRelationship, Has.Count.EqualTo(11));
                Assert.That(model.Elements.OfType<IDocumentation>().ToList()[0].Body, Is.EqualTo("The vehicles. "));

                Assert.That(definitions.Select(definition => definition.DeclaredName), Is.EqualTo(["Engine", "Power Train"]));
                Assert.That(definitions.Select(definition => definition.IsAbstract), Is.EqualTo([false, true]));
                Assert.That(subclassification.OwningRelatedElement, Is.SameAs(definitions[1]));
                Assert.That(subclassification.Superclassifier, Is.Null);

                Assert.That(model.Elements.OfType<ILiteralInteger>().ToList()[0].Value, Is.EqualTo(1500));
                Assert.That(model.Elements.OfType<ILiteralRational>().ToList()[0].Value, Is.EqualTo(2.5));
                Assert.That(model.Elements.OfType<ILiteralString>().ToList()[0].Value, Is.EqualTo("a \"b\""));
                Assert.That(model.Elements.OfType<ILiteralBoolean>().ToList()[0].Value, Is.True);

                Assert.That(alias, Is.TypeOf<Membership>());
                Assert.That(((IMembership)alias).MemberName, Is.EqualTo("E"));
                Assert.That(alias.OwnedRelatedElement, Is.Empty);

                Assert.That(comment.DeclaredShortName, Is.EqualTo("c 1"));
                Assert.That(comment.DeclaredName, Is.EqualTo("it's"));
                Assert.That(comment.Locale, Is.EqualTo("en-US"));
                Assert.That(comment.Body, Is.EqualTo("A remark. "));
                Assert.That(representation.Language, Is.EqualTo("ocl"));
                Assert.That(representation.Body, Is.EqualTo("true "));

                Assert.That(model.References.Select(reference => $"{reference.Owner.GetType().Name}.{reference.Property} = {reference.Name}"),
                    Is.EqualTo(["Subclassification.superclassifier = Engine", "FeatureTyping.type = Engine", "Membership.memberElement = Engine"]));
            }

            var unparsed = new ModelSynthesizer().Synthesize(new SysMLParser().Parse("package P {"));
            var tooLarge = new ModelSynthesizer().Synthesize(new SysMLParser().Parse("attribute x = 149597870700;"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(unparsed.Root, Is.Null);
                Assert.That(unparsed.IsValid, Is.False);
                Assert.That(unparsed.Elements, Is.Empty);
                Assert.That(unparsed.Diagnostics, Has.Count.EqualTo(1));

                Assert.That(tooLarge.Root, Is.Not.Null);
                Assert.That(tooLarge.IsValid, Is.False);
                Assert.That(tooLarge.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(tooLarge.Diagnostics[0].Message, Is.EqualTo("The integer '149597870700' is larger than 2147483647, the largest a LiteralInteger of this model holds."));
                Assert.That(tooLarge.Diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
                Assert.That(tooLarge.Diagnostics[0].Column, Is.EqualTo(15));

                Assert.That(() => new ModelSynthesizer().Synthesize(null), Throws.ArgumentNullException);
                Assert.That(() => new ModelSynthesizer().Synthesize(new SysMLParser().Parse("part def A;"), new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
            }
        }

        [Test]
        public void Synthesize_OnUsages_AppliesTheReferentialCases()
        {
            const string text = """
                part def Vehicle {
                    part engine;
                    ref part driver;
                    attribute mass;
                    in item fuel;
                    port fuelPort;
                    event occurrence started;
                    end part wheel;
                    action drive { part vehicle; ref part road; }
                }
                port def FuelPort {
                    port nested;
                    part inner;
                }
                attribute def Mass {
                    ref scale;
                }
                part topLevel;
                """;

            var model = new ModelSynthesizer().Synthesize(new SysMLParser().Parse(text));

            var composition = model.Elements.OfType<IUsage>().ToDictionary(usage => usage.DeclaredName, usage => usage.IsComposite);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(composition["engine"], Is.True);
                Assert.That(composition["driver"], Is.False);
                Assert.That(composition["mass"], Is.False);
                Assert.That(composition["fuel"], Is.False);
                Assert.That(composition["fuelPort"], Is.False);
                Assert.That(composition["started"], Is.False);
                Assert.That(composition["wheel"], Is.False);
                Assert.That(composition["drive"], Is.True);
                Assert.That(composition["vehicle"], Is.True);
                Assert.That(composition["road"], Is.False);
                Assert.That(composition["nested"], Is.True);
                Assert.That(composition["inner"], Is.True);
                Assert.That(composition["scale"], Is.False);
                Assert.That(composition["topLevel"], Is.False);
            }
        }

        [Test]
        public void Synthesize_OnImplicitValues_AssignsWhatTheAbstractSyntaxRequires()
        {
            const string text = """
                part def P;
                metadata def M;
                requirement def R { actor a; stakeholder h; }
                calc def C { in x; return part p : P; }
                variation part def V;
                part plain { @M; }
                part left;
                part right;
                connection link connect left to right;
                attribute huge = 1.5e400;
                """;

            var model = new ModelSynthesizer().Synthesize(new SysMLParser().Parse(text));

            var usages = model.Elements.OfType<IUsage>().Where(usage => usage.DeclaredName != null).ToDictionary(usage => usage.DeclaredName);
            var ends = model.Elements.OfType<IEndFeatureMembership>().SelectMany(membership => membership.OwnedRelatedElement.OfType<IFeature>()).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(usages["a"].Direction, Is.EqualTo(FeatureDirectionKind.In));
                Assert.That(usages["a"].IsComposite, Is.False);
                Assert.That(usages["h"].Direction, Is.EqualTo(FeatureDirectionKind.In));
                Assert.That(usages["x"].Direction, Is.EqualTo(FeatureDirectionKind.In));
                Assert.That(usages["p"].Direction, Is.EqualTo(FeatureDirectionKind.Out));
                Assert.That(usages["p"].IsComposite, Is.False);
                Assert.That(usages["plain"].Direction, Is.Null);
                Assert.That(usages["plain"].IsAbstract, Is.False);
                Assert.That(model.Elements.OfType<IDefinition>().Single(definition => definition.DeclaredName == "V").IsAbstract, Is.True);
                Assert.That(model.Elements.OfType<IDefinition>().Single(definition => definition.DeclaredName == "P").IsAbstract, Is.False);
                Assert.That(model.Elements.OfType<IMetadataUsage>().ToList(), Has.Count.EqualTo(1));
                Assert.That(ends, Has.Count.EqualTo(2));
                Assert.That(ends.Select(end => end.IsEnd), Is.All.True);
                Assert.That(ends.Select(end => end.IsComposite), Is.All.False);
                Assert.That(usages["left"].IsEnd, Is.False);
            }
        }

        [Test]
        public void Synthesize_OnForLoop_MakesTheLoopVariableAReferenceUsage()
        {
            var model = new ModelSynthesizer().Synthesize(new SysMLParser().Parse("package P { action def A { for n in (1, 2) { } } }"));

            var loopVariable = model.Elements.ToList().Find(element => element.DeclaredName == "n");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(loopVariable, Is.InstanceOf<IReferenceUsage>());
                Assert.That(((IReferenceUsage)loopVariable).IsComposite, Is.False);
            }
        }

        [Test]
        public void Synthesize_OnPortDefinition_OwnsItsConjugatedPortDefinition()
        {
            var model = new ModelSynthesizer().Synthesize(new SysMLParser().Parse("port def Socket; part plug { port socket : ~Socket; }"));

            var portDefinition = model.Elements.OfType<IPortDefinition>().ToList()[0];
            var conjugated = model.Elements.OfType<IConjugatedPortDefinition>().ToList();
            var conjugation = model.Elements.OfType<IPortConjugation>().ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(conjugated, Has.Count.EqualTo(1));
                Assert.That(conjugation, Has.Count.EqualTo(1));
                Assert.That(conjugated[0].OwningRelationship, Is.TypeOf<OwningMembership>());
                Assert.That(conjugated[0].OwningRelationship.OwningRelatedElement, Is.SameAs(portDefinition));
                Assert.That(conjugation[0].OwningRelatedElement, Is.SameAs(conjugated[0]));
                Assert.That(conjugation[0].OriginalPortDefinition, Is.SameAs(portDefinition));
                Assert.That(model.References, Has.Count.EqualTo(1));
                Assert.That(model.References[0].Owner, Is.TypeOf<ConjugatedPortTyping>());
                Assert.That(model.References[0].Property, Is.EqualTo("conjugatedPortDefinition"));
                Assert.That(model.References[0].Name.IsConjugated, Is.True);
                Assert.That(model.References[0].Name.ToString(), Is.EqualTo("Socket"));
            }
        }

        [Test]
        [TestCaseSource(typeof(LibraryCorpus), nameof(LibraryCorpus.QueryFiles))]
        public void Synthesize_OnModelLibraryFile_ReportsNoDiagnostic(string text, TextualNotationLanguage language)
        {
            TextualNotationParser parser = language == TextualNotationLanguage.KerML ? new KerMLParser() : new SysMLParser();

            var model = new ModelSynthesizer().Synthesize(parser.Parse(text));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.ToString()), Is.Empty);
                Assert.That(model.Elements.Where(element => element != model.Root && QueryOwner(element) == null), Is.Empty);
            }
        }

        [Test]
        [TestCaseSource(typeof(LibraryCorpus), nameof(LibraryCorpus.QueryWriterBaselines))]
        public void Synthesize_OnWriterBaseline_ReportsNoDiagnostic(string text)
        {
            var model = new ModelSynthesizer().Synthesize(new SysMLParser().Parse(text));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Diagnostics.Select(diagnostic => diagnostic.ToString()), Is.Empty);
                Assert.That(model.Elements.Where(element => element != model.Root && QueryOwner(element) == null), Is.Empty);
            }
        }

        private static IElement QueryOwner(IElement element)
        {
            return (IElement)element.OwningRelationship ?? (element as IRelationship)?.OwningRelatedElement;
        }
    }
}
