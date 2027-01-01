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
using Hl7.Cql.Iso8601;

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal partial class ExpressionVisitor
    {
        private readonly Regex DecimalExpression = new Regex(@"^-?\d*(\.\d+)$", RegexOptions.Compiled);

        /// <summary>
        /// The largest integer a .NET <see cref="decimal"/> scales, <see cref="decimal.MaxValue"/> without a decimal point.
        /// </summary>
        private static readonly System.Numerics.BigInteger MaxDecimalUnscaledValue = new(decimal.MaxValue);

        /// <summary>
        /// The largest Decimal the specification defines, (10^28 - 1) / 10^8 (developer's guide, Table 3-G).
        /// </summary>
        private const decimal SpecificationMaxDecimal = 99999999999999999999.99999999m;

        /// <summary>
        /// The locator of the <paramref name="length"/> characters starting at <paramref name="index"/> in the text of
        /// the single token that makes up <paramref name="context"/>.
        /// </summary>
        private static string TokenSpanLocator(Antlr4.Runtime.ParserRuleContext context, int index, int length)
        {
            var token = context.Start;
            return Hl7.Cql.CqlToElm.Extensions.FormatLocator(
                token.Line, token.Column + 1 + index,
                token.Line, token.Column + index + length);
        }

        /// <summary>
        /// The locator of the fractional seconds in a date/time or time token, which follow the first '.' after the
        /// 'T' at <paramref name="timeStart"/> and run for as many digits as there are.
        /// </summary>
        private static string FractionLocator(Antlr4.Runtime.ParserRuleContext context, string tokenText, int timeStart)
        {
            var start = tokenText.IndexOf('.', timeStart) + 1;
            var end = start;
            while (end < tokenText.Length && char.IsAsciiDigit(tokenText[end]))
                end++;
            return TokenSpanLocator(context, start, end - start);
        }

        /// <summary>
        /// The locator of the timezone offset in a date/time token, which is the 'Z', or the sign and everything after
        /// it, following the 'T' at <paramref name="timeStart"/>.
        /// </summary>
        private static string TimezoneOffsetLocator(Antlr4.Runtime.ParserRuleContext context, string tokenText, int timeStart)
        {
            var start = tokenText.IndexOfAny(['Z', '+', '-'], timeStart);
            return TokenSpanLocator(context, start, tokenText.Length - start);
        }

        public override Expression VisitBooleanLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.BooleanLiteralContext context)
        {
            var value = context.GetText();
            Literal literal;
            if (bool.TryParse(value, out var bv))
                literal = ElmFactory.Literal(bv);
            else 
                literal = ElmFactory.Literal(value)
                                    .AddError($"Unable to parse '{value}' as a boolean value.");
            return literal
                .WithLocator(context.Locator());
        }

        public override Expression VisitDateLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.DateLiteralContext context)
        {
            var dateLiteral = new Date
            {
            }
            .WithLocator(context.Locator())
            .WithResultType(SystemTypes.DateType);

            var dateText = context.GetText()[1..];

            if (DateIso8601.TryParse(dateText, out var date) && date is not null)
            {
                // Token text: @YYYY-MM-DD
                dateLiteral.year = ElmFactory.Literal(date!.Year)
                                             .WithLocator(TokenSpanLocator(context, 1, 4));

                if (date.Precision > Iso8601.DateTimePrecision.Year && date.Month is not null)
                {
                    dateLiteral.month = ElmFactory.Literal(date.Month.Value)
                                                  .WithLocator(TokenSpanLocator(context, 6, 2));
                }

                if (date.Precision > Iso8601.DateTimePrecision.Month && date.Day is not null)
                {
                    dateLiteral.day = ElmFactory.Literal(date.Day.Value)
                                                .WithLocator(TokenSpanLocator(context, 9, 2));
                }
                return dateLiteral;
            }
            else
            {
                return dateLiteral.AddError($"Unparseable date literal '{dateText}'.", ErrorType.syntax);
            }
        }

        public override Expression VisitDateTimeLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.DateTimeLiteralContext context)
        {
            var dateTimeLiteral = new Elm.DateTime
            {
            }.WithLocator(context.Locator()).WithResultType(SystemTypes.DateTimeType);

            var dateText = context.GetText()[1..];
            if (dateText.EndsWith("T"))
                dateText = dateText[0..^1];

            if (DateTimeIso8601.TryParse(dateText, out var dateTime) && dateTime is not null)
            {
                var integerType = SystemTypes.IntegerType;
                // Token text: @YYYY-MM-DDThh:mm:ss.fff(Z|+hh:mm|-hh:mm), with the time components counted from the 'T'.
                var tokenText = context.GetText();
                var timeStart = tokenText.IndexOf('T');
                dateTimeLiteral.year = new Literal
                {
                    value = dateTime!.Year.ToString(CultureInfo.InvariantCulture),
                    localId = NextId(),
                    locator = TokenSpanLocator(context, 1, 4),
                    resultTypeName = integerType.name,
                    valueType = integerType.name,
                    resultTypeSpecifier = integerType,
                };
                if (dateTime.Precision > Iso8601.DateTimePrecision.Year && dateTime.Month.HasValue)
                    dateTimeLiteral.month = new Literal
                    {
                        value = dateTime.Month.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TokenSpanLocator(context, 6, 2),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if (dateTime.Precision > Iso8601.DateTimePrecision.Month && dateTime.Day.HasValue)
                    dateTimeLiteral.day = new Literal
                    {
                        value = dateTime.Day.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TokenSpanLocator(context, 9, 2),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if (dateTime.Precision > Iso8601.DateTimePrecision.Day && dateTime.Hour.HasValue)
                    dateTimeLiteral.hour = new Literal
                    {
                        value = dateTime.Hour.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TokenSpanLocator(context, timeStart + 1, 2),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if (dateTime.Precision > Iso8601.DateTimePrecision.Hour && dateTime.Minute.HasValue)
                    dateTimeLiteral.minute = new Literal
                    {
                        value = dateTime.Minute.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TokenSpanLocator(context, timeStart + 4, 2),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if (dateTime.Precision > Iso8601.DateTimePrecision.Minute && dateTime.Second.HasValue)
                    dateTimeLiteral.second = new Literal
                    {
                        value = dateTime.Second.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TokenSpanLocator(context, timeStart + 7, 2),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if (dateTime.Precision > Iso8601.DateTimePrecision.Second && dateTime.Millisecond.HasValue)
                    dateTimeLiteral.millisecond = new Literal
                    {
                        value = dateTime.Millisecond.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = FractionLocator(context, tokenText, timeStart),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if ((dateTime.RationalOffset ?? (decimal?)dateTime.DayOffset?.TotalHours) is { } offset)
                {
                    var decimalType = SystemTypes.DecimalType;
                    dateTimeLiteral.timezoneOffset = new Literal
                    {
                        value = offset.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TimezoneOffsetLocator(context, tokenText, timeStart),
                        resultTypeName = decimalType.name,
                        valueType = decimalType.name,
                        resultTypeSpecifier = decimalType,
                    };
                }

                return dateTimeLiteral;
            }
            else
            {
                return dateTimeLiteral.AddError($"Unparseable date/time literal '{dateText}'.", ErrorType.syntax);
            }

        }

        public override Expression VisitLongNumberLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.LongNumberLiteralContext context)
        {
            var valueText = context.GetText()[..^1];

            Literal literal;
            if (long.TryParse(valueText, out long longValue))
                literal = ElmFactory.Literal(longValue);
            else
            {
                literal = ElmFactory.Literal(valueText)
                                    .WithResultType(SystemTypes.LongType);
                literal.valueType = SystemTypes.LongType.name;
                if (CqlToElmOptions.ValidateLiterals ?? true)
                    literal.AddError($"Unparseable long literal {valueText}.", ErrorType.syntax);
            }
            return literal
                .WithLocator(context.Locator());
        }

        public override Expression VisitNullLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.NullLiteralContext context)
        {
            var @null = new Null
            {
                valueType = SystemTypes.AnyType.name,
            };

            return @null
                .WithLocator(context.Locator())
                .WithResultType(SystemTypes.AnyType);
        }

        public override Expression VisitNumberLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.NumberLiteralContext context)
        {
            var value = context.GetText();
            var literal = ParseNumberLiteral(value);
            return literal
                .WithLocator(context.Locator());
        }

        private Expression ParseNumberLiteral(string value)
        {
            var literal = new Literal
            {
                value = value,
            };
            NamedTypeSpecifier typeSpecifier;
            if (DecimalExpression.IsMatch(value))
            {
                var abs = value;
                if (abs.StartsWith('-'))
                    abs = abs[1..];
                var parts = abs.Split('.');

                if (CqlToElmOptions.ValidateLiterals ?? true)
                {
                    var integerPart = parts[0];
                    // Trailing zeros after the decimal point do not change the value.
                    var fractionPart = parts.Length > 1 ? parts[1].TrimEnd('0') : "";

                    // A .NET decimal is an integer of at most 96 bits scaled by at most 28 digits after the decimal
                    // point, so a literal beyond either cannot be represented exactly, although the reference translator
                    // accepts it.
                    if (fractionPart.Length > 28
                        || System.Numerics.BigInteger.Parse("0" + integerPart + fractionPart, CultureInfo.InvariantCulture) > MaxDecimalUnscaledValue)
                    {
                        literal.AddError("Decimal literals must be representable exactly: at most 28 digits after the decimal point, and at most 79228162514264337593543950335 when the decimal point is left out.", ErrorType.syntax);
                    }
                    else
                    {
                        if (fractionPart.Length > 8)
                        {
                            // The specification is not clear whether more than 8 digits after the decimal point are
                            // allowed: the table of primitive types and their ranges in the developer's guide (Table
                            // 3-G) gives Decimal a step of 10^-8, while the type reference has implementations support
                            // at least 8 and possibly more. The reference translator accepts them, so this is a
                            // warning, not an error.
                            literal.AddError("Decimal literals with more than 8 digits after the decimal point go beyond the scale the specification requires; equality and comparison use only the first 8 digits.",
                                ErrorType.syntax, ErrorSeverity.warning);
                        }

                        // A .NET decimal holds the value exactly here, so parsing it does not round. The reference
                        // translator accepts a literal above the specification's maximum as well, so this too is a
                        // warning, not an error.
                        if (decimal.Parse(abs, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) > SpecificationMaxDecimal)
                        {
                            literal.AddError("Decimal literals greater than 99999999999999999999.99999999 in magnitude go beyond the range the specification requires.",
                                ErrorType.syntax, ErrorSeverity.warning);
                        }
                    }
                }
                typeSpecifier = SystemTypes.DecimalType;
            }
            else if (int.TryParse(value, out var i))
                typeSpecifier = SystemTypes.IntegerType;
            else if (long.TryParse(value, out var l) && !(CqlToElmOptions.LongsRequireSuffix ?? true))
            {
                typeSpecifier = SystemTypes.LongType;
            }
            else if (CqlToElmOptions.ValidateLiterals ?? true)
                return literal.AddError($"Unparseable numeric literal '{value}'.", ErrorType.syntax);
            else
            {
                typeSpecifier = SystemTypes.AnyType;
            }
            literal.valueType = typeSpecifier.name;
            return literal
                .WithResultType(typeSpecifier);
        }

        public override Expression VisitParenthesizedTerm([Antlr4.Runtime.Misc.NotNull] cqlParser.ParenthesizedTermContext context) =>
            Visit(context.expression());

        //   | ('+' | '-') expressionTerm                                                    #polarityExpressionTerm
        public override Expression VisitPolarityExpressionTerm([Antlr4.Runtime.Misc.NotNull] cqlParser.PolarityExpressionTermContext context)
        {
            var text = context.GetText();
            // A minus sign directly before the digits of the minimum Integer or the minimum Long
            // makes one literal with them: the digits alone are one above the maximum of the type.
            var negatedDigits = text.StartsWith('-') ? text[1..].TrimStart('0') : null;
            if (negatedDigits == "2147483648")
                return ElmFactory.Literal(-2147483648)
                                 .WithLocator(context.Locator());
            else if (negatedDigits == "9223372036854775808L")
                return ElmFactory.Literal(-9223372036854775808L)
                                 .WithLocator(context.Locator());
            else if (text == "-99999999999999999999.99999999")
                return ElmFactory.Literal(-99999999999999999999.99999999m)
                                 .WithLocator(context.Locator());
            else
            {
                var sign = context.GetChild(0).GetText();
                var expression = Visit(context.expressionTerm());

                // A sign in front of a number literal is part of the literal. A literal that failed to parse
                // has no numeric type and already carries its own error, so it takes the sign as well.
                if (expression is Literal literal && !IsStringOrBoolean(literal) && !(sign == "-" && isMinimumOfItsType(literal)))
                {
                    literal.value = apply(sign, literal.value);
                    return literal;
                }
                else if (sign == "-")
                {
                    if (expression is Quantity quantity)
                    {
                        quantity.value *= -1;
                        return quantity;
                    }
                    else
                    {
                        return InvocationBuilder.Invoke(SystemLibrary.Negate, expression)
                            .WithLocator(context.Locator());
                    }
                }
                else
                {
                    // Unary plus has no ELM node: it takes the operand types of Negate and gives its operand back.
                    // An operand that fits several of them is fine, since no overload has to be chosen.
                    var match = InvocationBuilder.MatchSignature(SystemLibrary.Negate, expression);
                    if (match.Compatible || match.Flags.HasFlag(SignatureMatchFlags.Ambiguous))
                        return expression;
                    var error = new CqlToElmError
                    {
                        errorSeverity = ErrorSeverity.error,
                        errorSeveritySpecified = true,
                        errorType = ErrorType.semantic,
                        message = MessagingProvider.CouldNotResolveFunction(sign, expression),
                    };
                    error.TrySetPosition(context.Locator());
                    return expression.AddError(error);
                }

                static bool IsStringOrBoolean(Literal literal) =>
                    literal.resultTypeSpecifier is { } type
                    && (type.Equals(SystemTypes.StringType) || type.Equals(SystemTypes.BooleanType));

                // The minimum has no positive counterpart in its type, so its negation stays an
                // operation, which overflows, instead of a literal outside the range of the type.
                static bool isMinimumOfItsType(Literal literal) =>
                    literal.resultTypeSpecifier == SystemTypes.IntegerType && literal.value == "-2147483648"
                    || literal.resultTypeSpecifier == SystemTypes.LongType && literal.value == "-9223372036854775808";

                string apply(string polarity, string number)
                {
                    if (polarity == "-")
                    {
                        if (number.StartsWith("-"))
                        {
                            return number.Substring(1);
                        }
                        else
                        {
                            return "-" + number;
                        }
                    }
                    else
                    {
                        return number;
                    }
                }
            }
        }

        public override Expression VisitQuantityLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.QuantityLiteralContext context)
        {
            var (decimalValue, unit) = context.quantity().Parse();
            var quantity = new Quantity
            {
                localId = NextId(),
                locator = context.Locator(),
                value = decimalValue,
                unit = unit,
                valueSpecified = true,
            }.WithResultType(SystemTypes.QuantityType);
            return quantity;
        }

        public override Expression VisitQuantity([Antlr4.Runtime.Misc.NotNull] cqlParser.QuantityContext context)
        {
            var quantity = new Quantity();
            var unit = context.unit()?.GetText();
            if (string.IsNullOrWhiteSpace(unit))
            {
                quantity.AddError($"Unit is missing");
            }
            else
            {
                quantity.unit = unit ?? "1";
            }
            if (!decimal.TryParse(context.NUMBER().GetText(), out var value))
            {
                quantity.AddError($"Could not parse {context.NUMBER()} as a number.");
            }
            else
            {
                quantity.value = value;
                quantity.valueSpecified = true;
            }
            return quantity
                .WithLocator(context.Locator())
                .WithResultType(SystemTypes.QuantityType);
        }

        public override Expression VisitRatioLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.RatioLiteralContext context)
        {
            var ratioType = SystemTypes.RatioType;
            var quantityType = SystemTypes.QuantityType;
            var quantities = context.ratio().quantity();

            var (numValue, numUnit) = quantities[0].Parse();
            var (denomValue, denomUnit) = quantities[1].Parse();

            var ratio = new Ratio
            {
                localId = NextId(),
                locator = context.Locator(),
                resultTypeName = ratioType.name,
                resultTypeSpecifier = ratioType,
                numerator = new Quantity
                {
                    localId = NextId(),
                    locator = quantities[0].Locator(),
                    value = numValue,
                    unit = numUnit,
                    resultTypeName = quantityType.name,
                    resultTypeSpecifier = quantityType,
                    valueSpecified = true,
                },
                denominator = new Quantity
                {
                    localId = NextId(),
                    locator = quantities[1].Locator(),
                    value = denomValue,
                    unit = denomUnit,
                    resultTypeName = quantityType.name,
                    resultTypeSpecifier = quantityType,
                    valueSpecified = true,
                }
            };
            return ratio;
        }

        public override Expression VisitStringLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.StringLiteralContext context)
        {
            var value = context.STRING().ParseString();

            var literal = new Literal
            {
                value = value,
                valueType = SystemTypes.StringType.name,
            }.WithLocator(context.Locator()).WithResultType(SystemTypes.StringType);
            return literal;
        }

        public override Expression VisitTimeLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.TimeLiteralContext context)
        {
            var literalText = context.GetText()[2..];

            var timeLiteral = new Time
            {
                localId = NextId(),
                locator = context.Locator(),
            }.WithLocator(context.Locator()).WithResultType(SystemTypes.TimeType);

            if (TimeIso8601.TryParse(literalText, out var time))
            {
                var integerType = SystemTypes.IntegerType;
                // Token text: @Thh:mm:ss.fff, with the time components counted from the 'T'.
                var tokenText = context.GetText();
                const int timeStart = 1;
                timeLiteral.hour = new Literal
                {
                    value = time!.Hour.ToString(CultureInfo.InvariantCulture),
                    localId = NextId(),
                    locator = TokenSpanLocator(context, timeStart + 1, 2),
                    resultTypeName = integerType.name,
                    valueType = integerType.name,
                    resultTypeSpecifier = integerType,
                };
                if (time.Precision > Iso8601.DateTimePrecision.Hour && time.Minute.HasValue)
                    timeLiteral.minute = new Literal
                    {
                        value = time.Minute.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TokenSpanLocator(context, timeStart + 4, 2),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if (time.Precision > Iso8601.DateTimePrecision.Minute && time.Second.HasValue)
                    timeLiteral.second = new Literal
                    {
                        value = time.Second.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = TokenSpanLocator(context, timeStart + 7, 2),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };
                if (time.Precision > Iso8601.DateTimePrecision.Second && time.Millisecond.HasValue)
                    timeLiteral.millisecond = new Literal
                    {
                        value = time.Millisecond.Value.ToString(CultureInfo.InvariantCulture),
                        localId = NextId(),
                        locator = FractionLocator(context, tokenText, timeStart),
                        resultTypeName = integerType.name,
                        valueType = integerType.name,
                        resultTypeSpecifier = integerType,
                    };

                return timeLiteral;
            }
            else
            {
                return timeLiteral.AddError($"Unparseable time literal '{literalText}'.", ErrorType.syntax);
            }

        }

        //    : 'Tuple'? '{' (':' | (tupleElementSelector (',' tupleElementSelector)*)) '}'
        public override Expression VisitTupleSelector([Antlr4.Runtime.Misc.NotNull] cqlParser.TupleSelectorContext context)
        {
            var tupleElementContexts = context.tupleElementSelector();
            var tupleElements = tupleElementContexts
                .Select(tec => tec.Parse(this))
                .OrderBy(te => te.name)
                .ToArray();

            var tupleTypeElementDefs = tupleElements.Select(te => new TupleElementDefinition
            {
                name = te.name,
                elementType = te.value.resultTypeSpecifier,
            })
            .OrderBy(e=>e.name)
            .ToArray();

            var resultType = new TupleTypeSpecifier
            {
                element = tupleTypeElementDefs
            };

            var tuple = new Elm.Tuple
            {
                element = tupleElements
            }.WithLocator(context.Locator()).WithResultType(resultType);

            return tuple;
        }

        public override Expression VisitSimpleNumberLiteral([NotNull] cqlParser.SimpleNumberLiteralContext context)
        {
            var value = context.GetText();
            var literal = ParseNumberLiteral(value);
            return literal
                .WithLocator(context.Locator());
        }

        public override Expression VisitSimpleStringLiteral([NotNull] cqlParser.SimpleStringLiteralContext context)
        {
            var value = context.STRING().ParseString();

            var literal = new Literal
            {
                value = value,
                valueType = SystemTypes.StringType.name,
            }.WithLocator(context.Locator()).WithResultType(SystemTypes.StringType);
            return literal;
        }

    }
}
