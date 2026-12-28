// ------------------------------------------------------------------------------------------------
// <copyright file="ModelBuilderTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;

    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Dal;
    using SysML2.NET.Extensions;
    using SysML2.NET.PSM.DTO;
    using SysML2.NET.Serializer.Json;

    using SySML2.NET.REST.Conformance.Tests.Contract;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;
    using DtoPackage = SysML2.NET.Core.DTO.Kernel.Packages.Package;

    [TestFixture]
    public class ModelBuilderTestFixture
    {
        [Test]
        public void VerifyBeginStep()
        {
            var builder = new ModelBuilder("first");
            var first = builder.Create<Package>("Package", PackageExtensions.ToDto);

            builder.BeginStep("second");

            var second = builder.Create<Package>("Package", PackageExtensions.ToDto);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(second.Id, Is.EqualTo(DeterministicGuid.Create("second/Package")));
                Assert.That(second.Id, Is.Not.EqualTo(first.Id));
                Assert.That(builder.ToDtos().Select(dto => dto.Id), Is.EqualTo((Guid[])[first.Id, second.Id]));
                Assert.That(() => builder.Create<Package>("Package", PackageExtensions.ToDto), Throws.ArgumentException.With.Message.Contains("second"));
            }
        }

        [Test]
        public void VerifyChanged()
        {
            var builder = new ModelBuilder("scope");
            var owner = builder.Create<Package>("Owner", PackageExtensions.ToDto);
            var untouched = builder.Create<Package>("Untouched", PackageExtensions.ToDto);
            owner.DeclaredName = "Owner";

            var before = builder.ToDtos();

            Assert.That(ModelBuilder.Changed([], before), Is.EqualTo(before));
            Assert.That(ModelBuilder.Changed(before, builder.ToDtos()), Is.Empty);

            owner.DeclaredName = "Renamed";
            var added = builder.Create<Package>("Added", PackageExtensions.ToDto);

            var after = builder.ToDtos();
            var changed = ModelBuilder.Changed(before, after);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(changed.Select(dto => dto.Id), Is.EqualTo((Guid[])[owner.Id, added.Id]));
                Assert.That(changed[0], Is.SameAs(after[0]));
                Assert.That(changed.Select(dto => dto.Id), Does.Not.Contain(untouched.Id));
            }
        }

        [Test]
        public void VerifyCreate()
        {
            var builder = new ModelBuilder("first");
            var package = builder.Create<Package>("Package", PackageExtensions.ToDto);
            var other = new ModelBuilder("second").Create<Package>("Package", PackageExtensions.ToDto);
            var projectId = Guid.NewGuid();
            var inProject = new ModelBuilder("first", projectId).Create<Package>("Package", PackageExtensions.ToDto);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(package.Id, Is.EqualTo(DeterministicGuid.Create("first/Package")));
                Assert.That(package.ElementId, Is.EqualTo(package.Id.ToString()));
                Assert.That(other.Id, Is.Not.EqualTo(package.Id));
                Assert.That(inProject.Id, Is.EqualTo(DeterministicGuid.Create(projectId, "first/Package")));
                Assert.That(inProject.Id, Is.Not.EqualTo(package.Id));
                Assert.That(() => builder.Create<Package>("Package", PackageExtensions.ToDto), Throws.ArgumentException);
            }
        }

        [Test]
        public void VerifyToDtos()
        {
            var builder = new ModelBuilder("scope");
            var package = builder.Create<Package>("Package", PackageExtensions.ToDto);
            package.DeclaredName = "Package";

            package.AliasIds = ["first"];

            var dtos = builder.ToDtos();

            package.AliasIds.Add("second");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dtos[0].AliasIds, Is.EqualTo((string[])["first"]), "a DTO keeps the aliases it was converted with");
                Assert.That(dtos, Has.Count.EqualTo(1));
                Assert.That(dtos[0], Is.TypeOf<SysML2.NET.Core.DTO.Kernel.Packages.Package>());
                Assert.That(dtos[0].Id, Is.EqualTo(package.Id));
                Assert.That(dtos[0].DeclaredName, Is.EqualTo("Package"));
            }

            var failing = new ModelBuilder("scope");
            failing.Create<Package>("Broken", (_, _, _) => throw new NotSupportedException("no conversion"));

            Assert.That(failing.ToDtos, Throws.InvalidOperationException
                .With.Message.Contains("scope/Broken")
                .And.InnerException.TypeOf<NotSupportedException>());
        }

        [Test]
        public void VerifyDelete()
        {
            var model = new DeletionModel(new RootModel());
            var builder = model.Builder;
            var before = builder.ToDtos();

            Assert.That(() => builder.Delete(new Package()), Throws.ArgumentException);
            Assert.That(() => builder.Delete(null), Throws.ArgumentException);
            Assert.That(builder.ToDtos(), Has.Count.EqualTo(before.Count));

            Guid[] packageWithContent = [model.Cascade.Id, model.Cascade.OwningRelationship.Id, model.Inner.Id, model.Inner.OwningRelationship.Id, model.Note.Id, model.Note.OwningRelationship.Id];
            builder.Delete(model.Cascade);
            var withoutPackage = builder.ToDtos();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(before.Select(dto => dto.Id).Except(withoutPackage.Select(dto => dto.Id)), Is.EquivalentTo(packageWithContent));
                Assert.That(ModelBuilder.Changed(before, withoutPackage).Select(dto => dto.Id), Is.EqualTo((Guid[])[model.Package.Id]), "the owner no longer refers to the membership");
            }

            Guid[] classifierWithSpecialization = [model.General.Id, model.General.OwningRelationship.Id, model.Specialization.Id];
            builder.Delete(model.General);
            var withoutClassifier = builder.ToDtos();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(withoutPackage.Select(dto => dto.Id).Except(withoutClassifier.Select(dto => dto.Id)), Is.EquivalentTo(classifierWithSpecialization), "the incoming relationships go too");
                Assert.That(ModelBuilder.Changed(withoutPackage, withoutClassifier).Select(dto => dto.Id), Is.EquivalentTo((Guid[])[model.Package.Id, model.Special.Id]));
            }
        }

        [Test]
        public void VerifyElements()
        {
            var builder = new ModelBuilder("scope");
            var first = builder.Create<Package>("First", PackageExtensions.ToDto);
            var second = builder.Create<Package>("Second", PackageExtensions.ToDto);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(builder.Elements.Select(entry => entry.Name), Is.EqualTo((string[])["scope/First", "scope/Second"]));
                Assert.That(builder.Elements[0].Element, Is.SameAs(first));
                Assert.That(builder.Elements[1].Element, Is.SameAs(second));
                Assert.That(new ModelBuilder("empty").Elements, Is.Empty);
            }
        }

        [Test]
        public void VerifyFind()
        {
            var builder = new ModelBuilder("scope");
            var package = builder.Create<Package>("Package", PackageExtensions.ToDto);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(builder.Find<Package>("scope/Package"), Is.SameAs(package));
                Assert.That(() => builder.Find<Package>("scope/Missing"), Throws.ArgumentException.With.Message.Contains("scope/Missing"));
                Assert.That(() => builder.Find<SysML2.NET.Core.POCO.Root.Namespaces.Namespace>("scope/Package"), Throws.ArgumentException);
            }
        }

        [Test]
        public void VerifyToCommitRequest()
        {
            var builder = new ModelBuilder("scope");
            builder.Create<Package>("First", PackageExtensions.ToDto);
            builder.Create<Package>("Second", PackageExtensions.ToDto);
            var dtos = builder.ToDtos();

            var request = ModelBuilder.ToCommitRequest(dtos, "description");
            var empty = ModelBuilder.ToCommitRequest(Enumerable.Empty<DtoElement>(), "empty");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(request.Description, Is.EqualTo("description"));
                Assert.That(request.Change, Has.Count.EqualTo(2));
                Assert.That(request.Change.Select(change => change.Identity.Id), Is.EqualTo(dtos.Select(dto => dto.Id)));
                Assert.That(request.Change[0].Payload, Is.SameAs(dtos[0]));
                Assert.That(request.Change[1].Payload, Is.SameAs(dtos[1]));
                Assert.That(empty.Change, Is.Empty);
            }

            var openApi = OpenApiDocument.Load(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "ptc-25-02-30.json"));
            var operation = openApi.Match(HttpMethod.Post, "projects/1/commits");
            var committed = ScenarioCommits.Build();

            using (Assert.EnterMultipleScope())
            {
                foreach (var (name, elements) in committed)
                {
                    var body = Serialize(ModelBuilder.ToCommitRequest(elements, name));

                    Assert.That(elements, Is.Not.Empty, name);
                    Assert.That(operation.CheckRequest(string.Empty, "application/json", body), Is.Empty, name);
                    Assert.That(body, Does.Not.Contain(Guid.Empty.ToString()), name);
                }

                Assert.That(operation.CheckRequest(string.Empty, "application/json", Serialize(ModelBuilder.ToCommitRequest(committed[0].Elements, committed[0].Name)).Replace("\"elementId\"", "\"unknown\"")), Is.Not.Empty, "the check finds a breach");
            }
        }

        private static string Serialize(CommitRequest request)
        {
            using var stream = new MemoryStream();
            new Serializer().SerializeRequest(request, SerializationModeKind.JSON, false, stream, new JsonWriterOptions());

            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }
}
