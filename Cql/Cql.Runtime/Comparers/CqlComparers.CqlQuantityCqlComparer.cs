/*
 * Copyright (c) 2023, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Fhir.Metrics;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Conversion;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Comparers;

partial class CqlComparers
{
    /// <summary>
    /// A comparer that compares two <see cref="CqlQuantity"/> instances, possibly by normalizing their values
    /// using the UCUM system.
    /// </summary>
    private class CqlQuantityCqlComparer(
        CqlComparers valueComparer,
        ICqlComparer<string> unitComparer,
        IMetricService? metricService = null) :
        CqlComparer<CqlQuantity>(CqlComparerEqualsImplementation.Compare)
    {
        private CqlComparers ValueComparer { get; } = valueComparer ?? throw new ArgumentNullException(nameof(valueComparer));

        private ICqlComparer<string> UnitComparer { get; } = unitComparer ?? throw new ArgumentNullException(nameof(unitComparer));

        private IMetricService MetricService { get; } = metricService ?? UcumConversionExtensions.Default;

        protected override int? CompareValues(
            CqlQuantity x,
            CqlQuantity y,
            string? precision)
        {
            var unitCompare = UnitComparer.Compare(UnitOrDefault(x), UnitOrDefault(y), precision);
            if (unitCompare == 0 || IsExtreme(x) || IsExtreme(y))
            {
                var valueComparison = ValueComparer.Compare(x.value, y.value, precision);
                return valueComparison;
            }

            if (!HaveTheSameArbitraryUnits(UnitOrDefault(x), UnitOrDefault(y)))
                return null;

            // A calendar year or month has no UCUM length; see TryApplyCalendarDurationSemantics.
            if (!UcumConversionExtensions.TryApplyCalendarDurationSemantics(ref x, ref y, forEquivalence: false))
                return null;

            // redo the comparison. TryCanonicalize succeeds for any valid UCUM unit, so the
            // canonical units have to agree before the values may be compared: quantities of
            // different base metrics are incommensurable, and comparing their canonical values
            // would answer as if both were dimensionless (1 'cm' = 0.01 'g').
            if (TryCanonicalize(x, out var left1)
                && TryCanonicalize(y, out var right1)
                && left1.unit == right1.unit)
            {
                // The metric service compares the two values in one unit. A canonical value is in
                // base units, where a clinical value can lie below the digits that a comparison of
                // decimals reads: 0.25 'mg/d' is 0.0000000029 'g.s-1'.
                if (x.TryCompare(y, MetricService, out var order))
                    return order;

                var valueComparison = ValueComparer.Compare(left1.value!, right1.value!, precision);
                return valueComparison;
            }

            // Spec §9.B, stated identically for Equal, Less, Greater, LessOrEqual, GreaterOrEqual
            // and between: "For comparisons involving quantities, the dimensions of each quantity
            // must be the same, but not necessarily the unit. [...] Attempting to operate on
            // quantities with invalid units will result in a null." Units that do not reduce to a
            // shared base unit -- incommensurable ('cm' vs 'g') or not valid UCUM at all -- make
            // the comparison unknown, not an error: real measure logic compares dirty clinical
            // data (a '%' against a '/min'), which must degrade to null rather than abort the
            // evaluation of the whole define. The default unit '1' is no exception: it is
            // dimensionless, so a value without a unit is comparable with a '%' but not with a
            // 'mm[Hg]'. An arbitrary unit such as '[IU]' is commensurable with no other unit, so
            // it is comparable only with a unit that has the same arbitrary unit in it.
            return null;
        }

        protected override bool EquivalentValues(
            CqlQuantity x,
            CqlQuantity y,
            string? precision)
        {
            var unitCompare = UnitComparer.Equivalent(UnitOrDefault(x), UnitOrDefault(y), precision);
            if (unitCompare || IsExtreme(x) || IsExtreme(y))
            {
                var valueComparison = ValueComparer.Equivalent(x.value, y.value, precision);
                return valueComparison;
            }

            if (!HaveTheSameArbitraryUnits(UnitOrDefault(x), UnitOrDefault(y)))
                return false;

            // A calendar year or month has no UCUM length; see TryApplyCalendarDurationSemantics.
            if (!UcumConversionExtensions.TryApplyCalendarDurationSemantics(ref x, ref y, forEquivalence: true))
                return false;

            // Spec §9.B: quantity equivalence considers unit conversion, so normalize the units
            // using UCUM and redo the comparison. The canonical units must agree for the same
            // reason they must in CompareValues, but where that method answers null, equivalence
            // never may -- it "will always return true or false": units that cannot be
            // canonicalized, or that canonicalize to different base metrics (incommensurable), are
            // simply not equivalent (spec example: 3.5 'cm2' ~ 3.5 'cm' is false).
            if (TryCanonicalize(x, out var left1)
                && TryCanonicalize(y, out var right1)
                && left1.unit == right1.unit)
            {
                var valueComparison = ValueComparer.Equivalent(left1.value, right1.value, precision);
                return valueComparison;
            }

            return false;
        }

        protected override int GetHashCodeValue(CqlQuantity value)
        {
            // Both equality (CompareValues) and equivalence (EquivalentValues) canonicalize units,
            // so the hash has to be taken over the canonical form: 1 'cm' and 0.01 'm' are equal
            // and must land in the same bucket for the HashSet-based operators (Distinct, Union,
            // Except) to deduplicate them. The value is hashed by the comparer of decimals, which
            // compares it, so two values that are equal hash alike: 1.0 'cm' and 1.00 'cm', and
            // 1 '1' and 1 'mol/mol', whose canonical value differs from 1 beyond the digits a
            // comparison reads.
            //
            // Known hash-contract gaps (non-fixable without breaking the equality semantics
            // themselves):
            //   Rounding-based equivalence: EquivalentValues rounds to the least-precise operand,
            //     which is non-transitive (0.15 ~ 0.2, 0.2 ~ 0.24, 0.15 !~ 0.24).
            //   The maximum and the minimum Quantity equal a quantity of the same value in any unit,
            //     and those are unequal to each other.
            //
            // A calendar year equals 12 months, which UCUM's 'a' and 'mo' only match up to rounding,
            // so years are hashed as the months they equal.
            value = UcumConversionExtensions.CalendarYearsAsMonths(value);
            if (TryCanonicalize(value, out var canonical))
                return combine(canonical.value, canonical.unit);

            // A unit UCUM cannot canonicalize -- and a quantity whose value is null, which this
            // comparer does not treat as a null quantity -- must still hash without throwing.
            return combine(value.value, UnitOrDefault(value));

            int combine(decimal? quantityValue, string? unit) =>
                HashCode.Combine(quantityValue is { } v ? ValueComparer.GetHashCode(v) : (int?)null, unit);
        }

        /// <summary>
        /// The unit of <paramref name="quantity"/>, where a quantity without a unit has the default unit.
        /// </summary>
        /// <remarks>
        /// CQL 1.5.3, Logical Specification, Equal: "When a quantity has no units specified, it is treated
        /// as a quantity with the default unit ('1')."
        /// </remarks>
        private static string UnitOrDefault(CqlQuantity quantity) => quantity.unit ?? UCUMUnits.Default;

        /// <summary>
        /// Whether <paramref name="quantity"/> is the maximum or the minimum Quantity value.
        /// </summary>
        /// <remarks>
        /// CQL 1.5.3, Appendix B, maximum and minimum, give both the default unit. A null boundary of a
        /// closed interval stands for them whatever the unit of the other boundary, so this comparer
        /// compares them by value alone with a quantity of any unit. They are the only quantities it
        /// compares that way.
        /// </remarks>
        private static bool IsExtreme(CqlQuantity quantity) =>
            quantity.value is decimal.MaxValue or decimal.MinValue && UnitOrDefault(quantity) == UCUMUnits.Default;

        /// <summary>
        /// Canonicalizes <paramref name="quantity"/>, with a canonical unit that names the dimension
        /// only.
        /// </summary>
        /// <remarks>
        /// The metric service can keep the unity in a canonical unit: <c>'1'</c> for <c>'1'</c> and
        /// <c>'{score}'</c>, <c>'1-1'</c> for <c>'/{hpf}'</c>, <c>'1.m-3'</c> for <c>'{cells}/uL'</c>,
        /// while <c>'%'</c> gets an empty unit. The unity adds no dimension, so its terms are left out,
        /// and a dimensionless result gets the default unit.
        /// </remarks>
        private bool TryCanonicalize(CqlQuantity quantity, [NotNullWhen(true)] out CqlQuantity? canonical)
        {
            var unit = UnitOrDefault(quantity);
            if (unit == UCUMUnits.Default)
            {
                canonical = quantity.unit is null ? new CqlQuantity(quantity.value, unit) : quantity;
                return quantity.value is not null;
            }

            if (!quantity.TryCanonicalize(MetricService, out canonical))
                return false;

            var dimension = CanonicalUnitWithoutUnity(canonical!.unit!);
            if (!ReferenceEquals(dimension, canonical.unit))
                canonical = new CqlQuantity(canonical.value, dimension);
            return true;
        }
    }

    /// <summary>
    /// Removes the terms of the unity, such as <c>1</c> and <c>1-1</c>, from a canonical unit, whose
    /// terms are separated by a period. Gives the default unit when no term is left.
    /// </summary>
    internal static string CanonicalUnitWithoutUnity(string canonicalUnit)
    {
        if (canonicalUnit.Length == 0)
            return UCUMUnits.Default;
        if (canonicalUnit[0] != '1' && !canonicalUnit.Contains(".1", StringComparison.Ordinal))
            return canonicalUnit;

        var terms = canonicalUnit.Split('.');
        var kept = terms.Where(static term => !isUnity(term)).ToArray();
        return kept.Length == terms.Length ? canonicalUnit
            : kept.Length == 0 ? UCUMUnits.Default
            : string.Join('.', kept);

        // A term is a base unit followed by its exponent, and no UCUM base unit starts with a digit.
        static bool isUnity(string term) => term.Length > 0 && term[0] == '1';
    }

    /// <summary>
    /// The units marked as arbitrary (<c>isArbitrary="yes"</c>) in the UCUM essence file of the metric
    /// service.
    /// </summary>
    /// <remarks>
    /// UCUM, section 4.5, Arbitrary Units: "arbitrary units are not 'of any specific dimension' and are
    /// not 'commensurable with' any other unit."
    /// </remarks>
    internal static readonly IReadOnlySet<string> ArbitraryUnits = new HashSet<string>(StringComparer.Ordinal)
    {
        "[hp_X]", "[hp_C]", "[hp_M]", "[hp_Q]", "[kp_X]", "[kp_C]", "[kp_M]", "[kp_Q]", "[iU]", "[IU]", "[arb'U]",
        "[USP'U]", "[GPL'U]", "[MPL'U]", "[APL'U]", "[beth'U]", "[anti'Xa'U]", "[todd'U]", "[dye'U]", "[smgy'U]",
        "[bdsk'U]", "[ka'U]", "[knk'U]", "[mclg'U]", "[tb'U]", "[CCID_50]", "[TCID_50]", "[EID_50]", "[PFU]",
        "[FFU]", "[CFU]", "[BAU]", "[AU]", "[Amb'a'1'U]", "[PNU]", "[Lf]", "[D'ag'U]", "[FEU]", "[ELU]", "[EU]",
    };

    /// <summary>
    /// Whether two units have the same arbitrary units to the same power, or none: <c>'[IU]/L'</c> and
    /// <c>'[IU]/mL'</c> do, <c>'[IU]'</c> and <c>'1'</c> do not, and neither do <c>'[IU]'</c> and
    /// <c>'[arb'U]'</c>. An arbitrary unit that is divided by itself is gone: <c>'[IU]/[IU]'</c> has none.
    /// <c>'[iU]'</c> and <c>'[IU]'</c> are two spellings of the international unit.
    /// </summary>
    /// <remarks>
    /// The canonical unit of the metric service cannot answer this, since it has no base for an arbitrary
    /// unit. Parentheses are not read; the metric service has no canonical form for a unit with them.
    /// </remarks>
    internal static bool HaveTheSameArbitraryUnits(string left, string right)
    {
        if (!left.Contains('[') && !right.Contains('['))
            return true;

        var inLeft = arbitraryUnitsIn(left);
        var inRight = arbitraryUnitsIn(right);
        if (inLeft is null || inRight is null)
            return inLeft is null && inRight is null;
        return inLeft.Count == inRight.Count
               && inLeft.All(power => inRight.TryGetValue(power.Key, out var other) && other == power.Value);

        // Each arbitrary unit in the text with its power, or null when none is left.
        static Dictionary<string, int>? arbitraryUnitsIn(string unit)
        {
            Dictionary<string, int>? powers = null;
            var sign = 1;       // 1 for a term in the numerator, -1 for one in the denominator
            var position = 0;
            while (position < unit.Length)
            {
                switch (unit[position])
                {
                    // An annotation is free text, so a bracket inside one names no unit.
                    case '{':
                        var annotationEnd = unit.IndexOf('}', position);
                        position = annotationEnd < 0 ? unit.Length : annotationEnd + 1;
                        continue;
                    case '/':
                        sign = -1;
                        break;
                    case '.':
                        sign = 1;
                        break;
                    case '[':
                        var end = unit.IndexOf(']', position);
                        if (end < 0)
                        {
                            position = unit.Length;
                            continue;
                        }

                        var code = unit[position..(end + 1)];
                        position = end + 1;
                        var exponent = readExponent(unit, ref position);
                        if (ArbitraryUnits.Contains(code))
                        {
                            if (code == "[iU]")
                                code = "[IU]";
                            powers ??= new(StringComparer.Ordinal);
                            var power = powers.GetValueOrDefault(code) + sign * exponent;
                            if (power == 0)
                                powers.Remove(code);
                            else
                                powers[code] = power;
                        }

                        continue;
                }

                position++;
            }

            return powers is { Count: > 0 } ? powers : null;
        }

        static int readExponent(string unit, ref int position)
        {
            var start = position;
            if (position < unit.Length && unit[position] is '+' or '-')
                position++;
            var digits = position;
            while (position < unit.Length && char.IsAsciiDigit(unit[position]))
                position++;
            if (position == digits)
            {
                position = start;
                return 1;
            }

            return int.TryParse(unit.AsSpan(start, position - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var exponent)
                ? exponent
                : 1;
        }
    }
}
