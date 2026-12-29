// -------------------------------------------------------------------------------------------------
// <copyright file="TokenTextTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Lexing
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers.Lexing;

    [TestFixture]
    public class TokenTextTestFixture
    {
        [Test]
        public void VerifyQueryCommentBody()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(TokenText.QueryCommentBody("/* one line */"), Is.EqualTo("one line "));
                Assert.That(TokenText.QueryCommentBody("/**/"), Is.Empty);
                Assert.That(TokenText.QueryCommentBody("/*\n * first\n * second\n */"), Is.EqualTo("first\nsecond\n"));
                Assert.That(TokenText.QueryCommentBody("/*  \r\n\t * first\r\n\t *second\r\n\t */"), Is.EqualTo("first\nsecond\n"));
                Assert.That(TokenText.QueryCommentBody("/* first\n   second\n   *  third */"), Is.EqualTo("first\nsecond\n third "));
                Assert.That(TokenText.QueryCommentBody("/*\n\n * after an empty line */"), Is.EqualTo("\nafter an empty line "));
                Assert.That(TokenText.QueryCommentBody("/* a * b */"), Is.EqualTo("a * b "));
                Assert.That(TokenText.QueryCommentBody("not a comment"), Is.EqualTo("not a comment"));
                Assert.That(() => TokenText.QueryCommentBody(null), Throws.ArgumentNullException);
            }
        }
    }
}
