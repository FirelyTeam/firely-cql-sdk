/*
 * Copyright (c) 2023, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Fhir.Metrics;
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
            var unitCompare = UnitComparer.Compare(x.unit, y.unit, precision);
            if (unitCompare == 0 || x.unit == "1" || y.unit == "1")
            {
                var valueComparison = ValueComparer.Compare(x.value, y.value, precision);
                return valueComparison;
            }

            // A calendar year or month has no UCUM length; see TryApplyCalendarDurationSemantics.
            if (!UcumConversionExtensions.TryApplyCalendarDurationSemantics(ref x, ref y, forEquivalence: false))
                return null;

            // redo the comparison. TryCanonicalize succeeds for any valid UCUM unit, so the
            // canonical units have to agree before the values may be compared: quantities of
            // different base metrics are incommensurable, and comparing their canonical values
            // would answer as if both were dimensionless (1 'cm' = 0.01 'g').
            if (x.TryCanonicalize(MetricService, out var left1)
                && y.TryCanonicalize(MetricService, out var right1)
                && left1!.unit == right1!.unit)
            {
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
            // evaluation of the whole define.
            return null;
        }

        protected override bool EquivalentValues(
            CqlQuantity x,
            CqlQuantity y,
            string? precision)
        {
            var unitCompare = UnitComparer.Equivalent(x!.unit, y!.unit, precision);
            if (unitCompare || x.unit == "1" || y.unit == "1")
            {
                var valueComparison = ValueComparer.Equivalent(x.value, y.value, precision);
                return valueComparison;
            }

            // A calendar year or month has no UCUM length; see TryApplyCalendarDurationSemantics.
            if (!UcumConversionExtensions.TryApplyCalendarDurationSemantics(ref x, ref y, forEquivalence: true))
                return false;

            // Spec §9.B: quantity equivalence considers unit conversion, so normalize the units
            // using UCUM and redo the comparison. The canonical units must agree for the same
            // reason they must in CompareValues, but where that method answers null, equivalence
            // never may -- it "will always return true or false": units that cannot be
            // canonicalized, or that canonicalize to different base metrics (incommensurable), are
            // simply not equivalent (spec example: 3.5 'cm2' ~ 3.5 'cm' is false).
            if (x.TryCanonicalize(MetricService, out var left1)
                && y.TryCanonicalize(MetricService, out var right1)
                && left1!.unit == right1!.unit)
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
            // Except) to deduplicate them. Value normalization covers the same-unit case, where
            // 1.0 'cm' and 1.00 'cm' are equal but have different decimal representations.
            //
            // Known hash-contract gaps (pre-existing, non-fixable without breaking the equality
            // semantics themselves):
            //   '1' unit wildcard: CompareValues treats unit '1' as matching any other unit, so
            //     (v, '1') equals (v, 'cm'), but their hashes differ. This is inherently
            //     non-transitive — (1,'1') equals both (1,'cm') and (1,'g') while those two are
            //     unequal — so no consistent hash exists for the '1' case.
            //   Rounding-based equivalence: EquivalentValues rounds to the least-precise operand,
            //     which is also non-transitive (0.15 ~ 0.2, 0.2 ~ 0.24, 0.15 !~ 0.24).
            //
            //   Calendar years and months: a year equals 12 months and 365 days, and a month 30 days,
            //     so 12 months equal a year but 360 days. No consistent hash exists for these either;
            //     the hash is taken over the UCUM units 'a' and 'mo', so a year or month can hash
            //     differently from the months or days it equals.
            //
            // Skip canonicalization for null/wildcard units: these can never benefit from unit
            // conversion (null has no UCUM meaning, '1' is already documented as unhashable above).
            if (value.unit != null && value.unit != "1" && value.TryCanonicalize(MetricService, out var canonical))
                return combine(canonical!.value, canonical.unit);

            // A unit UCUM cannot canonicalize -- and a quantity whose value or unit is null, which
            // this comparer does not treat as a null quantity -- must still hash without throwing.
            return combine(value.value, value.unit);

            static int combine(decimal? quantityValue, string? unit) =>
                HashCode.Combine(quantityValue is { } v ? NormalizeDecimalScale(v) : (decimal?)null, unit);
        }

    }
}
