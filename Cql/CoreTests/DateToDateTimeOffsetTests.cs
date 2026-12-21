/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// A DateTime without a timezone offset is at the offset of the evaluation request. For <c>ToDateTime</c> of a Date,
/// CQL 1.5.3 Errata 2, Appendix B, "ToDateTime": "the result will be a DateTime with the time components unspecified,
/// except for the timezone offset, which will be set to the timezone offset of the evaluation request timestamp"; for
/// any other DateTime, Author's Guide, "Date, DateTime, and Time Values": "If no timezone offset is specified, the
/// timezone offset of the evaluation request timestamp is used." So <c>duration</c> and <c>difference</c> between such
/// a value and a DateTime with an offset count from midnight at the request's offset, not at UTC.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class DateToDateTimeOffsetTests
{
    private static readonly CqlDate BirthDate = new(2025, 6, 1);

    private static ICqlOperators OperatorsAt(DateTimeOffset now) => FhirCqlContext.WithDataSource(now: now).Operators;

    private static CqlDateTime At(DateTimeOffset value) => new(value, Hl7.Cql.Iso8601.DateTimePrecision.Millisecond);

    // Half an hour past midnight on 2 June at +02:00 is 22:30 UTC on 1 June: one whole day after midnight on 1 June
    // at +02:00, but less than one after midnight on 1 June at UTC.
    private static readonly DateTimeOffset EastOfUtc = new(2025, 6, 2, 0, 30, 0, TimeSpan.FromHours(2));

    // Half an hour before midnight on 1 June at -05:00 is 04:30 UTC on 2 June: less than one whole day after midnight
    // on 1 June at -05:00, but more than one after midnight on 1 June at UTC.
    private static readonly DateTimeOffset WestOfUtc = new(2025, 6, 1, 23, 30, 0, TimeSpan.FromHours(-5));

    [TestMethod]
    public void CalculateAge_InDays_CountsFromMidnightAtTheRequestOffset_EastOfUtc()
    {
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(1, operators.CalculateAge(operators.ConvertDateToDateTime(BirthDate), "day"));
    }

    [TestMethod]
    public void CalculateAge_InDays_CountsFromMidnightAtTheRequestOffset_WestOfUtc()
    {
        var operators = OperatorsAt(WestOfUtc);

        Assert.AreEqual(0, operators.CalculateAge(operators.ConvertDateToDateTime(BirthDate), "day"));
    }

    [TestMethod]
    public void CalculateAge_InDays_IsUnchangedInUtc()
    {
        var nextDay = OperatorsAt(new DateTimeOffset(2025, 6, 2, 0, 30, 0, TimeSpan.Zero));
        var sameDay = OperatorsAt(new DateTimeOffset(2025, 6, 1, 23, 30, 0, TimeSpan.Zero));

        Assert.AreEqual(1, nextDay.CalculateAge(nextDay.ConvertDateToDateTime(BirthDate), "day"));
        Assert.AreEqual(0, sameDay.CalculateAge(sameDay.ConvertDateToDateTime(BirthDate), "day"));
    }

    [TestMethod]
    [DataRow("hour", 24, 23)]
    [DataRow("minute", 24 * 60 + 30, 23 * 60 + 30)]
    [DataRow("second", (24 * 60 + 30) * 60, (23 * 60 + 30) * 60)]
    [DataRow("millisecond", (24 * 60 + 30) * 60 * 1000, (23 * 60 + 30) * 60 * 1000)]
    public void CalculateAge_InTimeUnits_CountsFromMidnightAtTheRequestOffset(string precision, int east, int west)
    {
        var eastOperators = OperatorsAt(EastOfUtc);
        var westOperators = OperatorsAt(WestOfUtc);

        Assert.AreEqual(east, eastOperators.CalculateAge(eastOperators.ConvertDateToDateTime(BirthDate), precision));
        Assert.AreEqual(west, westOperators.CalculateAge(westOperators.ConvertDateToDateTime(BirthDate), precision));
    }

    [TestMethod]
    public void CalculateAge_InWeeks_CountsFromMidnightAtTheRequestOffset()
    {
        // Seven days and half an hour at +02:00; six days, 22 hours and a half at UTC.
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(1, operators.CalculateAge(operators.ConvertDateToDateTime(new CqlDate(2025, 5, 26)), "week"));
    }

    [TestMethod]
    public void CalculateAgeAt_WithAnExplicitAsOf_CountsFromMidnightAtTheRequestOffset()
    {
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(1, operators.CalculateAgeAt(operators.ConvertDateToDateTime(BirthDate), At(EastOfUtc), "day"));
    }

    [TestMethod]
    public void DurationBetween_ADateTimeConstructedWithoutTime_IsAtTheRequestOffset()
    {
        // DateTime(2025, 6, 1) has no offset either; the same rule applies to it.
        var operators = OperatorsAt(EastOfUtc);
        var constructed = operators.DateTime(2025, 6, 1, null, null, null, null, null);

        Assert.AreEqual(1, operators.DurationBetween(constructed, At(EastOfUtc), "day"));
    }

    [TestMethod]
    public void DurationBetween_YearsAndMonths_AreUnchanged()
    {
        var operators = OperatorsAt(EastOfUtc);
        var low = operators.ConvertDateToDateTime(new CqlDate(2024, 6, 2));

        Assert.AreEqual(1, operators.DurationBetween(low, At(EastOfUtc), "year"));
        Assert.AreEqual(12, operators.DurationBetween(low, At(EastOfUtc), "month"));
    }

    [TestMethod]
    public void DurationBetween_TwoValuesWithoutOffset_IsUnchanged()
    {
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(1, operators.DurationBetween(
            operators.ConvertDateToDateTime(BirthDate), operators.ConvertDateToDateTime(new CqlDate(2025, 6, 2)), "day"));
    }

    [TestMethod]
    public void DifferenceBetween_InDays_CountsBoundariesAtTheRequestOffset()
    {
        var east = OperatorsAt(EastOfUtc);
        var west = OperatorsAt(WestOfUtc);

        Assert.AreEqual(1, east.DifferenceBetween(east.ConvertDateToDateTime(BirthDate), At(EastOfUtc), "day"));
        Assert.AreEqual(0, west.DifferenceBetween(west.ConvertDateToDateTime(BirthDate), At(WestOfUtc), "day"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_CountsFromMidnightAtTheRequestOffset()
    {
        var east = OperatorsAt(EastOfUtc);
        var west = OperatorsAt(WestOfUtc);

        Assert.AreEqual(24, east.DifferenceBetween(east.ConvertDateToDateTime(BirthDate), At(EastOfUtc), "hour"));
        Assert.AreEqual(23, west.DifferenceBetween(west.ConvertDateToDateTime(BirthDate), At(WestOfUtc), "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_BelowHourPrecision_ReadsEachCalendarAtItsOwnOffset()
    {
        // Offsets are normalized "only when the comparison precision is hours, minutes, seconds, or milliseconds"
        // (Appendix B, "Difference"). 03:00 on 1 January at +02:00 is 1 January on its own calendar, although it is
        // 31 December at UTC and at the request's -05:00.
        var operators = OperatorsAt(WestOfUtc);
        var newYear = operators.ConvertDateToDateTime(new CqlDate(2025, 1, 1));
        var newYearInTheEast = At(new DateTimeOffset(2025, 1, 1, 3, 0, 0, TimeSpan.FromHours(2)));

        Assert.AreEqual(0, operators.DifferenceBetween(newYear, newYearInTheEast, "year"));
        Assert.AreEqual(0, operators.DifferenceBetween(newYear, newYearInTheEast, "month"));
        Assert.AreEqual(0, operators.DifferenceBetween(newYear, newYearInTheEast, "day"));
        Assert.AreEqual(true, operators.SameAs(newYear, newYearInTheEast, "day"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_NormalizesToTheRequestOffset()
    {
        // Midnight on 1 June at -05:00 is 07:00 on 1 June at +02:00: two hours later is 09:00.
        var operators = OperatorsAt(WestOfUtc);
        var midnight = operators.ConvertDateToDateTime(BirthDate);
        var nineInTheEast = At(new DateTimeOffset(2025, 6, 1, 9, 0, 0, TimeSpan.FromHours(2)));

        Assert.AreEqual(2, operators.DifferenceBetween(midnight, nineInTheEast, "hour"));
    }

    [TestMethod]
    public void DifferenceAndDuration_TwoValuesWithOffset_AreUnchanged()
    {
        var operators = OperatorsAt(EastOfUtc);
        var low = At(new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(0, operators.DifferenceBetween(low, At(EastOfUtc), "day"));
        Assert.AreEqual(0, operators.DurationBetween(low, At(EastOfUtc), "day"));
    }

    [TestMethod]
    public void DurationBetween_AtTheStartOfTheCalendar_FallsBackWhenTheRequestOffsetLeavesTheRange()
    {
        // Midnight on 1 January of year 1 at +02:00 lies before the first representable instant.
        var operators = OperatorsAt(EastOfUtc);
        var first = operators.ConvertDateToDateTime(new CqlDate(1, 1, 1));
        var high = At(new DateTimeOffset(1, 1, 2, 12, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(1, operators.DurationBetween(first, high, "day"));
        Assert.AreEqual(1, operators.DifferenceBetween(first, high, "day"));
    }

    [TestMethod]
    public void DurationAndDifference_AtTheEndOfTheCalendar_ReadTheLastDayAtTheRequestOffset()
    {
        // Midnight on 31 December 9999 at -05:00 is 05:00 UTC, still within range.
        var operators = OperatorsAt(WestOfUtc);
        var last = operators.ConvertDateToDateTime(new CqlDate(9999, 12, 31));
        var low = At(new DateTimeOffset(9999, 12, 29, 12, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(1, operators.DurationBetween(low, last, "day"));
        Assert.AreEqual(41, operators.DifferenceBetween(low, last, "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_FallsBackWhenConvertingToTheRequestOffsetLeavesTheRange()
    {
        // 23:00 UTC on 31 December 9999 is in year 10000 at +05:00.
        var operators = OperatorsAt(new DateTimeOffset(2025, 6, 2, 0, 30, 0, TimeSpan.FromHours(5)));
        var low = operators.ConvertDateToDateTime(new CqlDate(9999, 12, 31));
        var high = At(new DateTimeOffset(9999, 12, 31, 23, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(23, operators.DifferenceBetween(low, high, "hour"));
    }

    [TestMethod]
    public void ToDateTime_ReportsTheRequestOffset()
    {
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(2m, operators.TimezoneOffsetFrom(operators.ConvertDateToDateTime(BirthDate)));
    }

    [TestMethod]
    public void SameAs_AtDayPrecision_IsUnchanged()
    {
        // Comparisons at day precision read the calendar dates; they do not normalize offsets.
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(false, operators.SameAs(operators.ConvertDateToDateTime(BirthDate), At(EastOfUtc), "day"));
    }
}
