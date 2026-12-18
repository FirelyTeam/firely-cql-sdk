/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Antlr4.Runtime;
using Antlr4.Runtime.Tree;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// This class is a bit of a hack, but most of the time that I need to pass in a ParserRuleContext,
    /// it's just for getting the locator. In some cases, however, I already have a locator, but not the
    /// original ParserRuleContext. This class allows me to pass in an existing locator without having to create
    /// several overloads taking either a ParserRuleContext or a string.
    /// </summary>
    internal class StringLocatorRuleContext : ParserRuleContext
    {
        public StringLocatorRuleContext(string locator) => Locator = locator;

        public string Locator { get; }
    }

    internal static class Extensions
    {
        /// <summary>
        /// Whether <paramref name="element"/> itself carries an error, not counting the elements below it; a warning
        /// does not count.
        /// </summary>
        public static bool HasOwnError(this Hl7.Cql.Elm.Element element) =>
            element.annotation?.OfType<Hl7.Cql.Elm.CqlToElmError>().Any(e => e.errorSeverity == Hl7.Cql.Elm.ErrorSeverity.error) == true;

        /// <summary>
        /// The locator of the source text spanned by <paramref name="context"/>: <c>line:char-line:char</c>, with
        /// 1-based characters, running from the first character of the first token through the last character of the
        /// last token, or <c>line:char</c> when that span is a single character.
        /// </summary>
        public static string Locator(this ParserRuleContext context)
        {
            switch (context)
            {
                case StringLocatorRuleContext jlr:
                    return jlr.Locator;
                default:
                    var (endLine, endChar) = EndOf(context.Stop);
                    return FormatLocator(context.Start.Line, context.Start.Column + 1, endLine, endChar);
            }
        }

        /// <summary>
        /// The line and 1-based character of the last character of <paramref name="token"/>. A string or quoted
        /// identifier may span lines, so the end is found by scanning the token's text for line breaks
        /// (<c>\r\n</c>, <c>\n</c> or <c>\r</c>) rather than assuming it ends on the line it starts on.
        /// </summary>
        private static (int Line, int Char) EndOf(IToken token)
        {
            var text = token.Text;
            var line = token.Line;
            var lastLineStart = -1;

            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                        i++;
                }
                else if (text[i] != '\n')
                    continue;

                line++;
                lastLineStart = i + 1;
            }

            return lastLineStart < 0
                ? (line, token.Column + text.Length)
                : (line, text.Length - lastLineStart);
        }

        /// <summary>
        /// Formats a locator for the span from <paramref name="startLine"/>:<paramref name="startChar"/> through
        /// <paramref name="endLine"/>:<paramref name="endChar"/>, inclusive, with 1-based characters.
        /// </summary>
        public static string FormatLocator(int startLine, int startChar, int endLine, int endChar) =>
            startLine == endLine && startChar == endChar
                ? $"{startLine}:{startChar}"
                : $"{startLine}:{startChar}-{endLine}:{endChar}";

        public static string? Locator(this IParseTree pt) => pt switch
        {
            ParserRuleContext ctx => ctx.Locator(),
            // A keyword, such as the 'starts' of a timing phrase, spans its own token.
            ITerminalNode { Symbol: { } token } when EndOf(token) is var (endLine, endChar) =>
                FormatLocator(token.Line, token.Column + 1, endLine, endChar),
            _ => null,
        };

        /// <summary>
        /// The locator of the source text spanned by <paramref name="token"/>. The end of the input has no text, so it is
        /// located at the single character where it starts.
        /// </summary>
        public static string Locator(this IToken token)
        {
            if (token.Type == TokenConstants.EOF)
                return PointLocator(token.Line, token.Column);

            var (endLine, endChar) = EndOf(token);
            return FormatLocator(token.Line, token.Column + 1, endLine, endChar);
        }

        /// <summary>
        /// The locator of the single character at <paramref name="line"/> and the 0-based <paramref name="column"/>.
        /// </summary>
        public static string PointLocator(int line, int column) => FormatLocator(line, column + 1, line, column + 1);

    }
}
