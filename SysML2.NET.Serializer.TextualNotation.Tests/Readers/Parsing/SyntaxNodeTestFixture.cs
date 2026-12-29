// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxNodeTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    [TestFixture]
    public class SyntaxNodeTestFixture
    {
        [Test]
        public void VerifyConstructor()
        {
            var node = new SyntaxNode("Package", 3);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(node.Metaclass, Is.EqualTo("Package"));
                Assert.That(node.StartToken, Is.EqualTo(3));
                Assert.That(node.EndToken, Is.EqualTo(3));
                Assert.That(node.Assignments, Is.Empty);
                Assert.That(new SyntaxNode(null, 0).Metaclass, Is.Null);
            }
        }

        [Test]
        public void VerifyQueryValues()
        {
            var node = new SyntaxNode("Package", 0);
            var member = new SyntaxNode("OwningMembership", 1);

            node.Assignments.Add(new SyntaxAssignment("declaredName", false, "P", 1));
            node.Assignments.Add(new SyntaxAssignment("ownedRelationship", true, member, 2));
            node.Assignments.Add(new SyntaxAssignment("ownedRelationship", true, "text", 3));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(node.QueryValues("ownedRelationship"), Is.EqualTo(new object[] { member, "text" }));
                Assert.That(node.QueryValues("declaredName"), Is.EqualTo(new object[] { "P" }));
                Assert.That(node.QueryValues("declaredShortName"), Is.Empty);
            }
        }

        [Test]
        public void VerifyQueryChildren()
        {
            var node = new SyntaxNode("Package", 0);
            var first = new SyntaxNode("OwningMembership", 1);
            var second = new SyntaxNode("NamespaceImport", 2);

            Assert.That(node.QueryChildren(), Is.Empty);

            node.Assignments.Add(new SyntaxAssignment("declaredName", false, "P", 1));
            node.Assignments.Add(new SyntaxAssignment("ownedRelationship", true, first, 2));
            node.Assignments.Add(new SyntaxAssignment("ownedRelationship", true, second, 3));

            Assert.That(node.QueryChildren(), Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public void VerifyAdopt()
        {
            var node = new SyntaxNode("Expression", 2);
            node.Assignments.Add(new SyntaxAssignment("operator", false, "+", 2));

            var other = new SyntaxNode("LiteralInteger", 4) { EndToken = 5 };
            other.Assignments.Add(new SyntaxAssignment("value", false, "1", 4));

            node.Adopt(other);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(node.Metaclass, Is.EqualTo("LiteralInteger"));
                Assert.That(node.StartToken, Is.EqualTo(2));
                Assert.That(node.EndToken, Is.EqualTo(5));
                Assert.That(node.Assignments, Has.Count.EqualTo(1));
                Assert.That(node.Assignments[0].Property, Is.EqualTo("value"));
                Assert.That(other.Assignments, Has.Count.EqualTo(1));
            }

            var later = new SyntaxNode("Expression", 9);

            later.Adopt(other);

            Assert.That(later.StartToken, Is.EqualTo(4));
        }

        [Test]
        public void VerifyClone()
        {
            var child = new SyntaxNode("OwningMembership", 2) { EndToken = 4 };
            child.Assignments.Add(new SyntaxAssignment("visibility", false, "private", 2));

            var name = new QualifiedNameSyntax(["A"], false, false, null, 1, 2);
            var node = new SyntaxNode("Package", 0) { EndToken = 5 };
            node.Assignments.Add(new SyntaxAssignment("declaredName", false, "P", 1));
            node.Assignments.Add(new SyntaxAssignment("reference", false, name, 1));
            node.Assignments.Add(new SyntaxAssignment("ownedRelationship", true, child, 2));

            var clone = node.Clone();
            var clonedChild = (SyntaxNode)clone.Assignments[2].Value;

            child.Assignments.Clear();
            node.Assignments.RemoveAt(0);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone, Is.Not.SameAs(node));
                Assert.That(clone.Metaclass, Is.EqualTo("Package"));
                Assert.That(clone.StartToken, Is.Zero);
                Assert.That(clone.EndToken, Is.EqualTo(5));
                Assert.That(clone.Assignments, Has.Count.EqualTo(3));
                Assert.That(clone.Assignments[0].Value, Is.EqualTo("P"));
                Assert.That(clone.Assignments[1].Value, Is.SameAs(name));
                Assert.That(clone.Assignments[2].IsAddition, Is.True);
                Assert.That(clonedChild, Is.Not.SameAs(child));
                Assert.That(clonedChild.Metaclass, Is.EqualTo("OwningMembership"));
                Assert.That(clonedChild.EndToken, Is.EqualTo(4));
                Assert.That(clonedChild.Assignments, Has.Count.EqualTo(1));
                Assert.That(new SyntaxNode(null, 0).Clone().Assignments, Is.Empty);
            }
        }
    }
}
