/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using M = Fhir.Metrics;

namespace Hl7.Cql.Conversion
{
    /// <summary>
    /// Multiplies and divides quantities in the units of their operands: <c>2 'cm' * 3 'cm'</c> is <c>6 'cm2'</c> and
    /// <c>5 'mg' / 1 'd'</c> is <c>5 'mg/d'</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A unit is read as a product of terms, each a UCUM simple unit (an atom with an optional prefix), an optional
    /// annotation and an exponent. A whole number written as a factor, as in <c>'10.L/min'</c> or <c>'mg/(8.h)'</c>,
    /// is a term as well, and parentheses group the terms they hold.
    /// </para>
    /// <list type="number">
    /// <item>When the complete units of the operands are commensurable (<c>'m'</c> and <c>'cm'</c>, <c>'km/g'</c> and
    /// <c>'m/mg'</c>), the value in the less granular unit is converted to the most granular one, and both operands
    /// count as having that unit. When neither is more granular, that is the left operand's unit. Number factors
    /// count towards the size of a unit, so <c>'L/min'</c> is more granular than <c>'10.L/min'</c>. Single terms of
    /// units that are not commensurable as a whole are never converted.</item>
    /// <item>The terms are combined: a term of the right operand with the same unit as a term of the left operand
    /// adds its exponent (subtracts it for a division), any other term is appended. A term whose exponent becomes 0
    /// drops out, and the unit is <c>'1'</c> when none remain.</item>
    /// </list>
    /// <para>
    /// Units without a dimension (<c>'%'</c>, <c>'[IU]'</c>, <c>'{cells}'</c>) are not converted into each other.
    /// </para>
    /// </remarks>
    internal static class UcumUnitAlgebra
    {
        /// <summary>
        /// Multiplies two quantities in their operand units.
        /// </summary>
        /// <returns>
        /// <see langword="false"/> when a unit cannot be read as a product of valid UCUM simple units, in which case
        /// the caller decides what to do with the operands.
        /// </returns>
        /// <exception cref="OverflowException">The resulting value is outside the range of <see cref="decimal"/>.</exception>
        internal static bool TryMultiply(
            M.IMetricService service,
            decimal leftValue, string leftUnit,
            decimal rightValue, string rightUnit,
            out (decimal value, string unit) result) =>
            TryCombine(service, leftValue, leftUnit, rightValue, rightUnit, divide: false, out result);

        /// <summary>
        /// Divides two quantities in their operand units. The divisor's value must not be 0.
        /// </summary>
        /// <inheritdoc cref="TryMultiply" path="/returns"/>
        /// <exception cref="OverflowException">The resulting value is outside the range of <see cref="decimal"/>.</exception>
        internal static bool TryDivide(
            M.IMetricService service,
            decimal leftValue, string leftUnit,
            decimal rightValue, string rightUnit,
            out (decimal value, string unit) result) =>
            TryCombine(service, leftValue, leftUnit, rightValue, rightUnit, divide: true, out result);

        private static bool TryCombine(
            M.IMetricService service,
            decimal leftValue, string leftUnit,
            decimal rightValue, string rightUnit,
            bool divide,
            out (decimal value, string unit) result)
        {
            result = default;

            List<Term> terms = [];
            List<Term> rightTerms = [];
            if (!UnitParser.TryParse(leftUnit, terms)
                || !UnitParser.TryParse(rightUnit, rightTerms))
            {
                return false;
            }

            bool leftHasDimension = false;
            bool rightHasDimension = false;
            if (!tryValidate(terms, ref leftHasDimension) || !tryValidate(rightTerms, ref rightHasDimension))
                return false;

            if (leftHasDimension
                && rightHasDimension
                && leftUnit != rightUnit
                && tryGetFactors(out var leftToRight, out var rightToLeft))
            {
                if (leftToRight > 1m)
                {
                    // The right operand's unit is the most granular one.
                    leftValue *= leftToRight;
                    terms = [.. rightTerms];
                }
                else
                {
                    rightValue *= rightToLeft;
                    rightTerms = [.. terms];
                }
            }

            foreach (var rightTerm in rightTerms)
            {
                int exponent = divide ? -rightTerm.Exponent : rightTerm.Exponent;
                int sameUnit = terms.FindIndex(t => t.Symbol == rightTerm.Symbol);
                if (sameUnit >= 0)
                    terms[sameUnit] = terms[sameUnit].WithExponent(terms[sameUnit].Exponent + exponent);
                else
                    terms.Add(rightTerm.WithExponent(exponent));
            }

            result = (divide ? leftValue / rightValue : leftValue * rightValue, Format(terms));
            return true;

            // The metric service is asked about the units without their number factors and parentheses, which it
            // need not be able to read. The number factors are applied here.
            bool tryGetFactors(out decimal leftToRightFactor, out decimal rightToLeftFactor)
            {
                leftToRightFactor = rightToLeftFactor = 0m;
                string leftSimpleUnits = Format(terms, includeNumbers: false);
                string rightSimpleUnits = Format(rightTerms, includeNumbers: false);
                if (!TryGetFactor(service, leftSimpleUnits, rightSimpleUnits, out var simpleLeftToRight)
                    || !TryGetFactor(service, rightSimpleUnits, leftSimpleUnits, out var simpleRightToLeft))
                {
                    return false;
                }

                try
                {
                    var left = NumberFactor(terms);
                    var right = NumberFactor(rightTerms);
                    leftToRightFactor = simpleLeftToRight * (left.numerator * right.denominator) / (left.denominator * right.numerator);
                    rightToLeftFactor = simpleRightToLeft * (right.numerator * left.denominator) / (right.denominator * left.numerator);
                    return true;
                }
                catch (OverflowException)
                {
                    // A factor outside the range of Decimal cannot be applied, so the units are left as they are.
                    return false;
                }
            }

            bool tryValidate(List<Term> unitTerms, ref bool hasDimension)
            {
                foreach (var term in unitTerms)
                {
                    if (term.IsNumber)
                        continue;

                    if (!service.TryCanonicalize(("1", term.Symbol, UcumConversionExtensions.UcumSystemUrl), out var canonical))
                        return false;

                    hasDimension |= !IsDimensionless(canonical!.Value.unit);
                }

                return true;
            }
        }

        /// <summary>
        /// A canonical unit without any base unit in it, however the metric service writes that: empty, <c>1</c> or
        /// a product of unities.
        /// </summary>
        private static bool IsDimensionless(string canonicalUnit)
        {
            foreach (char c in canonicalUnit)
            {
                if (!char.IsAsciiDigit(c) && c is not ('.' or '-' or '+'))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// The number of <paramref name="toUnit"/> in one <paramref name="fromUnit"/>, when the two are proportional.
        /// Units on a scale with an offset, such as degrees Celsius, have no such factor.
        /// </summary>
        private static bool TryGetFactor(M.IMetricService service, string fromUnit, string toUnit, out decimal factor)
        {
            factor = 0m;
            if (!tryConvert("1", out decimal one) || !tryConvert("2", out decimal two) || one <= 0m)
                return false;

            if (Math.Abs(two - 2m * one) > one * 0.000000001m)
                return false;

            // Without trailing zeros, so that the scale of the result follows the operands and not the factor.
            factor = one / 1.0000000000000000000000000000m;
            return true;

            bool tryConvert(string amount, out decimal converted)
            {
                converted = 0m;
                try
                {
                    return service.TryConvertTo((amount, fromUnit, UcumConversionExtensions.UcumSystemUrl), toUnit, out var result)
                           && decimal.TryParse(result!.Value.value, NumberStyles.Float, CultureInfo.InvariantCulture, out converted);
                }
                catch (OverflowException)
                {
                    // A factor outside the range of Decimal cannot be applied, so the units are left as they are.
                    return false;
                }
            }
        }

        /// <summary>
        /// The product of the number factors among <paramref name="terms"/>, each raised to its exponent, as a
        /// fraction of whole numbers.
        /// </summary>
        /// <exception cref="OverflowException">A product is outside the range of <see cref="decimal"/>.</exception>
        private static (decimal numerator, decimal denominator) NumberFactor(List<Term> terms)
        {
            decimal numerator = 1m;
            decimal denominator = 1m;
            foreach (var term in terms)
            {
                if (!term.IsNumber)
                    continue;

                decimal number = decimal.Parse(term.Unit, NumberStyles.None, CultureInfo.InvariantCulture);
                for (int i = 0; i < term.Exponent; i++)
                    numerator *= number;

                for (int i = 0; i > term.Exponent; i--)
                    denominator *= number;
            }

            return (numerator, denominator);
        }

        private static string Format(List<Term> terms, bool includeNumbers = true)
        {
            StringBuilder unit = new();
            foreach (var term in terms)
            {
                if (term.Exponent <= 0 || (term.IsNumber && !includeNumbers))
                    continue;

                if (unit.Length > 0)
                    unit.Append('.');
                term.AppendTo(unit, '.');
            }

            foreach (var term in terms)
            {
                if (term.Exponent >= 0 || (term.IsNumber && !includeNumbers))
                    continue;

                unit.Append('/');
                term.AppendTo(unit, '/');
            }

            return unit.Length == 0 ? UCUMUnits.Default : unit.ToString();
        }

        /// <summary>
        /// One factor of a unit: a simple unit and an annotation, of which one may be empty, raised to an exponent.
        /// A whole number is a term with the digits as its unit.
        /// </summary>
        private readonly record struct Term(string Unit, string Annotation, int Exponent)
        {
            /// <summary>The term without its exponent, which is itself a valid UCUM unit.</summary>
            public string Symbol => Unit + Annotation;

            /// <summary>Whether the term is a whole number instead of a unit.</summary>
            public bool IsNumber => Annotation.Length == 0 && Unit.Length > 0 && Unit.AsSpan().IndexOfAnyExceptInRange('0', '9') < 0;

            public Term WithExponent(int exponent) => this with { Exponent = exponent };

            /// <summary>
            /// Writes the term with the absolute value of its exponent. An annotation without a unit and a number
            /// cannot carry an exponent, so they are repeated instead, joined by <paramref name="separator"/>.
            /// </summary>
            public void AppendTo(StringBuilder builder, char separator)
            {
                int exponent = Math.Abs(Exponent);
                if (Unit.Length == 0 || IsNumber)
                {
                    for (int i = 0; i < exponent; i++)
                    {
                        if (i > 0)
                            builder.Append(separator);
                        builder.Append(Symbol);
                    }

                    return;
                }

                builder.Append(Unit);
                if (exponent != 1)
                    builder.Append(exponent.ToString(CultureInfo.InvariantCulture));
                builder.Append(Annotation);
            }
        }

        /// <summary>
        /// Reads a UCUM unit expression into its terms. It does not check that the simple units exist.
        /// </summary>
        private ref struct UnitParser
        {
            private readonly ReadOnlySpan<char> _text;
            private readonly List<Term> _terms;
            private int _position;

            private UnitParser(ReadOnlySpan<char> text, List<Term> terms)
            {
                _text = text;
                _terms = terms;
                _position = 0;
            }

            /// <summary>
            /// Adds the terms of <paramref name="unit"/> to <paramref name="terms"/>. Terms with the same unit are
            /// merged.
            /// </summary>
            public static bool TryParse(string unit, List<Term> terms)
            {
                UnitParser parser = new(unit, terms);
                return parser.TryParseTerm(1) && parser._position == parser._text.Length;
            }

            private bool TryParseTerm(int sign)
            {
                int componentSign = sign;
                if (TryRead('/'))
                    componentSign = -sign;

                while (true)
                {
                    if (!TryParseComponent(componentSign))
                        return false;

                    if (TryRead('.'))
                        componentSign = sign;
                    else if (TryRead('/'))
                        componentSign = -sign;
                    else
                        return true;
                }
            }

            private bool TryParseComponent(int sign)
            {
                if (TryRead('('))
                    return TryParseTerm(sign) && TryRead(')');

                int start = _position;
                while (_position < _text.Length && _text[_position] is not ('.' or '/' or '(' or ')' or '{'))
                {
                    if (_text[_position] == '[' && !TrySkipTo(']'))
                        return false;

                    _position++;
                }

                var body = _text[start.._position];

                int annotationStart = _position;
                if (_position < _text.Length && _text[_position] == '{')
                {
                    if (!TrySkipTo('}'))
                        return false;

                    _position++;
                }

                string annotation = _text[annotationStart.._position].ToString();

                int unitLength = body.Length;
                while (unitLength > 0 && char.IsAsciiDigit(body[unitLength - 1]))
                    unitLength--;

                int exponent = 1;
                if (unitLength < body.Length)
                {
                    if (unitLength == 0)
                    {
                        // A number on its own is a factor. The unity changes nothing.
                        if (annotation.Length > 0
                            || !decimal.TryParse(body, NumberStyles.None, CultureInfo.InvariantCulture, out decimal number)
                            || number == 0m)
                        {
                            return false;
                        }

                        if (number != 1m)
                            Add(new Term(body.ToString(), "", sign));

                        return true;
                    }

                    int exponentStart = unitLength;
                    if (body[unitLength - 1] is '+' or '-')
                        unitLength--;

                    // A number cannot carry an exponent.
                    if (unitLength == 0
                        || body[..unitLength].IndexOfAnyExceptInRange('0', '9') < 0
                        || !int.TryParse(body[exponentStart..], NumberStyles.None, CultureInfo.InvariantCulture, out exponent)
                        || exponent == 0)
                    {
                        return false;
                    }

                    if (body[unitLength] == '-')
                        exponent = -exponent;
                }

                if (unitLength == 0 && annotation.Length == 0)
                    return false;

                Add(new Term(body[..unitLength].ToString(), annotation, sign * exponent));
                return true;
            }

            private void Add(Term term)
            {
                string symbol = term.Symbol;
                for (int i = 0; i < _terms.Count; i++)
                {
                    if (_terms[i].Symbol == symbol)
                    {
                        _terms[i] = _terms[i].WithExponent(_terms[i].Exponent + term.Exponent);
                        return;
                    }
                }

                _terms.Add(term);
            }

            private bool TryRead(char expected)
            {
                if (_position < _text.Length && _text[_position] == expected)
                {
                    _position++;
                    return true;
                }

                return false;
            }

            /// <summary>Moves to the next <paramref name="closing"/> character, which must exist.</summary>
            private bool TrySkipTo(char closing)
            {
                int offset = _text[_position..].IndexOf(closing);
                if (offset < 0)
                    return false;

                _position += offset;
                return true;
            }
        }
    }
}
