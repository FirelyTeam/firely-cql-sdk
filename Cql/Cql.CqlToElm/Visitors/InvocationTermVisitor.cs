/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Grammar;
using Hl7.Cql.Elm;
using Hl7.Cql.Model;

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal partial class ExpressionVisitor
    {
        // (qualifierExpression '.')* referentialIdentifier
        // Used where the grammar takes an identifier rather than an expression: a query source, the
        // terminology of a retrieve and the context of a retrieve. It resolves like the same identifier
        // in an expression, so a first qualifier that names an included library selects a definition
        // of that library.
        public override Expression VisitQualifiedIdentifierExpression([NotNull] cqlParser.QualifiedIdentifierExpressionContext context)
        {
            var qualifiers = context.qualifierExpression();
            if (qualifiers.Length > 0)
            {
                var term = qualifiers[0].referentialIdentifier().Parse();
                if (!LibraryBuilder.CurrentScope.TryResolveSymbol(term, out _))
                    return new IdentifierRef
                    {
                        name = term,
                    }.AddError(MessagingProvider.CouldNotResolveInCurrent(term))
                     .WithLocator(qualifiers[0].Locator());

                var expression = LibraryBuilder.CurrentScope.Ref(MessagingProvider, null, term);
                if (expression is UsingRef ur)
                    return SymbolScopeExtensions.MakeErrorReference(null, ur.UsingDef.localIdentifier,
                        MessagingProvider.UnexpectedTypeReference()).WithLocator(context.Locator());

                var members = qualifiers
                    .Skip(1)
                    .Select(qualifier => qualifier.referentialIdentifier())
                    .Append(context.referentialIdentifier());
                foreach (var member in members)
                    expression = accessMember(expression, member.Parse());
                return expression;
            }
            else
            {
                var term = context.referentialIdentifier().Parse();
                if (LibraryBuilder.CurrentScope.TryResolveSymbol(term, out _))
                    return rejectLibraryReference(LibraryBuilder.CurrentScope.Ref(MessagingProvider, null, term), context.Locator());
                else return new IdentifierRef
                {
                    name = term,
                }.AddError(MessagingProvider.CouldNotResolveInCurrent(term))
                 .WithLocator(context.Locator());
            }
        }

        public override Expression VisitTermExpression([NotNull] cqlParser.TermExpressionContext context) =>
            rejectLibraryReference(base.VisitTermExpression(context), context.Locator());

        public override Expression VisitTermExpressionTerm([NotNull] cqlParser.TermExpressionTermContext context) =>
            rejectLibraryReference(base.VisitTermExpressionTerm(context), context.Locator());

        // The left side of a '.' is the one place a model or an included library may stand: it qualifies a member.
        private Expression visitQualifier(cqlParser.ExpressionTermContext context) =>
            context is cqlParser.TermExpressionTermContext term
                ? base.VisitTermExpressionTerm(term)
                : Visit(context);

        // A model or an included library is not a value: it can only qualify the name of one of its members.
        private Expression rejectLibraryReference(Expression term, string locator)
        {
            if (term is UsingRef ur)
                return SymbolScopeExtensions.MakeErrorReference(null, ur.UsingDef.localIdentifier,
                    MessagingProvider.UnexpectedLibraryReference()).WithLocator(locator);
            else if (term is IncludeRef ir)
                return SymbolScopeExtensions.MakeErrorReference(null, ir.IncludeDef.localIdentifier,
                    MessagingProvider.ExpressionCannotBeLibraryRef(ir.IncludeDef.localIdentifier)).WithLocator(locator);
            else return term;
        }

        // A member of an included library is one of its definitions; a member of any other value is one of its properties.
        private Expression accessMember(Expression source, string memberName) =>
            source is IncludeRef ir
                ? LibraryBuilder.CurrentScope.Ref(MessagingProvider, ir.IncludeDef.localIdentifier, memberName)
                : navigateIntoType(source, memberName);

        public override Expression VisitInstanceSelector([NotNull] cqlParser.InstanceSelectorContext context)
        {
            var type = TypeSpecifierVisitor.Visit(context.namedTypeSpecifier());
            if (type is Elm.NamedTypeSpecifier namedType)
            {
                var modelType = ModelProvider.FindTypeInfoByNamedType(namedType);
                if (modelType != null)
                {
                    if (modelType.Type is ClassInfo @class)
                    {
                        var instanceElementContexts = context.instanceElementSelector();
                        var instanceElements = new InstanceElement[instanceElementContexts.Length];
                        for (int i = 0; i < instanceElementContexts.Length; i++)
                        {
                            var elementName = instanceElementContexts[i].referentialIdentifier().Parse();
                            if (!ModelProvider.TryGetElement(@class, elementName, out var classElement) || classElement is null)
                            {
                                return new Instance()
                                    .AddError($"Member {elementName} not found for type {namedType.name.Name}.")
                                    .WithLocator(context.Locator())
                                    .WithResultType(type);
                            }
                            else
                            {
                                Elm.TypeSpecifier elementType;
                                if (classElement.typeSpecifier is not null)
                                    elementType = classElement.typeSpecifier.ToElm(ModelProvider);
                                else if (classElement.type is not null)
                                {
                                    if (ModelProvider.TryGetTypeSpecifierForQualifiedName(classElement.type, out var ent))
                                        elementType = ent!;
                                    else
                                        return new Instance()
                                            .AddError($"The named type '{classElement.type}' for element {elementName} could not be resolved to any model type.")
                                            .WithLocator(context.Locator())
                                            .WithResultType(type);
                                }
                                else if (classElement.elementTypeSpecifier is Model.ListTypeSpecifier { elementTypeSpecifier: not null } nestedListTypeSpecifier)
                                {
                                    // The model declares the list's element type as a nested type specifier rather than by name.
                                    elementType = nestedListTypeSpecifier.ToElm(ModelProvider);
                                }
                                else if (classElement.elementTypeSpecifier is Model.ListTypeSpecifier { } listTypeSpecifier)
                                {
                                    // A list that declares its element type neither by name nor nested has no element type to resolve.
                                    if (listTypeSpecifier.elementType is null)
                                        return new Instance()
                                            .AddError($"Element {elementName} does not have any declared type.")
                                            .WithLocator(context.Locator())
                                            .WithResultType(type);
                                    else if (ModelProvider.TryGetTypeSpecifierForQualifiedName(listTypeSpecifier.elementType, out var elt))
                                        elementType = elt.ToListType();
                                    else
                                        return new Instance()
                                            .AddError($"The named type '{listTypeSpecifier.elementType}' for element {elementName} could not be resolved to any model type.")
                                            .WithLocator(context.Locator())
                                            .WithResultType(type);
                                }
                                else if (classElement.elementTypeSpecifier is Model.ChoiceTypeSpecifier { } choiceTypeSpecifier)
                                {
                                    var ct = choiceTypeSpecifier.choice.Select(c => c.ToElm(ModelProvider)).ToArray();
                                    elementType = new Elm.ChoiceTypeSpecifier { choice = ct };
                                }
                                else if (classElement.elementType is not null)
                                {
                                    if (ModelProvider.TryGetTypeSpecifierForQualifiedName(classElement.elementType, out var ent))
                                        elementType = ent!;
                                    else
                                        return new Instance()
                                            .AddError($"The named type '{classElement.elementType}' for element {elementName} could not be resolved to any model type.")
                                            .WithLocator(context.Locator())
                                            .WithResultType(type);
                                }
                                else
                                {
                                    return new Instance()
                                        .AddError($"Element {elementName} does not have any declared type.")
                                        .WithLocator(context.Locator())
                                        .WithResultType(type);
                                }
                                var elementExpression = Visit(instanceElementContexts[i]);
                                var conversionResult = CoercionProvider.Coerce(elementExpression, elementType);
                                if (conversionResult.Success)
                                {
                                    var instanceElement = new InstanceElement()
                                    {
                                        name = elementName,
                                        value = conversionResult.Result,
                                    };
                                    instanceElements[i] = instanceElement;
                                }
                                else
                                {
                                    // CoercionResult only carries a cost, so the diagnostic is composed here.
                                    return new Instance()
                                        .AddError($"The value for element {elementName} of type '{elementExpression.resultTypeSpecifier}' cannot be converted to the declared type '{elementType}'.")
                                        .WithLocator(context.Locator())
                                        .WithResultType(type);
                                }
                            }
                        }
                        var instance = new Instance
                        {
                            element = instanceElements,
                            classType = namedType.name,
                        };
                        return instance
                            .WithId()
                            .WithLocator(context.Locator())
                            .WithResultType(namedType);
                    }
                    else return new Instance()
                        .AddError($"The named type '{namedType.name.Name}' is not a class type.")
                        .WithLocator(context.Locator())
                        .WithResultType(type);
                }
                else return new Instance()
                    .AddError($"The named type '{namedType.name.Name}' could not be resolved to any model type.")
                    .WithLocator(context.Locator())
                    .WithResultType(type);
            }
            else return new Instance()
                .AddError("A named type is required in this context.")
                .WithLocator(context.Locator())
                .WithResultType(type);
        }

        // expressionTerm '.' qualifiedInvocation
        public override Expression VisitInvocationExpressionTerm([NotNull] cqlParser.InvocationExpressionTermContext context)
        {
            if (context.expressionTerm()?.GetText() == "\"EOB\"")
            {

            }
            var left = visitQualifier(context.expressionTerm());
            if (left is UsingRef ur)
                return SymbolScopeExtensions.MakeErrorReference(null, ur.UsingDef.localIdentifier,
                    MessagingProvider.UnexpectedTypeReference()).WithLocator(context.Locator());

            var invocation = context.GetChild(2) switch
            {
                cqlParser.QualifiedMemberInvocationContext memberCtx => memberInvocation(memberCtx),
                cqlParser.QualifiedFunctionInvocationContext functionCtx => functionInvocation(functionCtx.qualifiedFunction()),
                _ => throw new InvalidOperationException($"Unexpected token following '.' in rule expressionTerm")
            };
            return invocation;

            Expression memberInvocation(cqlParser.QualifiedMemberInvocationContext memberCtx) =>
                accessMember(left, memberCtx.referentialIdentifier().Parse())
                    .WithLocator(context.Locator());
            Expression functionInvocation(cqlParser.QualifiedFunctionContext functionCtx)
            {
                var locator = functionCtx.Locator();
                var functionName = functionCtx.identifierOrFunctionIdentifier().Parse();
                var @params = functionCtx.paramList()?.expression().Select(Visit)?.ToArray() ?? Array.Empty<Expression>();
                var invocation = left switch
                {
                    IncludeRef ir => createFunctionInvocation(ir.IncludeDef.localIdentifier, functionName, @params, fluent: false, locator),
                    { } => createFunctionInvocation(null, functionName, new[] { left }.Concat(@params).ToArray(), fluent: true, locator),
                    _ => throw new InvalidOperationException($"Left side of invocation expression term is null.")
                };
                return invocation;
            }
        }

        private Expression navigateIntoType(Expression source, string memberName)
        {
            return source.resultTypeSpecifier switch
            {
                Elm.NamedTypeSpecifier nts => navigateIntoNamedType(source, nts, memberName),
                Elm.TupleTypeSpecifier tts => navigateIntoTuple(source, tts, memberName),
                Elm.IntervalTypeSpecifier ivs => navigateIntoInterval(source, ivs, memberName),
                Elm.ListTypeSpecifier lts => navigateIntoList(source, lts, memberName),
                Elm.ChoiceTypeSpecifier cts => navigateIntoChoice(source, cts, memberName),
                _ => makeProp(source, memberName).AddError($"Type {source.resultTypeSpecifier} has no members.")
            };
        }

        // https://cql.hl7.org/03-developersguide.html#choice-types
        // Any element of any alternative of a choice can be accessed. The alternatives that do not
        // have the element are dropped; when the remaining ones disagree on the element's type, the
        // result is a choice of those types.
        private Property navigateIntoChoice(Expression source, Elm.ChoiceTypeSpecifier cts, string memberName)
        {
            // A nested choice is flattened first, so that every alternative is judged on its own.
            var alternatives = ElmFactory.FlattenChoice(cts).ToArray();
            var prop = makeProp(source, memberName);

            // Only a Property result can be merged into one: navigating into a list alternative
            // builds a query over its elements instead, which a single property access on the
            // choice cannot express.
            var listAlternative = alternatives.OfType<Elm.ListTypeSpecifier>().FirstOrDefault(hasMember);
            if (listAlternative is not null)
                return prop.AddError($"Member '{memberName}' of type {cts} is on its list alternative {listAlternative}, " +
                    $"which member access on a choice cannot navigate into. Cast the value to {listAlternative} with 'as' first.");

            var memberTypes = alternatives
                .Where(alternative => alternative is not Elm.ListTypeSpecifier)
                .Select(probe)
                .Where(member => member.GetErrors().Length == 0)
                .SelectMany(member => ElmFactory.FlattenChoice(member.resultTypeSpecifier))
                .Distinct()
                .ToArray();

            return memberTypes switch
            {
                [] => prop.AddError($"Type {cts} has no members."),
                [var single] => prop.WithResultType(single),
                _ => prop.WithResultType(new Elm.ChoiceTypeSpecifier(memberTypes)),
            };

            // Navigates into an alternative on a stand-in reference, so that the "member not found"
            // errors of the alternatives that lack the member stay off the resulting Property. Only
            // an alternative that is neither a list nor a choice is probed, so an error here means
            // the member is absent - never an unsupported navigation nested inside it.
            Expression probe(Elm.TypeSpecifier alternative) =>
                navigateIntoType(new AliasRef { name = "$this" }.WithResultType(alternative), memberName);

            // Whether the member can be reached from the type at all, looking through lists and
            // choices to the types that are probed.
            bool hasMember(Elm.TypeSpecifier type) => type switch
            {
                Elm.ListTypeSpecifier list => hasMember(list.elementType),
                Elm.ChoiceTypeSpecifier choice => ElmFactory.FlattenChoice(choice).Any(hasMember),
                _ => probe(type).GetErrors().Length == 0,
            };
        }

        private Expression navigateIntoList(Expression source, Elm.ListTypeSpecifier lts, string memberName)
        {
            if (lts is null)
            {
                throw new ArgumentNullException(nameof(lts));
            }
            // If we navigate into a list, say, Patient.name.family, we actually need to generate a
            // query. In this query, Patient.name is the source, and "family" is the property we need to
            // navigate into:
            //
            //    from Patient.name $this
            //    where $this.name is not null
            //    select $this.name
            //
            var aliasRef = new AliasRef { name = "$this" }.WithResultType(lts.elementType);
            var prop = navigateIntoType(aliasRef, memberName);

            var q = new Query()
            {
                source = new[] { new AliasedQuerySource()
                    {
                        expression = source,
                        alias = "$this"
                    }.WithResultType(lts) },
                where = new Not
                {
                    operand = new IsNull
                    {
                        operand = prop
                    }.WithResultType(SystemTypes.BooleanType)
                }.WithResultType(SystemTypes.BooleanType),
                @return = new ReturnClause()
                {
                    expression = prop,
                    distinct = false
                }
            }.WithResultType(prop.resultTypeSpecifier.ToListType());

            // If the result itself is again a list (as in Patient.name.given), then the FhirPath
            // logic requires us to flatten that list.
            return prop.resultTypeSpecifier switch
            {
                Elm.ListTypeSpecifier qlts => new Flatten { operand = q }.WithResultType(qlts),
                _ => q
            };
        }

        // https://build.fhir.org/ig/HL7/cql/04-logicalspecification.html#property
        // Property expressions can also be used to access the individual points and closed indicators
        // for interval types using the property names low, high, lowClosed, and highClosed.
        private Property navigateIntoInterval(Expression source, Elm.IntervalTypeSpecifier ivs, string memberName)
        {
            var prop = makeProp(source, memberName).WithResultType(ivs.pointType);

            return memberName switch
            {
                "low" or "high" => prop.WithResultType(ivs.pointType),
                "lowClosed" or "highClosed" => prop.WithResultType(SystemTypes.BooleanType),
                _ => prop.AddError($"Invalid interval property name '{memberName}'.")
            };
        }

        private Property makeProp(Expression source, string member) => new()
        {
            source = source,
            path = member,
            scope = null  // Don't know what this is for
        };

        private Property navigateIntoTuple(Expression source, Elm.TupleTypeSpecifier tts, string memberName)
        {
            var targetElement = tts.element.Where(e => e.name == memberName).SingleOrDefault();
            var prop = makeProp(source, memberName);

            if (targetElement is not null)
            {
                prop.WithResultType(targetElement.elementType);
            }
            else
            {
                prop.AddError($"Member '{memberName}' not found in tuple.");
                prop.WithResultType(SystemTypes.AnyType);
            }

            return prop;
        }

        private Property navigateIntoNamedType(Expression source, Elm.NamedTypeSpecifier nts, string memberName)
        {
            var (_, type) = ModelProvider.FindTypeInfoByNamedType(nts);

            var prop = makeProp(source, memberName);

            if (type is ClassInfo ci && ModelProvider.TryGetElement(ci, memberName, out var elementInfo))
            {
                return prop.WithResultType(elementInfo!.GetTypeSpecifierForElement(ModelProvider));
            }
            else
            {
                return prop
                    .AddError($"Member '{memberName}' not found for type {nts}.")
                    .WithResultType(SystemTypes.AnyType);
            }
        }



        // : referentialIdentifier             #memberInvocation
        public override Expression VisitMemberInvocation([NotNull] cqlParser.MemberInvocationContext context)
        {
            var identifier = context.referentialIdentifier().Parse();
            if (!LibraryBuilder.CurrentScope.TryResolveSymbol(null, identifier, out var def))
            {
                if (LibraryBuilder.CurrentScope.TryResolveSymbol(null, "$this", out var @this))
                {
                    var propertyExpression = navigateIntoType(@this!.ToRef(null), identifier);
                    // in a query context, when a property doesn't exist on $this, a could not resolve
                    // error is issued instead of a "member not found" error.
                    if (@this.Name == "$this" && propertyExpression.GetErrors()?.Length > 0)
                        return new AliasRef { name = identifier }
                            .AddError(MessagingProvider.CouldNotResolveInCurrent(identifier))
                            .WithLocator(context.Locator())
                            .WithResultType(SystemTypes.AnyType);
                    else
                        return propertyExpression;
                }
            }
            var @ref = LibraryBuilder.CurrentScope!
                                     .Ref(MessagingProvider, null, identifier)
                                     .WithLocator(context.Locator());
            if (def is Element element)
            {
                var errors = element.GetErrors()
                    .OfType<CircularReferenceError>()
                    .ToArray();
                foreach (var error in errors)
                    @ref.AddError(error);
            }
            return @ref;
        }

        // function  : referentialIdentifier '(' paramList? ')'
        public override Expression VisitFunction([NotNull] cqlParser.FunctionContext context)
        {
            var funcName = context.referentialIdentifier().Parse();
            var paramList = ParseParamList(context.paramList());
            return createFunctionInvocation(null, funcName, paramList, fluent: false, context.Locator());
        }

        private Expression createFunctionInvocation(string? libraryName, string funcName, Expression[] paramList, bool fluent, string locator)
        {
            // A fluent call has its target as first argument and is never qualified by a library name.
            System.Diagnostics.Debug.Assert(!(fluent && libraryName is not null), "A fluent call is never qualified by a library name.");
            IFunctionElement? symbolDef = null;
            // The fluent candidates, looked up once: for a fluent call, or for a call that may be one on $this.
            List<(string? LibraryName, IFunctionElement Functions)>? fluentCandidates = null;
            List<(string? LibraryName, IFunctionElement Functions)> candidates() =>
                fluentCandidates ??= LibraryBuilder.CurrentScope.ResolveFluentFunctionCandidates(funcName).ToList();
            // in some contexts, e.g. query sort statements like this:
            //
            // define fluent function foo(i Integer): i
            // define q: ({ 2,1}) sL sort by foo() asc
            //
            // we have to test the existence of $this.foo() first.
            // If it exists, it takes precedence over other matching non-fluent functions (for some reason).
            // Only a call without a target can be a call on $this: not a fluent call, which has its own target, and not a
            // call qualified by a library name.
            if (!fluent && libraryName is null && LibraryBuilder.CurrentScope.TryResolveSymbol("$this", out var @this))
            {
                var fluentParams = new Expression[] { @this.ToRef(null) }.Concat(paramList).ToArray();
                if (invokeFirstApplicableFluent(fluentParams) is { } thisInvocation)
                    return thisInvocation;
            }
            if (fluent)
            {
                // A fluent call resolves to the first candidate, in search order, with an applicable overload. An
                // ambiguous match is not applicable: the search goes on to the next candidate.
                if (candidates().Count == 0)
                    return unresolved();
                if (invokeFirstApplicableFluent(paramList) is { } fluentInvocation)
                    return fluentInvocation;
                // None is applicable: report the call against the only candidate, or as unresolved when there are several.
                if (candidates().Count > 1)
                    return unresolved();
                (libraryName, symbolDef) = candidates()[0];
            }
            else if (libraryName is null)
            {
                if (!LibraryBuilder.CurrentScope.TryResolveFunction(funcName, out symbolDef))
                    return unresolved();

            }
            else if (libraryName is not null)
            {
                if (LibraryBuilder.CurrentScope.TryResolveSymbol(libraryName, out var usingSymbol))
                {
                    if (usingSymbol is ReferencedLibrary refLib)
                    {
                        if (!refLib.Symbols.TryResolveFunction(funcName, out symbolDef))
                            return unresolved();
                    }
                    else
                        return unresolved();
                }
            }
            return invoke(symbolDef, libraryName, paramList, fluent);
            FunctionRef unresolved() => new FunctionRef { name = funcName, operand = paramList }
                    .WithResultType(SystemTypes.AnyType)
                    .WithLocator(locator)
                    .AddError(MessagingProvider.CouldNotResolveFunction(funcName, paramList));
            Expression initializeFunctionRef(FunctionDef funcDef, string? libraryName, Expression[] arguments, bool fluent)
            {
                var funcRef = InvocationBuilder.Invoke(funcDef, libraryName, arguments);
                if (funcRef is FunctionRef fr)
                    fr.libraryName = libraryName;
                if (fluent && !funcDef.fluent)
                    funcRef.AddError($"Function '{funcDef.name}' is called fluently, but its definition is not marked as fluent.");
                if (funcRef.resultTypeSpecifier is null)
                    throw new InvalidOperationException($"Missing result type specifier");
                return funcRef.WithLocator(locator);
            }
            Expression initializeOverload(OverloadedFunctionDef function, string? libraryName, Expression[] arguments, bool fluent)
            {
                var result = InvocationBuilder.MatchSignature(function, arguments);
                if (result.Compatible)
                {
                    var expression = InvocationBuilder.Invoke(result.Function, libraryName, arguments);
                    if (fluent && !result.Function.Fluent)
                        expression.AddError($"Function '{result.Function.Name}' is called fluently, but its definition is not marked as fluent.");
                    return expression.WithLocator(locator);
                }
                else
                    return new FunctionRef()
                    {
                        name = function.Name,
                        libraryName = libraryName,
                    }
                    .WithResultType(SystemTypes.AnyType)
                    .WithLocator(locator)
                    .AddError(result.Error() ?? throw new InvalidOperationException($"No compatible overload was found, but no error message was populated."));
            }

            // Invokes the first fluent candidate, in search order, that has an overload applicable to the arguments, under
            // the name of the library that defines it; returns null if no candidate has one.
            Expression? invokeFirstApplicableFluent(Expression[] arguments)
            {
                foreach (var (candidateLibrary, functions) in candidates())
                {
                    var result = functions switch
                    {
                        IHasSignature ihs        => InvocationBuilder.MatchSignature(ihs, arguments),
                        OverloadedFunctionDef ov => InvocationBuilder.MatchSignature(ov, arguments),
                        _                        => null
                    };
                    if (result?.Compatible ?? false)
                        return invoke(result.Function, candidateLibrary, arguments, true);
                }
                return null;
            }

            Expression invoke(IFunctionElement? symbolDef, string? libraryName, Expression[] paramList, bool fluent)
            {
                return symbolDef switch
                {
                    OverloadedFunctionDef overloadedDef => initializeOverload(overloadedDef, libraryName, paramList, fluent),
                    FunctionDef function => initializeFunctionRef(function, libraryName, paramList, fluent),
                    DeferredFunctionDef dfd => initializeFunctionRef(dfd.Resolve(), libraryName, paramList, fluent),
                    _ => unresolved()
                };
            }
        }





        // paramList : expression(',' expression)*
        public Expression[] ParseParamList(cqlParser.ParamListContext? context) => context?.expression().Select(Visit).ToArray()
            ?? Array.Empty<Expression>();


        // | '$this'                           #thisInvocation
        public override Expression VisitThisInvocation([NotNull] cqlParser.ThisInvocationContext context) =>
            LibraryBuilder.CurrentScope
                          .Ref(MessagingProvider, null, context.GetText())
                          .WithLocator(context.Locator());

        // | '$index'                          #indexInvocation
        public override Expression VisitIndexInvocation([NotNull] cqlParser.IndexInvocationContext context) =>
            LibraryBuilder.CurrentScope
                          .Ref(MessagingProvider, null, context.GetText())
                          .WithLocator(context.Locator());

        // | '$total'                          #totalInvocation
        public override Expression VisitTotalInvocation([NotNull] cqlParser.TotalInvocationContext context) =>
            LibraryBuilder.CurrentScope
                          .Ref(MessagingProvider, null, context.GetText())
                          .WithLocator(context.Locator());
    }

}
