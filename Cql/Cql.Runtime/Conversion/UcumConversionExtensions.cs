/*
 * Copyright (c) 2023, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using System.Collections.Generic;
using Hl7.Cql.Abstractions;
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
        /// <item>Against a calendar duration in weeks or below, a year counts as 365 days and a month as 30 days
        /// (<c>1 year ~ 365 days</c>, <c>1 month ~ 30 days</c>). The year or month is rewritten in days.</item>
        /// <item>Against a UCUM unit, equality and ordering have no answer: "UCUM definite-time duration quantities
        /// above days (and weeks) are not comparable to calendar duration quantities above days (and weeks)", and
        /// conversion between years or months and "definite-time durations (i.e. days or below) results in null".</item>
        /// <item>Equivalence against a UCUM unit does answer. A UCUM unit of weeks or below is its calendar
        /// counterpart (<c>1 day = 1 'd'</c>), so the 365 and 30 days apply. Any other UCUM unit is left to the
        /// calendar duration mapping, which pairs a year with <c>'a'</c> and a month with <c>'mo'</c>
        /// (<c>1 year ~ 1 'a'</c>).</item>
        /// </list>
        /// <para>Between years and months, a year is 12 months (<c>1 year = 12 months</c>) and is rewritten in months.
        /// A pair without years or months is left unchanged.</para>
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

            var otherUnit = daysPerX is null ? x.unit : y.unit;
            var otherIsCalendarUnit = otherUnit is not null && CalendarDurationMapping.ContainsKey(otherUnit);
            if (!otherIsCalendarUnit)
            {
                if (!forEquivalence)
                    return false;
                if (!CalendarDurationMapping.ContainsValue(otherUnit!) || otherUnit is UCUMUnits.Year or UCUMUnits.Month)
                    return true;
            }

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
        /// Whether one of two units is a calendar year or month and the other is not a calendar duration keyword.
        /// </summary>
        /// <remarks>
        /// Spec §9.B, Equal: "UCUM definite-time duration quantities above days (and weeks) are not comparable to
        /// calendar duration quantities above days (and weeks)", and conversion between years or months and
        /// "definite-time durations (i.e. days or below) results in null".
        /// </remarks>
        internal static bool IsCalendarYearOrMonthAgainstUcumUnit(string unitA, string unitB) =>
            IsCalendarYearOrMonth(unitA) ? !CalendarDurationMapping.ContainsKey(unitB)
            : IsCalendarYearOrMonth(unitB) && !CalendarDurationMapping.ContainsKey(unitA);

        private static bool IsCalendarYearOrMonth(string unit) => DaysPerCalendarYearOrMonth(unit) is not null;

        /// <summary>
        /// Converts between two calendar duration keywords of which at least one is a year or a month, by the
        /// calendar conversions of spec §9.B, Equivalent: a year is 12 months and 365 days, and a month is 30 days.
        /// </summary>
        /// <returns>
        /// <c>null</c> when the pair is not of that kind; otherwise whether the value could be converted.
        /// </returns>
        internal static bool? TryConvertCalendarYearOrMonth(decimal value, string fromUnit, string toUnit, M.IMetricService service, out decimal converted)
        {
            converted = default;
            var daysPerFrom = DaysPerCalendarYearOrMonth(fromUnit);
            var daysPerTo = DaysPerCalendarYearOrMonth(toUnit);
            if ((daysPerFrom is null && daysPerTo is null)
                || !CalendarDurationMapping.TryGetValue(fromUnit, out var fromUcumUnit)
                || !CalendarDurationMapping.TryGetValue(toUnit, out var toUcumUnit))
                return null;

            try
            {
                if (daysPerFrom is { } perFrom && daysPerTo is { } perTo)
                {
                    converted = perFrom == perTo ? value
                        : perFrom == CqlDateTimeMath.DaysPerYear ? value * MonthsPerYear
                        : value / MonthsPerYear;
                    return true;
                }

                if (daysPerFrom is { } days)
                {
                    if (!new CqlQuantity(value * days, UCUMUnits.Day).TryConvert(toUcumUnit, service, out var fromDays))
                        return false;
                    converted = fromDays!.value!.Value;
                    return true;
                }

                if (!new CqlQuantity(value, fromUcumUnit).TryConvert(UCUMUnits.Day, service, out var inDays))
                    return false;
                converted = inDays!.value!.Value / daysPerTo!.Value;
                return true;
            }
            catch (OverflowException)
            {
                // A value outside the range of Decimal cannot be represented, so the conversion fails.
                return false;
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
