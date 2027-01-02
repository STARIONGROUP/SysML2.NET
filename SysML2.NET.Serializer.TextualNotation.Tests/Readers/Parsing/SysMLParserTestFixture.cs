// ------------------------------------------------------------------------------------------------
// <copyright file="SysMLParserTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;
    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    [TestFixture]
    public class SysMLParserTestFixture
    {
        [Test]
        public void VerifyParse()
        {
            var parser = new SysMLParser();

            const string text = "package 'P Q' { part def A; part <q> r : A [1..*]; }";
            var tree = parser.Parse(text);
            var package = SyntaxTreeRenderer.Descend(tree.Root, 0, 0);
            var definition = SyntaxTreeRenderer.Descend(package, 1, 0);
            var usage = SyntaxTreeRenderer.Descend(package, 2, 0);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(parser.Language, Is.EqualTo(TextualNotationLanguage.SysML));
                Assert.That(tree.IsValid, Is.True);
                Assert.That(tree.Diagnostics, Is.Empty);
                Assert.That(tree.Root.Metaclass, Is.EqualTo("Namespace"));
                Assert.That(tree.Root.Assignments, Has.Count.EqualTo(1));
                Assert.That(tree.Root.Assignments[0].Property, Is.EqualTo("ownedRelationship"));
                Assert.That(SyntaxTreeRenderer.Descend(tree.Root, 0).Metaclass, Is.EqualTo("OwningMembership"));
                Assert.That(package.Metaclass, Is.EqualTo("Package"));
                Assert.That(package.Assignments[0].Value, Is.EqualTo("P Q"));
                Assert.That(tree.QuerySpan(package), Is.EqualTo((0, text.Length)));
                Assert.That(definition.Metaclass, Is.EqualTo("PartDefinition"));
                Assert.That(definition.QueryValues("declaredName"), Is.EqualTo(new object[] { "A" }));
                Assert.That(tree.QuerySpan(definition), Is.EqualTo((16, 11)));
                Assert.That(usage.Metaclass, Is.EqualTo("PartUsage"));
                Assert.That(usage.QueryValues("declaredShortName"), Is.EqualTo(new object[] { "q" }));
                Assert.That(usage.QueryValues("declaredName"), Is.EqualTo(new object[] { "r" }));
                Assert.That(SyntaxTreeRenderer.Descend(usage, 2).Metaclass, Is.EqualTo("FeatureTyping"));
                Assert.That(SyntaxTreeRenderer.Descend(usage, 3, 0).Metaclass, Is.EqualTo("MultiplicityRange"));
            }

            var typing = (QualifiedNameSyntax)SyntaxTreeRenderer.Descend(usage, 2).Assignments[0].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(typing.Segments, Is.EqualTo(new[] { "A" }));
                Assert.That(tree.Tokens[typing.StartToken].Text, Is.EqualTo("A"));
            }

            var corrected = parser.Parse("part p { end ref source; satisfy r by p; } action a { action s send m via p; } enum def E { #m enum e; }");
            var members = SyntaxTreeRenderer.Descend(corrected.Root, 0, 0);
            var send = SyntaxTreeRenderer.Descend(corrected.Root, 1, 0, 1, 0);
            var enumeration = SyntaxTreeRenderer.Descend(corrected.Root, 2, 0);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(SyntaxTreeRenderer.Descend(members, 1, 0).Metaclass, Is.EqualTo("ReferenceUsage"));
                Assert.That(SyntaxTreeRenderer.Descend(members, 1, 0).QueryValues("isEnd"), Is.EqualTo(new object[] { true }));
                Assert.That(SyntaxTreeRenderer.Descend(members, 2, 0).Metaclass, Is.EqualTo("SatisfyRequirementUsage"));
                Assert.That(SyntaxTreeRenderer.Descend(members, 2, 0).QueryValues("isNegated"), Is.Empty);
                Assert.That(corrected.Diagnostics, Is.Empty);
                Assert.That(send.Metaclass, Is.EqualTo("SendActionUsage"));
                Assert.That(send.QueryValues("declaredName"), Is.EqualTo(new object[] { "s" }));
                Assert.That(SyntaxTreeRenderer.Descend(enumeration, 1, 0).Metaclass, Is.EqualTo("EnumerationUsage"));
                Assert.That(SyntaxTreeRenderer.Descend(enumeration, 1, 0).QueryValues("declaredName"), Is.EqualTo(new object[] { "e" }));
            }

            var imports = SyntaxTreeRenderer.Descend(parser.Parse("package P { private import Q::*; public import R::S; private import T::**[@Safety]; }").Root, 0, 0);
            var filtered = SyntaxTreeRenderer.Descend(imports, 3);
            var filterPackage = SyntaxTreeRenderer.Descend(filtered, 1);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(SyntaxTreeRenderer.Descend(imports, 1).Metaclass, Is.EqualTo("NamespaceImport"));
                Assert.That(SyntaxTreeRenderer.Descend(imports, 1).QueryValues("visibility"), Is.EqualTo(new object[] { "private" }));
                Assert.That(SyntaxTreeRenderer.Descend(imports, 1).Assignments[1].Property, Is.EqualTo("importedNamespace"));
                Assert.That(SyntaxTreeRenderer.Descend(imports, 2).Metaclass, Is.EqualTo("MembershipImport"));
                Assert.That(SyntaxTreeRenderer.Descend(imports, 2).Assignments[1].Value.ToString(), Is.EqualTo("R::S"));
                Assert.That(filtered.Metaclass, Is.EqualTo("NamespaceImport"));
                Assert.That(filtered.Assignments[1].Property, Is.EqualTo("importedNamespace"));
                Assert.That(filterPackage.Metaclass, Is.EqualTo("Package"));
                Assert.That(SyntaxTreeRenderer.Descend(filterPackage, 0).Metaclass, Is.EqualTo("MembershipImport"));
                Assert.That(SyntaxTreeRenderer.Descend(filterPackage, 0).QueryValues("isRecursive"), Is.EqualTo(new object[] { true }));
                Assert.That(SyntaxTreeRenderer.Descend(filterPackage, 0).QueryValues("visibility"), Is.EqualTo(new object[] { "public" }));
                Assert.That(SyntaxTreeRenderer.Descend(filterPackage, 1).Metaclass, Is.EqualTo("ElementFilterMembership"));
                Assert.That(((SyntaxPropertyReference)filtered.Assignments[2].Value).Property, Is.EqualTo("importedNamespace"));
            }

            var missingSemicolon = parser.Parse("package P { part def A }");
            var unfinished = parser.Parse("package P {");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(missingSemicolon.IsValid, Is.False);
                Assert.That(missingSemicolon.Root, Is.Null);
                Assert.That(missingSemicolon.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(missingSemicolon.Diagnostics[0].ToString(), Is.EqualTo("1:24 Error: Unexpected '}'; expected ':>', ';', 'specializes', '{'."));
                Assert.That(unfinished.Root, Is.Null);
                Assert.That(unfinished.Diagnostics[0].Message, Does.StartWith("Unexpected the end of the text; expected "));
                Assert.That(unfinished.Diagnostics[0].Start, Is.EqualTo(11));
                Assert.That(parser.Parse("classifier C;").IsValid, Is.False);
                Assert.That(parser.Parse("package P { import Q::*; }").IsValid, Is.False);
                Assert.That(parser.Parse("part p { end source [1] ref r; }").IsValid, Is.True);
                Assert.That(parser.Parse("part p { end source [1] r; }").IsValid, Is.False);
                Assert.That(parser.Parse("part def A; }").IsValid, Is.False);
            }
        }

        [Test]
        public void Parse_OnExpression_BindsOperatorsByPrecedence()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Render("1 + 2 * 3"), Is.EqualTo("(+ 1 (* 2 3))"));
                Assert.That(Render("1 * 2 + 3"), Is.EqualTo("(+ (* 1 2) 3)"));
                Assert.That(Render("(1 + 2) * 3"), Is.EqualTo("(* (+ 1 2) 3)"));
                Assert.That(Render("1 - 2 - 3"), Is.EqualTo("(- (- 1 2) 3)"));
                Assert.That(Render("8 / 4 % 3"), Is.EqualTo("(% (/ 8 4) 3)"));
                Assert.That(Render("2 ** 3 ** 4"), Is.EqualTo("(** 2 (** 3 4))"));
                Assert.That(Render("2 ^ 3 * 4"), Is.EqualTo("(* (^ 2 3) 4)"));
                Assert.That(Render("-a ** b"), Is.EqualTo("(** (- a) b)"));
                Assert.That(Render("a ** -b"), Is.EqualTo("(** a (- b))"));
                Assert.That(Render("1 .. n + 1"), Is.EqualTo("(.. 1 (+ n 1))"));
                Assert.That(Render("a + 1 < b"), Is.EqualTo("(< (+ a 1) b)"));
                Assert.That(Render("a < b == c"), Is.EqualTo("(== (< a b) c)"));
                Assert.That(Render("a istype B == c"), Is.EqualTo("(== (istype a B) c)"));
                Assert.That(Render("a < b istype B"), Is.EqualTo("(istype (< a b) B)"));
                Assert.That(Render("a as B"), Is.EqualTo("(as a B)"));
                Assert.That(Render("a == b and c != d"), Is.EqualTo("(and (== a b) (!= c d))"));
                Assert.That(Render("a === b & c"), Is.EqualTo("(& (=== a b) c)"));
                Assert.That(Render("not a and b"), Is.EqualTo("(and (not a) b)"));
                Assert.That(Render("a and b xor c"), Is.EqualTo("(xor (and a b) c)"));
                Assert.That(Render("a xor b or c"), Is.EqualTo("(or (xor a b) c)"));
                Assert.That(Render("a | b xor c"), Is.EqualTo("(| a (xor b c))"));
                Assert.That(Render("a or b implies c"), Is.EqualTo("(implies (or a b) c)"));
                Assert.That(Render("a ?? b implies c"), Is.EqualTo("(?? a (implies b c))"));
                Assert.That(Render("if a ? b else c"), Is.EqualTo("(if a b c)"));
                Assert.That(Render("if a ?? b ? c else d + 1"), Is.EqualTo("(if (?? a b) c (+ d 1))"));
                Assert.That(Render("(1, 2, 3)"), Is.EqualTo("(, 1 (, 2 3))"));
                Assert.That(Render("(1, 2, 3,)"), Is.EqualTo("(, 1 (, 2 3))"));
                Assert.That(Render("(1,)"), Is.EqualTo("1"));
                Assert.That(Render("a[1, 2]"), Is.EqualTo("([ a (, 1 2))"));
                Assert.That(Render("a.b"), Is.EqualTo("(FeatureChainExpression a b)"));
                Assert.That(Render("a.b.c + 1"), Is.EqualTo("(+ (FeatureChainExpression a b c) 1)"));
                Assert.That(Render("a[1]"), Is.EqualTo("([ a 1)"));
                Assert.That(Render("a#(1)"), Is.EqualTo("(IndexExpression a 1)"));
                Assert.That(Render("f(1, y)"), Is.EqualTo("(InvocationExpression f 1 y)"));
                Assert.That(Render("a->f(1)"), Is.EqualTo("(InvocationExpression a f 1)"));
                Assert.That(Render("a.?{ in x; x > 1 }"), Is.EqualTo("(SelectExpression a (Expression (> x 1)))"));
                Assert.That(Render("null"), Is.EqualTo("(NullExpression)"));
                Assert.That(Render("\"text\""), Is.EqualTo("text"));
                Assert.That(Render("1.5E3"), Is.EqualTo("1.5E3"));
                Assert.That(Render("true"), Is.EqualTo("true"));
                Assert.That(Render("*"), Is.EqualTo("LiteralInfinity"));
                Assert.That(new SysMLParser().Parse("attribute x = 1 + ;").IsValid, Is.False);
                Assert.That(new SysMLParser().Parse("attribute x = (1 + 2;").IsValid, Is.False);
                Assert.That(new SysMLParser().Parse("attribute x = 1 2;").IsValid, Is.False);
                Assert.That(Render("a < if b ? c else d"), Is.EqualTo("(< a (if b c d))"));
                Assert.That(Render("a + if b ? 1 else 2 + 3"), Is.EqualTo("(+ a (if b 1 (+ 2 3)))"));
                Assert.That(Render("not if a ? b else c"), Is.EqualTo("(not (if a b c))"));
                Assert.That(Render("@T"), Is.EqualTo("(@ T)"));
                Assert.That(Render("not @T"), Is.EqualTo("(not (@ T))"));
                Assert.That(Render("not istype T"), Is.EqualTo("(not (istype T))"));
                Assert.That(Render("@A and not @B"), Is.EqualTo("(and (@ A) (not (@ B)))"));
                Assert.That(Render("a * b + c < @T"), Is.EqualTo("(< (+ (* a b) c) (@ T))"));
                Assert.That(Render("- as T"), Is.EqualTo("(- (as T))"));
                Assert.That(Render("a @ T == b"), Is.EqualTo("(== (@ a T) b)"));
                Assert.That(Render("a @@ T"), Is.EqualTo("(@@ (MetadataAccessExpression a) T)"));
                Assert.That(Render("a meta T"), Is.EqualTo("(meta (MetadataAccessExpression a) T)"));
                Assert.That(new SysMLParser().Parse("attribute x = 1 + as;").IsValid, Is.False);
                Assert.That(new SysMLParser().Parse("attribute x = a -> @T;").IsValid, Is.False);
                Assert.That(new SysMLParser().Parse("attribute x = a .? @T;").IsValid, Is.False);
                Assert.That(new SysMLParser().Parse("attribute x = a # @T;").IsValid, Is.False);
                Assert.That(new SysMLParser().Parse("attribute x = a.b meta T;").IsValid, Is.False);
                Assert.That(new SysMLParser().Parse("attribute x = not;").IsValid, Is.False);
            }
        }

        [Test]
        public void Parse_OnParenthesizedOperands_SpansTheParentheses()
        {
            const string text = "attribute x = (a) + (b) * c;";
            var tree = new SysMLParser().Parse(text);
            var sum = SyntaxTreeRenderer.Descend(tree.Root, 0, 0, 1, 0);
            var product = SyntaxTreeRenderer.Descend(sum, 2, 0, 0, 0);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(text.Substring(tree.QuerySpan(sum).Start, tree.QuerySpan(sum).Length), Is.EqualTo("(a) + (b) * c"));
                Assert.That(text.Substring(tree.QuerySpan(product).Start, tree.QuerySpan(product).Length), Is.EqualTo("(b) * c"));
                Assert.That(text.Substring(tree.QuerySpan(SyntaxTreeRenderer.Descend(sum, 0, 0, 0, 0)).Start, tree.QuerySpan(SyntaxTreeRenderer.Descend(sum, 0, 0, 0, 0)).Length), Is.EqualTo("(a)"));
                Assert.That(new SysMLParser().Parse("attribute x = (a + (b);").IsValid, Is.False);
            }

            const string sequenceText = "attribute x = (a, b, c);";
            var sequenceTree = new SysMLParser().Parse(sequenceText);
            var outer = SyntaxTreeRenderer.Descend(sequenceTree.Root, 0, 0, 1, 0);
            var inner = SyntaxTreeRenderer.Descend(outer, 2, 0);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sequenceText.Substring(sequenceTree.QuerySpan(outer).Start, sequenceTree.QuerySpan(outer).Length), Is.EqualTo("(a, b, c)"));
                Assert.That(SyntaxTreeRenderer.Descend(outer, 2).Metaclass, Is.EqualTo("FeatureMembership"));
                Assert.That(SyntaxTreeRenderer.Descend(outer, 2).Assignments[0].Property, Is.EqualTo("ownedMemberFeature"));
                Assert.That(sequenceText.Substring(sequenceTree.QuerySpan(inner).Start, sequenceTree.QuerySpan(inner).Length), Is.EqualTo("b, c"));
            }
        }

        [Test]
        public void Parse_OnLongOrDeepText_NeitherOverflowsNorStalls()
        {
            var parser = new SysMLParser();
            var members = string.Concat(Enumerable.Range(0, 3000).Select(index => $"attribute a{index}; "));
            var nestedCall = string.Concat(Enumerable.Repeat("f(", 40)) + "x" + new string(')', 40);
            var nestedPackages = string.Concat(Enumerable.Repeat("package P { ", 20000)) + new string('}', 20000);

            var sum = string.Join(" + ", Enumerable.Repeat("1", 2000));
            var sequence = string.Join(", ", Enumerable.Repeat("1", 5000));

            var nestedError = string.Concat(Enumerable.Repeat("part engine : Engine :> parts :>> base { ", 30)) + "attribute m : Real = ;" + new string('}', 30);

            var longBody = parser.Parse($"calc def C {{ {members} a0 + 1 }}");
            var longBodyWithFlow = parser.Parse($"package P {{ calc def C {{ {members} a0 }} part p {{ flow a.b.c to d.e; succession flow of T from a.b.c.d to e; }} }}");
            var invalidLongBody = parser.Parse($"calc def C {{ {members} a0 + }}");
            var deep = parser.Parse(nestedPackages);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(longBody.Diagnostics, Is.Empty);
                Assert.That(SyntaxTreeRenderer.Descend(longBody.Root, 0, 0).Assignments, Has.Count.EqualTo(3002));
                Assert.That(longBodyWithFlow.Diagnostics, Is.Empty);
                Assert.That(parser.Parse($"attribute x = f({sum});").Diagnostics, Is.Empty);
                Assert.That(parser.Parse($"attribute x = {{ {sum} }};").Diagnostics, Is.Empty);
                Assert.That(parser.Parse($"attribute x = ({sequence});").Diagnostics, Is.Empty);
                Assert.That(parser.Parse($"attribute x = ({sequence},);").Diagnostics, Is.Empty);
                Assert.That(parser.Parse($"attribute x = ({sequence}, );").Diagnostics, Is.Empty);
                Assert.That(parser.Parse($"attribute x = ({sequence},,);").IsValid, Is.False);
                Assert.That(parser.Parse(nestedError).IsValid, Is.False);
                Assert.That(parser.Parse(nestedError.Replace("= ;", "= 1;")).Diagnostics, Is.Empty);
                Assert.That(parser.Parse("part p : A :> b [1] ordered :>> c;").Diagnostics, Is.Empty);
                Assert.That(parser.Parse("part p [1] : A :> b;").Diagnostics, Is.Empty);
                Assert.That(parser.Parse("part p : A [1] :> b [2];").IsValid, Is.False);
                Assert.That(invalidLongBody.IsValid, Is.False);
                Assert.That(invalidLongBody.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(parser.Parse($"attribute x = {nestedCall};").Diagnostics, Is.Empty);
                Assert.That(parser.Parse($"attribute x = {nestedCall[..^1]};").IsValid, Is.False);
                Assert.That(deep.Root, Is.Null);
                Assert.That(deep.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(deep.Diagnostics[0].Message, Is.EqualTo("The text is nested more deeply than can be parsed."));
                Assert.That(parser.Parse("package P { package Q { part def A; } }").IsValid, Is.True);
            }
        }

        private static string Render(string expression)
        {
            var tree = new SysMLParser().Parse($"attribute x = {expression};");

            return tree.Root == null ? tree.Diagnostics[0].ToString() : SyntaxTreeRenderer.RenderExpression(SyntaxTreeRenderer.Descend(tree.Root, 0, 0, 1, 0));
        }
    }
}
