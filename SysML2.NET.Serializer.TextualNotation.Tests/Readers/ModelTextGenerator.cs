// -------------------------------------------------------------------------------------------------
// <copyright file="ModelTextGenerator.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    using SysML2.NET.Serializer.TextualNotation.Readers;

    public class ModelTextGenerator
    {
        private static readonly string[] Names = ["a", "b", "c", "d", "e"];

        private static readonly string[] ShortNames = [.. Names, "s", "t", "u"];

        private const char MarkStart = '\u0001';
        private const char MarkEnd = '\u0002';

        private readonly int seed;
        private readonly bool isKerML;
        private readonly double shortNameRatio;
        private readonly List<Declaration> declarations = [];
        private readonly Dictionary<int, int> replacements = [];
        private readonly List<(int Start, int Number)> writtenNames = [];

        private Random random;
        private int nameCount;

        public ModelTextGenerator(int seed, TextualNotationLanguage language, double shortNameRatio)
        {
            this.seed = seed;
            this.shortNameRatio = shortNameRatio;
            this.isKerML = language == TextualNotationLanguage.KerML;
        }

        public string Write()
        {
            this.random = new Random(this.seed);
            this.nameCount = 0;
            this.declarations.Clear();

            var root = new Declaration(null, "root", null, DeclarationKind.Package, string.Empty);

            this.Declare(root, DeclarationKind.Package, 1 + this.random.Next(2));
            this.Declare(root, DeclarationKind.Type, this.random.Next(2));

            foreach (var package in root.Members.Where(member => member.Kind == DeclarationKind.Package).ToList())
            {
                this.Declare(package, DeclarationKind.Package, this.random.Next(2));
                this.Declare(package, DeclarationKind.Type, 1 + this.random.Next(3));
                this.Declare(package, DeclarationKind.Function, this.random.Next(2));
                this.Declare(package, DeclarationKind.Feature, this.random.Next(3));
            }

            foreach (var type in this.declarations.Where(declaration => declaration.Kind is DeclarationKind.Type or DeclarationKind.Function).ToList())
            {
                this.Declare(type, DeclarationKind.Feature, this.random.Next(3));
                this.Declare(type, DeclarationKind.Type, this.random.Next(5) / 4);
            }

            foreach (var feature in this.declarations.Where(declaration => declaration.Kind == DeclarationKind.Feature).ToList())
            {
                this.Declare(feature, DeclarationKind.Feature, this.random.Next(4) / 2);
            }

            var types = this.declarations.Where(declaration => declaration.Kind == DeclarationKind.Type).ToList();

            foreach (var declaration in this.declarations.Where(declaration => declaration.Kind is DeclarationKind.Type or DeclarationKind.Feature))
            {
                var generals = declaration.Kind == DeclarationKind.Type && this.Chance(0.9) ? types[..types.IndexOf(declaration)] : types;

                if (generals.Count != 0 && this.Chance(0.4))
                {
                    declaration.General = generals[this.random.Next(generals.Count)];
                }
            }

            return this.RemoveMarks(string.Join('\n', this.WriteMembers(root)) + "\n");
        }

        public string WriteWithoutNamesAt(IEnumerable<int> positions)
        {
            foreach (var number in positions.Select(position => this.writtenNames.FindLast(name => name.Start <= position).Number).Distinct())
            {
                this.replacements[number] = this.replacements.GetValueOrDefault(number) + 1;
            }

            return this.Write();
        }

        private static string Mark(int number, string name)
        {
            return $"{MarkStart}{number.ToString(CultureInfo.InvariantCulture)}{MarkEnd}{name}";
        }

        private string RemoveMarks(string text)
        {
            var written = new StringBuilder();
            this.writtenNames.Clear();

            foreach (var part in text.Split(MarkStart))
            {
                var end = part.IndexOf(MarkEnd);

                if (end >= 0)
                {
                    this.writtenNames.Add((written.Length, int.Parse(part[..end], CultureInfo.InvariantCulture)));
                }

                written.Append(part, end + 1, part.Length - end - 1);
            }

            return written.ToString();
        }

        private bool Chance(double probability)
        {
            return this.random.NextDouble() < probability;
        }

        private string Choose(params string[] choices)
        {
            return choices[this.random.Next(choices.Length)];
        }

        private void Declare(Declaration owner, DeclarationKind kind, int count)
        {
            for (var index = 0; index < count; index++)
            {
                var used = owner.Members.SelectMany(member => new[] { member.Name, member.ShortName }).ToList();
                var free = Names.Except(used).ToList();

                if (free.Count == 0)
                {
                    return;
                }

                var visibility = owner.Owner == null || this.Chance(0.8) ? string.Empty : this.Choose("private ", "protected ");
                var name = free[this.random.Next(free.Count)];
                var freeShortNames = ShortNames.Except(used).Where(shortName => shortName != name).ToList();
                var shortName = this.Chance(0.2) && freeShortNames.Count != 0 ? freeShortNames[this.random.Next(freeShortNames.Count)] : null;
                var declaration = new Declaration(owner, name, shortName, kind, visibility);

                owner.Members.Add(declaration);
                this.declarations.Add(declaration);
            }
        }

        private Declaration Pick(Func<Declaration, bool> condition)
        {
            var candidates = this.declarations.Where(condition).ToList();

            return candidates.Count == 0 ? null : candidates[this.random.Next(candidates.Count)];
        }

        private string Refer(Declaration target)
        {
            var segments = target.QueryPath().Select(this.WriteName).ToArray();

            if (this.Chance(this.shortNameRatio))
            {
                return string.Join("::", segments[this.random.Next(segments.Length)..]);
            }

            var inheriting = target.Owner.Kind == DeclarationKind.Type && this.Chance(0.2)
                ? this.Pick(declaration => declaration.General == target.Owner && declaration.IsPublic)
                : null;

            return "$::" + (inheriting == null ? string.Join("::", segments) : $"{inheriting.Path}::{target.Name}");
        }

        private string WriteName(Declaration declaration)
        {
            return declaration.ShortName != null && this.Chance(0.5) ? declaration.ShortName : declaration.Name;
        }

        private static string WriteNames(Declaration declaration)
        {
            return declaration.ShortName == null ? declaration.Name : $"<{declaration.ShortName}> {declaration.Name}";
        }

        private string ReferTo(Func<Declaration, bool> condition)
        {
            var target = this.Pick(declaration => condition(declaration) && (declaration.IsPublic || this.shortNameRatio > 0.1));

            return target == null ? null : this.Choose(condition, number => Mark(number, this.Refer(target)));
        }

        private string Choose(Func<Declaration, bool> condition, Func<int, string> write)
        {
            var number = this.nameCount++;
            var name = write(number);
            var candidates = this.declarations.Where(declaration => condition(declaration) && declaration.IsPublic).ToList();

            return this.replacements.TryGetValue(number, out var replacementCount) && candidates.Count != 0
                ? Mark(number, "$::" + candidates[(number + replacementCount) % candidates.Count].Path)
                : name;
        }

        private string ReferToType()
        {
            return this.ReferTo(declaration => declaration.Kind == DeclarationKind.Type);
        }

        private string ReferToFeature()
        {
            return (this.Chance(0.25) ? this.ReferToStep() : null) ?? this.ReferTo(declaration => declaration.Kind == DeclarationKind.Feature);
        }

        private string ReferToStep()
        {
            if (this.Pick(declaration => declaration.Kind == DeclarationKind.Feature && declaration.IsPublic && QuerySteps(declaration).Any()) is not { } first)
            {
                return null;
            }

            var steps = QuerySteps(first).ToList();
            var step = steps[this.random.Next(steps.Count)];
            var isShort = this.Chance(0.85);

            return this.Choose(
                declaration => declaration.Kind == DeclarationKind.Feature,
                number => $"{Mark(number, this.Refer(first))}.{Mark(number, isShort ? step.Name : string.Join("::", step.Path.Split("::")[^2..]))}");
        }

        private static IEnumerable<Declaration> QuerySteps(Declaration feature)
        {
            return feature.Members.Concat(feature.General?.Members ?? []).Where(member => member.Kind == DeclarationKind.Feature && member.Visibility.Length == 0);
        }

        private IEnumerable<string> WriteMembers(Declaration owner)
        {
            var lines = owner.Members.Select(member => member.Visibility + this.WriteDeclaration(member)).ToList();
            var statementCount = this.random.Next(owner.Kind == DeclarationKind.Feature ? 2 : 4);

            for (var index = 0; index < statementCount; index++)
            {
                if (this.WriteStatement(owner) is { } statement)
                {
                    lines.Insert(this.random.Next(lines.Count + 1), statement);
                }
            }

            if (this.Chance(0.3))
            {
                foreach (var statement in this.WriteStatementsThatShareAName())
                {
                    lines.Insert(this.random.Next(lines.Count + 1), statement);
                }
            }

            if (owner.Kind == DeclarationKind.Function)
            {
                lines.Add(this.Chance(0.6) && this.ReferToType() is { } resultType ? $"return : {resultType};" : "return r;");
            }

            return lines;
        }

        private List<string> WriteStatementsThatShareAName()
        {
            var name = this.Choose(Names);
            var statements = new List<string>();

            for (var count = 2 + this.random.Next(2); count > 0; count--)
            {
                var reference = this.Chance(0.3)
                    ? this.Choose(declaration => declaration.Kind == DeclarationKind.Feature, number => Mark(number, name))
                    : this.ReferTo(declaration => declaration.Kind == DeclarationKind.Feature && declaration.Name == name);

                if (reference is { } feature)
                {
                    statements.Add(this.isKerML
                        ? $"feature {this.Choose("::>", "::>", ":>>", ":>")} {feature};"
                        : $"{this.Choose("perform", "perform", "event", "exhibit", "include", "ref ::>", "ref :>>", "satisfy")} {feature};");
                }
            }

            return this.isKerML || !this.Chance(0.3)
                ? statements
                : [this.WriteGroup(statements)];
        }

        private string WriteGroup(IEnumerable<string> statements)
        {
            var (group, keyword) = this.random.Next(5) switch
            {
                0 => ("requirement", "require"),
                1 => ("requirement", "frame"),
                2 => ("part", "assert"),
                _ => ("variation part", "variant")
            };

            return $"{group} w {{ {string.Join(' ', statements.Select(statement => $"{keyword} {statement[(statement.LastIndexOf(' ') + 1)..]}"))} }}";
        }

        private string WriteBody(Declaration declaration)
        {
            var lines = this.WriteMembers(declaration).ToList();

            return lines.Count == 0 ? ";" : $" {{ {string.Join(' ', lines)} }}";
        }

        private string WriteDeclaration(Declaration declaration)
        {
            switch (declaration.Kind)
            {
                case DeclarationKind.Package:
                    return $"package {WriteNames(declaration)}{this.WriteBody(declaration)}";
                case DeclarationKind.Function:
                    return $"{(this.isKerML ? "function" : "calc def")} {WriteNames(declaration)}{this.WriteBody(declaration)}";
                case DeclarationKind.Type:
                    var general = declaration.General == null || !declaration.General.IsPublic ? null : this.Refer(declaration.General);

                    return $"{(this.isKerML ? "class" : "part def")} {WriteNames(declaration)}{(general == null ? string.Empty : $" :> {general}")}{this.WriteBody(declaration)}";
                default:
                    var keyword = this.isKerML ? "feature" : this.Choose("part", "attribute", "action", "ref");

                    return $"{keyword} {WriteNames(declaration)}{this.WriteSpecialization(declaration)}{this.WriteValue()}{this.WriteBody(declaration)}";
            }
        }

        private string WriteSpecialization(Declaration declaration)
        {
            if (declaration.General is { IsPublic: true } general)
            {
                return " : " + this.Refer(general);
            }

            var symbol = this.random.Next(8) switch { 0 => " :> ", 1 => " :>> ", 2 => " ::> ", _ => null };

            return symbol != null && this.ReferToFeature() is { } feature ? symbol + feature : string.Empty;
        }

        private string WriteValue()
        {
            return this.Chance(0.35) && this.WriteExpression(0) is { } expression ? this.Choose(" = ", " := ", " default ") + expression : string.Empty;
        }

        private string WriteExpression(int depth)
        {
            var feature = this.ReferToFeature();

            if (feature == null || depth > 1)
            {
                return feature ?? "1";
            }

            var type = this.ReferToType();

            switch (this.random.Next(12))
            {
                case 0 when type != null:
                    return $"new {type}({this.WriteExpression(depth + 1)}, {this.WriteExpression(depth + 1)})";
                case 1 when this.ReferTo(declaration => declaration.Kind == DeclarationKind.Function) is { } function:
                    return $"{function}({this.WriteExpression(depth + 1)})";
                case 2:
                    return $"{this.ReferTo(declaration => declaration.Kind == DeclarationKind.Feature)}({this.WriteExpression(depth + 1)})";
                case 3:
                    return $"{feature}#(1)";
                case 4:
                    return $"{feature} + {this.WriteExpression(depth + 1)}";
                case 5 when type != null:
                    return $"{feature} {this.Choose("as", "istype", "hastype")} {type}";
                case 6:
                    return $"{feature}.?{{ in f; {this.WriteExpression(depth + 1)} }}";
                case 7:
                    return $"({feature}, {this.WriteExpression(depth + 1)})";
                default:
                    return feature;
            }
        }

        private string WriteStatement(Declaration owner)
        {
            var visibility = this.Choose("private ", "private ", "public ", "protected ");
            var any = this.ReferTo(_ => true);
            var feature = this.ReferToFeature();
            var type = this.ReferToType();

            switch (this.random.Next(this.isKerML ? 13 : 15))
            {
                case 12:
                    return this.WriteUnnamedOwner();
                case 0 or 1:
                    return $"{visibility}import {this.Choose(string.Empty, string.Empty, "all ")}{any}{this.Choose("::*", "::*", "::**", "::*::**", string.Empty, string.Empty)}{(this.Chance(0.2) ? "[true]" : string.Empty)};";
                case 2:
                    return $"{this.Choose(string.Empty, "private ")}alias {this.Choose("f", "g", "a", "b")} for {any};";
                case 3:
                    return $"dependency {any}, {this.ReferTo(_ => true)} to {this.ReferTo(_ => true)};";
                case 4:
                    return $"comment about {any} /* c */";
                case 5 when owner.Kind == DeclarationKind.Package && owner.Owner != null:
                    return "filter true;";
            }

            if (feature == null || type == null)
            {
                return null;
            }

            return this.isKerML ? this.WriteKerMLStatement(feature, type) : this.WriteSysMLStatement(feature, type);
        }

        private string WriteUnnamedOwner()
        {
            var keyword = this.isKerML ? "feature" : this.Choose("part", "action");
            var outer = this.Choose(Names);
            var inner = this.Choose(Names.Except([outer]).ToArray());
            var reference = this.isKerML ? $"feature ::> {outer}::{inner};" : $"{this.Choose("perform", "ref :>>", "event")} {outer}::{inner};";

            return $"{keyword} {{ {keyword} {outer} {{ {keyword} {inner}; }} {this.Choose($"{keyword} {inner} :> {outer}::{inner};", reference)} }}";
        }

        private string WriteKerMLStatement(string feature, string type)
        {
            return this.random.Next(9) switch
            {
                0 => $"specialization subtype {type} specializes {this.ReferToType()};",
                1 => $"specialization subset {this.ReferTo(declaration => declaration.Kind == DeclarationKind.Feature)} subsets {feature};",
                2 => $"disjoining disjoint {type} from {this.ReferToType()};",
                3 => $"inverting inverse {this.ReferTo(declaration => declaration.Kind == DeclarationKind.Feature)} of {feature};",
                4 => $"featuring of {this.ReferTo(declaration => declaration.Kind == DeclarationKind.Feature)} by {type};",
                5 => $"feature u unions {feature}, {this.ReferToFeature()};",
                6 => $"feature redefines {feature};",
                7 => $"class v conjugates {type};",
                _ => $"connector from {feature} to {this.ReferToFeature()};"
            };
        }

        private string WriteSysMLStatement(string feature, string type)
        {
            return this.random.Next(13) switch
            {
                0 => $"perform {feature};",
                1 => $"perform action :>> {feature} ::> {this.ReferToFeature()};",
                2 => $"event {feature};",
                3 => $"ref :>> {feature};",
                4 => $"connect {feature} to {this.ReferToFeature()};",
                5 => $"bind {feature} = {this.ReferToFeature()};",
                6 => $"satisfy {feature};",
                7 => $"view {{ expose {this.ReferTo(_ => true)}{this.Choose("::*", "::**", string.Empty)}; }}",
                8 => $"action {{ assign {this.ReferToStep() ?? feature} := {this.WriteExpression(1)}; }}",
                9 => $"action {{ action {this.Choose(Names)}; first {feature} then {this.ReferToFeature()}; }}",
                10 => $"ref ::> {feature}{this.WriteValue()};",
                11 => $"part [1] : {type}{this.WriteValue()};",
                _ => $"exhibit {feature};"
            };
        }

        private enum DeclarationKind
        {
            Package,

            Type,

            Function,

            Feature
        }

        private sealed class Declaration
        {
            public Declaration(Declaration owner, string name, string shortName, DeclarationKind kind, string visibility)
            {
                this.Owner = owner;
                this.Name = name;
                this.ShortName = shortName;
                this.Kind = kind;
                this.Visibility = visibility;
            }

            public Declaration Owner { get; }

            public string Name { get; }

            public string ShortName { get; }

            public DeclarationKind Kind { get; }

            public string Visibility { get; }

            public Declaration General { get; set; }

            public List<Declaration> Members { get; } = [];

            public bool IsPublic => this.Owner == null || (this.Visibility.Length == 0 && this.Owner.IsPublic);

            public string Path => string.Join("::", this.QueryPath().Select(declaration => declaration.Name));

            public IEnumerable<Declaration> QueryPath()
            {
                return this.Owner.Owner == null ? [this] : this.Owner.QueryPath().Append(this);
            }
        }
    }
}
