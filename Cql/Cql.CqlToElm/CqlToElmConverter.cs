/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Antlr4.Runtime;
using Hl7.Cql.CqlToElm.Grammar;
using Hl7.Cql.CqlToElm.Visitors;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Converts CQL To ELM.
    /// </summary>
    public class CqlToElmConverter
    {
        /// <summary>
        /// Converts CQL To ELM.
        /// </summary>
        public CqlToElmConverter(IServiceProvider services,
            ILogger<CqlToElmConverter> logger)
        {
            Services = services;
            Logger = logger;
        }

        /// <summary>
        /// CQL to Elm IServiceProvider
        /// </summary>
        private IServiceProvider Services { get; }

        /// <summary>
        /// CQL to Elm Logger
        /// </summary>
        private ILogger<CqlToElmConverter> Logger { get; }

        /// <summary>
        /// Converts the CQL contained in <paramref name="cqlLibrary"/> to an ELM <see cref="Library"/>.
        /// </summary>
        /// <param name="cqlLibrary">A <see cref="TextReader"/> which contains a complete CQL library</param>
        /// <returns>The <see cref="Library"/> which represents this CQL.</returns>
        /// <exception cref="ArgumentException">if <paramref name="cqlLibrary"/> is empty.</exception>
        public Library ConvertLibrary(TextReader cqlLibrary) => ConvertLibrary(cqlLibrary.ReadToEnd());

        /// <summary>
        /// Converts the CQL contained in <paramref name="cqlLibrary"/> to an ELM <see cref="Library"/>.
        /// </summary>
        /// <param name="cqlLibrary">A <see cref="Stream"/> which contains a complete CQL library</param>
        /// <returns>The <see cref="Library"/> which represents this CQL.</returns>
        /// <exception cref="ArgumentException">if <paramref name="cqlLibrary"/> is empty.</exception>
        public Library ConvertLibrary(Stream cqlLibrary) => ConvertLibrary(new StreamReader(cqlLibrary));

        /// <summary>
        /// Converts the CQL contained in <paramref name="cql"/> to an ELM <see cref="Library"/>.
        /// </summary>
        /// <param name="cql">A <see cref="string"/> which contains a complete CQL library</param>
        /// <returns>The <see cref="Library"/> which represents this CQL.</returns>
        /// <exception cref="ArgumentException">if <paramref name="cql"/> is empty.</exception>
        public Library ConvertLibrary(string cql)
        {
            if (cql.Length == 0)
                throw new ArgumentException(@"The provided text reader is empty and cannot be read.", nameof(cql));

            using var scope = Services.CreateScope();
            var libraryVisitorScoped = scope.GetLibraryVisitorScoped();
            var libraryBuilder = GetBuilder(libraryVisitorScoped, cql);
            var lib = libraryBuilder.Build();
           if (lib.GetErrors().Any(e => e.errorSeverity == ErrorSeverity.error))
                Logger.LogWarning("Parsed ELM tree contains errors.");
            return lib;
        }

        /// <summary>
        /// Builds the library in <paramref name="cql"/>. A library with syntax errors is built from its errors alone (see
        /// <see cref="LibraryVisitor.CreateSyntaxErrorBuilder"/>).
        /// </summary>
        /// <param name="libraryVisitor">The visitor that builds the library.</param>
        /// <param name="cql">The CQL of the library, which may be empty.</param>
        /// <param name="identifier">The identifier of the library when it has no <c>library</c> declaration, or one with a
        /// syntax error.</param>
        internal LibraryBuilder GetBuilder(LibraryVisitor libraryVisitor, string cql, VersionedIdentifier? identifier = null)
        {
            using var cqlLibrary = new StringReader(cql);
            return GetBuilder(libraryVisitor, cqlLibrary, identifier);
        }

        internal LibraryBuilder GetBuilder(LibraryVisitor libraryVisitor, TextReader cqlReader, VersionedIdentifier? identifier = null)
        {
            var libraryContext = ParseLibrary(cqlReader, Services.GetRequiredService<MessageProvider>(), out var syntaxErrors);
            if (syntaxErrors.Count > 0)
                return libraryVisitor.CreateSyntaxErrorBuilder(libraryContext, syntaxErrors, identifier);

            var libraryBuilder = libraryVisitor.VisitLibrary(libraryContext, identifier);
            return libraryBuilder;
        }


        /// <summary>
        /// Parses <paramref name="cqlLibrary"/>, returning the syntax errors the lexer and the parser report in
        /// <paramref name="syntaxErrors"/>, each located at the input it reports.
        /// </summary>
        internal static cqlParser.LibraryContext ParseLibrary(TextReader cqlLibrary, MessageProvider messaging, out IReadOnlyList<CqlToElmError> syntaxErrors)
        {
            var errorListener = new CollectingErrorListener(messaging);

            var antlStream = new AntlrInputStream(cqlLibrary);
            var lexer = new cqlLexer(antlStream);
            lexer.RemoveErrorListeners();
            lexer.AddErrorListener(errorListener);

            var parser = new cqlParser(new CommonTokenStream(lexer));
            parser.RemoveErrorListeners();
            parser.AddErrorListener(errorListener);

            var library = parser.library();
            syntaxErrors = errorListener.Errors;
            return library;
        }


        /// <summary>
        /// Collects the syntax errors of the lexer and the parser as translation errors. The lexer reports a character it
        /// cannot read, located at that character; the parser reports a token, located at that token.
        /// </summary>
        private sealed class CollectingErrorListener(MessageProvider messaging) : IAntlrErrorListener<int>, IAntlrErrorListener<IToken>
        {
            public List<CqlToElmError> Errors { get; } = [];

            public void SyntaxError(TextWriter output, IRecognizer recognizer, int offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e) =>
                Add(msg, Extensions.FormatLocator(line, charPositionInLine + 1, line, charPositionInLine + 1));

            public void SyntaxError(TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e) =>
                Add(msg, offendingSymbol?.Locator() ?? Extensions.FormatLocator(line, charPositionInLine + 1, line, charPositionInLine + 1));

            private void Add(string msg, string locator)
            {
                var error = new CqlToElmError
                {
                    message = messaging.SyntaxError(msg),
                    errorSeverity = ErrorSeverity.error,
                    errorSeveritySpecified = true,
                    errorType = ErrorType.syntax,
                };
                error.TrySetPosition(locator);
                Errors.Add(error);
            }
        }
    }
}
