// -------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationWorkspaceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Workspace
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Systems.Attributes;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Semantics.Implied;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Resolution;
    using SysML2.NET.Serializer.TextualNotation.Readers.Workspace;

    [TestFixture]
    public class TextualNotationWorkspaceTestFixture
    {
        private const string LibraryText = "package Library { part def Wheel; part def Engine; }";

        private const string UseText = "package Use { part car { part w : Library::Wheel; } }";

        private TextualNotationWorkspace workspace;

        private TextualNotationDocument library;

        private TextualNotationDocument use;

        [SetUp]
        public void SetUp()
        {
            this.workspace = new TextualNotationWorkspace();
            this.use = this.workspace.Add("use", UseText, TextualNotationLanguage.SysML);
            this.library = this.workspace.Add("library", LibraryText, TextualNotationLanguage.SysML);
        }

        [Test]
        public void VerifyAdd()
        {
            var libraryModel = this.library.Model;
            var libraryIdentifiers = this.library.Model.Elements.Select(element => element.Id).ToList();
            var alone = new TextualNotationWorkspace().Add("use", UseText, TextualNotationLanguage.SysML);
            var withError = this.workspace.Add("broken", "part def 5; part def Kept;", TextualNotationLanguage.SysML);
            var external = new TextualNotationWorkspace(new RootNamespaceIndex([this.library.Model.Root])).Add("use", UseText, TextualNotationLanguage.SysML);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(alone.Model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(this.library.Model, Is.SameAs(libraryModel));
                Assert.That(this.library.Model.Elements.Select(element => element.Id), Is.EqualTo(libraryIdentifiers));
                Assert.That(this.workspace.Documents, Is.EqualTo(new[] { this.use, this.library, withError }));
                Assert.That(this.use.Model.Diagnostics, Is.Empty);
                Assert.That(this.use.Model.Elements.OfType<IFeatureTyping>().Single().Type, Is.SameAs(this.library.Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Wheel")));
                Assert.That(withError.Model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(withError.Model.Elements.OfType<IPartDefinition>().Select(definition => definition.DeclaredName), Is.EqualTo(new[] { "Kept" }));
                Assert.That(external.Model.Diagnostics, Is.Empty);
                Assert.That(() => this.workspace.Add("use", "part def X;", TextualNotationLanguage.SysML), Throws.ArgumentException);
                Assert.That(() => this.workspace.Add(null, "part def X;", TextualNotationLanguage.SysML), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.Add("other", null, TextualNotationLanguage.SysML), Throws.ArgumentNullException);
                Assert.That(this.workspace.Documents, Has.Count.EqualTo(3));
            }
        }

        [Test]
        public void VerifyAddRange()
        {
            var empty = new TextualNotationWorkspace();
            var added = empty.AddRange([("use", UseText, TextualNotationLanguage.SysML), ("library", LibraryText, TextualNotationLanguage.SysML)]);
            var libraryModel = added[1].Model;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added.Select(document => document.Name), Is.EqualTo(["use", "library"]));
                Assert.That(empty.Documents, Is.EqualTo(added));
                Assert.That(added[0].Model.Diagnostics, Is.Empty);
                Assert.That(added[0].Model.Elements.OfType<IFeatureTyping>().Single().Type, Is.SameAs(libraryModel.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Wheel")));
                Assert.That(empty.AddRange([]), Is.Empty);
                Assert.That(added[1].Model, Is.SameAs(libraryModel));
                Assert.That(() => empty.AddRange([("other", "part def X;", TextualNotationLanguage.SysML), ("other", "part def Y;", TextualNotationLanguage.SysML)]), Throws.ArgumentException);
                Assert.That(() => empty.AddRange([("other", "part def X;", TextualNotationLanguage.SysML), ("use", "part def Y;", TextualNotationLanguage.SysML)]), Throws.ArgumentException);
                Assert.That(() => empty.AddRange([(null, "part def X;", TextualNotationLanguage.SysML)]), Throws.ArgumentNullException);
                Assert.That(() => empty.AddRange([("other", null, TextualNotationLanguage.SysML)]), Throws.ArgumentNullException);
                Assert.That(() => empty.AddRange(null), Throws.ArgumentNullException);
                Assert.That(empty.Documents, Has.Count.EqualTo(2));
            }
        }

        [Test]
        public void VerifyRemove()
        {
            var other = this.workspace.Add("other", "package Other { part def O { part :>> missing { attribute m; } } }", TextualNotationLanguage.SysML);
            var otherModel = other.Model;
            var otherIdentifiers = other.Model.Elements.Select(element => element.Id).ToList();

            var isRemoved = this.workspace.Remove(this.library);
            var isRemovedAgain = this.workspace.Remove(this.library);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(isRemoved, Is.True);
                Assert.That(isRemovedAgain, Is.False);
                Assert.That(this.workspace.Remove(null), Is.False);
                Assert.That(this.workspace.Documents, Is.EqualTo(new[] { this.use, other }));
                Assert.That(other.Model, Is.SameAs(otherModel));
                Assert.That(other.Model.Elements.Select(element => element.Id), Is.EqualTo(otherIdentifiers));
                Assert.That(this.use.Model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(this.use.Model.Elements.OfType<IFeatureTyping>().Single().Type, Is.Null);
            }
        }

        [Test]
        public void Submit_OnDependentDocuments_ReadsOnlyWhatItCanAffect()
        {
            var texts = new Dictionary<string, string>
            {
                ["base"] = "package Base { part def Vehicle { part engine : Engine; attribute mass; } part def Engine; }",
                ["mid"] = "package Mid { private import Base::*; part def Car :> Vehicle { part :>> engine; } }",
                ["top"] = "package Top { part myCar : Mid::Car { attribute :>> mass; part spare : Wheel; } }",
                ["aside"] = "package Aside { part def Alone { attribute a; } part alone : Alone; }",
                ["global"] = "package Global { part w : Wheel; part m : Missing; }",
                ["wheels"] = "part def Wheel; part def Rim;"
            };

            var incremental = new TextualNotationWorkspace();
            incremental.AddRange(texts.Select(text => (text.Key, text.Value, TextualNotationLanguage.SysML)));
            var documents = incremental.Documents.ToDictionary(document => document.Name);
            var asideModel = documents["aside"].Model;
            var midModel = documents["mid"].Model;
            var topModel = documents["top"].Model;
            var globalModel = documents["global"].Model;

            incremental.Submit(documents["base"], "package Base { part def Vehicle { part motor : Engine; attribute mass; } part def Engine; }");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(documents["aside"].Model, Is.SameAs(asideModel));
                Assert.That(documents["global"].Model, Is.SameAs(globalModel));
                Assert.That(documents["mid"].Model, Is.Not.SameAs(midModel));
                Assert.That(documents["top"].Model, Is.Not.SameAs(topModel));
                Assert.That(documents["mid"].Model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(QueryOutlines(incremental), Is.EqualTo(QueryOutlines(ReadAfresh(incremental))));
            }

            topModel = documents["top"].Model;
            incremental.Submit(documents["wheels"], "part def Rim; part def Missing;");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(documents["aside"].Model, Is.SameAs(asideModel));
                Assert.That(documents["global"].Model, Is.Not.SameAs(globalModel));
                Assert.That(documents["top"].Model, Is.Not.SameAs(topModel));
                Assert.That(documents["global"].Model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'Wheel' cannot be resolved."]));
                Assert.That(QueryOutlines(incremental), Is.EqualTo(QueryOutlines(ReadAfresh(incremental))));
            }

            var second = incremental.Add("second", "part def Wheel { attribute fromSecond; } part def Alone;", TextualNotationLanguage.SysML);
            var afterAdd = QueryOutlines(incremental);
            var afreshAfterAdd = QueryOutlines(ReadAfresh(incremental));
            incremental.Submit(documents["wheels"], "part def Wheel; part def Rim;");
            var afterDuplicate = QueryOutlines(incremental);
            var afreshAfterDuplicate = QueryOutlines(ReadAfresh(incremental));
            incremental.Remove(second);
            incremental.Remove(documents["mid"]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(afterAdd, Is.EqualTo(afreshAfterAdd));
                Assert.That(afterDuplicate, Is.EqualTo(afreshAfterDuplicate));
                Assert.That(documents["aside"].Model, Is.SameAs(asideModel));
                Assert.That(documents["top"].Model.Diagnostics, Is.Not.Empty);
                Assert.That(QueryOutlines(incremental), Is.EqualTo(QueryOutlines(ReadAfresh(incremental))));
            }
        }

        [Test]
        public void Add_OnNamesThatDependOnTheReading_GivesTheModelOfAFullRead()
        {
            var unnamedAtRoot = new TextualNotationWorkspace();
            unnamedAtRoot.Add("lib", "package L { part def V { part engine; } }", TextualNotationLanguage.SysML);
            unnamedAtRoot.Add("kept", "part v : L::V; part :>> L::V::engine;", TextualNotationLanguage.SysML);
            var use = unnamedAtRoot.Add("use", "package U { part x :> engine; }", TextualNotationLanguage.SysML);

            var unnamedBeforeNamed = new TextualNotationWorkspace();
            unnamedBeforeNamed.Add("d0", "part :>> w;", TextualNotationLanguage.SysML);
            var named = unnamedBeforeNamed.Add("d1", "attribute w;", TextualNotationLanguage.SysML);
            var added = unnamedBeforeNamed.Add("new", "part :>> w;", TextualNotationLanguage.SysML);

            var privateBeforePublic = new TextualNotationWorkspace();
            privateBeforePublic.Add("kept", "private part def N; public part def N { attribute second; }", TextualNotationLanguage.SysML);
            var usesPrivate = privateBeforePublic.Add("use", "package U { part x : N; }", TextualNotationLanguage.SysML);

            var reportedInOrder = new TextualNotationWorkspace();
            var edited = reportedInOrder.Add("use", "part x : M::Q::A { attribute foo; attribute :>> foo; }", TextualNotationLanguage.SysML);
            var mid = reportedInOrder.Add("mid", "package M { part p : Missing1; package Q { part def A :> Missing3; } }", TextualNotationLanguage.SysML);
            reportedInOrder.Submit(edited, "part x;");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(use.Model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'engine' cannot be resolved."]));
                Assert.That(QueryOutlines(unnamedAtRoot), Is.EqualTo(QueryOutlines(ReadAfresh(unnamedAtRoot))));
                Assert.That(added.Model.Elements.OfType<IRedefinition>().Single().RedefinedFeature, Is.SameAs(named.Model.Elements.OfType<IAttributeUsage>().Single()));
                Assert.That(QueryOutlines(unnamedBeforeNamed), Is.EqualTo(QueryOutlines(ReadAfresh(unnamedBeforeNamed))));
                Assert.That(usesPrivate.Model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'N' cannot be resolved."]));
                Assert.That(QueryOutlines(privateBeforePublic), Is.EqualTo(QueryOutlines(ReadAfresh(privateBeforePublic))));
                Assert.That(mid.Model.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo(["The name 'Missing1' cannot be resolved.", "The name 'Missing3' cannot be resolved."]));
                Assert.That(QueryOutlines(reportedInOrder), Is.EqualTo(QueryOutlines(ReadAfresh(reportedInOrder))));
            }
        }

        [Test]
        public void VerifySubmit()
        {
            var carBefore = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "car");
            var wheelPartBefore = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w");
            var libraryModelBefore = this.library.Model;

            var rejected = this.workspace.Submit(this.use, "package Use { part car { part w : Library::Wheel; part 5; } }");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rejected.IsAccepted, Is.False);
                Assert.That(rejected.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(rejected.Model.Elements.OfType<IFeatureTyping>().Single().Type, Is.SameAs(this.library.Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Wheel")));
                Assert.That(this.use.Text, Is.EqualTo(UseText));
                Assert.That(this.use.Model.Elements, Has.Member(carBefore));
                Assert.That(this.library.Model, Is.SameAs(libraryModelBefore));
            }

            var whole = this.workspace.Submit(this.use, "package Use { part car { part w : Library::Wheel; part e : Library::Engine; attribute mass; } }");
            var carAfter = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "car");
            var wheelPartAfter = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w");
            var enginePart = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "e");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whole.IsAccepted, Is.True);
                Assert.That(whole.Model, Is.SameAs(this.use.Model));
                Assert.That(whole.Diagnostics, Is.Empty);
                Assert.That(carAfter, Is.Not.SameAs(carBefore));
                Assert.That(carAfter.Id, Is.EqualTo(carBefore.Id));
                Assert.That(wheelPartAfter.Id, Is.EqualTo(wheelPartBefore.Id));
                Assert.That(enginePart.Id, Is.Not.EqualTo(wheelPartBefore.Id));
                Assert.That(enginePart.OwnedRelationship.OfType<IFeatureTyping>().Single().Type, Is.SameAs(this.library.Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Engine")));
                Assert.That(this.use.Model.Elements.OfType<IAttributeUsage>().ToList(), Has.Count.EqualTo(1));
            }

            var single = this.workspace.Submit(this.use, wheelPartAfter, "part w : Library::Engine;");
            var wheelPartEdited = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(single.IsAccepted, Is.True);
                Assert.That(this.use.Text, Is.EqualTo("package Use { part car { part w : Library::Engine; part e : Library::Engine; attribute mass; } }"));
                Assert.That(wheelPartEdited.Id, Is.EqualTo(wheelPartBefore.Id));
                Assert.That(wheelPartEdited.OwnedRelationship.OfType<IFeatureTyping>().Single().Type, Has.Property("DeclaredName").EqualTo("Engine"));
            }

            var noted = this.workspace.Submit(this.use, wheelPartEdited, "part w : Library::Engine; // checked");
            var broken = this.workspace.Add("broken", "part def 5; part def Kept;", TextualNotationLanguage.SysML);
            var onBroken = this.workspace.Submit(broken, broken.Model.Elements.OfType<IPartDefinition>().Single(), "part def Kept { }");
            var providersCreated = 0;
            var counting = new TextualNotationWorkspace(null, () =>
            {
                providersCreated++;
                return null;
            });
            var counted = counting.Add("counted", "part def A;", TextualNotationLanguage.SysML);
            counting.Submit(counted, "part def B;");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(noted.IsAccepted, Is.True);
                Assert.That(this.use.Model.Elements.OfType<IPartUsage>().Select(part => part.DeclaredName), Is.EquivalentTo(new[] { "car", "w", "e" }));
                Assert.That(onBroken.IsAccepted, Is.False);
                Assert.That(broken.Text, Is.EqualTo("part def 5; part def Kept;"));
                Assert.That(this.workspace.Remove(broken), Is.True);
                Assert.That(providersCreated, Is.EqualTo(2));
            }

            var dependent = this.workspace.Add("dependent", "package Dep { part def B :> Library::Car { part :>> engine { attribute m; part p : Library::Wheel; } } }", TextualNotationLanguage.SysML);
            this.workspace.Submit(this.library, "package Library { part def Wheel; part def Engine; part def Car { part engine; } }");
            var dependentIdentifiers = dependent.Model.Elements.Select(element => element.Id).ToList();
            var dependentModel = dependent.Model;
            var carRenamed = this.workspace.Submit(this.library, "package Library { part def Wheel; part def Engine; part def Car { part motor; } }");
            var commented = this.workspace.Add("commented", "package C { attribute a; attribute b; part x; doc /* d */ part y; }", TextualNotationLanguage.SysML);
            var unclosedNote = "attribute b; //* todo";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(carRenamed.IsAccepted, Is.True);
                Assert.That(dependent.Model, Is.Not.SameAs(dependentModel));
                Assert.That(dependent.Model.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(dependent.Model.Elements.Select(element => element.Id), Is.EqualTo(dependentIdentifiers));
                Assert.That(() => this.workspace.Submit(commented, commented.Model.Elements.OfType<IAttributeUsage>().Single(attribute => attribute.DeclaredName == "b"), unclosedNote), Throws.ArgumentException);
                Assert.That(() => this.workspace.Submit(commented, commented.Model.Elements.OfType<IAttributeUsage>().Single(attribute => attribute.DeclaredName == "b"), "attribute b /* open"), Throws.ArgumentException);
                Assert.That(commented.Text, Does.Not.Contain("todo").And.Not.Contain("open"));
                Assert.That(commented.Model.Elements.OfType<IPartUsage>().ToList(), Has.Count.EqualTo(2));
                Assert.That(this.workspace.Remove(commented), Is.True);
                Assert.That(this.workspace.Remove(dependent), Is.True);
            }

            var wheelDefinition = this.library.Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Wheel");
            var renamed = this.workspace.Submit(this.library, this.library.Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Engine"), "part def Motor;");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(renamed.IsAccepted, Is.True);
                Assert.That(renamed.Diagnostics, Is.Empty);
                Assert.That(this.library.Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Wheel").Id, Is.EqualTo(wheelDefinition.Id));
                Assert.That(this.use.Model.Diagnostics, Has.Count.EqualTo(2));
                Assert.That(this.use.Model.Diagnostics.Select(diagnostic => diagnostic.Message), Has.All.Contain("Engine"));

                Assert.That(() => this.workspace.Submit(null, "part def X;"), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.Submit(this.use, (string)null), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.Submit(this.use, wheelDefinition, "part def X;"), Throws.ArgumentException);
                Assert.That(() => this.workspace.Submit(this.use, wheelPartEdited, null), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.Submit(this.use, null, "part def X;"), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.Submit(this.use, wheelPartEdited, " "), Throws.ArgumentException);
                Assert.That(() => this.workspace.Submit(null, wheelPartEdited, "part def X;"), Throws.ArgumentNullException);
                Assert.That(() => new TextualNotationWorkspace().Submit(this.use, "part def X;"), Throws.ArgumentException);
            }
        }

        [Test]
        public async Task VerifyAddRangeAsync()
        {
            using var readings = new HeldReadings();
            using var cancellation = new CancellationTokenSource();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);
            var added = await held.AddRangeAsync([("use", UseText, TextualNotationLanguage.SysML), ("library", LibraryText, TextualNotationLanguage.SysML)]);
            var documents = held.Documents;
            var models = added.Select(document => document.Model).ToList();

            readings.IsHolding = true;
            var adding = held.AddRangeAsync([("other", "package Library { part def Extra; }", TextualNotationLanguage.SysML)], cancellation.Token);
            await readings.WaitUntilReading();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added.Select(document => document.Name), Is.EqualTo(["use", "library"]));
                Assert.That(added[0].Model.Diagnostics, Is.Empty);
                Assert.That(held.Documents, Is.SameAs(documents));
                Assert.That(documents, Is.EqualTo(added));
                Assert.That(() => held.Add("sync", "part def X;", TextualNotationLanguage.SysML), Throws.InvalidOperationException);
                Assert.That(() => held.Remove(added[0]), Throws.InvalidOperationException);
                Assert.That(() => held.Submit(added[0], UseText), Throws.InvalidOperationException);
                Assert.That(() => held.Submit(added[0], added[0].Model.Elements.OfType<IPartUsage>().First(), "part x;"), Throws.InvalidOperationException);
            }

            await cancellation.CancelAsync();
            readings.Release();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => adding, Throws.InstanceOf<OperationCanceledException>());
                Assert.That(held.Documents, Is.SameAs(documents));
                Assert.That(added.Select(document => document.Model), Is.EqualTo(models));
            }

            readings.IsHolding = false;
            var again = await held.AddRangeAsync([("other", "package Library { part def Extra; }", TextualNotationLanguage.SysML)]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(held.Documents, Is.EqualTo([..added, ..again]));
                Assert.That(documents, Has.Count.EqualTo(2));
                Assert.That(added[0].Model, Is.Not.SameAs(models[0]));
                Assert.That(await held.AddRangeAsync([]), Is.Empty);
                Assert.That(() => held.AddRangeAsync(null), Throws.ArgumentNullException);
                Assert.That(() => held.AddRangeAsync([(null, "part def X;", TextualNotationLanguage.SysML)]), Throws.ArgumentNullException);
                Assert.That(() => held.AddRangeAsync([("last", null, TextualNotationLanguage.SysML)]), Throws.ArgumentNullException);
                Assert.That(() => held.AddRangeAsync([("use", "part def X;", TextualNotationLanguage.SysML)]), Throws.ArgumentException);
                Assert.That(() => held.AddRangeAsync([("last", "part def X;", TextualNotationLanguage.SysML)], new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => held.Add("last", "part def X;", TextualNotationLanguage.SysML), Throws.Nothing);
            }
        }

        [Test]
        public async Task AddRangeAsync_TwiceWithOneName_FailsForTheSecondCall()
        {
            using var readings = new HeldReadings();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);

            readings.IsHolding = true;
            var first = held.AddRangeAsync([("same", "part def First;", TextualNotationLanguage.SysML)]);
            await readings.WaitUntilReading();
            var second = held.AddRangeAsync([("same", "part def Second;", TextualNotationLanguage.SysML)]);

            readings.IsHolding = false;
            readings.Release();
            var added = await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => second, Throws.ArgumentException);
                Assert.That(held.Documents, Is.EqualTo(added));
                Assert.That(added[0].Text, Is.EqualTo("part def First;"));
            }
        }

        [Test]
        public async Task AddRangeAsync_WhenTheReadingFails_LeavesTheWorkspaceAsItWas()
        {
            var isFailing = false;
            var failing = new TextualNotationWorkspace(null, () => isFailing ? throw new NotSupportedException() : null);
            var added = await failing.AddRangeAsync([("use", UseText, TextualNotationLanguage.SysML)]);
            var documents = failing.Documents;
            var model = added[0].Model;

            isFailing = true;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => failing.AddRangeAsync([("library", LibraryText, TextualNotationLanguage.SysML)]), Throws.TypeOf<NotSupportedException>());
                Assert.That(() => failing.SubmitAsync(added[0], "part def X;"), Throws.TypeOf<NotSupportedException>());
                Assert.That(failing.Documents, Is.SameAs(documents));
                Assert.That(added[0].Model, Is.SameAs(model));
                Assert.That(added[0].Text, Is.EqualTo(UseText));
            }

            isFailing = false;
            await failing.AddRangeAsync([("library", LibraryText, TextualNotationLanguage.SysML)]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(failing.Documents, Has.Count.EqualTo(2));
                Assert.That(added[0].Model.Diagnostics, Is.Empty);
            }
        }

        [Test]
        public async Task VerifyRemoveAsync()
        {
            var useModel = this.use.Model;

            Assert.That(() => this.workspace.RemoveAsync(this.library, new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.workspace.Documents, Is.EqualTo([this.use, this.library]));
                Assert.That(this.use.Model, Is.SameAs(useModel));
                Assert.That(await this.workspace.RemoveAsync(this.library), Is.True);
                Assert.That(await this.workspace.RemoveAsync(this.library), Is.False);
                Assert.That(await this.workspace.RemoveAsync(null), Is.False);
                Assert.That(this.workspace.Documents, Is.EqualTo([this.use]));
                Assert.That(this.use.Model.Diagnostics, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task RemoveAsync_WhenCancelledWhileReading_LeavesTheWorkspaceAsItWas()
        {
            using var cancellation = new CancellationTokenSource();
            using var readings = new HeldReadings();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);
            var added = held.AddRange([("use", UseText, TextualNotationLanguage.SysML), ("library", LibraryText, TextualNotationLanguage.SysML)]);
            var documents = held.Documents;
            var models = added.Select(document => document.Model).ToList();

            readings.IsHolding = true;
            var removing = held.RemoveAsync(added[1], cancellation.Token);
            await readings.WaitUntilReading();
            await cancellation.CancelAsync();
            readings.Release();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => removing, Throws.InstanceOf<OperationCanceledException>());
                Assert.That(held.Documents, Is.SameAs(documents));
                Assert.That(added.Select(document => document.Model), Is.EqualTo(models));
            }

            readings.IsHolding = false;

            Assert.That(await held.RemoveAsync(added[1]), Is.True);
        }

        [Test]
        public async Task RemoveAsync_WhenCancelledAfterTheReading_LeavesTheWorkspaceAsItWas()
        {
            using var cancellation = new CancellationTokenSource();
            using var readings = new HeldReadings();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);
            var added = held.AddRange([("kept", "package U { part x; }", TextualNotationLanguage.SysML), ("aside", "package Aside { part def Alone; }", TextualNotationLanguage.SysML)]);
            var documents = held.Documents;

            readings.IsHolding = true;
            var removing = held.RemoveAsync(added[1], cancellation.Token);
            await readings.WaitUntilReading();
            await cancellation.CancelAsync();
            readings.Release();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => removing, Throws.InstanceOf<OperationCanceledException>());
                Assert.That(held.Documents, Is.SameAs(documents));
            }

            readings.IsHolding = false;

            Assert.That(await held.RemoveAsync(added[1]), Is.True);
        }

        [Test]
        public async Task VerifySubmitAsync()
        {
            var documents = this.workspace.Documents;
            var afterwards = new TextualNotationWorkspace();
            afterwards.AddRange([("use", UseText, TextualNotationLanguage.SysML), ("library", LibraryText, TextualNotationLanguage.SysML)]);
            afterwards.Submit(afterwards.Documents[1], "package Library { part def Wheel; part def Motor; }");

            var carBefore = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "car");
            var accepted = await this.workspace.SubmitAsync(this.library, "package Library { part def Wheel; part def Motor; }");
            var outlines = QueryOutlines(this.workspace);
            var rejected = await this.workspace.SubmitAsync(this.use, "package Use { part 5; part w : Library::Motor; }");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(accepted.IsAccepted, Is.True);
                Assert.That(accepted.Model, Is.SameAs(this.library.Model));
                Assert.That(this.workspace.Documents, Is.SameAs(documents));
                Assert.That(outlines, Is.EqualTo(QueryOutlines(afterwards)));
                Assert.That(this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "car").Id, Is.EqualTo(carBefore.Id));
                Assert.That(rejected.IsAccepted, Is.False);
                Assert.That(rejected.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(rejected.Model.Elements.OfType<IFeatureTyping>().Single().Type, Is.Not.Null);
                Assert.That(QueryOutlines(this.workspace), Is.EqualTo(outlines));
            }

            var wheelPart = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w");
            var single = await this.workspace.SubmitAsync(this.use, wheelPart, "part w : Library::Motor;");
            var motorPart = this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(single.IsAccepted, Is.True);
                Assert.That(this.use.Text, Is.EqualTo("package Use { part car { part w : Library::Motor; } }"));
                Assert.That(this.use.Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w").Id, Is.EqualTo(wheelPart.Id));

                Assert.That(() => this.workspace.SubmitAsync(null, "part def X;"), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.SubmitAsync(this.use, (string)null), Throws.ArgumentNullException);
                Assert.That(() => new TextualNotationWorkspace().SubmitAsync(this.use, "part def X;"), Throws.ArgumentException);
                Assert.That(() => this.workspace.SubmitAsync(this.use, "part def X;", new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(() => this.workspace.SubmitAsync(null, carBefore, "part x;"), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.SubmitAsync(this.use, carBefore, null), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.SubmitAsync(this.use, null, "part x;"), Throws.ArgumentNullException);
                Assert.That(() => this.workspace.SubmitAsync(this.use, carBefore, " "), Throws.ArgumentException);
                Assert.That(() => this.workspace.SubmitAsync(this.use, carBefore, "part x;"), Throws.ArgumentException);
                Assert.That(() => this.workspace.SubmitAsync(this.use, motorPart, "part x;", new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(this.use.Text, Is.EqualTo("package Use { part car { part w : Library::Motor; } }"));
            }
        }

        [Test]
        public async Task SubmitAsync_WhenCancelled_LeavesTheWorkspaceAsItWas()
        {
            using var cancellation = new CancellationTokenSource();
            using var readings = new HeldReadings();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);
            var added = held.AddRange([("use", UseText, TextualNotationLanguage.SysML), ("library", LibraryText, TextualNotationLanguage.SysML)]);
            var models = added.Select(document => document.Model).ToList();
            var outlines = QueryOutlines(held);

            readings.IsHolding = true;
            var submitting = held.SubmitAsync(added[1], "package Library { part def Motor; }", cancellation.Token);
            await readings.WaitUntilReading();

            Assert.That(QueryOutlines(held), Is.EqualTo(outlines));

            await cancellation.CancelAsync();
            readings.Release();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => submitting, Throws.InstanceOf<OperationCanceledException>().With.Property(nameof(OperationCanceledException.CancellationToken)).EqualTo(cancellation.Token));
                Assert.That(added.Select(document => document.Model), Is.EqualTo(models));
                Assert.That(added[1].Text, Is.EqualTo(LibraryText));
                Assert.That(QueryOutlines(held), Is.EqualTo(outlines));
            }

            readings.IsHolding = false;
            var outcome = held.Submit(added[1], "package Library { part def Motor; }");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(outcome.IsAccepted, Is.True);
                Assert.That(added[0].Model.Diagnostics, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task SubmitAsync_WithLaterSubmissions_ReplacesOnlyTheEarlierTextsOfTheDocument()
        {
            using var readings = new HeldReadings();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);
            var added = held.AddRange([("use", UseText, TextualNotationLanguage.SysML), ("library", LibraryText, TextualNotationLanguage.SysML)]);
            var wheelPart = added[0].Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w");

            readings.IsHolding = true;
            var adding = held.AddRangeAsync([("other", "part def Other;", TextualNotationLanguage.SysML)]);
            await readings.WaitUntilReading();

            var ofOtherDocument = held.SubmitAsync(added[1], "package Library { part def Wheel; attribute def Speed; }");
            var replaced = held.SubmitAsync(added[0], "package Use { part replaced; }");
            var replacing = held.SubmitAsync(added[0], "package Use { part car { part front; part w : Library::Wheel; } }");

            Assert.That(() => replaced, Throws.InstanceOf<OperationCanceledException>());

            var withError = held.SubmitAsync(added[0], "package Use { part 5; }");
            var ofElement = held.SubmitAsync(added[0], wheelPart, "part w : Library::Wheel { }");
            var ofLostElement = held.SubmitAsync(added[1], added[1].Model.Elements.OfType<IPartDefinition>().Single(definition => definition.DeclaredName == "Engine"), "part def Engine { }");

            readings.IsHolding = false;
            readings.Release();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(await adding, Has.Count.EqualTo(1));
                Assert.That((await ofOtherDocument).IsAccepted, Is.True);
                Assert.That((await replacing).IsAccepted, Is.True);
                Assert.That((await withError).IsAccepted, Is.False);
                Assert.That((await ofElement).IsAccepted, Is.True);
                Assert.That(() => ofLostElement, Throws.ArgumentException);
                Assert.That(added[0].Text, Is.EqualTo("package Use { part car { part front; part w : Library::Wheel { } } }"));
                Assert.That(added[0].Model.Diagnostics, Is.Empty);
                Assert.That(added[0].Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w").Id, Is.EqualTo(wheelPart.Id));
            }
        }

        [Test]
        public async Task SubmitAsync_OfAWholeTextAfterAnElement_DoesNotReplaceTheElement()
        {
            const string later = "package Use { part car { part w : Library::Wheel; part later; } }";

            using var readings = new HeldReadings();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);
            var added = held.AddRange([("use", UseText, TextualNotationLanguage.SysML), ("library", LibraryText, TextualNotationLanguage.SysML)]);
            var wheelPart = added[0].Model.Elements.OfType<IPartUsage>().Single(part => part.DeclaredName == "w");

            readings.IsHolding = true;
            var ofElement = held.SubmitAsync(added[0], wheelPart, "part w : Library::Wheel { }");
            await readings.WaitUntilReading();
            var ofText = held.SubmitAsync(added[0], later);

            readings.IsHolding = false;
            readings.Release();

            using (Assert.EnterMultipleScope())
            {
                Assert.That((await ofElement).IsAccepted, Is.True);
                Assert.That((await ofText).IsAccepted, Is.True);
                Assert.That(added[0].Text, Is.EqualTo(later));
                Assert.That(() => held.SubmitAsync(added[0], wheelPart, "part x;"), Throws.ArgumentException);
            }
        }

        [Test]
        public void SubmitAsync_WithASynchronizationContext_MakesTheChangeOnIt()
        {
            using var cancellation = new CancellationTokenSource();
            using var context = new QueueingContext();
            using var readings = new HeldReadings();
            var held = new TextualNotationWorkspace(null, readings.CreateProvider);
            var document = held.Add("library", LibraryText, TextualNotationLanguage.SysML);
            var model = document.Model;

            readings.IsHolding = true;
            var cancelled = context.Call(() => held.SubmitAsync(document, "package Library { }", cancellation.Token));
            readings.Release();
            var first = context.Take();
            cancellation.Cancel();
            context.RunUntilDone(first, cancelled);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => cancelled, Throws.InstanceOf<OperationCanceledException>());
                Assert.That(document.Model, Is.SameAs(model));
            }

            var submitting = context.Call(() => held.SubmitAsync(document, "package Library { part def Wheel; part def Motor; }"));
            readings.Release();
            first = context.Take();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(submitting.IsCompleted, Is.False);
                Assert.That(document.Model, Is.SameAs(model));
                Assert.That(document.Text, Is.EqualTo(LibraryText));
            }

            context.RunUntilDone(first, submitting);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(submitting.Result.IsAccepted, Is.True);
                Assert.That(document.Model, Is.SameAs(submitting.Result.Model));
            }
        }

        private static TextualNotationWorkspace ReadAfresh(TextualNotationWorkspace workspace)
        {
            var afresh = new TextualNotationWorkspace();
            afresh.AddRange(workspace.Documents.Select(document => (document.Name, document.Text, document.Language)));

            return afresh;
        }

        private static List<string> QueryOutlines(TextualNotationWorkspace workspace)
        {
            return
            [
                ..workspace.Documents.SelectMany(document => (document.Model.Root == null ? [] : ModelOutline.Write(document.Model.Root, element => QueryLocation(workspace, element)))
                    .Concat(document.Model.Diagnostics.Select(diagnostic => diagnostic.ToString()))
                    .Concat(document.Model.ImpliedNames.Select(implied => $"{ModelOutline.Locate(implied.Key)} is named {implied.Value}"))
                    .Prepend(document.Name))
            ];
        }

        private static string QueryLocation(TextualNotationWorkspace workspace, IElement element)
        {
            var owner = workspace.Documents.FirstOrDefault(document => document.Model.Origins.ContainsKey(element));

            return $"{owner?.Name}:{ModelOutline.Locate(element)}";
        }

        private sealed class HeldReadings : IDisposable
        {
            private readonly SemaphoreSlim started = new(0);

            private readonly SemaphoreSlim released = new(0);

            public bool IsHolding { get; set; }

            public IImpliedRelationshipProvider CreateProvider()
            {
                if (this.IsHolding)
                {
                    this.started.Release();
                    this.released.Wait(TimeSpan.FromSeconds(30));
                }

                return null;
            }

            public void Dispose()
            {
                this.started.Dispose();
                this.released.Dispose();
            }

            public void Release() => this.released.Release();

            public Task WaitUntilReading() => this.started.WaitAsync(TimeSpan.FromSeconds(30));
        }

        private sealed class QueueingContext : SynchronizationContext, IDisposable
        {
            private readonly BlockingCollection<Action> posted = [];

            public T Call<T>(Func<T> action)
            {
                var previous = Current;
                SetSynchronizationContext(this);

                try
                {
                    return action();
                }
                finally
                {
                    SetSynchronizationContext(previous);
                }
            }

            public void Dispose() => this.posted.Dispose();

            public override void Post(SendOrPostCallback callback, object state) => this.posted.Add(() => callback(state));

            public void RunUntilDone(Action first, Task task)
            {
                this.Call(() =>
                {
                    first();

                    while (!task.IsCompleted)
                    {
                        this.Take()();
                    }

                    return task;
                });
            }

            public Action Take()
            {
                return this.posted.TryTake(out var callback, TimeSpan.FromSeconds(30)) ? callback : throw new TimeoutException("Nothing is posted.");
            }
        }
    }
}
