// -------------------------------------------------------------------------------------------------
// <copyright file="SubmissionResultTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Workspace
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Workspace;

    [TestFixture]
    public class SubmissionResultTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var valid = new TextualNotationReader().Read("part def A;", TextualNotationLanguage.SysML);
            var invalid = new TextualNotationReader().Read("part def 5;", TextualNotationLanguage.SysML);

            var accepted = new SubmissionResult(true, valid);
            var rejected = new SubmissionResult(false, invalid);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(accepted.IsAccepted, Is.True);
                Assert.That(accepted.Model, Is.SameAs(valid));
                Assert.That(accepted.Diagnostics, Is.Empty);
                Assert.That(rejected.IsAccepted, Is.False);
                Assert.That(rejected.Model, Is.SameAs(invalid));
                Assert.That(rejected.Diagnostics, Has.Count.EqualTo(1));
            }
        }
    }
}
