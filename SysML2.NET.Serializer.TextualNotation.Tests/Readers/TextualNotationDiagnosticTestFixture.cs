// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationDiagnosticTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;

    [TestFixture]
    public class TextualNotationDiagnosticTestFixture
    {
        [Test]
        public void VerifyToString()
        {
            var source = new SourceText("first\nsecond");
            var diagnostic = new TextualNotationDiagnostic(DiagnosticSeverity.Error, "the message", source, 8, 3);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                Assert.That(diagnostic.Start, Is.EqualTo(8));
                Assert.That(diagnostic.Length, Is.EqualTo(3));
                Assert.That(diagnostic.Line, Is.EqualTo(2));
                Assert.That(diagnostic.Column, Is.EqualTo(3));
                Assert.That(diagnostic.ToString(), Is.EqualTo("2:3 Error: the message"));
            }

            var warning = new TextualNotationDiagnostic(DiagnosticSeverity.Warning, "the warning", source, 0, 0);

            Assert.That(warning.ToString(), Is.EqualTo("1:1 Warning: the warning"));
        }
    }
}
