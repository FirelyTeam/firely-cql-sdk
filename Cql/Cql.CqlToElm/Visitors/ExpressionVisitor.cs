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

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal partial class ExpressionVisitor(
        // Owning LibraryBuilder
        LibraryBuilder libraryBuilder,
        // Services
        IModelProvider modelProvider,
        CoercionProvider coercionProvider,
        ElmFactory elmFactory,
        MessageProvider messagingProvider,
        InvocationBuilder invocationBuilder,
        IOptions<CqlToElmOptions> cqlToElmOptions,
        Func<LibraryBuilder, TypeSpecifierVisitor> typeSpecifierVisitorFactory) : Visitor<Expression>
    {
        private InvocationBuilder InvocationBuilder => invocationBuilder;
        private MessageProvider MessagingProvider => messagingProvider;
        private ElmFactory ElmFactory => elmFactory;
        private CoercionProvider CoercionProvider => coercionProvider;
        private IModelProvider ModelProvider => modelProvider;
        private LibraryBuilder LibraryBuilder => libraryBuilder;
        private CqlToElmOptions CqlToElmOptions { get; } = cqlToElmOptions.Value;
        private TypeSpecifierVisitor TypeSpecifierVisitor { get; } = typeSpecifierVisitorFactory(libraryBuilder);

        private string NextId() => LibraryBuilder.NextId();

        /// <summary>
        /// A construct without a translation becomes a <see cref="Null"/> of type Any that carries an error
        /// naming the construct, so translation continues and the gap is reported.
        /// </summary>
        protected override Expression UnhandledRule(Antlr4.Runtime.ParserRuleContext context) =>
            new Null()
                .AddError(MessagingProvider.ConstructNotImplemented(RuleName(context), SourceText(context)))
                .WithLocator(context.Locator())
                .WithResultType(SystemTypes.AnyType);


        // 'Interval' ('['|'(') expression ',' expression (']'|')')
        // TODO: make a system function & validate it
        // validation API would need access to config options
        public override Expression VisitIntervalSelector([Antlr4.Runtime.Misc.NotNull] cqlParser.IntervalSelectorContext context)
        {
            var lowClosed = context.GetChild(1).GetText() switch
            {
                "[" => true,
                "(" => false,
                var c => throw new InvalidOperationException($"Parser returned unexpected character '{c}' in interval selector.") // this really can't happen
            };

            var highClosed = context.GetChild(5).GetText() switch
            {
                "]" => true,
                ")" => false,
                var c => throw new InvalidOperationException($"Parser returned unexpected character '{c}' in interval selector.") // this really can't happen
            };

            var expressions = context.expression();
            var low = Visit(expressions[0]);
            var high = Visit(expressions[1]);

            // When enabled, allow Interval<Any> to be created for Interval[null, null].
            if ((CqlToElmOptions.AllowNullIntervals ?? false)
                && low is Null
                && low.resultTypeSpecifier == SystemTypes.AnyType
                && high is Null
                && high.resultTypeSpecifier == SystemTypes.AnyType)
            {
                return new Interval { low = low, high = high, lowClosed = lowClosed, highClosed = highClosed }
                    .WithLocator(context.Locator())
                    .WithResultType(SystemTypes.AnyType.ToIntervalType());
            }

            var intervalSelector = InvocationBuilder.MatchSignature(SystemLibrary.Interval,
                                                                    low,
                                                                    high,
                                                                    ElmFactory.Literal(lowClosed), ElmFactory.Literal(highClosed));

            if (intervalSelector.Compatible)
            {
                var interval = InvocationBuilder.Invoke(intervalSelector);
                // TODO: this should be incorporated in the validation framework
                // The validation framework is static and can't accept configuration options :(
                if (CqlToElmOptions.ValidateIntervals ?? false)
                {
                    if (intervalSelector.Function.ResultTypeSpecifier is IntervalTypeSpecifier intervalType)
                    {
                        var pointType = intervalType.pointType;
                        if (pointType.IsOrderedType())
                        {
                            if (low is Quantity lowQuantity && high is Quantity highQuantity
                                && !UnitsAreCompatible(lowQuantity.unit, highQuantity.unit))
                            {
                                interval.AddError($"Intervals of quantities must be of compatible units.");
                            }
                        }
                    }
                    else throw new InvalidOperationException($"Interval selector function's return type is not an interval."); // should only happen if SystemLibrary is broken
                }
                return interval
                    .WithLocator(context.Locator());
            }
            else
            {
                // The bounds stay in the tree, so their own errors, such as a number out of range, are reported too.
                var interval = new Interval { low = low, high = high, lowClosed = lowClosed, highClosed = highClosed };
                // A bound left without a type already has its error, which a failed resolution would only repeat.
                if (!IsUntypedWithError(low) && !IsUntypedWithError(high))
                    interval.AddError(MessagingProvider.CouldNotResolveFunction("Interval", low.resultTypeSpecifier, high.resultTypeSpecifier));
                return interval
                    .WithLocator(context.Locator())
                    .WithResultType((low.resultTypeSpecifier ?? high.resultTypeSpecifier ?? SystemTypes.AnyType).ToIntervalType());
            }
        }

        /// <summary>
        /// Whether <paramref name="argument"/> was left without a type because of an error of its own, such as a number
        /// out of range. A call that does not resolve because of it reports no error of its own, which would only repeat
        /// that one.
        /// </summary>
        private static bool IsUntypedWithError(Expression argument) =>
            argument.resultTypeSpecifier is null && argument.HasOwnError();

        // : ('List' ('<' typeSpecifier '>')?)? '{' (expression (',' expression)*)? '}'
        public override Expression VisitListSelector([Antlr4.Runtime.Misc.NotNull] cqlParser.ListSelectorContext context)
        {
            var typeSpecifier = context.typeSpecifier() is { } tsContext ? TypeSpecifierVisitor.Visit(tsContext) : null;
            var elements = context
                .expression()
                .Select(Visit)
                .ToArray();
            if (elements.Length == 0)
                return new List() { element = Array.Empty<Expression>(), }
                    .WithLocator(context.Locator())
                    .WithResultType((typeSpecifier ?? SystemTypes.AnyType).ToListType());
            else
            {
                var typedElements = new Expression[elements.Length];
                // A declared element type governs; otherwise the elements are unified pairwise like the
                // branches of a conditional, except that elements with no common type make a List<Any>
                // rather than a list of a choice, as the reference translator does.
                var elementType = typeSpecifier ?? SystemTypes.AnyType;
                if (typeSpecifier is null)
                {
                    foreach (var candidate in elements.Select(ele => ele.resultTypeSpecifier).Distinct())
                    {
                        var common = CoercionProvider.FindCompatibleType(elementType, candidate);
                        if (common is ChoiceTypeSpecifier && common != elementType && common != candidate)
                        {
                            elementType = SystemTypes.AnyType;
                            break;
                        }
                        elementType = common;
                    }
                }

                for (int i = 0; i < elements.Length; i++)
                {
                    var ei = elements[i];
                    var result = CoercionProvider.Coerce(ei, elementType);
                    if (result.Success)
                        typedElements[i] = result.Result;
                    else
                    {
                        typedElements[i] = ei.AddError(MessagingProvider.TypeFoundIsNotExpected(ei.resultTypeSpecifier, elementType));
                    }
                }

                return new List
                {
                    element = typedElements,
                }
                .WithLocator(context.Locator())
                .WithResultType(elementType.ToListType());
            }

        }

        //  '[' (contextIdentifier '->')? namedTypeSpecifier (':' (codePath codeComparator)? terminology)? ']'
        public override Expression VisitRetrieve([Antlr4.Runtime.Misc.NotNull] cqlParser.RetrieveContext context)
        {
            var contextExpression = context.contextIdentifier() is { } contextIdentifier
                ? Visit(contextIdentifier.qualifiedIdentifierExpression())
                : null;
            var codePath = context.codePath()?.GetText();
            var codeComparator = context.codeComparator()?.GetText();
            var contextTerm = context.terminology();
            var terminology = contextTerm is null ? null : Visit(contextTerm);
            var type = (NamedTypeSpecifier)TypeSpecifierVisitor.Visit(context.namedTypeSpecifier());

            if (terminology is not null)
            {
                // Both are written into the ELM so that a consumer without the model information can
                // process the retrieve: a list or a vocabulary (value set, code system) matches with
                // `in`, a code or a concept with `~`, as in the reference translator.
                codePath ??= ModelProvider.GetPrimaryCodePath(type);
                var terminologyType = terminology.resultTypeSpecifier;
                if (terminologyType is ListTypeSpecifier
                    || terminologyType == SystemTypes.ValueSetType
                    || terminologyType == SystemTypes.CodeSystemType)
                    codeComparator ??= "in";
                else
                {
                    codeComparator ??= "~";
                    terminology = new ToList
                    {
                        operand = terminology
                    };
                }
            }

            var retrieve = new Retrieve
            {
                dataType = type.name,
                templateId = ModelProvider.GetTemplateId(type),
                context = contextExpression,
                codeComparator = codeComparator,
                codes = terminology,
                codeProperty = codePath,
            }.WithResultType(type.ToListType()).WithLocator(context.Locator());

            if (ModelProvider.IsUnretrievableClass(type))
                retrieve.AddError(MessagingProvider.DataTypeNotRetrievable(type));
            return retrieve;
        }

        public override Expression VisitTerminology([Antlr4.Runtime.Misc.NotNull] cqlParser.TerminologyContext context)
        {
            var qie = context.qualifiedIdentifierExpression();
            var e = context.expression();
            if (e is not null)
                return Visit(e);
            return Visit(qie);
        }


        private Expression VisitBinaryWithPrecision(OverloadedFunctionDef systemFunction,
            Antlr4.Runtime.ParserRuleContext context,
            cqlParser.PluralDateTimePrecisionContext precisionContext,
            cqlParser.ExpressionTermContext[] expressionTerms)
        {
            var precision = Precision(precisionContext);
            var lhs = Visit(expressionTerms[0]);
            var rhs = Visit(expressionTerms[1]);

            var expression = precision switch
            {
                { } => InvocationBuilder.Invoke(systemFunction, lhs, rhs, precision),
                _   => InvocationBuilder.Invoke(systemFunction, lhs, rhs),
            };
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }


        // The precision of a timing phrase, which a message does not list as an argument of the call.
        private Literal Precision(cqlParser.DateTimePrecisionContext context)
        {
            return ElmFactory.PhrasePrecision(Enum.GetName(context.Parse())!);
        }

        private Literal? Precision(cqlParser.PluralDateTimePrecisionContext context)
        {
            if (context is null)
                return null;
            else
            {
                var name = Enum.GetName(context.Parse());
                if (name is null)
                    return null;
                else return ElmFactory.Literal(name);
            }
        }
        // The precision of a timing phrase, which a message does not list as an argument of the call.
        private Literal? Precision(cqlParser.DateTimePrecisionSpecifierContext context)
        {
            var dtp = context?.dateTimePrecision();
            if (dtp is null)
                return null;
            else
            {
                var name = Enum.GetName(dtp.Parse());
                if (name is null)
                    return null;
                else return ElmFactory.PhrasePrecision(name);
            }
        }


        private Literal? Precision(cqlParser.DateTimeComponentContext context)
        {
            var dtp = context?.dateTimePrecision();
            if (dtp is null)
                return null;
            else
            {
                var name = Enum.GetName(dtp.Parse());
                if (name is null)
                    return null;
                else return ElmFactory.Literal(name);
            }
        }
    }
}
