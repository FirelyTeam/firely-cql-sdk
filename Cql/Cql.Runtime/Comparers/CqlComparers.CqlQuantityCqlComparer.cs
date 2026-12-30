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
    /// A comparer that compares two <see cref="CqlQuantity"/> instances. The metric service compares the units; this
    /// comparer adds the calendar durations and the maximum and minimum Quantity of CQL.
    /// </summary>
    /// <remarks>
    /// Spec §9.B, stated identically for Equal, Less, Greater, LessOrEqual, GreaterOrEqual and between: "For
    /// comparisons involving quantities, the dimensions of each quantity must be the same, but not necessarily the
    /// unit. [...] Attempting to operate on quantities with invalid units will result in a null." Such a comparison is
    /// unknown, not an error: real measure logic compares dirty clinical data, which must degrade to null rather than
    /// abort the evaluation of the whole define. Equivalence "will always return true or false", so there it is false.
    /// </remarks>
    private class CqlQuantityCqlComparer(
        CqlComparers valueComparer,
        IMetricService? metricService = null) :
        CqlComparer<CqlQuantity>(CqlComparerEqualsImplementation.Compare)
    {
        private CqlComparers ValueComparer { get; } = valueComparer ?? throw new ArgumentNullException(nameof(valueComparer));

        private IMetricService MetricService { get; } = metricService ?? MetricServiceQuantityExtensions.Default;

        /// <summary>
        /// A quantity with an invalid unit is not known to be equal to itself.
        /// </summary>
        protected override bool DefaultEqualityImpliesEquality => false;

        protected override int? CompareValues(
            CqlQuantity x,
            CqlQuantity y,
            string? precision)
        {
            var (xUnit, yUnit) = (x.UnitOrDefault(), y.UnitOrDefault());
            if (IsExtreme(x) || IsExtreme(y))
                return ValueComparer.Compare(x.value, y.value, precision);

            if (x.value is not { } xValue || y.value is not { } yValue)
                return xUnit == yUnit ? ValueComparer.Compare(x.value, y.value, precision) : null;

            // Two quantities in one unit differ only in their values, which compare as any two Decimals do. Across
            // units the metric service compares exactly: a difference that is large in one unit can lie below the
            // scale of a Decimal in the other.
            if (xUnit == yUnit)
                return MetricService.IsValidUnit(CalendarDurations.ToUcumUnit(xUnit))
                    ? ValueComparer.Compare(x.value, y.value, precision)
                    : null;

            return CalendarDurations.TryGetComparableUnits(xUnit, yUnit, forEquivalence: false, out var ucumUnits)
                ? MetricService.Compare(xValue, ucumUnits.Left, yValue, ucumUnits.Right)
                : null;
        }

        protected override bool EquivalentValues(
            CqlQuantity x,
            CqlQuantity y,
            string? precision)
        {
            var (xUnit, yUnit) = (x.UnitOrDefault(), y.UnitOrDefault());
            if (xUnit == yUnit || IsExtreme(x) || IsExtreme(y))
                return ValueComparer.Equivalent(x.value, y.value, precision);

            if (x.value is not { } xValue
                || y.value is not { } yValue
                || !CalendarDurations.TryGetComparableUnits(xUnit, yUnit, forEquivalence: true, out var ucumUnits)
                || MetricService.Compare(xValue, ucumUnits.Left, yValue, ucumUnits.Right) is not { } order)
                return false;

            // Spec §9.B, Equivalent: "the values are the same quantity when considering unit conversion [...] and using
            // decimal equivalent semantics for the value", which rounds to the least precise value. The base units
            // give both values one unit to be rounded in.
            return order == 0
                   || (MetricService.Canonicalize(xValue, ucumUnits.Left) is { } xCanonical
                       && MetricService.Canonicalize(yValue, ucumUnits.Right) is { } yCanonical
                       && ValueComparer.Equivalent(xCanonical, yCanonical, precision));
        }

        protected override int GetHashCodeValue(CqlQuantity value)
        {
            // Quantities that are equal hash alike, so that the HashSet-based operators (Distinct, Union, Except)
            // deduplicate 1 'cm' and 0.01 'm'.
            //
            // Known hash-contract gaps (non-fixable without breaking the equality semantics
            // themselves):
            //   Rounding-based equivalence: EquivalentValues rounds to the least-precise operand,
            //     which is non-transitive (0.15 ~ 0.2, 0.2 ~ 0.24, 0.15 !~ 0.24).
            //   The maximum and the minimum Quantity equal a quantity of the same value in any unit,
            //     and those are unequal to each other.
            //   A value with more digits than the scale of a Decimal equals the value cut off there in its own unit,
            //     and its exact amount in another unit: 0.000000001 'kg' = 0 'kg', and = 0.000001 'g'.
            //
            // Quantities in one unit are equal as their values are, so the value is hashed as CompareValues reads it.
            var unit = value.UnitOrDefault();
            if (value.value is { } quantityValue
                && MetricService.GetHashCode(decimal.Round(quantityValue, DecimalScale, MidpointRounding.ToZero), CalendarDurations.ToUcumUnit(unit)) is { } hashCode)
                return hashCode;

            // A unit that is not valid UCUM -- and a quantity whose value is null, which this comparer does not
            // treat as a null quantity -- must still hash without throwing.
            return HashCode.Combine(value.value is { } v ? ValueComparer.GetHashCode(v) : (int?)null, unit);
        }

        /// <summary>
        /// The digits after the decimal point that a comparison of two Decimals reads.
        /// </summary>
        private const int DecimalScale = 8;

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
            quantity.value is decimal.MaxValue or decimal.MinValue && quantity.UnitOrDefault() == UCUMUnits.Default;
    }
}
