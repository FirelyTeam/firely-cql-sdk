/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Conversion;

/// <summary>
/// The calendar duration keywords of CQL (<c>year</c>, <c>days</c>), which are not UCUM units, and the UCUM units
/// that the CQL specification has them stand for.
/// </summary>
internal static class CalendarDurations
{
    // CQL 1.5.3, Appendix B, Equivalent: "1 year ~ 365 days" and "1 month ~ 30 days".
    private static readonly string YearInDays = $"{CqlDateTimeMath.DaysPerYear}.{UCUMUnits.Day}";
    private static readonly string MonthInDays = $"{CqlDateTimeMath.DaysPerMonth}.{UCUMUnits.Day}";

    /// <summary>
    /// The UCUM unit of a calendar duration keyword (<c>"days"</c> gives <c>"d"</c>), or <see langword="null"/> for
    /// any other unit.
    /// </summary>
    private static string? UcumUnitOrNull(string unit) =>
        unit switch
        {
            "year" or "years"               => UCUMUnits.Year,
            "month" or "months"             => UCUMUnits.Month,
            "week" or "weeks"               => UCUMUnits.Week,
            "day" or "days"                 => UCUMUnits.Day,
            "hour" or "hours"               => UCUMUnits.Hour,
            "minute" or "minutes"           => UCUMUnits.Minute,
            "second" or "seconds"           => UCUMUnits.Second,
            "millisecond" or "milliseconds" => UCUMUnits.Millisecond,
            _                               => null,
        };

    /// <summary>
    /// The UCUM unit of a calendar duration keyword, or the unit itself when it is not such a keyword.
    /// </summary>
    internal static string ToUcumUnit(string unit) => UcumUnitOrNull(unit) ?? unit;

    internal static bool IsKeyword(string unit) => UcumUnitOrNull(unit) is not null;

    /// <summary>
    /// Whether both units are keywords of the same calendar duration, such as <c>day</c> and <c>days</c>.
    /// </summary>
    internal static bool AreSame(string left, string right) =>
        UcumUnitOrNull(left) is { } ucumUnit && ucumUnit == UcumUnitOrNull(right);

    private static bool IsYearOrMonth(string unit) => unit is "year" or "years" or "month" or "months";

    private static bool IsWeekOrBelow(string ucumUnit) =>
        ucumUnit is UCUMUnits.Week or UCUMUnits.Day or UCUMUnits.Hour or UCUMUnits.Minute or UCUMUnits.Second or UCUMUnits.Millisecond;

    /// <summary>
    /// Gives the UCUM units in which two quantities have to be compared.
    /// </summary>
    /// <remarks>
    /// CQL 1.5.3, Appendix B, Equal and Equivalent. A calendar duration of weeks or below is its UCUM unit
    /// (<c>1 day = 1 'd'</c>), and calendar years and months compare with each other (<c>1 year = 12 months</c>).
    /// Between a calendar year or month and any other unit, equality and ordering have no answer. Equivalence does:
    /// against weeks or below a year counts as 365 days and a month as 30 days, and against any other unit they are
    /// their UCUM counterparts (<c>1 year ~ 1 'a'</c>).
    /// </remarks>
    /// <param name="left">The unit of the first quantity.</param>
    /// <param name="right">The unit of the second quantity.</param>
    /// <param name="forEquivalence"><c>true</c> for equivalence, <c>false</c> for equality and ordering.</param>
    /// <param name="ucumUnits">The UCUM units of the two quantities.</param>
    /// <returns><c>false</c> when the calendar duration semantics leave the pair without an answer.</returns>
    internal static bool TryGetComparableUnits(string left, string right, bool forEquivalence, out (string Left, string Right) ucumUnits)
    {
        ucumUnits = (ToUcumUnit(left), ToUcumUnit(right));
        if (IsYearOrMonth(left) == IsYearOrMonth(right))
            return true;
        if (!forEquivalence)
            return false;

        if (IsWeekOrBelow(ucumUnits.Right))
            ucumUnits.Left = inDays(ucumUnits.Left);
        else if (IsWeekOrBelow(ucumUnits.Left))
            ucumUnits.Right = inDays(ucumUnits.Right);
        return true;

        static string inDays(string yearOrMonth) => yearOrMonth == UCUMUnits.Year ? YearInDays : MonthInDays;
    }

    /// <summary>
    /// Gives the UCUM units with which a quantity has to be converted to another unit.
    /// </summary>
    /// <remarks>
    /// CQL 1.5.3, Appendix B, ConvertQuantity, gives "an equivalent Quantity with the target unit", so a calendar year
    /// or month converts to and from the other durations as it is equivalent to them. Calendar durations of weeks or
    /// below convert among each other and with their UCUM units, as Equal has them: "1 week = 7 days", "1 day = 24
    /// hours", down to "1 second = 1000 milliseconds".
    /// </remarks>
    /// <param name="from">The unit of the quantity.</param>
    /// <param name="to">The target unit.</param>
    /// <param name="ucumUnits">The UCUM units of the quantity and of the target.</param>
    /// <returns><c>false</c> when a calendar duration has no conversion to or from the other unit.</returns>
    internal static bool TryGetConvertibleUnits(string from, string to, out (string From, string To) ucumUnits)
    {
        var areComparable = TryGetComparableUnits(from, to, forEquivalence: true, out ucumUnits);
        if (from == to)
            return true;
        if (IsYearOrMonth(from) || IsYearOrMonth(to))
            return areComparable && isDuration(ToUcumUnit(from)) && isDuration(ToUcumUnit(to));
        return (!IsKeyword(from) && !IsKeyword(to)) || (IsWeekOrBelow(ucumUnits.From) && IsWeekOrBelow(ucumUnits.To));

        static bool isDuration(string ucumUnit) => IsWeekOrBelow(ucumUnit) || ucumUnit is UCUMUnits.Year or UCUMUnits.Month;
    }
}
