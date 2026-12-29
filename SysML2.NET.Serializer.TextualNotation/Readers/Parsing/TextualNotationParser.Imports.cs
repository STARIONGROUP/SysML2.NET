// ------------------------------------------------------------------------------------------------
// <copyright file="TextualNotationParser.Imports.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Parsing
{
    using System;

    /// <summary>
    /// The hand-coded parsing of the import productions, which are left-recursive in the grammar
    /// through <c>FilterPackage</c>.
    /// </summary>
    public abstract partial class TextualNotationParser
    {
        /// <summary>
        /// Parses the production <c>FilterPackageMember</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected abstract bool ParseFilterPackageMember(SyntaxNode node, Func<bool> next);

        /// <summary>
        /// Parses the production <c>ImportDeclaration</c>, reading every filter that follows as a
        /// member of one filter package.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected bool ParseImportDeclaration(SyntaxNode node, Func<bool> next)
        {
            return this.ParseImport(node, true, true, next);
        }

        /// <summary>
        /// Parses the production <c>MembershipImport</c>.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected bool ParseMembershipImport(SyntaxNode node, Func<bool> next)
        {
            return this.ParseImport(node, true, false, next);
        }

        /// <summary>
        /// Parses the production <c>NamespaceImport</c>, reading every filter that follows as a
        /// member of one filter package.
        /// </summary>
        /// <param name="node">The element being synthesized.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when the production matches and the continuation succeeds.</returns>
        protected bool ParseNamespaceImport(SyntaxNode node, Func<bool> next)
        {
            return this.ParseImport(node, false, true, next);
        }

        /// <summary>
        /// Parses an import declaration of the admitted kinds, for as long as the continuation succeeds.
        /// </summary>
        /// <param name="node">The import being synthesized.</param>
        /// <param name="admitsMembershipImport">Whether an unfiltered import of a membership is admitted.</param>
        /// <param name="admitsNamespaceImport">Whether an import of a namespace or of a filter package is admitted.</param>
        /// <param name="next">The continuation that parses what follows.</param>
        /// <returns><c>true</c> when an admitted import declaration is at the cursor and the continuation succeeds.</returns>
        private bool ParseImport(SyntaxNode node, bool admitsMembershipImport, bool admitsNamespaceImport, Func<bool> next)
        {
            var mark = this.Mark(node);

            if (this.ParseImport(node, admitsMembershipImport, admitsNamespaceImport) && next())
            {
                return true;
            }

            this.Reset(mark, node);
            return false;
        }

        /// <summary>
        /// Parses a <c>MembershipImport</c> or <c>NamespaceImport</c> into the import being synthesized.
        /// </summary>
        /// <param name="node">The import being synthesized.</param>
        /// <param name="admitsMembershipImport">Whether an unfiltered import of a membership is admitted.</param>
        /// <param name="admitsNamespaceImport">Whether an import of a namespace or of a filter package is admitted.</param>
        /// <returns><c>true</c> when an admitted import declaration is at the cursor.</returns>
        private bool ParseImport(SyntaxNode node, bool admitsMembershipImport, bool admitsNamespaceImport)
        {
            var start = this.Position;
            var import = new SyntaxNode(null, start);

            if (!this.ParseImportedName(import))
            {
                return false;
            }

            if (!admitsNamespaceImport || !this.Current.Is("["))
            {
                if (!(import.Metaclass == "NamespaceImport" ? admitsNamespaceImport : admitsMembershipImport))
                {
                    return false;
                }

                this.Refine(node, import.Metaclass);
                node.Assignments.AddRange(import.Assignments);
                return true;
            }

            import.EndToken = this.Position;

            import.Assignments.Add(new SyntaxAssignment("visibility", false, "public", this.Position));

            var package = new SyntaxNode("Package", start);
            package.Assignments.Add(new SyntaxAssignment(OwnedRelationship, true, import, start));

            while (this.Current.Is("["))
            {
                if (!this.AppendMember(package, this.ParseFilterPackageMember))
                {
                    return false;
                }
            }

            package.EndToken = this.Position;

            this.Refine(node, "NamespaceImport");
            node.Assignments.Add(new SyntaxAssignment("importedNamespace", false, package, start));
            node.Assignments.Add(new SyntaxAssignment("ownedRelatedElement", true, new SyntaxPropertyReference("importedNamespace"), start));

            return true;
        }

        /// <summary>
        /// Parses the qualified name of a <c>MembershipImport</c> or <c>NamespaceImport</c> and what follows it.
        /// </summary>
        /// <param name="import">The import being synthesized.</param>
        /// <returns><c>true</c> when a qualified name is at the cursor.</returns>
        private bool ParseImportedName(SyntaxNode import)
        {
            var isNamespaceImport = false;
            var mark = this.Position;

            if (this.ParseQualifiedName(null))
            {
                isNamespaceImport = this.Current.Is("::") && this.Tokens[this.Position + 1].Is("*");
            }

            this.Position = mark;
            import.Metaclass = isNamespaceImport ? "NamespaceImport" : "MembershipImport";

            if (!this.AssignReference(import, isNamespaceImport ? "importedNamespace" : "importedMembership", false, false, null))
            {
                return false;
            }

            if (isNamespaceImport)
            {
                this.Position += 2;
            }

            if (this.Current.Is("::") && this.Tokens[this.Position + 1].Is("**"))
            {
                this.Position++;
                import.Assignments.Add(new SyntaxAssignment("isRecursive", false, true, this.Position));
                this.Position++;
            }

            return true;
        }
    }
}
