// ------------------------------------------------------------------------------------------------
// <copyright file="SyntaxTreeRenderer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers.Parsing
{
    using System;
    using System.Collections.Generic;

    using SysML2.NET.Serializer.TextualNotation.Readers.Parsing;

    public static class SyntaxTreeRenderer
    {
        public static SyntaxNode Descend(SyntaxNode node, params int[] path)
        {
            foreach (var index in path)
            {
                node = (SyntaxNode)node.Assignments[index].Value;
            }

            return node;
        }

        public static string RenderExpression(SyntaxNode expression)
        {
            if (expression.Metaclass.StartsWith("Literal", StringComparison.Ordinal))
            {
                return expression.Assignments.Count == 0 ? expression.Metaclass : Convert.ToString(expression.Assignments[0].Value);
            }

            var parts = QueryParts(expression);
            var operatorIndex = expression.Assignments.FindIndex(assignment => assignment.Property == "operator");

            if (operatorIndex < 0 && expression.Metaclass == "FeatureReferenceExpression" && parts.Count == 1)
            {
                return parts[0];
            }

            var label = operatorIndex < 0 ? expression.Metaclass : (string)expression.Assignments[operatorIndex].Value;

            return parts.Count == 0 ? $"({label})" : $"({label} {string.Join(' ', parts)})";
        }

        private static List<string> QueryParts(SyntaxNode node)
        {
            var parts = new List<string>();

            foreach (var assignment in node.Assignments)
            {
                switch (assignment.Value)
                {
                    case QualifiedNameSyntax name:
                        parts.Add(name.ToString());
                        break;

                    case SyntaxNode child when child.Metaclass.EndsWith("Expression", StringComparison.Ordinal) || child.Metaclass.StartsWith("Literal", StringComparison.Ordinal):
                        parts.Add(RenderExpression(child));
                        break;

                    case SyntaxNode child:
                        parts.AddRange(QueryParts(child));
                        break;
                }
            }

            return parts;
        }
    }
}
