// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiSchemaRegistryTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Contract
{
    using System;
    using System.Linq;
    using System.Text.Json.Nodes;

    using NUnit.Framework;

    [TestFixture]
    public class OpenApiSchemaRegistryTestFixture
    {
        private const string Components = """
            {
              "Name": { "$id": "relative/Name", "type": "string" },
              "First": { "$id": "relative/Shared", "type": "integer" },
              "Second": { "$id": "relative/Shared", "type": "boolean" }
            }
            """;

        private OpenApiSchemaRegistry registry;

        [SetUp]
        public void SetUp()
        {
            this.registry = new OpenApiSchemaRegistry(JsonNode.Parse(Components)!.AsObject());
        }

        [Test]
        public void VerifyCompile()
        {
            Assert.That(() => new OpenApiSchemaRegistry(null), Throws.TypeOf<ArgumentNullException>());

            var reference = JsonNode.Parse("""{ "$ref": "#/components/schemas/Name" }""");
            var other = new OpenApiSchemaRegistry(JsonNode.Parse("""{ "Name": { "type": "integer" } }""")!.AsObject());
            var name = this.registry.Normalize(reference);
            var otherName = other.Normalize(reference);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.registry.Compile(name).Validate("\"n\""), Is.True);
                Assert.That(this.registry.Compile(name).Validate("5"), Is.False);
                Assert.That(other.Compile(otherName).Validate("\"n\""), Is.False);
                Assert.That(other.Compile(otherName).Validate("5"), Is.True);
            }

            var verdicts = Enumerable.Range(0, 200).AsParallel().Select(index => this.registry.Compile(name).Validate(index % 2 == 0 ? "\"n\"" : "5") == (index % 2 == 0)).ToList();

            Assert.That(verdicts, Is.All.True);
        }

        [Test]
        public void VerifyNormalize()
        {
            var original = JsonNode.Parse("""{ "$id": "x", "items": [{ "$ref": "relative/Name" }, { "$ref": "relative/Shared" }] }""");
            var normalized = this.registry.Normalize(original);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(original!["$id"], Is.Not.Null);
                Assert.That(normalized["$id"], Is.Null);
                Assert.That((string)normalized["items"]![0]!["$ref"], Does.EndWith("#/$defs/Name"));
                Assert.That((string)normalized["items"]![1]!["$ref"], Is.EqualTo("relative/Shared"), "an $id that two schemas share names neither");
            }
        }

        [Test]
        public void VerifyResolve()
        {
            var reference = this.registry.Normalize(JsonNode.Parse("""{ "$ref": "relative/Name" }"""));

            using (Assert.EnterMultipleScope())
            {
                Assert.That((string)this.registry.Resolve(reference)?["type"], Is.EqualTo("string"));
                Assert.That(this.registry.Resolve(JsonNode.Parse("{}")), Is.Null);
                Assert.That(this.registry.Resolve(JsonNode.Parse("""{ "$ref": "#/elsewhere" }""")), Is.Null);
            }
        }
    }
}
