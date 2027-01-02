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
    internal partial class ExpressionVisitor
    {
        // | expression 'is' 'not'? ('null' | 'true' | 'false')                                            #booleanExpression
        public override Expression VisitBooleanExpression([NotNull] cqlParser.BooleanExpressionContext context)
        {
            var lastChild = context.children[^1].GetText();
            var isNot = context.children[^2].GetText() == "not";
            var operand = Visit(context.expression());

            Expression boolean = lastChild switch
            {
                "null"  => InvocationBuilder.Invoke(SystemLibrary.IsNull, operand),
                "true"  => InvocationBuilder.Invoke(SystemLibrary.IsTrue, operand),
                "false" => InvocationBuilder.Invoke(SystemLibrary.IsFalse, operand),
                _       => throw new InvalidOperationException($"Unexpected boolean comparison argument {lastChild}.")
            };

            if (isNot)
                boolean = InvocationBuilder.Invoke(SystemLibrary.Not, boolean);

            return boolean
                .WithId()
                .WithLocator(context.Locator());
        }

        //     | 'singleton' 'from' expressionTerm                                             #elementExtractorExpressionTerm
        public override Expression VisitElementExtractorExpressionTerm([NotNull] cqlParser.ElementExtractorExpressionTermContext context)
        {
            var operand = Visit(context.expressionTerm());

            var expression = InvocationBuilder.Invoke(SystemLibrary.SingletonFrom, operand);
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        //     | 'exists' expression                                                                           #existenceExpression
        public override Expression VisitExistenceExpression([NotNull] cqlParser.ExistenceExpressionContext context)
        {
            var operand = Visit(context.expression());

            var expression = InvocationBuilder.Invoke(SystemLibrary.Exists, operand);
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        // | 'not' expression                                                                              #notExpression
        public override Expression VisitNotExpression([NotNull] cqlParser.NotExpressionContext context)
        {
            var operand = Visit(context.expression());
            var expression = InvocationBuilder.Invoke(SystemLibrary.Not, operand);
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        //    | 'point' 'from' expressionTerm                                                 #pointExtractorExpressionTerm
        public override Expression VisitPointExtractorExpressionTerm([NotNull] cqlParser.PointExtractorExpressionTermContext context)
        {
            var operand = Visit(context.expressionTerm());
            var expression = InvocationBuilder.Invoke(SystemLibrary.PointFrom, operand);
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        //    | 'predecessor' 'of' expressionTerm                                             #predecessorExpressionTerm
        public override Expression VisitPredecessorExpressionTerm([NotNull] cqlParser.PredecessorExpressionTermContext context)
        {
            var operand = Visit(context.expressionTerm());
            var expression = InvocationBuilder.Invoke(SystemLibrary.Predecessor, operand);

            if (!operand.resultTypeSpecifier.IsOrderedType())
                expression.AddError("Predecessor can only be applied to types that are ordered.");

            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        //     | 'successor' 'of' expressionTerm                                               #successorExpressionTerm
        public override Expression VisitSuccessorExpressionTerm([NotNull] cqlParser.SuccessorExpressionTermContext context)
        {
            var operand = Visit(context.expressionTerm());
            var expression = InvocationBuilder.Invoke(SystemLibrary.Successor, operand);

            if (!operand.resultTypeSpecifier.IsOrderedType())
                expression.AddError("Successor can only be applied to types that are ordered.");

            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        //   | ('start' | 'end') 'of' expressionTerm                                         #timeBoundaryExpressionTerm
        public override Expression VisitTimeBoundaryExpressionTerm([NotNull] cqlParser.TimeBoundaryExpressionTermContext context)
        {
            var startOrEnd = context.GetChild(0).GetText();
            var operand = Visit(context.expressionTerm());

            var expression = startOrEnd switch
            {
                "start" => InvocationBuilder.Invoke(SystemLibrary.Start, operand),
                "end"   => InvocationBuilder.Invoke(SystemLibrary.End, operand),
                _       => throw new InvalidOperationException($"Parser returned unknown start or end keyword '{startOrEnd}' in a time boundary expression.")
            };
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        //    ('minimum' | 'maximum') namedTypeSpecifier                                    #typeExtentExpressionTerm
        public override Expression VisitTypeExtentExpressionTerm([NotNull] cqlParser.TypeExtentExpressionTermContext context)
        {
            var extent = context.GetChild(0).GetText();
            var typeSpecifier = (NamedTypeSpecifier)TypeSpecifierVisitor.Visit(context.namedTypeSpecifier());

            Expression expression = extent switch
            {
                "minimum" => ElmFactory.MinValue(typeSpecifier),
                "maximum" => ElmFactory.MaxValue(typeSpecifier),
                _         => throw new InvalidOperationException($"Parser returned unknown extent '{extent}' in a type extent expression.")
            };

            if (!typeSpecifier.IsOrderedType())
                expression.AddError($"Can only determine {extent} for types that are ordered.");

            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        //   'width' expressionTerm                                                          #widthExpressionTerm
        public override Expression VisitWidthExpressionTerm([NotNull] cqlParser.WidthExpressionTermContext context)
        {
            var operand = Visit(context.expressionTerm());

            var expression = InvocationBuilder.Invoke(SystemLibrary.Width, operand);
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        // Whether the type has a list type in it whose elements decide a type test, which is every list type but
        // List<Any>.
        private static bool TestsListElements(TypeSpecifier? typeSpecifier) =>
            typeSpecifier switch
            {
                ListTypeSpecifier list => list.elementType is not NamedTypeSpecifier named
                                          || named.name != SystemTypes.AnyType.name,
                IntervalTypeSpecifier interval => TestsListElements(interval.pointType),
                TupleTypeSpecifier tuple => tuple.element?.Any(element => TestsListElements(element.elementType)) ?? false,
                ChoiceTypeSpecifier choice => choice.choice?.Any(TestsListElements) ?? false,
                _ => false,
            };

        //   expression ('is' | 'as') typeSpecifier
        public override Expression VisitTypeExpression([NotNull] cqlParser.TypeExpressionContext context)
        {
            var operand = Visit(context.expression());
            var @operator = context.GetChild(1).GetText();
            var typeSpecifier = TypeSpecifierVisitor.Visit(context.typeSpecifier());

            Expression expression;
            // The is operator is performed at run time. When the operand's declared type is a proper subtype of the
            // tested type (Developer's Guide, Subtyping: lists, intervals and tuples are covariant, and every type is
            // a subtype of Any), the only value that fails the test is null, so it translates to
            // `not (operand is null)`. This gives the specified answer where a run-time type test cannot, such as
            // `Interval[1, 2] is Interval<Any>`, because the run-time representation of a generic type is not
            // covariant. A test against the operand's own type stays a run-time test, and so does a test against a
            // type with a list of anything but Any in it: a list is tested by its elements, and a list with no
            // elements, or with only null elements, is not of any list type more specific than List<Any>.
            if (@operator == "is" && operand.resultTypeSpecifier is { } operandType
                && operandType != typeSpecifier
                && !TestsListElements(typeSpecifier)
                && operandType.IsProperSubtypeOf(typeSpecifier, ModelProvider))
            {
                expression = new Not
                {
                    operand = new IsNull { operand = operand }
                        .WithResultType(SystemTypes.BooleanType)
                        .WithId()
                        .WithLocator(context.Locator()),
                }.WithResultType(SystemTypes.BooleanType);
            }
            else if (@operator == "is")
            {
                expression = new Is
                {
                    operand = operand,
                    isTypeSpecifier = typeSpecifier,
                    isType = typeSpecifier is NamedTypeSpecifier nts ? typeSpecifier.resultTypeName : null
                }.WithResultType(SystemTypes.BooleanType);
            }
            else if (@operator == "as")
            {
                // using the as operator is an explicit cast.  we will statically determine some failures.
                expression = new As
                {
                    operand = operand,
                    asTypeSpecifier = typeSpecifier,
                    asType = typeSpecifier is NamedTypeSpecifier nts ? typeSpecifier.resultTypeName : null
                }.WithResultType(typeSpecifier);
                if (!CoercionProvider.CanBeExplicitlyCast(operand.resultTypeSpecifier, typeSpecifier))
                    expression
                        .AddError(MessagingProvider.TypeCannotBeCast(operand.resultTypeSpecifier, typeSpecifier));
            }
            else throw new InvalidOperationException($"Unexpected term {@operator}.  Expected 'is' or 'as'.");

            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        // 'cast' expression 'as' typeSpecifier                                                          #castExpression
        public override Expression VisitCastExpression([NotNull] cqlParser.CastExpressionContext context)
        {
            // using the as operator is an explicit cast.  we will statically determine some failures.
            var operand = Visit(context.expression());
            var typeSpecifier = TypeSpecifierVisitor.Visit(context.typeSpecifier());
            var expression = new As
            {
                operand = operand,
                asTypeSpecifier = typeSpecifier,
                asType = typeSpecifier is NamedTypeSpecifier nts ? typeSpecifier.resultTypeName : null,
                strict = true,
            }.WithResultType(typeSpecifier);
            var cost = CoercionProvider.GetCoercionCost(operand.resultTypeSpecifier, typeSpecifier);
            if (cost > CoercionCost.Cast)
                expression
                    .AddError(MessagingProvider.TypeCannotBeCast(operand.resultTypeSpecifier, typeSpecifier));
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        public override Expression VisitConversionExpressionTerm([NotNull] cqlParser.ConversionExpressionTermContext context)
        {
            var expression = Visit(context.expression());
            var tsContext = context.typeSpecifier();
            if (tsContext is not null)
            {
                var type = TypeSpecifierVisitor.Visit(tsContext);
                UnaryExpression convert;
                if (type is NamedTypeSpecifier nts)
                {
                    if (nts == SystemTypes.IntegerType)
                        convert = new ToInteger().WithResultType(SystemTypes.IntegerType);
                    if (nts == SystemTypes.LongType)
                        convert = new ToLong().WithResultType(SystemTypes.LongType);
                    else if (nts == SystemTypes.DecimalType)
                        convert = new ToDecimal().WithResultType(SystemTypes.DecimalType);
                    else if (nts == SystemTypes.DateTimeType)
                        convert = new ToDateTime().WithResultType(SystemTypes.DateTimeType);
                    else if (nts == SystemTypes.DateType)
                        convert = new ToDate().WithResultType(SystemTypes.DateType);
                    else if (nts == SystemTypes.TimeType)
                        convert = new ToTime().WithResultType(SystemTypes.TimeType);
                    else if (nts == SystemTypes.ConceptType)
                        convert = new ToConcept().WithResultType(SystemTypes.ConceptType);
                    else if (nts == SystemTypes.BooleanType)
                        convert = new ToBoolean().WithResultType(SystemTypes.BooleanType);
                    else if (nts == SystemTypes.StringType)
                        convert = new ToString().WithResultType(SystemTypes.StringType);
                    else
                        convert = new Elm.Convert() { toTypeSpecifier = type }.WithResultType(type);
                }
                else {
                    convert = new Elm.Convert() { toTypeSpecifier = type }.WithResultType(type);
                }
                convert.operand = expression;
                return convert
                    .WithId()
                    .WithLocator(context.Locator());
            }
            else
            {
                var unit = context.unit();
                Literal literal;
                if (unit.dateTimePrecision() is { } dtpc)
                {
                    var parsedDtpc = dtpc.Parse();
                    literal = ElmFactory.Literal(parsedDtpc);
                }
                else if (unit.pluralDateTimePrecision() is { } pdtpc)
                {
                    var parsedPdtpc = pdtpc.Parse();
                    literal = ElmFactory.Literal(parsedPdtpc);
                }
                else if (unit.STRING() is { } unitString)
                {
                    var parsedUnitString = unitString.ParseString() ?? unitString.GetText();
                    literal = ElmFactory.Literal(parsedUnitString);
                }
                else
                    throw new InvalidOperationException("Syntax error; expected unit.");
                return new ConvertQuantity { operand = [expression, literal] }
                    .WithId()
                    .WithLocator(context.Locator())
                    .WithResultType(SystemTypes.QuantityType);
            }
        }

        public override Expression VisitTimeUnitExpressionTerm([NotNull] cqlParser.TimeUnitExpressionTermContext context)
        {
            var operand = Visit(context.expressionTerm());
            var dtcText = context.dateTimeComponent().GetText();
            Expression expression;
            if (dtcText == "date")
            {
                expression = InvocationBuilder.Invoke(SystemLibrary.DateFrom, operand);
            }
            else if (dtcText == "time")
            {
                expression = InvocationBuilder.Invoke(SystemLibrary.TimeFrom, operand);
            }
            else if (dtcText == "timezoneoffset")
            {
                expression = InvocationBuilder.Invoke(SystemLibrary.TimezoneOffsetFrom, operand);
            }
            else
            {
                var precision = Precision(context.dateTimeComponent());
                if (precision is null)
                    return new DateTimeComponentFrom { operand = operand }
                        .AddError($"Invalid precision: {context.dateTimeComponent().GetText()}")
                        .WithId()
                        .WithLocator(context.Locator())
                        .WithResultType(SystemTypes.IntegerType);
                 expression = InvocationBuilder.Invoke(SystemLibrary.TimeComponent, operand, precision);

            }
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        public override Expression VisitAggregateExpressionTerm([NotNull] cqlParser.AggregateExpressionTermContext context)
        {
            var operand = Visit(context.expression());
            var expression = context.GetChild(0).GetText() switch
            {
                "distinct" => InvocationBuilder.Invoke(SystemLibrary.Distinct, operand),
                "flatten"  => handleFlatten(operand),
                var keyword => new Null()
                    .WithResultType(SystemTypes.AnyType)
                    .AddError($"Aggregate expression '{keyword}' is not supported."),
            };
            return expression
                .WithId()
                .WithLocator(context.Locator());

            Expression handleFlatten(Expression operand)
            {
                // there is special logic for handling a List<ValueSet>
                if (operand.resultTypeSpecifier == SystemTypes.ValueSetType.ToListType())
                {
                    var result = CoercionProvider.Coerce(operand, SystemTypes.CodeType.ToListType().ToListType());
                    if (!result.Success)
                        throw new InvalidOperationException($"Coercion provider declined to convert List<ValueSet> to List<List<Code>>");
                    return InvocationBuilder.Invoke(SystemLibrary.Flatten, result.Result);
                }
                return InvocationBuilder.Invoke(SystemLibrary.Flatten, operand);
            }
        }



    }
}
