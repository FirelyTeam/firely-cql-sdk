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
    /// annotation and an exponent. The terms of the right operand are folded into those of the left operand:
    /// </para>
    /// <list type="bullet">
    /// <item>a term with the same unit adds its exponent (subtracts it for a division);</item>
    /// <item>a term with another unit of the same dimension (<c>'m'</c> and <c>'cm'</c>) is first converted to the
    /// most granular of the two units, which scales the value; when neither is more granular, the left operand's unit
    /// is kept;</item>
    /// <item>any other term is appended.</item>
    /// </list>
    /// <para>
    /// A term whose exponent becomes 0 drops out, and the unit is <c>'1'</c> when none remain. Units without a
    /// dimension (<c>'%'</c>, <c>'[IU]'</c>, <c>'{cells}'</c>) are only combined with the same unit, never converted
    /// into each other.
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
            if (!UnitParser.TryParse(leftUnit, negate: false, terms)
                || !UnitParser.TryParse(rightUnit, negate: divide, rightTerms))
            {
                return false;
            }

            Dictionary<string, string> canonicalUnits = new(StringComparer.Ordinal);
            if (!tryCanonicalizeAll(terms) || !tryCanonicalizeAll(rightTerms))
                return false;

            decimal value = divide ? leftValue / rightValue : leftValue * rightValue;

            foreach (var rightTerm in rightTerms)
                value = Fold(service, terms, canonicalUnits, rightTerm, value);

            result = (value, Format(terms));
            return true;

            bool tryCanonicalizeAll(List<Term> unitTerms)
            {
                foreach (var term in unitTerms)
                {
                    if (canonicalUnits.ContainsKey(term.Symbol))
                        continue;

                    if (!service.TryCanonicalize(("1", term.Symbol, UcumConversionExtensions.UcumSystemUrl), out var canonical))
                        return false;

                    canonicalUnits[term.Symbol] = canonical!.Value.unit;
                }

                return true;
            }
        }

        /// <summary>
        /// Folds <paramref name="incoming"/> into <paramref name="terms"/> and returns the value, scaled when a term
        /// had to be converted to another unit.
        /// </summary>
        private static decimal Fold(
            M.IMetricService service,
            List<Term> terms,
            Dictionary<string, string> canonicalUnits,
            Term incoming,
            decimal value)
        {
            int sameUnit = terms.FindIndex(t => t.Symbol == incoming.Symbol);
            if (sameUnit >= 0)
            {
                terms[sameUnit] = terms[sameUnit].WithExponent(terms[sameUnit].Exponent + incoming.Exponent);
                return value;
            }

            string canonicalUnit = canonicalUnits[incoming.Symbol];
            if (!IsDimensionless(canonicalUnit))
            {
                for (int i = 0; i < terms.Count; i++)
                {
                    var existing = terms[i];
                    if (canonicalUnits[existing.Symbol] != canonicalUnit
                        || !TryGetFactor(service, existing.Symbol, incoming.Symbol, out var existingToIncoming)
                        || !TryGetFactor(service, incoming.Symbol, existing.Symbol, out var incomingToExisting))
                    {
                        continue;
                    }

                    if (existingToIncoming > 1m)
                    {
                        // The incoming unit is the most granular one: the existing term moves to it.
                        value = Scale(value, existingToIncoming, existing.Exponent);
                        terms[i] = incoming.WithExponent(existing.Exponent + incoming.Exponent);
                    }
                    else
                    {
                        value = Scale(value, incomingToExisting, incoming.Exponent);
                        terms[i] = existing.WithExponent(existing.Exponent + incoming.Exponent);
                    }

                    return value;
                }
            }

            terms.Add(incoming);
            return value;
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

        private static decimal Scale(decimal value, decimal factor, int exponent)
        {
            for (int i = Math.Abs(exponent); i > 0; i--)
                value = exponent > 0 ? value * factor : value / factor;

            return value;
        }

        private static string Format(List<Term> terms)
        {
            StringBuilder unit = new();
            foreach (var term in terms)
            {
                if (term.Exponent <= 0)
                    continue;

                if (unit.Length > 0)
                    unit.Append('.');
                term.AppendTo(unit, '.');
            }

            foreach (var term in terms)
            {
                if (term.Exponent >= 0)
                    continue;

                unit.Append('/');
                term.AppendTo(unit, '/');
            }

            return unit.Length == 0 ? UCUMUnits.Default : unit.ToString();
        }

        /// <summary>
        /// One factor of a unit: a simple unit and an annotation, of which one may be empty, raised to an exponent.
        /// </summary>
        private readonly record struct Term(string Unit, string Annotation, int Exponent)
        {
            /// <summary>The term without its exponent, which is itself a valid UCUM unit.</summary>
            public string Symbol => Unit + Annotation;

            public Term WithExponent(int exponent) => this with { Exponent = exponent };

            /// <summary>
            /// Writes the term with the absolute value of its exponent. An annotation without a unit cannot carry an
            /// exponent, so it is repeated instead, joined by <paramref name="separator"/>.
            /// </summary>
            public void AppendTo(StringBuilder builder, char separator)
            {
                int exponent = Math.Abs(Exponent);
                if (Unit.Length == 0)
                {
                    for (int i = 0; i < exponent; i++)
                    {
                        if (i > 0)
                            builder.Append(separator);
                        builder.Append(Annotation);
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
        /// Reads a UCUM unit expression into its terms. It does not check that the simple units exist; a number as a
        /// factor (<c>'12.h'</c>) other than 1 is not supported.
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
            /// Adds the terms of <paramref name="unit"/> to <paramref name="terms"/>, with their exponents negated
            /// when <paramref name="negate"/> is set. Terms with the same unit are merged.
            /// </summary>
            public static bool TryParse(string unit, bool negate, List<Term> terms)
            {
                UnitParser parser = new(unit, terms);
                return parser.TryParseTerm(negate ? -1 : 1) && parser._position == parser._text.Length;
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
                        // A number on its own is a factor. Only the unity, which changes nothing, is read.
                        return body is "1" && annotation.Length == 0;
                    }

                    int exponentStart = unitLength;
                    if (body[unitLength - 1] is '+' or '-')
                        unitLength--;

                    if (unitLength == 0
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
