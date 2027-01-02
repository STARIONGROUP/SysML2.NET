// -------------------------------------------------------------------------------------------------
// <copyright file="SyntaxModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Synthesis
{
    using NUnit.Framework;

    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;
    using SysML2.NET.Serializer.TextualNotation.Readers.Synthesis;

    [TestFixture]
    public class SyntaxModelTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var tree = new SysMLParser().Parse("package P;");
            var invalidTree = new SysMLParser().Parse("package P {");

            var model = new SyntaxModel(tree);
            var invalidModel = new SyntaxModel(invalidTree);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Tree, Is.SameAs(tree));
                Assert.That(model.Root, Is.Null);
                Assert.That(model.Elements, Is.Empty);
                Assert.That(model.Origins, Is.Empty);
                Assert.That(model.References, Is.Empty);
                Assert.That(model.Diagnostics, Is.Empty);
                Assert.That(invalidModel.Diagnostics, Is.EqualTo(invalidTree.Diagnostics));
            }
        }

        [Test]
        public void VerifyIsValid()
        {
            var tree = new SysMLParser().Parse("package P;");
            var model = new SyntaxModel(tree);

            Assert.That(model.IsValid, Is.False);

            model.Root = new Namespace();

            Assert.That(model.IsValid, Is.True);

            model.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Warning, "a remark", tree.Source, 0, 1));

            Assert.That(model.IsValid, Is.True);

            model.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, "a defect", tree.Source, 0, 1));

            Assert.That(model.IsValid, Is.False);
        }
    }
}
