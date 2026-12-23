/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Scopes;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{
    internal class LibraryBuilder
    {
        private static readonly VersionedIdentifier schemaIdentifier = new() { id = "urn:hl7-org:elm", version = "r1" };

        /// <summary>
        /// Creates a new instance from an existing library.  Its symbol table will be populated with its existing definitions.
        /// </summary>
        public static LibraryBuilder CreateFromExisting(Library library) => throw new NotImplementedException();

        /// <summary>
        /// Creates a new instance that resolves references into an existing library.
        /// </summary>
        /// <remarks>
        /// The builder only resolves references into <paramref name="library"/> and is never built: its symbol table holds
        /// the signatures of the definitions, without their expressions. A statement whose ELM declares no result type, or a
        /// function with an operand whose ELM declares no type, cannot be referenced with a type, so it is left out, and a
        /// reference to it does not resolve. The names of definitions that clash with a definition added before them, which
        /// a reference could not tell apart, are returned in <paramref name="conflictingNames"/>; a builder with conflicting
        /// names must not be used. Otherwise, the errors in <paramref name="library"/> that name no library are named
        /// after it, as a library that references its definitions can reach them.
        /// </remarks>
        public static LibraryBuilder CreateReference(
            Library library,
            SystemLibrary systemLibrary,
            LocalIdentifierProvider localIdentifierProvider,
            IModelProvider modelProvider,
            out IReadOnlyList<string> conflictingNames)
        {
            var conflicts = new List<string>();
            conflictingNames = conflicts;
            var builder = new LibraryBuilder(library.identifier, systemLibrary, localIdentifierProvider, modelProvider);
            var symbols = builder.SymbolTable;
            symbols.HasMappedTypesFromElm = builder.TargetTypes.AnyWasMapped(library.usings ?? []);

            // The symbol table combines the overloads of a function, so the overloads added so far are kept to tell
            // whether a function can join them.
            var overloadsByName = new Dictionary<string, List<IFunctionElement>>();

            void AddReferenceDefinition(IDefinitionElement definition)
            {
                // Nothing can reference a definition without a name.
                if (string.IsNullOrEmpty(definition.Name))
                    return;

                if (definition is IFunctionElement function)
                {
                    if (!overloadsByName.TryGetValue(function.Name, out var overloads))
                        overloadsByName[function.Name] = overloads = [];

                    if (!OverloadedFunctionDef.CanCombine([.. overloads, function]))
                    {
                        conflicts.Add(definition.Name);
                        return;
                    }

                    overloads.Add(function);
                }

                if (!symbols.TryAdd(definition))
                    conflicts.Add(definition.Name);
            }

            foreach (var parameter in library.parameters ?? [])
            {
                if ((parameter.parameterTypeSpecifier ?? parameter.parameterType?.ToNamedType() ?? parameter.GetTypeSpecifier()) is { } parameterType)
                    AddReferenceDefinition(new ParameterDef { name = parameter.name, accessLevel = parameter.accessLevel, parameterTypeSpecifier = parameterType });
            }

            foreach (var codeSystem in library.codeSystems ?? [])
                AddReferenceDefinition(new CodeSystemDef { name = codeSystem.name, accessLevel = codeSystem.accessLevel, id = codeSystem.id, version = codeSystem.version });

            foreach (var valueSet in library.valueSets ?? [])
                AddReferenceDefinition(new ValueSetDef { name = valueSet.name, accessLevel = valueSet.accessLevel, id = valueSet.id, version = valueSet.version });

            foreach (var code in library.codes ?? [])
                AddReferenceDefinition(new CodeDef { name = code.name, accessLevel = code.accessLevel, id = code.id });

            foreach (var concept in library.concepts ?? [])
                AddReferenceDefinition(new ConceptDef { name = concept.name, accessLevel = concept.accessLevel });

            foreach (var statement in library.statements ?? [])
            {
                if (CreateReferenceDefinition(statement) is { } definition)
                    AddReferenceDefinition(definition);
            }

            // The definitions share their types with the ELM, so a library that references them can reach its errors:
            // an error that names no library is taken to be this library's, and keeps the position the ELM gives it.
            // A library with conflicting names cannot be referenced, so its ELM is left as it is.
            if (conflicts.Count == 0)
            {
                foreach (var error in library.GetErrors().Where(IsUnclaimed))
                    SetLibrary(error, library.identifier);
            }

            return builder;
        }

        private static ExpressionDef? CreateReferenceDefinition(ExpressionDef statement)
        {
            if (statement.GetTypeSpecifier() is not { } resultType)
                return null;

            if (statement is not FunctionDef function)
                return new ExpressionDef
                {
                    name = statement.name,
                    accessLevel = statement.accessLevel,
                    context = statement.context,
                    resultTypeSpecifier = resultType,
                };

            var operands = new List<OperandDef>();
            foreach (var operand in function.operand ?? [])
            {
                if (operand.GetTypeSpecifier() is not { } operandType)
                    return null;

                operands.Add(new OperandDef { name = operand.name, operandTypeSpecifier = operandType });
            }

            return new FunctionDef
            {
                name = function.name,
                accessLevel = function.accessLevel,
                context = function.context,
                fluent = function.fluent,
                fluentSpecified = function.fluentSpecified,
                external = function.external,
                externalSpecified = function.externalSpecified,
                operand = [.. operands],
                resultTypeSpecifier = resultType,
            };
        }

        public LibraryBuilder(VersionedIdentifier identifier, SystemLibrary systemLibrary, LocalIdentifierProvider localIdentifierProvider, IModelProvider modelProvider)
        {
            Identifier = identifier;
            SymbolTable = new SymbolTable(Identifier.ToString()!, systemLibrary);
            CurrentScope = SymbolTable;
            LocalIdentifierProvider = localIdentifierProvider;
            TargetTypes = new TargetTypeMapper(modelProvider);
        }

        public VersionedIdentifier Identifier { get; set; }
        public LocalIdentifierProvider LocalIdentifierProvider { get; }
        internal string NextId() => LocalIdentifierProvider.Next();

        /// <summary>
        /// Writes the types this library holds, those of its own models and those it reaches through its includes, as the
        /// types they map to.
        /// </summary>
        public TargetTypeMapper TargetTypes { get; }

        /// <summary>
        /// Builds a library from the current state of the builder.
        /// </summary>
        /// <remarks>
        /// The library holds the types it uses as the types they map to (see <see cref="TargetTypeMapper"/>), also those
        /// it reaches through an include of a library that uses another model. It is a copy, so the definitions of the
        /// builder keep their own types for the libraries that reference them.
        /// </remarks>
        public Library Build()
        {
            var symbols = SymbolTable;
            var expressionDefs = symbols.OfType<ExpressionDef>()
                .Concat(symbols.OfType<DeferredExpressionDef>().Select(dd => dd.Resolve()));
            var functionDefs = symbols.OfType<FunctionDef>()
                .Concat(symbols.OfType<OverloadedFunctionDef>()
                    .SelectMany(od => od.Functions.Select(f => f switch
                    {
                        FunctionDef fd => fd,
                        DeferredFunctionDef dfd => dfd.Resolve(),
                        _ => throw new NotSupportedException("Unknown function element type")
                    })))
                .Concat(symbols.OfType<DeferredFunctionDef>().Select(dfd => dfd.Resolve()));
            var statements = expressionDefs
                .Concat(functionDefs)
                .ToArray();
            var library = new Library
            {
                identifier = Identifier,
                schemaIdentifier = schemaIdentifier,
                usings = symbols.OfType<UsingDef>().ToArray(),
                includes = symbols.OfType<IncludeDef>().ToArray(),
                parameters = symbols.OfType<ParameterDef>().ToArray(),
                codeSystems = symbols.OfType<CodeSystemDef>().ToArray(),
                valueSets = symbols.OfType<ValueSetDef>().ToArray(),
                codes = symbols.OfType<CodeDef>().ToArray(),
                concepts = symbols.OfType<ConceptDef>().ToArray(),
                contexts = symbols.OfType<ContextDef>().ToArray(),
                statements = statements,
                annotation = errors.ToArray()
            };

            return TargetTypes.MapCopy(ClaimErrors(library));
        }

        /// <summary>
        /// Names every error in <paramref name="element"/> that names no library yet after this library, and gives those
        /// of them without a position the position of the closest enclosing element that has a locator.
        /// </summary>
        /// <remarks>
        /// A reference shares its result type with the definition it refers to, so a definition can reach the errors of
        /// an included library. That library claimed them when it added or resolved its definition, before the reference
        /// to it was complete, so they keep its name and positions whichever library is built first.
        /// </remarks>
        public T ClaimErrors<T>(T element) where T : Element
        {
            var unclaimed = element.GetErrors().Where(IsUnclaimed).ToArray();
            if (unclaimed.Length == 0)
                return element;

            if (!unclaimed.All(e => e.HasPosition()))
                element.FillMissingErrorPositions(IsUnclaimed);
            foreach (var error in unclaimed)
                SetLibrary(error, Identifier);
            return element;
        }

        private static readonly Func<CqlToElmError, bool> IsUnclaimed = error => error.libraryId is null;

        private static void SetLibrary(CqlToElmError error, VersionedIdentifier library)
        {
            error.librarySystem = string.IsNullOrEmpty(library.system) ? null : library.system;
            error.libraryId = library.id;
            error.libraryVersion = library.version;
        }

        private readonly List<CqlToElmError> errors = new();

        public SymbolTable SymbolTable { get; }

        /// <summary>
        /// The cycles among the expression and function definitions of this library.
        /// </summary>
        public DefinitionCycles Cycles { get; } = new();

        public ISymbolScope CurrentScope { get; private set; }

        /// <summary>
        /// Whether the library has a <c>using</c> for the model named <paramref name="modelName"/>, or for a model that maps
        /// onto it when the library includes ELM that uses such a model: that ELM writes the types of QICore, for example,
        /// as the FHIR types they map to, so the library gets FHIR values although it and its include use only QICore.
        /// </summary>
        public bool UsesModel(string modelName) =>
            SymbolTable.OfType<UsingDefSymbol>().Any(usingDef =>
                usingDef.Model.name == modelName
                || (SymbolTable.HasMappedTypesFromElm && TargetTypes.MapsOnto(usingDef.Model, modelName)));

        /// <summary>
        /// Adds an error that belongs to the library as a whole, positioned at <paramref name="locator"/>.
        /// </summary>
        /// <param name="message">The text of the message.</param>
        /// <param name="errorType">The kind of error.</param>
        /// <param name="locator">Where in the library the message applies.</param>
        /// <param name="severity">The severity of the message: an error unless given, such as a warning.</param>
        public void AddError(string message, ErrorType errorType, string? locator, ErrorSeverity severity = ErrorSeverity.error)
        {
            var error = new CqlToElmError()
            {
                message = message,
                errorSeverity = severity,
                errorSeveritySpecified = true,
                errorType = errorType
            };
            error.TrySetPosition(locator);
            errors.Add(error);
        }

        /// <summary>
        /// Adds an error that belongs to the library as a whole, keeping the position it already has.
        /// </summary>
        public void AddError(CqlToElmError error) => errors.Add(error);

        /// <summary>
        /// Enters a scope that is directly descended from this Library's root scope.
        /// This can be used, e.g. while evaluating function definitions to ensure that
        /// building a FunctionDef while in the midst of building another one does not allow
        /// the new FunctionDef to inherit scope values it shouldn't.
        /// </summary>
        /// <returns></returns>
        public ISymbolScope EnterStatementScope(string statement) =>
            new LibraryBuilderSubscope(this, SymbolTable.EnterScope(statement));

     
        public ISymbolScope EnterScope(string reason) => 
            new LibraryBuilderSubscope(this, CurrentScope.EnterScope(reason));

        [DebuggerDisplay("{Name,nq}")]
        private class LibraryBuilderSubscope : ISymbolScope
        {
            public LibraryBuilderSubscope(LibraryBuilder builder, ISymbolScope newScope)
            {
                ReturnScope = builder.CurrentScope;
                builder.CurrentScope = newScope;
                Builder = builder;
            }

            public LibraryBuilder Builder { get; }

            public ISymbolScope ReturnScope { get; init; }

            public ISymbolScope? Parent => CurrentScope.Parent;

            public IEnumerable<ReferencedLibrary> ReferencedLibraries => CurrentScope.ReferencedLibraries;

            public string Name => CurrentScope.Name;

            private ISymbolScope CurrentScope => Builder.CurrentScope;

            public void Dispose()
            {
                //Debug.WriteLine($"Exiting scope {CurrentScope.Name}");
                Builder.CurrentScope = ReturnScope;
            }

            public ISymbolScope EnterScope(string name) =>
                new LibraryBuilderSubscope(Builder, CurrentScope.EnterScope(name));

            public IEnumerator<IDefinitionElement> GetEnumerator()
            {
                return CurrentScope.GetEnumerator();
            }

            public bool TryAdd(IDefinitionElement symbol)
            {
                return CurrentScope.TryAdd(symbol);
            }

            public IEnumerable<(string? LibraryName, IFunctionElement Functions)> ResolveFluentFunctionCandidates(string identifier)
            {
                return CurrentScope.ResolveFluentFunctionCandidates(identifier);
            }

            public bool TryResolveFunction(string identifier, [NotNullWhen(true)] out IFunctionElement? symbol)
            {
                return CurrentScope.TryResolveFunction(identifier, out symbol);
            }

            public bool TryResolveSymbol(string identifier, [NotNullWhen(true)] out IDefinitionElement? symbol)
            {
                return CurrentScope.TryResolveSymbol(identifier, out symbol);
            }

            IEnumerator IEnumerable.GetEnumerator()
            {
                return ((IEnumerable)CurrentScope).GetEnumerator();
            }
        }
    }
}
