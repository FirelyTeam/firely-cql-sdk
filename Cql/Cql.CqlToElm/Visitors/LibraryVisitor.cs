/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Grammar;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal sealed class LibraryVisitor(
        SystemLibrary systemLibrary,
        IOptions<CqlToElmOptions> cqlToElmOptions,
        IModelProvider modelProvider,
        LocalIdentifierProvider localIdentifierProvider,
        Func<LibraryBuilder, LibraryVisitor.DefinitionVisitor> definitionVisitorFactory)
        : Visitor<LibraryBuilder>
    {
        private Func<LibraryBuilder, DefinitionVisitor> DefinitionVisitorFactory => definitionVisitorFactory;
        private LocalIdentifierProvider LocalIdentifierProvider => localIdentifierProvider;
        private IModelProvider ModelProvider => modelProvider;
        private SystemLibrary SystemLibrary => systemLibrary;
        private CqlToElmOptions CqlToElmOptions { get; } = cqlToElmOptions.Value;

        /// <summary>
        /// The context of a statement that comes before any <c>context</c> declaration.
        /// </summary>
        private const string UnfilteredContext = "Unfiltered";

        private UsingDefSymbol? GetDefaultSystemModel()
        {
            var systemUri = CqlToElmOptions.SystemElmModelUri;
            var systemVersion = CqlToElmOptions.SystemElmModelVersion ?? SystemTypes.SystemModelVersion;

            if (string.IsNullOrWhiteSpace(systemUri))
                return null;

            // The implicit System using carries no version in the ELM: the model is
            // resolved with the configured version, but the library never declared one.
            return ModelProvider.TryGetModelFromUri(systemUri, out var model, systemVersion) ?
                new UsingDefSymbol("System", null, model)
                : null;
        }

        /// <summary>
        /// Creates a builder that resolves references into a library available only as ELM.
        /// </summary>
        internal LibraryBuilder CreateReferenceBuilder(
            ElmLibrary elmLibrary,
            out IReadOnlyList<string> conflictingNames) =>
            LibraryBuilder.CreateReference(elmLibrary, SystemLibrary, LocalIdentifierProvider, ModelProvider, out conflictingNames);

        /// <summary>
        /// Creates the builder of a library whose CQL has syntax errors. The builder holds the errors and no definitions:
        /// the parse tree the parser recovers from a syntax error can lack any part of a rule, so it is not visited.
        /// </summary>
        /// <param name="context">The parse tree of the library.</param>
        /// <param name="syntaxErrors">The syntax errors, each with its position.</param>
        /// <param name="identifier">The identifier of the library when its <c>library</c> declaration is missing or has a
        /// syntax error.</param>
        internal LibraryBuilder CreateSyntaxErrorBuilder(
            cqlParser.LibraryContext context,
            IEnumerable<(string Message, string Locator)> syntaxErrors,
            VersionedIdentifier? identifier)
        {
            var declaration = context.libraryDefinition();
            var libraryIdentifier = declaration is not null && !HasSyntaxError(declaration)
                ? declaration.Parse()
                : identifier ?? new VersionedIdentifier();
            var libraryBuilder = new LibraryBuilder(libraryIdentifier, SystemLibrary, LocalIdentifierProvider, ModelProvider);
            foreach (var (message, locator) in syntaxErrors)
                libraryBuilder.AddError(message, ErrorType.syntax, locator);
            return libraryBuilder;

            // A rule the parser could not match has an exception, and a token it had to make up or skip is an error node.
            static bool HasSyntaxError(IParseTree tree) => tree switch
            {
                IErrorNode => true,
                ParserRuleContext { exception: not null } => true,
                _ => Enumerable.Range(0, tree.ChildCount).Any(i => HasSyntaxError(tree.GetChild(i))),
            };
        }

        // libraryDefinition? definition* statement* EOF;
        // definition : usingDefinition | includeDefinition | codesystemDefinition  | valuesetDefinition  | codeDefinition
        //     | conceptDefinition | parameterDefinition ;
        public override LibraryBuilder VisitLibrary([NotNull] cqlParser.LibraryContext context) => VisitLibrary(context, null);

        /// <param name="context">The parse tree of the library.</param>
        /// <param name="identifier">The identifier of the library when it has no <c>library</c> declaration.</param>
        internal LibraryBuilder VisitLibrary(cqlParser.LibraryContext context, VersionedIdentifier? identifier)
        {

            var libraryIdentifier = context.libraryDefinition()?.Parse()
                ?? identifier
                ?? throw new InvalidOperationException($"This library does not have an identifier and cannot be processed.");
            var libraryBuilder = new LibraryBuilder(libraryIdentifier, SystemLibrary, LocalIdentifierProvider, ModelProvider);
            // Add the default model, System
            if (GetDefaultSystemModel() is { } systemModel)
                libraryBuilder.CurrentScope.TryAdd(systemModel);

            var defVisitor = DefinitionVisitorFactory(libraryBuilder);

            // Parse the definitions, this function will insert the visited definitions into the current scope.
            defVisitor.VisitDefinitions(context.definition());

            // The same is true for statements, although we have a specific visitor for those,
            // to handle the fact that statements can be expressions or contexts and we need
            // to make sure we change the context when we encounter one.
            defVisitor.VisitStatements(context.statement());

            return libraryBuilder;
        }


        internal sealed class DefinitionVisitor(
            // Owning LibraryBuilder
            LibraryBuilder libraryBuilder,
            // Services
            IModelProvider modelProvider,
            ILibraryProvider libraryProvider,
            CoercionProvider coercionProvider,
            MessageProvider messaging,
            InvocationBuilder invocationBuilder,
            Func<LibraryBuilder, ExpressionVisitor> expressionVisitorFactory,
            Func<LibraryBuilder, TypeSpecifierVisitor> typeSpecifierVisitorFactory) : Visitor<IDefinitionElement>
        {
            private InvocationBuilder InvocationBuilder => invocationBuilder;
            private MessageProvider MessagingProvider => messaging;
            private CoercionProvider CoercionProvider => coercionProvider;
            private ILibraryProvider LibraryProvider => libraryProvider;
            private IModelProvider ModelProvider => modelProvider;
            private LibraryBuilder LibraryBuilder => libraryBuilder;
            private ExpressionVisitor ExpressionVisitor => expressionVisitorFactory(libraryBuilder);
            private TypeSpecifierVisitor TypeSpecifierVisitor => typeSpecifierVisitorFactory(libraryBuilder);


            //   : 'include' qualifiedIdentifier ('version' versionSpecifier)? ('called' localIdentifier)?
            public override IDefinitionElement VisitIncludeDefinition([NotNull] cqlParser.IncludeDefinitionContext context)
            {
                var (qualifier, id) = context.qualifiedIdentifier().Parse();
                var libraryName = string.IsNullOrWhiteSpace(qualifier) ? id : $"{qualifier}.{id}";
                var version = context.versionSpecifier()?.STRING().ParseString();
                var localIdentifier = context.localIdentifier()?.identifier().Parse() ?? id;
                var vi = new VersionedIdentifier { id = libraryName, version = version };

                var resolveSuccess = LibraryProvider.TryResolveLibrary(libraryName, version, out var includedLibraryBuilder, out var error);
                if (resolveSuccess && includedLibraryBuilder is not null)
                {
                    return new ReferencedLibrary(localIdentifier, vi, includedLibraryBuilder.SymbolTable)
                        .WithLocator(context.Locator());
                }
                else
                {
                    error ??= MessagingProvider.UnableToResolveLibrary(libraryName, version);
                    var errorInclude = new ReferencedLibrary(localIdentifier, vi, new Scopes.SymbolTable(vi.ToString()!, null));
                    return errorInclude
                        .AddError(error!)
                        .WithLocator(context.Locator());
                }
            }

            // 'using' qualifiedIdentifier ('version' versionSpecifier)? ('called' localIdentifier)?
            public override IDefinitionElement VisitUsingDefinition([NotNull] cqlParser.UsingDefinitionContext context)
            {
                // Although the rule allows for multiple qualifiers, it is not clear what a qualified model name would mean.
                // For now, we take the whole qualified name as the name of the model.
                var (ns, id) = context.qualifiedIdentifier().Parse();
                var modelName = string.IsNullOrWhiteSpace(ns) ? $"{id}" : $"{ns}.{id}";
                var modelVersion = context.versionSpecifier()?.STRING().ParseString();
                var localIdentifier = context.localIdentifier()?.identifier().Parse() ?? modelName;

                var success = ModelProvider.TryGetModelFromName(modelName, out var model, modelVersion);

                if (success)
                    return new UsingDefSymbol(localIdentifier, modelVersion, model!).WithLocator(context.Locator());
                else
                {
                    var emptyModel = new Model.ModelInfo() { name = modelName, version = modelVersion! };
                    var error = $"Model {modelName} version {modelVersion ?? "<unspecified>"} is not available.";
                    var usingDef = new UsingDefSymbol(localIdentifier, modelVersion, emptyModel).AddError(error);
                    return usingDef.WithLocator(context.Locator());
                }
            }

            //accessModifier? 'codesystem' identifier ':' codesystemId('version' versionSpecifier)?
            public override IDefinitionElement VisitCodesystemDefinition([NotNull] cqlParser.CodesystemDefinitionContext context)
            {
                var codeSystemDef = new CodeSystemDef
                {
                    accessLevel = context.accessModifier().Parse(),
                    name = context.identifier().Parse(),
                    id = context.codesystemId().STRING().ParseString(),
                    version = context.versionSpecifier()?.STRING().ParseString(),
                }.WithLocator(context.Locator()).WithResultType(SystemTypes.CodeSystemType);

                return codeSystemDef;
            }

            //  : accessModifier? 'valueset' identifier ':' valuesetId ('version' versionSpecifier)? codesystems?
            public override IDefinitionElement VisitValuesetDefinition([NotNull] cqlParser.ValuesetDefinitionContext context)
            {
                var valueSetDef = new ValueSetDef
                {
                    accessLevel = context.accessModifier().Parse(),
                    name = context.identifier().Parse(),
                    id = context.valuesetId().STRING().ParseString(),
                    version = context.versionSpecifier()?.STRING().ParseString(),
                    codeSystem = context.codesystems()?.codesystemIdentifier().Select(csi =>
                        rejectPrivate(csi.Parse())).ToArray(),
                }.WithLocator(context.Locator()).WithResultType(SystemTypes.ValueSetType);

                return valueSetDef;
            }

            //: accessModifier? 'code' identifier ':' codeId 'from' codesystemIdentifier displayClause?
            public override IDefinitionElement VisitCodeDefinition([NotNull] cqlParser.CodeDefinitionContext context)
            {
                var codeDef = new CodeDef()
                {
                    accessLevel = context.accessModifier().Parse(),
                    name = context.identifier().Parse(),
                    id = context.codeId().STRING().ParseString(),
                    codeSystem = rejectPrivate(context.codesystemIdentifier().Parse()),
                    display = context.displayClause()?.STRING()?.ParseString(),
                }.WithLocator(context.Locator()).WithResultType(SystemTypes.CodeType);

                return codeDef;
            }

            //: accessModifier? 'concept' identifier ':' '{' codeIdentifier(',' codeIdentifier)* '}' displayClause?
            public override IDefinitionElement VisitConceptDefinition([NotNull] cqlParser.ConceptDefinitionContext context)
            {
                var conceptDef = new ConceptDef
                {
                    accessLevel = context.accessModifier().Parse(),
                    name = context.identifier().Parse(),
                    code = context.codeIdentifier().Select(ci => rejectPrivate(ci.Parse())).ToArray(),
                    display = context.displayClause()?.STRING().ParseString(),
                }.WithLocator(context.Locator()).WithResultType(SystemTypes.ConceptType);

                return conceptDef;
            }

            // A code system or code that another library declares private cannot be referenced from this library. A
            // reference that names no library, or that does not resolve, is left as it is.
            private CodeSystemRef? rejectPrivate(CodeSystemRef? reference) =>
                reference is not null && isPrivate<CodeSystemDef>(reference.libraryName, reference.name)
                    ? reference.AddError(privateError(reference.libraryName!, reference.name))
                    : reference;

            private CodeRef rejectPrivate(CodeRef reference) =>
                isPrivate<CodeDef>(reference.libraryName, reference.name)
                    ? reference.AddError(privateError(reference.libraryName!, reference.name))
                    : reference;

            private string privateError(string libraryAlias, string name) =>
                MessagingProvider.IdentifierIsPrivate(name, LibraryBuilder.CurrentScope.GetLibraryName(libraryAlias));

            private bool isPrivate<TDefinition>(string? libraryName, string name) where TDefinition : IDefinitionElement =>
                libraryName is not null
                && LibraryBuilder.CurrentScope.TryResolveSymbol(libraryName, name, out var definition)
                && definition is TDefinition
                && definition.Access == AccessModifier.Private;

            //: accessModifier? 'parameter' identifier (typeSpecifier)? ('default' expression)?
            //    public override ParameterDef VisitParameterDefinition([NotNull] cqlParser.ParameterDefinitionContext context)
            public override IDefinitionElement VisitParameterDefinition([NotNull] cqlParser.ParameterDefinitionContext context)
            {
                var paramDef = new ParameterDef
                {
                    accessLevel = context.accessModifier().Parse(),
                    name = context.identifier().Parse(),
                }.WithLocator(context.Locator());

                var defaultExpr = context.expression() is { } expr ? ExpressionVisitor.Visit(expr) : null;
                var typeSpec = context.typeSpecifier() is { } ts ? TypeSpecifierVisitor.Visit(ts) : null;

                var coercedDefault = (typeSpec, defaultExpr) switch
                {
                    ({ } t, null) => new Null().WithResultType(t),
                    (null, { } def) => def,
                    ({ } t, { } def) => coerceDefault(t, def),
                    (null, null) => null,
                };

                if (coercedDefault is null)
                {
                    paramDef.AddError("Parameter must have either a type or a default value.");
                    paramDef.parameterTypeSpecifier = SystemTypes.AnyType;
                }
                else
                {
                    if (coercedDefault is not Null) paramDef.@default = coercedDefault;
                    paramDef.parameterTypeSpecifier = coercedDefault.resultTypeSpecifier;
                }

                paramDef.parameterType = paramDef.parameterTypeSpecifier.TryToQualifiedName();
                ConversionSignatures.Fill(paramDef, LibraryBuilder.SymbolTable, CoercionProvider, MessagingProvider);
                SubtypeArguments.RemoveCasts(paramDef, LibraryBuilder.SymbolTable, CoercionProvider, ModelProvider);
                return paramDef.WithResultType(paramDef.parameterTypeSpecifier);

                Expression coerceDefault(TypeSpecifier type, Expression defaultExpr)
                {
                    var result = CoercionProvider.Coerce(defaultExpr, type);

                    if (result.Success)
                        return result.Result;
                    else
                        return defaultExpr.AddError(MessagingProvider.TypeFoundIsNotExpected(defaultExpr.resultTypeSpecifier, type));
                }
            }

            // 'define' accessModifier? identifier ':' expression
            public override IDefinitionElement VisitExpressionDefinition([NotNull] cqlParser.ExpressionDefinitionContext context)
            {
                var name = context.identifier().Parse();
                var expression = ExpressionVisitor.Visit(context.expression());
                if (expression is null)
                {
                    var msg = $"Expression type {context.expression().GetType()} is not implemented.";
                    var errorDef = new ExpressionDef()
                    {
                        accessLevel = context.accessModifier().Parse(),
                        name = name,
                        expression = new Null().WithResultType(SystemTypes.AnyType)
                    };
                    return errorDef
                        .AddError(msg)
                        .WithLocator(context.Locator())
                        .WithResultType(SystemTypes.AnyType);
                }
                else
                {
                    var def = new ExpressionDef
                    {
                        accessLevel = context.accessModifier().Parse(),
                        name = name,
                        expression = expression,
                    };
                    return def
                        .WithLocator(context.Locator())
                        .WithResultType(expression.resultTypeSpecifier);
                }
            }

            public override IDefinitionElement VisitOperandDefinition([NotNull] cqlParser.OperandDefinitionContext context)
            {
                var identifier = context.referentialIdentifier().Parse();
                var type = TypeSpecifierVisitor.Visit(context.typeSpecifier());

                var od = new OperandDef() { name = identifier, operandTypeSpecifier = type };
                return od.WithLocator(context.Locator()).WithResultType(type);
            }

            public void VisitDefinitions(cqlParser.DefinitionContext[] context)
            {
                var definitions = new List<IDefinitionElement>();
                foreach (var definitionContext in context)
                {
                    var definition = Visit(definitionContext);
                    add(definition);
                    definitions.Add(definition);
                }

                // A terminology definition may name one declared after it, so its references are resolved once all
                // definitions are in scope.
                foreach (var definition in definitions)
                {
                    switch (definition)
                    {
                        case ValueSetDef valueSet:
                            foreach (var codeSystem in valueSet.codeSystem ?? [])
                                rejectUnresolved<CodeSystemDef>(codeSystem, codeSystem.libraryName, codeSystem.name);
                            break;
                        case CodeDef { codeSystem: { } codeSystem }:
                            rejectUnresolved<CodeSystemDef>(codeSystem, codeSystem.libraryName, codeSystem.name);
                            break;
                        case ConceptDef concept:
                            foreach (var code in concept.code ?? [])
                                rejectUnresolved<CodeDef>(code, code.libraryName, code.name);
                            break;
                    }
                }
            }

            // A reference to a code system or code that names no definition of that kind is an error. An include that
            // could not be resolved has its own error, so a reference into it gets none.
            private void rejectUnresolved<TDefinition>(Element reference, string? libraryName, string name) where TDefinition : IDefinitionElement
            {
                var scope = LibraryBuilder.CurrentScope;
                if (scope.TryResolveSymbol(libraryName, name, out var definition) && definition is TDefinition)
                    return;
                if (libraryName is null)
                    reference.AddError(MessagingProvider.CouldNotResolveInCurrent(name));
                else if (!scope.TryResolveSymbol(libraryName, out var library) || library is not ReferencedLibrary referencedLibrary)
                    reference.AddError(MessagingProvider.CouldNotResolveInLibrary(name, libraryName));
                else if (!referencedLibrary.HasOwnError())
                    reference.AddError(MessagingProvider.CouldNotResolveInLibrary(name, referencedLibrary.path));
            }

            // statement : expressionDefinition   | contextDefinition | functionDefinition ;
            public void VisitStatements(cqlParser.StatementContext[] context)
            {
                ContextDef? activeContext = null;
                List<string> definedContexts = new();

                var table = LibraryBuilder.SymbolTable;

                // The functions defined so far, as their names and operand types are written.
                var writtenSignatures = new HashSet<string>();

                // Go over the statements in order, since they can be interleaved
                // with context statements, which become active immediately.
                foreach (var statementContext in context)
                {
#if DEBUG
                    var statementText = statementContext.GetText();
#endif
                    // A statement is built lazily, after the loop has moved on: it takes the context in force here.
                    var statementContextName = activeContext?.name ?? UnfilteredContext;
                    if (statementContext.expressionDefinition() is { } edCtx)
                    {
                        var access = edCtx.accessModifier().Parse();
                        var name = edCtx.identifier().Parse();
                        if (name is null)
                            throw new InvalidOperationException($"Expression definition name could not be parsed.");
                        DeferredExpressionDef dd = null!;
                        dd = new DeferredExpressionDef(name, access,
                            () => LibraryBuilder.Cycles.Build(dd, null, () =>
                            {
                                var ed = (ExpressionDef)Visit(edCtx);
                                ed.context = statementContextName;
                                ConversionSignatures.Fill(ed, LibraryBuilder.SymbolTable, CoercionProvider, MessagingProvider);
                                SubtypeArguments.RemoveCasts(ed, LibraryBuilder.SymbolTable, CoercionProvider, ModelProvider);
                                return LibraryBuilder.ClaimErrors(ed);
                            }));
                        if (!table.TryAdd(dd))
                            LibraryBuilder.AddError(MessagingProvider.IdentifierAlreadyInUse(dd.Name), ErrorType.semantic, edCtx.Locator());
                    }
                    else if (statementContext.functionDefinition() is { } fdCtx)
                    {
                        var access = fdCtx.accessModifier().Parse();
                        var fluent = fdCtx.fluentModifier() is not null;
                        var name = fdCtx.identifierOrFunctionIdentifier().Parse();
                        var signature = fdCtx.operandDefinition()
                            .Select(Visit)
                            .Cast<OperandDef>()
                            .Select(LibraryBuilder.ClaimErrors)
                            .ToArray();
                        DeferredFunctionDef dd = null!;
                        dd = new DeferredFunctionDef(access, fluent, name, signature,
                            () =>
                            {
                                var returnType = fdCtx.typeSpecifier() is { } ts ? TypeSpecifierVisitor.Visit(ts) : null;
                                return LibraryBuilder.Cycles.Build(dd, returnType, () =>
                                {
                                    var fd = createFunctionDef(access, fluent, name, signature, returnType, fdCtx);
                                    fd.context = statementContextName;
                                    ConversionSignatures.Fill(fd, LibraryBuilder.SymbolTable, CoercionProvider, MessagingProvider);
                                    SubtypeArguments.RemoveCasts(fd, LibraryBuilder.SymbolTable, CoercionProvider, ModelProvider);
                                    return LibraryBuilder.ClaimErrors(fd);
                                });
                            });
                        var writtenSignature = $"{name}({string.Join(",", fdCtx.operandDefinition().Select(op => op.typeSpecifier().GetText()))})";
                        var isWrittenTheSame = !writtenSignatures.Add(writtenSignature);
                        var added = table.TryAdd(dd);
                        if (!added)
                        {
                            // The name is taken either by a function with the same operand types or by a non-function.
                            var isFunction = table.TryResolveSymbol(dd.Name, out var existing) && existing is IFunctionElement;
                            var operandErrors = signature.SelectMany(op => op.GetErrors()).ToArray();

                            // The function is left out, so the errors of its operands are reported here, as the
                            // definition carrying them is not in the library.
                            foreach (var error in operandErrors)
                                LibraryBuilder.AddError(error);

                            // An operand type that could not be resolved falls back to Any, so a clash of a function with
                            // such an operand says nothing about a redefinition, unless its operand types are written
                            // the same as those of a function defined before it.
                            var clashesOnlyThroughUnresolvedTypes = isFunction
                                && operandErrors.Any(e => e.errorSeverity == ErrorSeverity.error)
                                && !isWrittenTheSame;
                            if (!clashesOnlyThroughUnresolvedTypes)
                            {
                                var message = isFunction
                                    ? MessagingProvider.FunctionRedefined(dd.Name)
                                    : MessagingProvider.IdentifierAlreadyInUse(dd.Name);
                                LibraryBuilder.AddError(message, ErrorType.semantic, fdCtx.Locator());
                            }
                        }
                        else if (overloadWrittenTheSame(dd) is { } elmOperandTypes)
                        {
                            // The ELM writes each type as the type it maps to, so two overloads on different profiles of
                            // the same base type get the same signature in ELM, and a call to either names both.
                            var message = MessagingProvider.FunctionDiffersOnlyByProfile(
                                dd.Name,
                                signature.Select(op => op.GetTypeSpecifier()),
                                elmOperandTypes);
                            LibraryBuilder.AddError(message, ErrorType.semantic, fdCtx.Locator());
                        }

                        if (added)
                            reportHiding(dd, fdCtx.Locator());
                    }
                    else if (statementContext.contextDefinition() is { } cdCtx)
                    {
                        // If we encounter a context statement, it will be applied to all
                        // subsequent expressions we encounter
                        var cd = (ContextDef)Visit(cdCtx);
                        activeContext = cd;
                        // Make sure we create just one ContextDef per model type.
                        if (!definedContexts.Contains(cd.name))
                        {
                            add(cd);

                            if (cd.resultTypeSpecifier is not null && !cd.IsUnfiltered)
                            {
                                // Build an expression named after the context, which will
                                // do a retrieve for all data of that type.
                                ExpressionDef exprDef = buildContextExpression(statementContext, cd);
                                add(exprDef);
                            }

                            definedContexts.Add(cd.name);
                        }
                    }
                    else
                        throw new InvalidOperationException(
                            "Encountered unknown statement type in statement rule.");
                }

                // A call resolves to the library's own functions before the System ones, so a function that shares a call
                // with a System operator of its name hides that operator in function syntax: a function that is not fluent
                // takes the call, and a fluent one takes it to report that it needs method syntax. A fluent function that
                // shares a call with the FHIRPath method of its name hides that method in method syntax, the only syntax
                // that reaches the method. A FHIRPath method this translator does not implement yet has no signature to
                // compare, so there the name alone hides it. Every overload that hides is reported, so that what the
                // warnings say does not depend on the order of the definitions.
                void reportHiding(DeferredFunctionDef function, string locator)
                {
                    var operandTypes = function.Operands.Select(operand => operand.GetTypeSpecifier()).ToArray();
                    table.TryResolveSystemFunction(function.Name, out var system);
                    // descendants, which the System library defines as a fluent function, is a method and no operator.
                    var systemMethod = system is IHasSignature { Fluent: true } ? system : SystemLibrary.FhirPathMethod(function.Name);
                    if (system is not null && system != systemMethod && sharedCallOverload(function, system) is { } overload)
                    {
                        // The optional operands of the System operator that the function has no operand for are not part of
                        // the call they share.
                        var systemOperandTypes = overload.Operands.Take(operandTypes.Length).Select(operand => operand.GetTypeSpecifier());
                        report(function.Fluent
                            ? MessagingProvider.FluentFunctionHidesSystemOperator(function.Name, operandTypes, systemOperandTypes)
                            : MessagingProvider.FunctionHidesSystemOperator(function.Name, operandTypes, systemOperandTypes));
                    }
                    else if (function.Fluent && SystemLibrary.FhirPathMethodNames.Contains(function.Name)
                             && (systemMethod is null || sharedCallOverload(function, systemMethod) is not null))
                        report(MessagingProvider.FunctionHidesFhirPathMethod(function.Name, operandTypes));

                    void report(string message) =>
                        LibraryBuilder.AddError(message, ErrorType.semantic, locator, ErrorSeverity.warning);
                }

                // The overload of system that shares a call with function, if any: a call with as many arguments as the
                // function has operands that both take, with the overload's operand types and taken by the function, or with
                // the function's operand types and taken by the overload. A generic operand type is no type a call can have,
                // so a generic overload is only matched against a call with the function's operand types.
                IHasSignature? sharedCallOverload(IHasSignature function, IFunctionElement system)
                {
                    var functionTypes = function.Operands.Select(operand => operand.GetTypeSpecifier()).ToArray();
                    if (functionTypes.Any(type => type is null))
                        return null;

                    var overloads = system.Overloads();

                    // The set operators take any two lists or any two intervals, casting lists of different element types to
                    // a list of their choice, which their signatures do not show.
                    if (system == SystemLibrary.Union || system == SystemLibrary.Intersect || system == SystemLibrary.Except)
                        return overloads.FirstOrDefault(overload => overload.Operands.Select(operand => operand.GetTypeSpecifier()).ToArray() switch
                        {
                            [ListTypeSpecifier, ListTypeSpecifier] => functionTypes is [ListTypeSpecifier, ListTypeSpecifier]
                                || InvocationBuilder.MatchSignature(function, callWith([SystemTypes.AnyType.ToListType(), SystemTypes.AnyType.ToListType()])).Compatible,
                            [IntervalTypeSpecifier, IntervalTypeSpecifier] => functionTypes is [IntervalTypeSpecifier, IntervalTypeSpecifier]
                                || InvocationBuilder.MatchSignature(function, callWith([SystemTypes.AnyType.ToIntervalType(), SystemTypes.AnyType.ToIntervalType()])).Compatible,
                            _ => false,
                        });

                    return overloads.FirstOrDefault(overload =>
                    {
                        // An overload with optional operands, such as a precision, takes a call without them.
                        var required = overload is SystemFunction { RequiredParameterCount: { } count } ? count : overload.Operands.Count();
                        var systemTypes = overload.Operands.Select(operand => operand.GetTypeSpecifier()).ToArray();
                        if (functionTypes.Length < required || functionTypes.Length > systemTypes.Length)
                            return false;
                        systemTypes = systemTypes[..functionTypes.Length];
                        if (systemTypes.Any(type => type is null))
                            return false;
                        return InvocationBuilder.MatchSignature(overload, callWith(functionTypes!)).Compatible
                            || (!systemTypes.Any(isGeneric) && InvocationBuilder.MatchSignature(function, callWith(systemTypes!)).Compatible);
                    });

                    static bool isGeneric(TypeSpecifier? type) => type switch
                    {
                        ParameterTypeSpecifier => true,
                        ListTypeSpecifier list => isGeneric(list.elementType),
                        IntervalTypeSpecifier interval => isGeneric(interval.pointType),
                        _ => false,
                    };

                    // Arguments of the given types and nothing else, standing for a call.
                    static Expression[] callWith(TypeSpecifier[] types) =>
                        types.Select(type => (Expression)new AliasRef { name = "$argument" }.WithResultType(type)).ToArray();
                }

                // The operand types of function as the ELM writes them, when an overload defined before it is written
                // with the same operand types; null otherwise.
                TypeSpecifier?[]? overloadWrittenTheSame(DeferredFunctionDef function)
                {
                    if (!table.TryResolveSymbol(function.Name, out var symbol) || symbol is not OverloadedFunctionDef overloads
                        || !LibraryBuilder.TargetTypes.MapsAny(table.OfType<UsingDef>()))
                        return null;

                    var written = writtenOperandTypes(function);
                    return overloads.Functions
                        .Any(overload => !ReferenceEquals(overload, function) && writtenOperandTypes(overload).SequenceEqual(written))
                        ? written
                        : null;
                }

                TypeSpecifier?[] writtenOperandTypes(IHasSignature function) =>
                    function.Operands
                        .Select(operand => operand.GetTypeSpecifier() is { } type ? LibraryBuilder.TargetTypes.MapCopy(type) : null)
                        .ToArray();

                FunctionDef createFunctionDef(AccessModifier access, bool fluent, string name, OperandDef[] signature,
                    TypeSpecifier? returnType, cqlParser.FunctionDefinitionContext context)
                {

                    var functionDef = new FunctionDef
                    {
                        accessLevel = access,
                        name = name,
                        fluent = fluent,
                        fluentSpecified = fluent,
                        operand = signature,
                    }.WithLocator(context.Locator());

                    var functionBody = context.functionBody();
                    if (functionBody is not null)
                    {
                        var scopeName = $"{name}({signature.Select(op => op.resultTypeSpecifier.ToString())})";
                        // Enter a new scope for the function body, so that the operands are visible
                        using (var scope = LibraryBuilder.EnterStatementScope(scopeName))
                        {
                            foreach (var operand in signature)
                                scope.TryAdd(operand);

                            // Visit the function body, which will add the expression to the functionDef
                            functionDef.expression = ExpressionVisitor.Visit(functionBody.expression());
                        }

                        // If the function has a return type, make sure the expression is of that type.
                        var expressionType = functionDef.expression.resultTypeSpecifier;
                        if (returnType is not null)
                        {
                            var result = CoercionProvider.Coerce(functionDef.expression, returnType);
                            if (!result.Success)
                                functionDef.AddError($"Function {functionDef.name} has declared return type {returnType} but " +
                                    $"the function body returns incompatible type {expressionType}.");

                            functionDef.WithResultType(returnType);
                        }
                        else
                            functionDef.WithResultType(expressionType);
                    }
                    else
                    {
                        functionDef.external = true;
                        functionDef.externalSpecified = true;
                        if (returnType is null)
                        {
                            functionDef.AddError("External functions must specify a return type.");
                            functionDef.WithResultType(SystemTypes.AnyType);   //TODO: might want to introduce some kind of error type.
                        }
                        else
                            functionDef.WithResultType(returnType);
                    }
                    if (functionDef.resultTypeSpecifier is null)
                    {
                        throw new InvalidOperationException($"Result type specifier of function is null");
                    }
                    return functionDef;
                }
            }

            private void add(IDefinitionElement s)
            {
                if (s is Element element)
                    LibraryBuilder.ClaimErrors(element);
                if (!LibraryBuilder.CurrentScope.TryAdd(s))
                    LibraryBuilder.AddError($"Duplicate identifier {s.Name} in scope.", ErrorType.semantic, (s as Element)?.locator);
            }

            private ExpressionDef buildContextExpression(cqlParser.StatementContext statementContext, ContextDef cd)
            {
                var resultType = cd.resultTypeSpecifier as NamedTypeSpecifier ??
                    throw new InvalidOperationException($"ContextDef {cd.name} has a resultType that is not a named type specifier.");

                var retrieve = new Retrieve
                {
                    dataType = resultType.name,
                    templateId = ModelProvider.GetTemplateId(resultType),
                }.WithLocator(statementContext.Locator()).WithResultType(resultType.ToListType());

                var singleton = InvocationBuilder.Invoke(SystemLibrary.SingletonFrom, retrieve);
                var exprDef = new ExpressionDef
                {
                    // The expression is named after the context, which can name another class than its own name.
                    name = cd.name[(cd.name.LastIndexOf('.') + 1)..],
                    expression = singleton,
                    context = cd.name,
                }.WithLocator(statementContext.Locator()).WithResultType(singleton.resultTypeSpecifier);

                return exprDef;
            }

            //    : 'context' (modelIdentifier '.')? identifier
            public override IDefinitionElement VisitContextDefinition(cqlParser.ContextDefinitionContext context)
            {
                var identifier = context.identifier().Parse()!;
                var modelIdentifier = context.modelIdentifier()?.identifier().Parse();

                var cd = new ContextDef
                {
                    name = modelIdentifier is null ? identifier : $"{modelIdentifier}.{identifier}"
                }.WithLocator(context.Locator());


                if (!cd.IsUnfiltered)
                {
                    string? error = null;
                    TypeSpecifier? resultType = null;
                    if (modelIdentifier is not null) // two terms
                    {
                        if (LibraryBuilder.SymbolTable.TryResolveSymbol(modelIdentifier, out var symbol))
                        {
                            if (symbol is UsingDefSymbol ud)
                            {
                                var type = contextType(ud, identifier) ?? TypeSpecifierVisitor.GetModelType(ud, identifier);
                                if (type is not null)
                                    resultType = type.ToNamedType();
                                else
                                {
                                    // library UsingTeest version '1.0.0'
                                    // using FHIR
                                    // context FHIR.doesnotexist
                                    error = MessagingProvider.CouldNotResolveContextName(identifier, modelIdentifier);
                                }
                            }
                            else
                            {
                                // library UsingTeest version '1.0.0'
                                // define derp: false
                                // context derp.herp
                                error = MessagingProvider.CouldNotResolveModel(modelIdentifier);
                            }

                        }
                        else
                        {
                            // library UsingTeest version '1.0.0'
                            // context doesnot.exist
                            error = MessagingProvider.CouldNotResolveModel(modelIdentifier);
                        }
                    }
                    else
                    {
                        var usings = LibraryBuilder.SymbolTable.OfType<UsingDefSymbol>();
                        var contextTypes = usings.Select(ud => contextType(ud, identifier)).OfType<ModelType>().ToList();
                        if (contextTypes is [var declaredContextType])
                            resultType = declaredContextType.ToNamedType();
                        // A context name is not a type name: the warning for a type name more than one used model
                        // declares does not apply to it.
                        else if (TypeSpecifierVisitor.TryGetMatchingTypes(usings, identifier, out var modelType, out _, out _))
                            resultType = modelType.ToNamedType();
                        else
                        {
                            var models = usings
                                .Select(ud => ud.localIdentifier)
                                .Where(li => li != "System")
                                .ToArray();
                            error = MessagingProvider.CouldNotResolveContextName(identifier, models);
                        }
                    }
                    cd = cd.WithResultType(resultType);
                    if (error is not null) cd.AddError(error);
                }

                return cd;

                // The class a model declares for the context of this name in its contextInfo, such as PatientProfile for
                // the Patient context of US Core.
                ModelType? contextType(UsingDefSymbol usingDef, string name) =>
                    usingDef.Model.FindContextInfo(name)?.contextType is { name: { } typeName }
                        ? TypeSpecifierVisitor.GetModelType(usingDef, typeName)
                        : null;
            }
        }
    }
}
