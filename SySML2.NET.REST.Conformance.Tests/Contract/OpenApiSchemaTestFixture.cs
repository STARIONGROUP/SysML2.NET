// ------------------------------------------------------------------------------------------------
// <copyright file="OpenApiSchemaTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Contract
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    using NUnit.Framework;

    [TestFixture]
    public class OpenApiSchemaTestFixture
    {
        private const string Components = """
            {
              "A": { "type": "object", "properties": { "@type": { "const": "A" }, "a/b": { "type": "string" } }, "required": ["@type", "a/b"], "additionalProperties": false },
              "B": {
                "$id": "relative/B",
                "anyOf": [
                  { "type": "object", "properties": { "@type": { "const": "B" }, "count": { "type": "integer" }, "note": { "oneOf": [{ "type": "string" }, { "type": "null" }] }, "required": { "type": "string" } }, "required": ["@type", "count", "note"] },
                  { "$ref": "#/components/schemas/A" }
                ]
              },
              "Change": { "type": "object", "properties": { "payload": { "oneOf": [{ "$ref": "relative/B" }, { "type": "null" }] } } }
            }
            """;

        private static readonly string[] MissingInB = ["/ required: Required properties [\"count\",\"note\"] are not present"];

        private OpenApiSchemaRegistry registry;

        [SetUp]
        public void SetUp()
        {
            this.registry = new OpenApiSchemaRegistry(JsonNode.Parse(Components)!.AsObject());
        }

        [Test]
        public void VerifyCheck()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new OpenApiSchema(null, this.registry), Throws.TypeOf<ArgumentNullException>());
                Assert.That(() => new OpenApiSchema(JsonNode.Parse("{}"), null), Throws.TypeOf<ArgumentNullException>());
            }

            const string Union = """{ "$ref": "#/components/schemas/B" }""";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Check(Union, """{"@type":"B","count":1,"note":null}"""), Is.Empty);
                Assert.That(this.Check(Union, """{"@type":"A","a/b":"x"}"""), Is.Empty);
                Assert.That(this.Check(Union, """{"@type":"B"}"""), Is.EqualTo(MissingInB));
                Assert.That(this.Check(Union, """{"@type":"B","count":1,"note":null,"required":5}"""), Has.Count.EqualTo(1).And.One.StartsWith("/required type: "));
                Assert.That(this.Check(Union, """{"@type":"B","count":1,"note":5}"""), Has.Count.EqualTo(1).And.One.StartsWith("/note type: "));
                Assert.That(this.Check(Union, """{"@type":"A","a/b":5}"""), Has.Count.EqualTo(1).And.One.StartsWith("/a~1b type: "));
                Assert.That(this.Check(Union, """{"@type":"A","a/b":"x","extra":1}"""), Is.EqualTo((string[])["/extra additionalProperties: The property is not declared"]));
                Assert.That(this.Check(Union, """{"@type":"C"}"""), Is.EqualTo((string[])["/@type const: \"C\" is none of the types the schema admits"]));
                Assert.That(this.Check(Union, "{}"), Is.EqualTo((string[])["/ required: Required properties [\"@type\"] are not present"]));
                Assert.That(this.Check(Union, "5"), Is.EqualTo((string[])["/ anyOf: The value does not match the alternatives of the schema"]));
                Assert.That(this.Check("""{ "oneOf": [{ "type": "integer" }, { "type": "number" }] }""", "5"), Is.EqualTo((string[])["/ oneOf: The value does not match the alternatives of the schema"]));
                Assert.That(this.Check("false", "5"), Is.Not.Empty);
            }
        }

        [Test]
        public void VerifyCheckNestedUnion()
        {
            const string Commit = """{ "type": "object", "properties": { "change": { "type": "array", "items": { "$ref": "#/components/schemas/Change" } } } }""";

            var errors = this.Check(Commit, """{"change":[{"payload":null},{"payload":{"@type":"B"}},{"payload":{"@type":"C"}}]}""");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Check(Commit, """{"change":[{"payload":null},{"payload":{"@type":"A","a/b":"x"}}]}"""), Is.Empty);
                Assert.That(errors, Is.EquivalentTo((string[])["/change/1/payload required: Required properties [\"count\",\"note\"] are not present", "/change/2/payload/@type const: \"C\" is none of the types the schema admits"]));
            }
        }

        [Test]
        public void VerifyCheckPublishedSchemas()
        {
            var document = JsonNode.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "ptc-25-02-30.json")));
            this.registry = new OpenApiSchemaRegistry(document!["components"]!["schemas"]!.AsObject());

            const string Commit = """{ "$ref": "#/components/schemas/CommitRequest" }""";
            const string Request = """{"@type":"Commit","change":[{"@type":"DataVersion","payload":PAYLOAD,"identity":{"@id":"3fa85f64-5717-4562-b3fc-2c963f66afa6"}}]}""";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Check(Commit, Request.Replace("PAYLOAD", """{"@type":"Package","declaredName":"P"}""")), Is.Empty);
                Assert.That(this.Check(Commit, Request.Replace("PAYLOAD", """{"@type":"Package","declaredName":5}""")), Has.Count.EqualTo(1).And.One.StartsWith("/change/0/payload/declaredName type: "));
                Assert.That(this.Check(Commit, Request.Replace("PAYLOAD", """{"@type":"Nonsense"}""")), Has.Count.EqualTo(1).And.One.StartsWith("/change/0/payload/@type const: "));
            }
        }

        private List<string> Check(string schema, string value)
        {
            using var document = JsonDocument.Parse(value);

            return new OpenApiSchema(JsonNode.Parse(schema), this.registry).Check(document.RootElement).Select(error => error.ToString()).ToList();
        }
    }
}
