/*
 * Copyright (c) 2023, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using System.Collections.Generic;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Comparers;
using Hl7.Cql.Primitives;
using M = Fhir.Metrics;

namespace Hl7.Cql.Conversion
{
    /// <summary>
    /// Utility functions for working with Firely's UCUM library, which allows full support for conversions within the UCUM unit system.
    /// </summary>
    internal static class UcumConversionExtensions
    {
        internal const string UcumSystemUrl = "http://unitsofmeasure.org";

        /// <summary>
        /// The default <see cref="M.IMetricService"/> used when no custom service is injected.
        /// </summary>
        internal static M.IMetricService Default { get; } = new DefaultUcumMetricService();

        /// <summary>
        /// Bidirectional mapping between CQL calendar duration units and their UCUM equivalents.
        /// See https://github.com/FirelyTeam/firely-cql-sdk/issues/1084#issuecomment-3718899170
        /// </summary>
        private static readonly Dictionary<string, string> CalendarDurationMapping = InitializeCalendarDurationMapping();

        private const int MonthsPerYear = 12;

        /// <summary>
        /// Try to canonicalize the system type quantity to Ucum base quantity using the supplied metric service.
        /// So a 1,000 cm will be 10 m. Or an inch will be converted to a meter.
        /// </summary>
        /// <param name="quantity">A system type Quantity of system Ucum</param>
        /// <param name="service">The <see cref="M.IMetricService"/> to use for the conversion.</param>
        /// <param name="canonicalizedQuantity">The converted system type Quantity when the conversion was a success.</param>
        /// <returns><c>true</c> when the conversion succeeded. Or <c>false</c> otherwise.</returns>
        public static bool TryCanonicalize(this CqlQuantity quantity, M.IMetricService service, out CqlQuantity? canonicalizedQuantity)
        {
            if (quantity is not { value: { } quantityValue, unit: { } quantityUnit })
            {
                canonicalizedQuantity = null;
                return false;
            }

            // Convert CQL calendar duration units to UCUM equivalents before canonicalization.
            // This ensures units like "week" are converted to "wk" before passing to IMetricService.
            if (CalendarDurationMapping.TryGetValue(quantityUnit, out var ucumUnit))
                quantityUnit = ucumUnit;

            try
            {
                // Call the decimal overload from MetricServiceExtensions explicitly to avoid extension method resolution ambiguity.
                if (M.MetricServiceExtensions.TryCanonicalize(service, (quantityValue, quantityUnit, UcumSystemUrl), out var canonical))
                {
                    canonicalizedQuantity = new(canonical!.Value.Item1, canonical.Value.Item2);
                    return true;
                }
            }
            catch (OverflowException)
            {
                // A canonical value outside the range of Decimal cannot be represented, so the quantity has no canonical form.
            }

            canonicalizedQuantity = null;
            return false;
        }

        /// <summary>
        /// Asks the metric service how two quantities compare. Both need a value and a unit.
        /// </summary>
        /// <param name="quantity">The left quantity.</param>
        /// <param name="other">The right quantity.</param>
        /// <param name="service">The <see cref="M.IMetricService"/> that compares the two.</param>
        /// <param name="order">-1 when <paramref name="quantity"/> is less than <paramref name="other"/>, 0 when
        /// they are equal and 1 when it is greater.</param>
        /// <returns><c>true</c> when the metric service compared the two quantities, <c>false</c> otherwise.</returns>
        internal static bool TryCompare(this CqlQuantity quantity, CqlQuantity other, M.IMetricService service, out int order)
        {
            order = 0;
            if (quantity is not { value: { } value, unit: { } unit }
                || other is not { value: { } otherValue, unit: { } otherUnit })
                return false;

            try
            {
                // Call the decimal overload from MetricServiceExtensions explicitly to avoid extension method resolution ambiguity.
                if (M.MetricServiceExtensions.TryCompare(
                        service,
                        (value, ToUcumUnit(unit), UcumSystemUrl),
                        (otherValue, ToUcumUnit(otherUnit), UcumSystemUrl),
                        out var comparison))
                {
                    order = Math.Sign(comparison.Value);
                    return true;
                }
            }
            catch (OverflowException)
            {
                // A value outside the range the metric service can represent has no comparison there.
            }

            return false;
        }

        /// <summary>
        /// Try to convert a quantity to another unit using the supplied metric service.
        /// </summary>
        /// <remarks>
        /// This method implements special handling for FHIR calendar duration units, following the FHIRPath specification
        /// (https://hl7.org/fhirpath/N1/#time-valued-quantities and https://fhir.hl7.org/fhir/fhirpath.html#quantity).
        ///
        /// When converting between CQL calendar duration units (year, month, week, day, hour, minute, second, millisecond)
        /// and their UCUM equivalents (a, mo, wk, d, h, min, s, ms), the conversion is performed as a 1-to-1 mapping
        /// without using the metric service. This aligns with FHIR's simplification that these units
        /// are treated as equivalent for conversion purposes, even though semantically "1 a != 1 year" but "1 a ~ 1 year" in CQL.
        ///
        /// For all other unit conversions, the supplied <see cref="M.IMetricService"/> is used.
        /// </remarks>
        /// <returns>false if the conversion was not possible, true otherwise.</returns>
        /// <exception cref="ArgumentException"></exception>
        public static bool TryConvert(this CqlQuantity quantity, string unit, M.IMetricService service, out CqlQuantity? convertedQuantity)
        {
            if (quantity.value is not { } quantityValue) throw new ArgumentException("Quantity should have a value for UCUM conversion.", nameof(quantity));
            if (quantity.unit is not { } quantityUnit) throw new ArgumentException("Quantity should have a unit for UCUM conversion.", nameof(quantity));

            // Special handling for FHIR calendar duration units - perform 1-to-1 mapping.
            // This follows FHIRPath's simplification for time-valued quantities.
            if (HasAssumedSameCalendarUnits(quantityUnit, unit))
            {
                convertedQuantity = new(quantityValue, unit);
                return true;
            }

            try
            {
                // Call the decimal overload from MetricServiceExtensions explicitly to avoid extension method resolution ambiguity.
                if (M.MetricServiceExtensions.TryConvertTo(service, (quantityValue, quantityUnit, UcumSystemUrl), unit, out var converted))
                {
                    convertedQuantity = new(converted!.Value.Item1, converted.Value.Item2);
                    return true;
                }
            }
            catch (OverflowException)
            {
                // A converted value outside the range of Decimal cannot be represented, so the conversion fails.
            }

            convertedQuantity = null;
            return false;
        }

        /// <summary>
        /// Returns <see langword="true"/> if both units are CQL calendar duration aliases that map to the same UCUM unit
        /// (e.g., <c>"day"</c> and <c>"days"</c> both map to <c>"d"</c>).
        /// </summary>
        internal static bool AreSameCqlCalendarUnit(string? unitA, string? unitB) =>
            unitA != null && unitB != null
            && CalendarDurationMapping.TryGetValue(unitA, out var ucumA)
            && CalendarDurationMapping.TryGetValue(unitB, out var ucumB)
            && string.Equals(ucumA, ucumB, StringComparison.Ordinal);

        /// <summary>
        /// Applies calendar duration semantics to a pair of quantities of which at least one is in calendar years or
        /// months, before the pair is canonicalized through UCUM.
        /// </summary>
        /// <remarks>
        /// <para>A calendar year or month has no definite length, so UCUM cannot convert it: the UCUM year is 365.25
        /// days and the UCUM month 30.4375 days. Spec §9.B, Equal and Equivalent, gives the rules instead.</para>
        /// <list type="bullet">
        /// <item>Between years and months, a year is 12 months (<c>1 year = 12 months</c>) and is rewritten in
        /// months.</item>
        /// <item>Against any other unit, equality and ordering have no answer: "UCUM definite-time duration
        /// quantities above days (and weeks) are not comparable to calendar duration quantities above days (and
        /// weeks)", and "unit conversion between variable length calendar durations (i.e. years and months) and
        /// definite-time durations (i.e. days or below) results in null".</item>
        /// <item>Equivalence does answer. Against a duration of weeks or below, as a calendar keyword or as its
        /// UCUM unit, a year counts as 365 days and a month as 30 days (<c>1 year ~ 365 days</c>,
        /// <c>1 month ~ 30 days</c>), and the year or month is rewritten in days. Any other UCUM unit is left to
        /// the calendar duration mapping, which pairs a year with <c>'a'</c> and a month with <c>'mo'</c>
        /// (<c>1 year ~ 1 'a'</c>).</item>
        /// </list>
        /// <para>A pair without years or months is left unchanged.</para>
        /// </remarks>
        /// <param name="x">The first quantity; rewritten when its years or months are converted.</param>
        /// <param name="y">The second quantity; rewritten when its years or months are converted.</param>
        /// <param name="forEquivalence"><c>true</c> for equivalence, <c>false</c> for equality and ordering.</param>
        /// <returns><c>false</c> when the pair is not comparable; otherwise <c>true</c>.</returns>
        internal static bool TryApplyCalendarDurationSemantics(ref CqlQuantity x, ref CqlQuantity y, bool forEquivalence)
        {
            var daysPerX = DaysPerCalendarYearOrMonth(x.unit);
            var daysPerY = DaysPerCalendarYearOrMonth(y.unit);
            if (daysPerX is null && daysPerY is null)
                return true;
            if (daysPerX is not null && daysPerY is not null)
            {
                // A year is 12 months exactly; UCUM's 'a' and 'mo' only agree on that up to rounding.
                if (daysPerX == daysPerY)
                    return true;
                return daysPerX == CqlDateTimeMath.DaysPerYear
                    ? tryRewrite(ref x, MonthsPerYear, "months")
                    : tryRewrite(ref y, MonthsPerYear, "months");
            }

            if (!forEquivalence)
                return false;

            var otherUnit = daysPerX is null ? x.unit : y.unit;
            var otherUcumUnit = otherUnit is null ? null : ToUcumUnit(otherUnit);
            if (!CalendarDurationMapping.ContainsValue(otherUcumUnit!) || otherUcumUnit is UCUMUnits.Year or UCUMUnits.Month)
                return true;

            return daysPerX is { } perX
                ? tryRewrite(ref x, perX, UCUMUnits.Day)
                : tryRewrite(ref y, daysPerY!.Value, UCUMUnits.Day);

            static bool tryRewrite(ref CqlQuantity quantity, int factor, string unit)
            {
                if (quantity.value is not { } value)
                    return true;

                try
                {
                    quantity = new(value * factor, unit);
                    return true;
                }
                catch (OverflowException)
                {
                    // A value outside the range of Decimal cannot be represented, so the pair cannot be compared.
                    return false;
                }
            }
        }

        /// <summary>
        /// A quantity in calendar years as the months it equals (<c>1 year = 12 months</c>); any other quantity
        /// as it is. Two quantities in years or months that are equal are then written the same way.
        /// </summary>
        internal static CqlQuantity CalendarYearsAsMonths(CqlQuantity quantity)
        {
            if (quantity.value is not { } value || DaysPerCalendarYearOrMonth(quantity.unit) != CqlDateTimeMath.DaysPerYear)
                return quantity;

            try
            {
                return new(value * MonthsPerYear, "months");
            }
            catch (OverflowException)
            {
                // A number of months outside the range of Decimal cannot be represented.
                return quantity;
            }
        }

        /// <summary>
        /// Converts a value from or to calendar years or months.
        /// </summary>
        /// <remarks>
        /// Spec §9.B, ConvertQuantity: the operator "converts a Quantity to an equivalent Quantity with the given
        /// unit", so a conversion follows the rules of equivalence. A year is 12 months. Against a duration of
        /// weeks or below, as a calendar keyword or as its UCUM unit, a year counts as 365 days and a month as 30
        /// days. The UCUM year <c>'a'</c> and month <c>'mo'</c> stand for the calendar year and month
        /// (<c>1 year ~ 1 'a'</c>). A year or month converts to no other unit and no other unit converts to it.
        /// </remarks>
        /// <returns>
        /// <c>null</c> when neither unit is a calendar year or month; otherwise whether the value could be converted.
        /// </returns>
        internal static bool? TryConvertCalendarYearOrMonth(decimal value, string fromUnit, string toUnit, out decimal converted)
        {
            converted = default;
            if (DaysPerCalendarYearOrMonth(fromUnit) is null && DaysPerCalendarYearOrMonth(toUnit) is null)
                return null;

            try
            {
                decimal inTargetUnit;
                if (monthsPer(fromUnit) is { } monthsPerFrom && monthsPer(toUnit) is { } monthsPerTo)
                    inTargetUnit = monthsPerFrom == monthsPerTo ? value : value * monthsPerFrom / monthsPerTo;
                else if (millisecondsPer(fromUnit) is { } millisecondsPerFrom && millisecondsPer(toUnit) is { } millisecondsPerTo)
                    inTargetUnit = value * millisecondsPerFrom / millisecondsPerTo;
                else
                    return false;

                converted = CqlComparerSharedMethods.NormalizeDecimalScale(inTargetUnit);
                return true;
            }
            catch (OverflowException)
            {
                // A value outside the range of Decimal cannot be represented, so the conversion fails.
                return false;
            }

            static int? monthsPer(string unit) =>
                ToUcumUnit(unit) switch
                {
                    UCUMUnits.Year => MonthsPerYear,
                    UCUMUnits.Month => 1,
                    _ => null,
                };

            static decimal? millisecondsPer(string unit)
            {
                const decimal perDay = 24 * 60 * 60 * 1000;
                if (DaysPerCalendarYearOrMonth(unit) is { } days)
                    return days * perDay;

                return ToUcumUnit(unit) switch
                {
                    UCUMUnits.Week => 7 * perDay,
                    UCUMUnits.Day => perDay,
                    UCUMUnits.Hour => 60 * 60 * 1000,
                    UCUMUnits.Minute => 60 * 1000,
                    UCUMUnits.Second => 1000,
                    UCUMUnits.Millisecond => 1,
                    _ => null,
                };
            }
        }

        /// <summary>
        /// The days a calendar year or month counts for, or <c>null</c> for any other unit.
        /// </summary>
        private static int? DaysPerCalendarYearOrMonth(string? unit) =>
            unit switch
            {
                "year" or "years" => CqlDateTimeMath.DaysPerYear,
                "month" or "months" => CqlDateTimeMath.DaysPerMonth,
                _ => null,
            };

        /// <summary>
        /// The UCUM unit of a CQL calendar duration keyword (<c>"days"</c> gives <c>"d"</c>), or the unit itself when
        /// it is not such a keyword.
        /// </summary>
        internal static string ToUcumUnit(string unit) =>
            CalendarDurationMapping.TryGetValue(unit, out var ucumUnit) ? ucumUnit : unit;

        /// <summary>
        /// Initializes the bidirectional mapping between CQL calendar duration units and UCUM units.
        /// This implements the FHIR simplification where calendar duration units are treated as equivalent
        /// for conversion purposes. See https://github.com/FirelyTeam/firely-cql-sdk/issues/1084#issuecomment-3718899170
        /// for the specification of which units should be mapped.
        /// </summary>
        private static Dictionary<string, string> InitializeCalendarDurationMapping()
        {
            var mapping = new Dictionary<string, string>(StringComparer.Ordinal);

            void AddMappingSingularAndPlural(string cqlUnitSingular, string ucumUnit)
            {
                var cqlUnitPlural = $"{cqlUnitSingular}s"; // In these cases, plural is just adding 's'
                mapping[cqlUnitSingular] = ucumUnit;
                mapping[cqlUnitPlural] = ucumUnit;
            }

            // Add all calendar duration unit mappings
            // Based on https://hl7.org/fhirpath/N1/#time-valued-quantities
            AddMappingSingularAndPlural("year", "a");
            AddMappingSingularAndPlural("month", "mo");
            AddMappingSingularAndPlural("week", "wk");
            AddMappingSingularAndPlural("day", "d");
            AddMappingSingularAndPlural("hour", "h");
            AddMappingSingularAndPlural("minute", "min");
            AddMappingSingularAndPlural("second", "s");
            AddMappingSingularAndPlural("millisecond", "ms");

            return mapping;
        }

        /// <summary>
        /// Determines whether the specified CQL calendar unit and UCUM unit are assumed to represent the same calendar
        /// duration.
        /// </summary>
        /// <remarks>This method checks for a known mapping between CQL calendar units and UCUM units,
        /// using a case-insensitive comparison. Use this method to verify compatibility when converting or comparing
        /// calendar-based durations between CQL and UCUM representations.</remarks>
        /// <param name="fromCqlUnit">The calendar unit as defined in CQL to compare. Cannot be null.</param>
        /// <param name="toUcumUnit">The UCUM unit to compare against the CQL calendar unit. Cannot be null.</param>
        /// <returns>true if the CQL calendar unit and UCUM unit are assumed to represent the same calendar duration; otherwise,
        /// false.</returns>
        private static bool HasAssumedSameCalendarUnits(string fromCqlUnit, string toUcumUnit)
        {
            return CalendarDurationMapping.TryGetValue(fromCqlUnit, out var expectedToUnit)
                && string.Equals(expectedToUnit, toUcumUnit, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Default <see cref="M.IMetricService"/> implementation used when no custom service is injected.
        /// Delegates all operations to <see cref="M.FhirMetricService"/>.
        /// </summary>
#pragma warning disable CS8767 // IMetricService is compiled without full NRT annotations; delegate implementations match at runtime.
        private sealed class DefaultUcumMetricService : M.IMetricService
        {
            private static readonly M.FhirMetricService _fhirService = new();

            public bool TryCanonicalize((string value, string unit, string? codesystem) quantity, out (string value, string unit, string? codesystem)? canonical)
                => _fhirService.TryCanonicalize(quantity, out canonical);

            public bool TryConvertTo((string value, string unit, string? codesystem) quantity, string targetUnit, out (string value, string unit, string? codesystem)? result)
                => _fhirService.TryConvertTo(quantity, targetUnit, out result);

            public bool TryAdd((string value, string unit, string? codesystem) x, (string value, string unit, string? codesystem) y, out (string value, string unit, string? codesystem)? result)
                => _fhirService.TryAdd(x, y, out result);

            public bool TrySubtract((string value, string unit, string? codesystem) x, (string value, string unit, string? codesystem) y, out (string value, string unit, string? codesystem)? result)
                => _fhirService.TrySubtract(x, y, out result);

            public bool TryMultiply((string value, string unit, string? codesystem) x, (string value, string unit, string? codesystem) y, out (string value, string unit, string? codesystem)? result)
                => _fhirService.TryMultiply(x, y, out result);

            public bool TryDivide((string value, string unit, string? codesystem) x, (string value, string unit, string? codesystem) y, out (string value, string unit, string? codesystem)? result)
                => _fhirService.TryDivide(x, y, out result);

            public bool TryCompare((string value, string unit, string? codesystem) x, (string value, string unit, string? codesystem) y, out int? result)
                => _fhirService.TryCompare(x, y, out result);
        }
#pragma warning restore CS8767
    }
}
