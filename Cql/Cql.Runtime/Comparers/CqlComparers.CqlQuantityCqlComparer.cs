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

            // redo the comparison. TryCanonicalize succeeds for any valid UCUM unit, so the
            // canonical units have to agree before the values may be compared: quantities of
            // different base metrics are incommensurable, and comparing their canonical values
            // would answer as if both were dimensionless (1 'cm' = 0.01 'g').
            if (TryCanonicalize(x, out var left1)
                && TryCanonicalize(y, out var right1)
                && left1.unit == right1.unit)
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
            // evaluation of the whole define. The default unit '1' is no exception: it is
            // dimensionless, so a value without a unit is comparable with a '%' but not with a
            // 'mm[Hg]'.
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
            // Except) to deduplicate them. Value normalization covers the same-unit case, where
            // 1.0 'cm' and 1.00 'cm' are equal but have different decimal representations.
            //
            // Known hash-contract gaps (non-fixable without breaking the equality semantics
            // themselves):
            //   Rounding-based equivalence: EquivalentValues rounds to the least-precise operand,
            //     which is non-transitive (0.15 ~ 0.2, 0.2 ~ 0.24, 0.15 !~ 0.24).
            //   The maximum and the minimum Quantity equal a quantity of the same value in any unit,
            //     and those are unequal to each other.
            if (TryCanonicalize(value, out var canonical))
                return combine(canonical.value, canonical.unit);

            // A unit UCUM cannot canonicalize -- and a quantity whose value is null, which this
            // comparer does not treat as a null quantity -- must still hash without throwing.
            return combine(value.value, UnitOrDefault(value));

            static int combine(decimal? quantityValue, string? unit) =>
                HashCode.Combine(quantityValue is { } v ? NormalizeDecimalScale(v) : (decimal?)null, unit);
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
        /// CQL 1.5.3, Appendix B, maximum and minimum, define one maximum and one minimum Quantity, both
        /// with the default unit, and a null boundary of a closed interval stands for them whatever the
        /// unit of the other boundary. They therefore bound the quantities of every dimension, and are
        /// the only quantities compared by value alone.
        /// </remarks>
        private static bool IsExtreme(CqlQuantity quantity) =>
            quantity.value is decimal.MaxValue or decimal.MinValue && UnitOrDefault(quantity) == UCUMUnits.Default;

        /// <summary>
        /// Canonicalizes <paramref name="quantity"/>, with the unit of every dimensionless result
        /// written as the default unit.
        /// </summary>
        /// <remarks>
        /// The metric service writes the canonical unit of a dimensionless quantity in two ways: as
        /// <c>'1'</c> for <c>'1'</c> itself and as an empty unit for <c>'%'</c>. Both are the same
        /// dimension, so one spelling is used for both.
        /// </remarks>
        private bool TryCanonicalize(CqlQuantity quantity, [NotNullWhen(true)] out CqlQuantity? canonical)
        {
            var withUnit = quantity.unit is null ? new CqlQuantity(quantity.value, UCUMUnits.Default) : quantity;
            if (!withUnit.TryCanonicalize(MetricService, out canonical))
                return false;

            if (canonical!.unit is { Length: 0 })
                canonical = new CqlQuantity(canonical.value, UCUMUnits.Default);
            return true;
        }

    }
}
