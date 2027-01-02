// ------------------------------------------------------------------------------------------------
// <copyright file="Lexer.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Readers.Lexing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    using SysML2.NET.LexicalRules;

    /// <summary>
    /// Divides a text into the lexical tokens of the KerML or SysML textual notation (KerML 8.2.2,
    /// SysML 8.2.2.1.2), leaving out white space and notes.
    /// </summary>
    public class Lexer
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Lexer" /> class.
        /// </summary>
        /// <param name="source">The text to divide.</param>
        /// <param name="language">The language whose reserved keywords apply.</param>
        private Lexer(SourceText source, TextualNotationLanguage language)
        {
            this.Source = source;
            this.Text = source.Text;

            this.ReservedKeywords = language == TextualNotationLanguage.KerML
                ? KerMLKeywords.ReservedKeywords
                : Keywords.ReservedKeywords;
        }

        /// <summary>
        /// Gets the text being divided, with its line starts.
        /// </summary>
        private SourceText Source { get; }

        /// <summary>
        /// Gets the text being divided.
        /// </summary>
        private string Text { get; }

        /// <summary>
        /// Gets the reserved keywords of the language being read.
        /// </summary>
        private ISet<string> ReservedKeywords { get; }

        /// <summary>
        /// Gets the tokens found so far.
        /// </summary>
        private List<Token> Tokens { get; } = [];

        /// <summary>
        /// Gets the problems found so far.
        /// </summary>
        private List<TextualNotationDiagnostic> Diagnostics { get; } = [];

        /// <summary>
        /// Gets or sets the offset of the next character to read.
        /// </summary>
        private int Position { get; set; }

        /// <summary>
        /// Divides a text into tokens.
        /// </summary>
        /// <param name="text">The text to divide.</param>
        /// <param name="language">The language whose reserved keywords apply.</param>
        /// <returns>The tokens and the problems found; the tokens end with an end-of-input token.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text" /> is <c>null</c>.</exception>
        public static LexerResult Tokenize(string text, TextualNotationLanguage language)
        {
            var lexer = new Lexer(new SourceText(text), language);
            lexer.ReadTokens();

            return new LexerResult(lexer.Source, lexer.Tokens, lexer.Diagnostics);
        }

        /// <summary>
        /// Queries whether a character can start a basic name.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> for an ASCII letter or an underscore.</returns>
        private static bool QueryIsBasicInitialCharacter(char character)
        {
            return character is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '_';
        }

        /// <summary>
        /// Queries whether a character is a decimal digit.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> for <c>0</c> through <c>9</c>.</returns>
        private static bool QueryIsDecimalDigit(char character) => character is >= '0' and <= '9';

        /// <summary>
        /// Queries whether a character is part of a line terminator.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> for a carriage return or a line feed.</returns>
        private static bool QueryIsLineTerminator(char character) => character is '\n' or '\r';

        /// <summary>
        /// Reads every token of the text.
        /// </summary>
        private void ReadTokens()
        {
            while (this.Position < this.Text.Length)
            {
                var character = this.Text[this.Position];

                switch (character)
                {
                    case ' ' or '\t' or '\f' or '\n' or '\r':
                        this.Position++;
                        break;
                    case '/' when this.QueryStartsWith("//*"):
                        this.SkipMultilineNote();
                        break;
                    case '/' when this.QueryStartsWith("//"):
                        this.SkipSingleLineNote();
                        break;
                    case '/' when this.QueryStartsWith("/*"):
                        this.ReadRegularComment();
                        break;
                    case '\'':
                        this.ReadQuoted('\'', TokenKind.Name, "unrestricted name");
                        break;
                    case '"':
                        this.ReadQuoted('"', TokenKind.StringValue, "string value");
                        break;
                    default:
                        this.ReadNameNumberOrSymbol(character);
                        break;
                }
            }

            this.Tokens.Add(new Token(TokenKind.EndOfInput, this.Text.Length, string.Empty, string.Empty));
        }

        /// <summary>
        /// Queries whether the text continues with the given characters at the current position.
        /// </summary>
        /// <param name="expected">The characters.</param>
        /// <returns><c>true</c> when the text continues with the characters.</returns>
        private bool QueryStartsWith(string expected)
        {
            return string.CompareOrdinal(this.Text, this.Position, expected, 0, expected.Length) == 0;
        }

        /// <summary>
        /// Skips a note that runs to the end of the line.
        /// </summary>
        private void SkipSingleLineNote()
        {
            while (this.Position < this.Text.Length && !QueryIsLineTerminator(this.Text[this.Position]))
            {
                this.Position++;
            }
        }

        /// <summary>
        /// Skips a note delimited by <c>//*</c> and <c>*/</c>, or to the end of the line when no <c>*/</c> follows.
        /// </summary>
        private void SkipMultilineNote()
        {
            var end = this.Text.IndexOf("*/", this.Position + 3, StringComparison.Ordinal);

            if (end < 0)
            {
                this.SkipSingleLineNote();
                return;
            }

            this.Position = end + 2;
        }

        /// <summary>
        /// Reads a regular comment delimited by <c>/*</c> and <c>*/</c>.
        /// </summary>
        private void ReadRegularComment()
        {
            var start = this.Position;
            var end = this.Text.IndexOf("*/", start + 2, StringComparison.Ordinal);

            if (end < 0)
            {
                this.Report("The comment is not closed by '*/'.", start, 2);
                this.AddToken(TokenKind.Unknown, start, this.Text.Length);
                return;
            }

            this.AddToken(TokenKind.RegularComment, start, end + 2);
        }

        /// <summary>
        /// Reads an unrestricted name or a string value, replacing its escape sequences (KerML 8.2.2.3).
        /// </summary>
        /// <param name="quote">The character that opens and closes the token.</param>
        /// <param name="kind">The kind of token to add.</param>
        /// <param name="description">The name of the lexical element, for messages.</param>
        private void ReadQuoted(char quote, TokenKind kind, string description)
        {
            var start = this.Position;
            var value = new StringBuilder();
            var offset = start + 1;

            while (offset < this.Text.Length && this.Text[offset] != quote && !QueryIsLineTerminator(this.Text[offset]))
            {
                var character = this.Text[offset];

                if (character != '\\')
                {
                    value.Append(character);
                    offset++;
                    continue;
                }

                if (offset + 1 == this.Text.Length || QueryIsLineTerminator(this.Text[offset + 1]))
                {
                    offset++;
                    break;
                }

                var escaped = this.Text[offset + 1];

                switch (escaped)
                {
                    case '\'' or '"' or '\\':
                        value.Append(escaped);
                        break;
                    case 'b':
                        value.Append('\b');
                        break;
                    case 'f':
                        value.Append('\f');
                        break;
                    case 't':
                        value.Append('\t');
                        break;
                    case 'n':
                        value.Append('\n');
                        break;
                    default:
                        this.Report($"'\\{escaped}' is not an escape sequence.", offset, 2);
                        value.Append(escaped);
                        break;
                }

                offset += 2;
            }

            if (offset >= this.Text.Length || this.Text[offset] != quote)
            {
                this.Report($"The {description} is not closed by {quote} on the line it starts on.", start, 1);
                this.AddToken(TokenKind.Unknown, start, offset);
                return;
            }

            this.Position = offset + 1;
            this.Tokens.Add(new Token(kind, start, this.Text.Substring(start, this.Position - start), value.ToString()));
        }

        /// <summary>
        /// Reads a basic name, a keyword, a numeric value or a symbol.
        /// </summary>
        /// <param name="character">The character at the current position.</param>
        private void ReadNameNumberOrSymbol(char character)
        {
            var start = this.Position;

            if (QueryIsBasicInitialCharacter(character))
            {
                var end = start + 1;

                while (end < this.Text.Length && (QueryIsBasicInitialCharacter(this.Text[end]) || QueryIsDecimalDigit(this.Text[end])))
                {
                    end++;
                }

                var kind = this.ReservedKeywords.Contains(this.Text.Substring(start, end - start)) ? TokenKind.Keyword : TokenKind.Name;
                this.AddToken(kind, start, end);
                return;
            }

            if (QueryIsDecimalDigit(character))
            {
                this.ReadNumericValue();
                return;
            }

            var symbol = Symbols.ReservedSymbols.FirstOrDefault(this.QueryStartsWith);

            if (symbol != null)
            {
                this.AddToken(TokenKind.Symbol, start, start + symbol.Length);
                return;
            }

            var length = char.IsHighSurrogate(character) && start + 1 < this.Text.Length ? 2 : 1;
            this.Report($"'{this.Text.Substring(start, length)}' is not part of any lexical element.", start, length);
            this.AddToken(TokenKind.Unknown, start, start + length);
        }

        /// <summary>
        /// Reads a decimal value, or an exponential value when an exponent follows (KerML 8.2.2.4).
        /// </summary>
        private void ReadNumericValue()
        {
            var start = this.Position;
            var end = this.SkipDecimalDigits(start);

            if (end < this.Text.Length && this.Text[end] is 'e' or 'E')
            {
                var exponent = end + 1;

                if (exponent < this.Text.Length && this.Text[exponent] is '+' or '-')
                {
                    exponent++;
                }

                if (exponent < this.Text.Length && QueryIsDecimalDigit(this.Text[exponent]))
                {
                    this.AddToken(TokenKind.ExponentialValue, start, this.SkipDecimalDigits(exponent));
                    return;
                }
            }

            this.AddToken(TokenKind.DecimalValue, start, end);
        }

        /// <summary>
        /// Finds the end of a run of decimal digits.
        /// </summary>
        /// <param name="start">The offset the run starts at.</param>
        /// <returns>The offset of the first character after the run.</returns>
        private int SkipDecimalDigits(int start)
        {
            var end = start;

            while (end < this.Text.Length && QueryIsDecimalDigit(this.Text[end]))
            {
                end++;
            }

            return end;
        }

        /// <summary>
        /// Adds a token whose value is its text and moves past it.
        /// </summary>
        /// <param name="kind">The kind of token.</param>
        /// <param name="start">The offset of the first character of the token.</param>
        /// <param name="end">The offset of the first character after the token.</param>
        private void AddToken(TokenKind kind, int start, int end)
        {
            var text = this.Text.Substring(start, end - start);
            this.Tokens.Add(new Token(kind, start, text, text));
            this.Position = end;
        }

        /// <summary>
        /// Records a lexical error.
        /// </summary>
        /// <param name="message">The description of the error.</param>
        /// <param name="start">The offset of the first character concerned.</param>
        /// <param name="length">The number of characters concerned.</param>
        private void Report(string message, int start, int length)
        {
            this.Diagnostics.Add(new TextualNotationDiagnostic(DiagnosticSeverity.Error, message, this.Source, start, length));
        }
    }
}
