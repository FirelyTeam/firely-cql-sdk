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
    /// The units UCUM marks as arbitrary (<c>isArbitrary="yes"</c> in the UCUM essence file).
    /// </summary>
    /// <remarks>
    /// UCUM, section 4.5, Arbitrary Units: "arbitrary units are not 'of any specific dimension' and are
    /// not 'commensurable with' any other unit."
    /// </remarks>
    private static readonly HashSet<string> ArbitraryUnits = new(StringComparer.Ordinal)
    {
        "[hp_X]", "[hp_C]", "[hp_M]", "[hp_Q]", "[kp_X]", "[kp_C]", "[kp_M]", "[kp_Q]", "[UA]", "[iU]", "[IU]",
        "[arb'U]", "[USP'U]", "[GPL'U]", "[MPL'U]", "[APL'U]", "[beth'U]", "[anti'Xa'U]", "[todd'U]", "[dye'U]",
        "[smgy'U]", "[bdsk'U]", "[ka'U]", "[knk'U]", "[mclg'U]", "[tb'U]", "[CCID_50]", "[TCID_50]", "[EID_50]",
        "[PFU]", "[FFU]", "[CFU]", "[IR]", "[BAU]", "[AU]", "[Amb'a'1'U]", "[PNU]", "[Lf]", "[D'ag'U]", "[FEU]",
        "[ELU]", "[EU]", "[Shore_A_scale]", "[Shore_D_scale]", "[Shore_OO_scale]",
    };

    /// <summary>
    /// Whether two units name the same arbitrary units, or none: <c>'[IU]/L'</c> and <c>'[IU]/mL'</c> do,
    /// <c>'[IU]'</c> and <c>'1'</c> do not, and neither do <c>'[IU]'</c> and <c>'[arb'U]'</c>.
    /// <c>'[iU]'</c> and <c>'[IU]'</c> are two spellings of the international unit.
    /// </summary>
    internal static bool HaveTheSameArbitraryUnits(string left, string right)
    {
        var inLeft = arbitraryUnitsIn(left);
        var inRight = arbitraryUnitsIn(right);
        return inLeft is null || inRight is null
            ? inLeft is null && inRight is null
            : inLeft.SetEquals(inRight);

        static HashSet<string>? arbitraryUnitsIn(string unit)
        {
            HashSet<string>? found = null;
            var position = 0;
            while (position < unit.Length)
            {
                // An annotation is free text, so a bracket inside one names no unit.
                var closing = unit[position] switch
                {
                    '{' => unit.IndexOf('}', position),
                    '[' => unit.IndexOf(']', position),
                    _   => position,
                };
                if (closing < 0)
                    break;
                if (unit[position] == '[' && ArbitraryUnits.TryGetValue(unit[position..(closing + 1)], out var arbitrary))
                    (found ??= new(StringComparer.Ordinal)).Add(arbitrary == "[iU]" ? "[IU]" : arbitrary);
                position = closing + 1;
            }

            return found;
        }
    }
}
