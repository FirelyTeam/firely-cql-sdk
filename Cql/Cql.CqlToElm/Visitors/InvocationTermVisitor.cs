/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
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

                var expression = LibraryBuilder.Ref(MessagingProvider, null, term);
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
                    return rejectLibraryReference(LibraryBuilder.Ref(MessagingProvider, null, term), context.Locator());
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
        // An identifier that did not resolve, or a call of type Any that is an error, already has its error, so a member of it,
        // or of one of its members, is not looked for.
        private Expression accessMember(Expression source, string memberName) => source switch
        {
            IncludeRef ir => LibraryBuilder.Ref(MessagingProvider, ir.IncludeDef.localIdentifier, memberName),
            _ when isMemberOfUnresolved(source) => makeProp(source, memberName).WithResultType(SystemTypes.AnyType),
            _ => navigateIntoType(source, memberName),
        };

        private static bool isMemberOfUnresolved(Expression source) => source switch
        {
            IdentifierRef unresolved => unresolved.HasOwnError(),
            FunctionRef call when call.resultTypeSpecifier == SystemTypes.AnyType => call.HasOwnError(),
            Property { source: { } inner } property when !property.HasOwnError() => isMemberOfUnresolved(inner),
            _ => false,
        };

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
                                if (!classElement.TryGetTypeSpecifierForElement(ModelProvider, out var elementType, out var typeError))
                                {
                                    return new Instance()
                                        .AddError(typeError)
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
        private Expression navigateIntoChoice(Expression source, Elm.ChoiceTypeSpecifier cts, string memberName)
        {
            // A nested choice is flattened first, so that every alternative is judged on its own.
            var alternatives = ElmFactory.FlattenChoice(cts).ToArray();
            var prop = makeProp(source, memberName);

            // Only a Property result can be merged into one: navigating into a list alternative
            // builds a query over its elements instead, which a single property access on the
            // choice cannot express.
            var listAlternative = alternatives.OfType<Elm.ListTypeSpecifier>().FirstOrDefault(list => hasMember(list, memberName));
            if (listAlternative is not null)
                return prop.AddError($"Member '{memberName}' of type {cts} is on its list alternative {listAlternative}, " +
                    $"which member access on a choice cannot navigate into. Cast the value to {listAlternative} with 'as' first.");

            // An alternative has the member when navigating into it succeeds, or when it declares the member but the
            // model gives the member a type that cannot be resolved; it then keeps that error.
            var members = alternatives
                .Where(alternative => alternative is not Elm.ListTypeSpecifier)
                .Select(alternative => (alternative, member: probeMember(alternative, memberName)))
                .Select(probed => (probed.alternative, probed.member, errors: navigationErrors(probed.member)))
                .Where(probed => probed.errors.Length == 0 || declaresMember(probed.alternative, memberName))
                .ToArray();
            var memberTypes = members
                .Where(probed => probed.errors.Length == 0)
                .SelectMany(probed => ElmFactory.FlattenChoice(probed.member.resultTypeSpecifier))
                .Distinct()
                .ToArray();

            var errors = members.SelectMany(probed => probed.errors).DistinctBy(error => error.message).ToArray();
            foreach (var error in errors)
                prop.AddError(error);

            if (members.Length == 0)
                return prop.AddError($"Type {cts} has no members.");

            Elm.TypeSpecifier memberType = memberTypes switch
            {
                [] => SystemTypes.AnyType,
                [var single] => single,
                _ => new Elm.ChoiceTypeSpecifier(memberTypes),
            };

            // Where every alternative that has the member gives it the same target, and the member is a single value in each
            // or a list of the same type in each, the member is read through that target, as on any one of them.
            var targets = members.Select(probed => classElementOf(probed.alternative, memberName)?.target).Distinct().ToArray();
            var oneShape = memberType is Elm.ListTypeSpecifier || !memberTypes.Any(type => type is Elm.ListTypeSpecifier);
            return readElement(prop, errors.Length == 0 && oneShape && targets.Length == 1 ? targets[0] : null, memberType);
        }

        // The element the model declares for the member of a class type, if any.
        private ClassInfoElement? classElementOf(Elm.TypeSpecifier type, string memberName) =>
            type is Elm.NamedTypeSpecifier nts
            && ModelProvider.FindTypeInfoByNamedType(nts).Type is ClassInfo ci
            && ModelProvider.TryGetElement(ci, memberName, out var element)
                ? element
                : null;

        // Navigates into a type on a stand-in reference, so that the "member not found" errors of the
        // alternatives of a choice that lack the member stay off the resulting Property.
        private Expression probeMember(Elm.TypeSpecifier type, string memberName) =>
            navigateIntoType(new AliasRef { name = "$this" }.WithResultType(type), memberName);

        // The errors navigation put on a probed member itself. The errors on the types it reaches belong to
        // whoever declared those types, such as another library, and say nothing about the navigation.
        private static CqlToElmError[] navigationErrors(Expression member) =>
            member.annotation?.OfType<CqlToElmError>().ToArray() ?? [];

        // Whether the member can be reached from the type at all, looking through lists and choices.
        // A class or tuple type that declares the member has it, even when the member's type cannot be
        // resolved; for any other type, an error from the probe means the member is absent.
        private bool hasMember(Elm.TypeSpecifier type, string memberName) => type switch
        {
            Elm.ListTypeSpecifier list => hasMember(list.elementType, memberName),
            Elm.ChoiceTypeSpecifier choice => ElmFactory.FlattenChoice(choice).Any(alternative => hasMember(alternative, memberName)),
            Elm.NamedTypeSpecifier or Elm.TupleTypeSpecifier => declaresMember(type, memberName),
            _ => navigationErrors(probeMember(type, memberName)).Length == 0,
        };

        /// <summary>
        /// Whether a class or tuple type declares <paramref name="memberName"/>, whether or not the type of that
        /// member can be resolved. Any other type declares nothing.
        /// </summary>
        private bool declaresMember(Elm.TypeSpecifier type, string memberName) => type switch
        {
            Elm.NamedTypeSpecifier => classElementOf(type, memberName) is not null,
            Elm.TupleTypeSpecifier tts => tts.element.Any(e => e.name == memberName),
            _ => false,
        };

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

        private Expression navigateIntoNamedType(Expression source, Elm.NamedTypeSpecifier nts, string memberName)
        {
            var (_, type) = ModelProvider.FindTypeInfoByNamedType(nts);

            var prop = makeProp(source, memberName);

            if (type is ClassInfo ci && ModelProvider.TryGetElement(ci, memberName, out var elementInfo))
            {
                return elementInfo!.TryGetTypeSpecifierForElement(ModelProvider, out var elementType, out var error)
                    ? readElement(prop, elementInfo!.target, elementType)
                    : prop.AddError(error).WithResultType(SystemTypes.AnyType);
            }
            else
            {
                return prop
                    .AddError($"Member '{memberName}' not found for type {nts}.")
                    .WithResultType(SystemTypes.AnyType);
            }
        }

        // The target of an element that a model maps onto a member of what the element holds is %value.<path>, where the
        // path is one name or several with dots between them. It is mostly the value of a primitive of the model mapped
        // onto: QICore declares Patient.birthDate a System.Date with the target %value.value, and FHIR holds it in the
        // value of a FHIR.date.
        private const string PathTargetPrefix = "%value.";

        // The path that a %value.<path> target names, or null for every other target.
        private static string? mappedPath(string? target) =>
            target is not null
            && target.StartsWith(PathTargetPrefix, StringComparison.Ordinal)
            && target[PathTargetPrefix.Length..] is var path
            && path.Split('.').All(name => name.Length > 0 && name.All(c => char.IsLetterOrDigit(c) || c == '_'))
                ? path
                : null;

        /// <summary>
        /// The read of an element whose property is <paramref name="element"/>, of the type the model declares for it,
        /// <paramref name="elementType"/>. An element whose <paramref name="target"/> is <c>%value.</c> and a
        /// path of one or more names, such as <c>%value.value</c>, is read as one <c>Property</c> with that path on top of
        /// the element, and for a list as a query that returns that <c>Property</c> of each, the shapes the reference ELM
        /// has for <c>%value.value</c>. The element itself, which holds a type of the model mapped onto, is not typed, as
        /// in the reference ELM. Every other <c>target</c> is not interpreted (#407). In a sort,
        /// <see cref="readSortedElement"/> rewrites the element in each shape this returns, so a new shape needs a case
        /// there too.
        /// </summary>
        private Expression readElement(Property element, string? target, Elm.TypeSpecifier elementType)
        {
            if (mappedPath(target) is not { } path)
                return element.WithResultType(elementType);

            if (elementType is not Elm.ListTypeSpecifier list)
                return makeProp(element, path).WithResultType(elementType);

            const string alias = "$this";
            return new Query
            {
                source = [new AliasedQuerySource { expression = element, alias = alias }],
                @return = new ReturnClause
                {
                    expression = makeProp(new AliasRef { name = alias }, path).WithResultType(list.elementType),
                    distinct = false,
                },
            }.WithResultType(list);
        }

        /// <summary>
        /// The read of an element of the value being sorted, <paramref name="read"/>, built as a <c>Property</c> of
        /// <paramref name="sortedElement"/> (the <c>$this</c> of a sort), with that <c>Property</c> written as an
        /// <c>IdentifierRef</c> naming the element: the ELM for "an attribute in an unambiguous iteration scope such as
        /// Sort", as the reference translator writes it. It keeps the type of the <c>Property</c>, so the element under a
        /// <c>%value.&lt;path&gt;</c> read stays untyped (see <see cref="readElement"/>). The cases are the shapes
        /// <see cref="readElement"/> returns; any other read, such as navigation into a list, is left as it is.
        /// </summary>
        private static Expression readSortedElement(Expression read, IdentifierRef sortedElement)
        {
            switch (read)
            {
                case Property element when element.source == sortedElement:
                    return asIdentifierRef(element);
                case Property { source: Property element } value when element.source == sortedElement:
                    value.source = asIdentifierRef(element);
                    return value;
                case Query { source: [{ expression: Property element } source] } values when element.source == sortedElement:
                    source.expression = asIdentifierRef(element);
                    return values;
                default:
                    return read;
            }

            static IdentifierRef asIdentifierRef(Property element) =>
                new IdentifierRef { name = element.path }.WithResultType(element.resultTypeSpecifier);
        }

        // : referentialIdentifier             #memberInvocation
        public override Expression VisitMemberInvocation([NotNull] cqlParser.MemberInvocationContext context)
        {
            var identifier = context.referentialIdentifier().Parse();
            // A function name does not resolve an identifier (see SymbolScopeExtensions.Ref), so it does not hide a property of $this.
            if (!LibraryBuilder.CurrentScope.TryResolveSymbol(null, identifier, out var def) || def is IFunctionElement)
            {
                if (LibraryBuilder.CurrentScope.TryResolveSymbol(null, "$this", out var @this))
                {
                    var thisRef = @this!.ToRef(null);
                    var propertyExpression = navigateIntoType(thisRef, identifier);
                    var hasErrors = propertyExpression.GetErrors().Any(error => error.errorSeverity == ErrorSeverity.error);
                    // in a query context, when a property doesn't exist on $this, a could not resolve
                    // error is issued instead of a "member not found" error. A property that exists, but
                    // whose type cannot be resolved, keeps its own error.
                    if (@this.Name == "$this" && hasErrors
                        && (thisRef.resultTypeSpecifier is not { } thisType || !hasMember(thisType, identifier)))
                        return new AliasRef { name = identifier }
                            .AddError(MessagingProvider.CouldNotResolveInCurrent(identifier))
                            .WithLocator(context.Locator())
                            .WithResultType(SystemTypes.AnyType);
                    // A sort declares its $this as an IdentifierRef (see QueryExpressionVisitor.handleSort).
                    else if (thisRef is IdentifierRef sortedElement && !hasErrors)
                        return readSortedElement(propertyExpression, sortedElement);
                    else
                        return propertyExpression;
                }
            }
            return LibraryBuilder.Ref(MessagingProvider, null, identifier)
                                 .WithLocator(context.Locator());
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
            if (fluent && libraryName is not null)
                throw new ArgumentException("A fluent call is never qualified by a library name.", nameof(libraryName));

            IFunctionElement? symbolDef = null;
            // The fluent candidates, looked up once: for a fluent call, or for a call that may be one on $this.
            List<(string? LibraryName, IFunctionElement Functions)>? fluentCandidates = null;
            List<(string? LibraryName, IFunctionElement Functions)> candidates() =>
                fluentCandidates ??= LibraryBuilder.SymbolTable.ResolveFluentFunctionCandidates(funcName).ToList();
            // in some contexts, e.g. query sort statements like this:
            //
            // define fluent function foo(i Integer): i
            // define q: ({ 2,1}) sL sort by foo() asc
            //
            // we have to test the existence of $this.foo() first.
            // If it exists, it takes precedence over other matching non-fluent functions (for some reason).
            // Only a call without a target can be a call on $this: not a fluent call, which has its own target, and not a
            // call qualified by a library name. A call on $this that several functions take equally well is reported, as any call is.
            if (!fluent && libraryName is null && LibraryBuilder.CurrentScope.TryResolveSymbol("$this", out var @this))
            {
                var fluentParams = new Expression[] { @this.ToRef(null) }.Concat(paramList).ToArray();
                if (fluentCall(fluentParams) is { } thisInvocation)
                    return thisInvocation;
            }
            if (fluent)
            {
                // Only a function defined as fluent applies to a call in method syntax.
                if (fluentCall(paramList) is { } fluentInvocation)
                    return fluentInvocation;

                // Without an applicable function, X.union(Y), X.intersect(Y) and X.exclude(Y) are the FHIRPath methods
                // the spec defines as X union Y, X intersect Y and X except Y.
                if (setOperatorNamed(funcName, fluent: true) is { } setOperator && paramList.Length == 2)
                    return setOperation(setOperator, funcName, paramList[0], paramList[1], locator, calledAs: funcName);

                // X.toString() is the FHIRPath method the spec defines as ToString(X), and so for the other methods that are
                // a System function with the target as its first argument. The call is resolved as that call in function
                // syntax is: to a function of the library itself that applies, fluent or not, before the System function.
                if (SystemLibrary.FhirPathMethodFunction(funcName) is { } functionName
                    && createFunctionInvocation(null, functionName, paramList, fluent: false, locator) is var functionCall
                    && !functionCall.HasOwnError())
                    return functionCall;

                // None is applicable: report the call against the first candidate that takes the arguments in functions
                // that are not fluent, those the call can reach before the private ones of an include, else as unresolved.
                foreach (var (candidateLibrary, functions) in candidates())
                {
                    if (callWhereTaken(notFluentOverloads(reachableOverloads(functions, candidateLibrary)), candidateLibrary, paramList, fluent: true) is { } notFluentCall)
                        return notFluentCall;
                }
                foreach (var (candidateLibrary, functions) in candidates())
                {
                    if (callWhereTaken(notFluentOverloads(functions), candidateLibrary, paramList, fluent: true) is { } notFluentCall)
                        return notFluentCall;
                }
                return candidates() is [var (onlyLibrary, onlyFunctions)]
                    ? noneApplies(onlyFunctions.Overloads(), onlyLibrary)
                    : unresolved();
            }
            else if (libraryName is null)
            {
                // The library's own functions come first: when one applies to the arguments, or several do and the
                // call is ambiguous between them, the call is to the library's function, even where a System function
                // of the same name would need fewer conversions.
                if (LibraryBuilder.SymbolTable.TryResolveLocalFunction(funcName, out var own)
                    && ownFunctionCall(own, null) is { } ownCall)
                    return ownCall;

                // Union(X, Y), Intersect(X, Y) and Except(X, Y) are the operators X union Y, X intersect Y and X except Y
                // invoked as functions, and translate as those do.
                if (setOperatorNamed(funcName, fluent: false) is { } setOperator && paramList.Length == 2)
                    return setOperation(setOperator, funcName, paramList[0], paramList[1], locator, calledAs: funcName);

                // SameOrBefore(X, Y) and SameOrAfter(X, Y) take a point and an interval, as X same or before Y does.
                var systemArguments = paramList;
                if (funcName is nameof(SystemLibrary.SameOrBefore) or nameof(SystemLibrary.SameOrAfter) && paramList is [var left, var right, ..])
                {
                    var (systemLeft, systemRight) = PointAsInterval(left, right);
                    if (!ReferenceEquals(systemLeft, left) || !ReferenceEquals(systemRight, right))
                        systemArguments = [systemLeft, systemRight, .. paramList[2..]];
                }

                // Then the System function. Beside own functions, which do not apply here, it takes the call only where it
                // applies in function syntax itself; else the call is to none of them.
                LibraryBuilder.SymbolTable.TryResolveSystemFunction(funcName, out symbolDef);
                var systemCall = own is null && systemArguments == paramList
                    ? invoke(symbolDef)
                    : callWhereTaken(notFluentOverloads(symbolDef), null, systemArguments, fluent: false);
                // A call that is an error with the point made an interval is reported below, with the arguments as written.
                if (systemCall is not null
                    && (systemArguments == paramList || !systemCall.HasOwnError()))
                {
                    if (!IsMembership(systemCall))
                        ReportIncomparablePoints(systemCall);
                    return systemCall;
                }
                if (own is not null)
                    return callWhereTaken(notFluentOverloads(symbolDef), null, paramList, fluent: false)
                        ?? noneApplies([.. own.Overloads(), .. symbolDef.Overloads()], null);
            }
            else if (libraryName is not null)
            {
                if (LibraryBuilder.CurrentScope.TryResolveSymbol(libraryName, out var usingSymbol))
                {
                    if (usingSymbol is ReferencedLibrary refLib)
                    {
                        // Only the library named is searched, as the spec says: a System operator is not called
                        // through it, even when the library defines no function of the name.
                        if (!refLib.TryResolveOwnFunction(funcName, out symbolDef))
                            return unresolved(libraryName);

                        // The functions of the named library are matched as a library's own functions are.
                        if (ownFunctionCall(symbolDef, libraryName) is { } ownCall)
                            return ownCall;
                    }
                    else
                        return unresolved();
                }
            }
            return invoke(symbolDef);

            // A call in function syntax to the functions a library defines itself: to the functions that are not fluent
            // when one applies or several do ambiguously; else, when a fluent function or several apply, the call is reported
            // as one that needs method syntax, rather than left to a System function of the name; else null.
            // Of the functions of an included library, the public ones are matched first: a private function takes the call,
            // and is reported, only where no public one applies.
            Expression? ownFunctionCall(IFunctionElement functions, string? library)
            {
                if (library is not null && reachableOverloads(functions, library) is var reachable && reachable != functions
                    && (reachable is null ? null : callInFunctionSyntax(reachable, library)) is { } reachableCall)
                    return reachableCall;
                return callInFunctionSyntax(functions, library);
            }

            Expression? callInFunctionSyntax(IFunctionElement functions, string? library) =>
                callWhereTaken(notFluentOverloads(functions), library, paramList, fluent: false)
                ?? callWhereTaken(fluentOverloads(functions), library, paramList, fluent: false);

            // An unresolved call names the library only when it was searched: an include of this library.
            FunctionRef unresolved(string? searchedLibrary = null) => noneApplies([], searchedLibrary);
            // The call to a function. A function that is still being built has no result yet, and
            // the call closes a cycle: it has the type the function declares, or Any. It is written under the name of the
            // function with its operand types, so that it does not refer to the function: C# that calls itself without end
            // could be compiled from that. A call in method syntax to a function that reads the birth date of the patient is
            // an error whatever that birth date is, so it is not read, which could be an error too.
            Expression initializeFunctionRef(IHasSignature function, string? libraryName, Expression[] arguments, bool fluent)
            {
                var call = LibraryBuilder.Cycles.IsBeingBuilt(function, out var declaredType)
                    ? new FunctionRef
                    {
                        name = MessageProvider.WithOperandTypes(function.Name, function.Operands.Select(operand => operand.GetTypeSpecifier())),
                        libraryName = libraryName,
                        operand = arguments,
                    }.WithResultType(declaredType ?? SystemTypes.AnyType)
                    : fluent && function is SystemFunction { ReadsPatientBirthDate: true }
                    ? new FunctionRef { name = function.Name, operand = arguments }.WithResultType(function.ResultTypeSpecifier!)
                    : InvocationBuilder.Invoke(function, libraryName, withPatientBirthDate(function, arguments));
                // Looked for once the function is built, which is when it is known to be in a cycle. A call that already is
                // an error, because the function does not take the arguments, has that error only.
                if (callError(function, libraryName, arguments, fluent) is { } error && !call.HasOwnError())
                    call.AddError(error);
                return call.WithLocator(locator);
            }
            // The call as the author wrote it, where none of the overloads takes the arguments.
            FunctionRef noneApplies(IReadOnlyList<IHasSignature> overloads, string? library) =>
                notApplicable(overloads, library, paramList, () => MessagingProvider.CouldNotResolveFunction(funcName, paramList));

            // The call that is an error over the overloads: none of them takes the arguments, or several do equally well.
            FunctionRef notApplicable(IReadOnlyList<IHasSignature> overloads, string? libraryName, Expression[] arguments, Func<string> error)
            {
                // The arguments stay in the tree, so their own errors are reported too.
                var functionRef = new FunctionRef()
                {
                    name = funcName,
                    libraryName = libraryName,
                    operand = arguments,
                }
                .WithResultType(SystemTypes.AnyType)
                .WithLocator(locator);
                // A wrong number of arguments is a mistake of its own, which the untyped argument does not explain.
                if (!arguments.Any(IsUntypedWithError)
                    || !overloads.Any(overload => InvocationBuilder.MatchSignature(overload, arguments)
                                                      is { HasTooFewArguments: false, HasTooManyArguments: false }))
                    functionRef.AddError(error());
                return functionRef;
            }

            // The error, if any, of a call that resolved to a function. A private function can only be called from the
            // library that defines it. As the reference translator does, that error names the library that defines the
            // function, not the alias it is included under, and it is the only error reported on the call. Otherwise, a
            // function is called fluently exactly when it is defined as fluent. Otherwise, the call must not close a cycle, or
            // lead from outside a cycle to a function in one. The alias is looked up among the includes of the library,
            // which an operand, alias or let of the same name in the current scope hides.
            string? callError(IHasSignature function, string? libraryName, Expression[] arguments, bool fluent)
            {
                if (libraryName is not null && function.Access == AccessModifier.Private)
                    return MessagingProvider.IdentifierIsPrivate(function.Name, LibraryBuilder.SymbolTable.GetLibraryName(libraryName));
                if (fluent && !function.Fluent)
                    return notFluentError(function, libraryName, arguments, function.Operands.Select(operand => operand.GetTypeSpecifier()));
                if (!fluent && function.Fluent)
                    return MessagingProvider.FluentFunctionCalledWithoutFluentSyntax(function.Name, arguments);
                if (LibraryBuilder.Cycles.AddReference(function))
                    return circularReference(function, libraryName);
                return null;
            }

            // The error of a call that several overloads, all fluent or all not, take equally well. It is ambiguous only when
            // it can call at least two of them: else it has the error of a call to one of them, looked for in the order of
            // callError.
            string tieError(SignatureMatchResult match, string? libraryName, Expression[] arguments, bool fluent)
            {
                // The author can choose only between the functions the call can reach.
                var reachable = match.Tied.Where(tied => libraryName is null || tied.Function.Access != AccessModifier.Private).ToArray();
                if (libraryName is not null && reachable.Length < 2)
                    return MessagingProvider.IdentifierIsPrivate(funcName, LibraryBuilder.SymbolTable.GetLibraryName(libraryName));
                return (fluent, match.Function.Fluent) switch
                {
                    (true, false) => notFluentError(match.Function, libraryName, arguments, operandTypes: null),
                    (false, true) => MessagingProvider.FluentFunctionCalledWithoutFluentSyntax(funcName, arguments),
                    // A call that is ambiguous within one generic signature has no overloads that tie.
                    _ => reachable is [] ? match.Error()! : MessagingProvider.CallIsAmbiguous(funcName, arguments, reachable),
                };
            }

            // The error of a call in method syntax to a function that is not fluent, which it names, with the operands that the
            // call has arguments for: a System function can have optional ones after them.
            string notFluentError(IHasSignature function, string? libraryName, Expression[] arguments, IEnumerable<Elm.TypeSpecifier?>? operandTypes) =>
                MessagingProvider.FunctionCalledFluentlyIsNotFluent(function.Name, arguments, function is SystemFunction,
                    libraryName is null ? null : LibraryBuilder.SymbolTable.GetLibraryName(libraryName), operandTypes?.Take(arguments.Length));

            // Names the function as the author wrote it, with its operand types when its library overloads the name.
            string circularReference(IHasSignature function, string? libraryName)
            {
                IFunctionElement? functions;
                if (libraryName is not null && LibraryBuilder.SymbolTable.TryResolveSymbol(libraryName, out var library) && library is ReferencedLibrary included)
                    included.TryResolveOwnFunction(function.Name, out functions);
                else
                    LibraryBuilder.SymbolTable.TryResolveLocalFunction(function.Name, out functions);
                return functions is OverloadedFunctionDef { Functions.Count: > 1 }
                    ? MessagingProvider.CannotResolveCircularReference(function.Name, function.Operands.Select(operand => operand.GetTypeSpecifier()))
                    : MessagingProvider.CannotResolveCircularReference(function.Name);
            }

            // The call in method syntax to the first candidate, in search order, with fluent overloads that take the
            // arguments, under the name of the library that defines it; null if no candidate has one. As in function
            // syntax, a candidate with several that take them equally well ends the search: that is reported, and no later
            // candidate is called in their place. The private functions of an included library are not candidates: one
            // takes the call, and is reported, only where no candidate has a function the call can reach that applies.
            Expression? fluentCall(Expression[] arguments)
            {
                foreach (var (candidateLibrary, functions) in candidates())
                {
                    if (reachableOverloads(functions, candidateLibrary) is { } reachable
                        && callWhereTaken(fluentOverloads(reachable), candidateLibrary, arguments, fluent: true) is { } call)
                        return call;
                }
                foreach (var (candidateLibrary, functions) in candidates())
                {
                    if (callWhereTaken(fluentOverloads(functions), candidateLibrary, arguments, fluent: true) is { } call)
                        return call;
                }
                return null;
            }

            // The call to the overload that applies to the arguments, or, when several do equally well, the call with the
            // error of that; null when none applies.
            Expression? callWhereTaken(OverloadedFunctionDef? overloads, string? libraryName, Expression[] arguments, bool fluent)
            {
                if (overloads is null)
                    return null;
                // A single function is matched as itself: the match of a set of overloads does not say what a call is
                // ambiguous over when that is the types one generic signature can be bound to.
                var match = overloads.Functions is [var only]
                    ? InvocationBuilder.MatchSignature(only, arguments)
                    : InvocationBuilder.MatchSignature(overloads, arguments);
                if (match.Compatible)
                    return initializeFunctionRef(match.Function, libraryName, arguments, fluent);
                return match.IsAmbiguous
                    ? notApplicable(overloads.Functions, libraryName, arguments, () => tieError(match, libraryName, arguments, fluent))
                    : null;
            }

            static OverloadedFunctionDef? overloadsWhere(IFunctionElement? functions, Func<IHasSignature, bool> predicate) =>
                functions.Overloads().Where(predicate).ToArray<IFunctionElement>() is { Length: > 0 } selected
                    ? OverloadedFunctionDef.Create(selected)
                    : null;

            // The overloads a call can reach: all of this library's own, and the public ones of an included library; the
            // functions as given when that is all of them, and null when it is none.
            static IFunctionElement? reachableOverloads(IFunctionElement functions, string? library) =>
                library is null || functions.Overloads().All(function => function.Access != AccessModifier.Private)
                    ? functions
                    : overloadsWhere(functions, function => function.Access != AccessModifier.Private);

            // The overloads defined as fluent, the only ones a call in method syntax can invoke; null if there are none.
            static OverloadedFunctionDef? fluentOverloads(IFunctionElement functions) =>
                overloadsWhere(functions, function => function.Fluent);

            // The other overloads, the only ones a call in function syntax can invoke; null if there are none.
            static OverloadedFunctionDef? notFluentOverloads(IFunctionElement? functions) =>
                overloadsWhere(functions, function => !function.Fluent);

            // The call in function syntax to a function or a set of overloads, whether or not it takes the arguments.
            Expression invoke(IFunctionElement? functions)
            {
                return functions switch
                {
                    OverloadedFunctionDef overloads => callWhereTaken(overloads, libraryName, paramList, fluent: false)
                        ?? noneApplies(overloads.Functions, libraryName),
                    // The birth date of the patient is read only for a call that has the arguments of the function, and the
                    // error of any other call names the function as the author wrote it.
                    SystemFunction { ReadsPatientBirthDate: true } function when !InvocationBuilder.MatchSignature(function, paramList).Compatible =>
                        noneApplies([function], libraryName),
                    IHasSignature function => initializeFunctionRef(function, libraryName, paramList, fluent: false),
                    _ => unresolved()
                };
            }

            // The set operator a call of this name stands for: the FHIRPath method when fluent, the operator invoked
            // as a function when not.
            static OverloadedFunctionDef? setOperatorNamed(string name, bool fluent) => (name, fluent) switch
            {
                (_, true)            => SystemLibrary.FhirPathMethod(name),
                ("Union", false)     => SystemLibrary.Union,
                ("Intersect", false) => SystemLibrary.Intersect,
                ("Except", false)    => SystemLibrary.Except,
                _                    => null
            };
        }

        // The arguments a function is invoked with: one that reads the birth date of the patient gets it before the
        // arguments of the call.
        private Expression[] withPatientBirthDate(IHasSignature function, Expression[] arguments) =>
            function is SystemFunction { ReadsPatientBirthDate: true } ? [patientBirthDate(), .. arguments] : arguments;

        /// <summary>
        /// The birth date of the patient, as the <c>AgeIn…</c> operators read it: the element that the model of the type
        /// of <c>Patient</c> declares for it, the <c>birthDateElement</c> of its <c>Patient</c> context info or else its
        /// <c>patientBirthDatePropertyName</c>, read from <c>Patient</c> as the reference translator writes it: an element
        /// of the class itself as any element is read, so a QICore <c>birthDate</c> is the <c>value</c> of its FHIR
        /// primitive, and a longer path, such as FHIR's <c>birthDate.value</c>, as one property with that path. Its type
        /// is the type the model gives the element, so it is converted only where that type needs it. Without a
        /// <c>Patient</c> definition, or a birth date element, the result is a null date that carries the error. <c>Patient</c> is resolved as any identifier is, so an operand, alias or let of
        /// that name is read instead of the <c>Patient</c> definition, as the reference translator does.
        /// </summary>
        private Expression patientBirthDate()
        {
            const string patient = "Patient";
            if (!LibraryBuilder.CurrentScope.TryResolveSymbol(patient, out _))
                return ElmFactory.Null(SystemTypes.DateType).AddError(MessagingProvider.CouldNotResolveInCurrent(patient));

            var source = LibraryBuilder.Ref(MessagingProvider, null, patient);
            // A reference that is an error, such as one that closes a cycle, has that error only.
            if (source.HasOwnError())
                return new Null { annotation = source.annotation }.WithResultType(SystemTypes.DateType);
            ModelInfo? model = null;
            if (source.resultTypeSpecifier is Elm.NamedTypeSpecifier patientType)
            {
                var (uri, _) = patientType;
                ModelProvider.TryGetModelFromUri(uri, out model);
            }
            var element = model?.FindContextInfo(patient)?.birthDateElement ?? model?.patientBirthDatePropertyName;
            if (element is null)
                return ElmFactory.Null(SystemTypes.DateType)
                    .AddError(MessagingProvider.CouldNotDetermineBirthDateElement(source.resultTypeSpecifier));

            // An element of the class itself is read as any element is, its target included: QICore's birthDate is the
            // value of a FHIR.date, as in the reference ELM.
            if (!element.Contains('.'))
                return navigateIntoType(source, element);

            // A longer path is resolved one element at a time for its type; the errors of each step are those of the path.
            var birthDate = makeProp(source, element);
            Expression step = source;
            foreach (var member in element.Split('.'))
            {
                step = navigateIntoType(step, member);
                foreach (var error in navigationErrors(step))
                    birthDate.AddError(error);
            }
            return birthDate.WithResultType(step.resultTypeSpecifier);
        }

        // paramList : expression(',' expression)*
        public Expression[] ParseParamList(cqlParser.ParamListContext? context) => context?.expression().Select(Visit).ToArray()
            ?? Array.Empty<Expression>();


        // | '$this'                           #thisInvocation
        public override Expression VisitThisInvocation([NotNull] cqlParser.ThisInvocationContext context) =>
            LibraryBuilder.Ref(MessagingProvider, null, context.GetText())
                          .WithLocator(context.Locator());

        // | '$index'                          #indexInvocation
        public override Expression VisitIndexInvocation([NotNull] cqlParser.IndexInvocationContext context) =>
            LibraryBuilder.Ref(MessagingProvider, null, context.GetText())
                          .WithLocator(context.Locator());

        // | '$total'                          #totalInvocation
        public override Expression VisitTotalInvocation([NotNull] cqlParser.TotalInvocationContext context) =>
            LibraryBuilder.Ref(MessagingProvider, null, context.GetText())
                          .WithLocator(context.Locator());
    }

}
