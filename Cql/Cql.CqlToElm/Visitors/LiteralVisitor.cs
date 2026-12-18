/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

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
                if (dateTime.RationalOffset.HasValue)
                {
                    var decimalType = SystemTypes.DecimalType;
                    dateTimeLiteral.timezoneOffset = new Literal
                    {
                        value = dateTime.RationalOffset.Value.ToString(CultureInfo.InvariantCulture),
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
            if (long.TryParse(valueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longValue))
                literal = ElmFactory.Literal(longValue);
            else
            {
                literal = ElmFactory.Literal(valueText)
                                    .WithResultType(SystemTypes.LongType);
                literal.valueType = SystemTypes.LongType.name;
                // No execution environment can hold a Long outside the range of a long, so this is an error whatever
                // ValidateLiterals says.
                literal.AddError($"Unparseable long literal '{valueText}'.");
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
                // C# generation reads the text of a Decimal literal into a .NET decimal, so a value it cannot hold is
                // an error whatever ValidateLiterals says; CheckDecimalLimits leaves only its warnings to that option.
                CheckDecimalLimits(literal, value.TrimStart('-'), "Decimal literals");
                typeSpecifier = SystemTypes.DecimalType;
            }
            else if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                typeSpecifier = SystemTypes.IntegerType;
            else if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) && !(CqlToElmOptions.LongsRequireSuffix ?? true))
            {
                typeSpecifier = SystemTypes.LongType;
            }
            else
                // A number that does not fit its type cannot be held by any execution environment, so this is an error
                // whatever ValidateLiterals says. The literal is left without a type.
                return literal.AddError($"Unparseable numeric literal '{value}'.");
            literal.valueType = typeSpecifier.name;
            return literal
                .WithResultType(typeSpecifier);
        }

        /// <summary>
        /// Checks the text of an unsigned decimal number against the limits of a Decimal, and adds the diagnostics to
        /// <paramref name="element"/>, starting each message with <paramref name="subject"/>. It is an error when a
        /// .NET decimal cannot hold the value exactly, whatever <see cref="CqlToElmOptions.ValidateLiterals"/> says.
        /// Otherwise, under <see cref="CqlToElmOptions.ValidateLiterals"/>, more than 8 digits after the decimal point
        /// and a value above the specification's maximum are each a warning.
        /// </summary>
        /// <returns>Whether a .NET decimal holds the value exactly.</returns>
        private bool CheckDecimalLimits(Element element, string unsignedText, string subject)
        {
            var parts = unsignedText.Split('.');
            var integerPart = parts[0];
            // Trailing zeros after the decimal point do not change the value.
            var fractionPart = parts.Length > 1 ? parts[1].TrimEnd('0') : "";

            // A .NET decimal is an integer of at most 96 bits scaled by at most 28 digits after the decimal point, so
            // a number beyond either cannot be represented exactly, although the reference translator accepts it.
            if (fractionPart.Length > 28
                || System.Numerics.BigInteger.Parse("0" + integerPart + fractionPart, CultureInfo.InvariantCulture) > MaxDecimalUnscaledValue)
            {
                element.AddError($"{subject} must be representable exactly: at most 28 digits after the decimal point, and at most 79228162514264337593543950335 when the decimal point is left out.", ErrorType.syntax);
                return false;
            }

            if (!(CqlToElmOptions.ValidateLiterals ?? true))
                return true;

            if (fractionPart.Length > 8)
            {
                // The specification is not clear whether more than 8 digits after the decimal point are allowed: the
                // table of primitive types and their ranges in the developer's guide (Table 3-G) gives Decimal a step
                // of 10^-8, while the type reference has implementations support at least 8 and possibly more. The
                // reference translator accepts them, so this is a warning, not an error.
                element.AddError($"{subject} with more than 8 digits after the decimal point go beyond the scale the specification requires; equality and comparison use only the first 8 digits.",
                    ErrorType.syntax, ErrorSeverity.warning);
            }

            // A .NET decimal holds the value exactly here, so parsing it does not round. The reference translator
            // accepts a value above the specification's maximum as well, so this too is a warning, not an error.
            if (decimal.Parse(unsignedText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) > SpecificationMaxDecimal)
            {
                element.AddError($"{subject} greater than 99999999999999999999.99999999 in magnitude go beyond the range the specification requires.",
                    ErrorType.syntax, ErrorSeverity.warning);
            }
            return true;
        }

        /// <summary>
        /// The quantity that <paramref name="context"/> stands for, located at it and numbered. A value that a .NET decimal cannot
        /// hold exactly is an error on the quantity, which is then left without a value.
        /// </summary>
        /// <remarks>
        /// Every path that turns a quantity into ELM builds it here, so the same text gives the same ELM wherever it
        /// appears: a quantity literal, a ratio, a <c>within</c> or <c>before</c>/<c>after</c> offset, or the
        /// <c>starting</c> value of an aggregate. The unit is the one <see cref="TerminalParsers.Parse(cqlParser.QuantityContext)"/>
        /// gives: without its quotes, and <c>'1'</c> when there is none.
        /// </remarks>
        private Quantity ParseQuantity(cqlParser.QuantityContext context)
        {
            var (valueText, unit) = context.Parse();
            var quantity = new Quantity
            {
                unit = unit,
            }
            .WithLocator(context.Locator())
            .WithResultType(SystemTypes.QuantityType);
            SetQuantityValue(quantity, valueText);
            return quantity;
        }

        /// <summary>
        /// Sets the value of <paramref name="quantity"/> to the unsigned number <paramref name="valueText"/>, parsed
        /// independently of culture, or leaves it without a value and adds the error when a .NET decimal cannot hold
        /// it exactly (see <see cref="CheckDecimalLimits"/>).
        /// </summary>
        private void SetQuantityValue(Quantity quantity, string valueText)
        {
            if (CheckDecimalLimits(quantity, valueText, "Quantity values"))
            {
                quantity.value = decimal.Parse(valueText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
                quantity.valueSpecified = true;
            }
        }

        public override Expression VisitParenthesizedTerm([Antlr4.Runtime.Misc.NotNull] cqlParser.ParenthesizedTermContext context) =>
            Visit(context.expression());

        //   | ('+' | '-') expressionTerm                                                    #polarityExpressionTerm
        public override Expression VisitPolarityExpressionTerm([Antlr4.Runtime.Misc.NotNull] cqlParser.PolarityExpressionTermContext context)
        {
            var text = context.GetText();
            if (context.GetChild(0).GetText() == "-" && NegatedMinimum(context.expressionTerm()) is { } minimum)
                return minimum.WithLocator(context.Locator());
            else if (text == "-99999999999999999999.99999999")
                return ElmFactory.Literal(-99999999999999999999.99999999m)
                                 .WithLocator(context.Locator());
            else
            {
                var sign = context.GetChild(0).GetText();
                var expression = Visit(context.expressionTerm());

                if (expression is Literal literal)
                {
                    var signed = apply(sign, literal.value);
                    // Negating the minimum Integer or Long gives a value its type cannot hold, so it stays a Negate,
                    // which evaluates to null, rather than becoming a literal out of range. A literal already out of
                    // range has its error, and takes the sign.
                    if (fitsItsType(literal, literal.value) && !fitsItsType(literal, signed))
                        return new Negate
                        {
                            operand = literal,
                        }
                        .WithLocator(context.Locator())
                        .WithResultType(literal.resultTypeSpecifier);
                    literal.value = signed;
                    // An error of the literal, such as a number out of range, is about the signed number, so it is
                    // located at the sign as well.
                    foreach (var error in literal.annotation?.OfType<CqlToElmError>() ?? [])
                        error.TrySetPosition(context.Locator());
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
                        return new Negate
                        {
                            operand = expression,
                        }
                        .WithLocator(context.Locator())
                        .WithResultType(expression.resultTypeSpecifier);
                    }
                }
                else return expression;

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

                static bool fitsItsType(Literal literal, string value) =>
                    literal.valueType == SystemTypes.IntegerType.name
                        ? int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)
                        : literal.valueType != SystemTypes.LongType.name
                          || long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
            }
        }

        /// <summary>
        /// The minimum Integer or Long when <paramref name="operand"/> of a <c>-</c> is the number that, negated, gives
        /// it: a number literal, possibly in parentheses, whose value is one more than the maximum of its type.
        /// Negating it would go out of range, so the signed number is the literal. The value decides, not how it is
        /// written, so leading zeros and parentheses are allowed. An unsuffixed number is a Long only when
        /// <see cref="CqlToElmOptions.LongsRequireSuffix"/> is off.
        /// </summary>
        private Literal? NegatedMinimum(cqlParser.ExpressionTermContext operand)
        {
            while (operand is cqlParser.TermExpressionTermContext termContext)
            {
                switch (termContext.term())
                {
                    case cqlParser.ParenthesizedTermContext { } parenthesized
                        when parenthesized.expression() is cqlParser.TermExpressionContext inner:
                        operand = inner.expressionTerm();
                        continue;
                    case cqlParser.LiteralTermContext { } literalTerm:
                        return literalTerm.literal() switch
                        {
                            cqlParser.LongNumberLiteralContext longNumber
                                when long.TryParse("-" + longNumber.GetText()[..^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                                     && value == long.MinValue
                                => ElmFactory.Literal(long.MinValue),
                            cqlParser.NumberLiteralContext number
                                when int.TryParse("-" + number.GetText(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                                     && value == int.MinValue
                                => ElmFactory.Literal(int.MinValue),
                            cqlParser.NumberLiteralContext number
                                when !(CqlToElmOptions.LongsRequireSuffix ?? true)
                                     && long.TryParse("-" + number.GetText(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                                     && value == long.MinValue
                                => ElmFactory.Literal(long.MinValue),
                            _ => null,
                        };
                    default:
                        return null;
                }
            }
            return null;
        }

        public override Expression VisitQuantityLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.QuantityLiteralContext context) =>
            ParseQuantity(context.quantity());

        public override Expression VisitQuantity([Antlr4.Runtime.Misc.NotNull] cqlParser.QuantityContext context) =>
            ParseQuantity(context);

        public override Expression VisitRatioLiteral([Antlr4.Runtime.Misc.NotNull] cqlParser.RatioLiteralContext context)
        {
            var ratioType = SystemTypes.RatioType;
            var quantities = context.ratio().quantity();

            var ratioId = NextId();
            var numerator = ParseQuantity(quantities[0]);
            var denominator = ParseQuantity(quantities[1]);

            var ratio = new Ratio
            {
                localId = ratioId,
                locator = context.Locator(),
                resultTypeName = ratioType.name,
                resultTypeSpecifier = ratioType,
                numerator = numerator,
                denominator = denominator,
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
