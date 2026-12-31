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
/// timezone offset of the evaluation request timestamp is used." So <c>duration</c> between such a value and a DateTime
/// with an offset counts from midnight at the request's offset, not at UTC.
/// <para>
/// <c>difference</c> follows Appendix H, "Difference Calculations": "When difference is calculated for hours or finer
/// units, timezone offsets should be normalized prior to truncation [...]. When difference is calculated for days or
/// coarser units, however, the time components (including timezone offset) should be truncated without normalization".
/// Normalization applies "if the timezone offsets are not the same". So at hours and finer two values at the same offset
/// are read at that offset and two values at different offsets at the request's offset, and at days and coarser each
/// value is read on its own calendar, whether or not it has an offset. A value without an offset is at the request's
/// offset.
/// </para>
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class DateToDateTimeOffsetTests
{
    private static readonly CqlDate BirthDate = new(2025, 6, 1);

    private static ICqlOperators OperatorsAt(DateTimeOffset now) => FhirCqlContext.WithDataSource(now: now).Operators;

    /// <summary>
    /// The count for a value without a time of day, which may be at any time of its day: one bound is counted from
    /// midnight at the request's offset, the other from the last instant of that day.
    /// </summary>
    private static CqlUncertain<int> Range(int low, int high) => new(low, high);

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

        Assert.AreEqual(Range(0, 1), operators.CalculateAge(operators.ConvertDateToDateTime(BirthDate), "day"));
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

        Assert.AreEqual(Range(0, 1), nextDay.CalculateAge(nextDay.ConvertDateToDateTime(BirthDate), "day"));
        Assert.AreEqual(0, sameDay.CalculateAge(sameDay.ConvertDateToDateTime(BirthDate), "day"));
    }

    [TestMethod]
    [DataRow("hour", 0, 24, 0, 23)]
    [DataRow("minute", 30, 24 * 60 + 30, -29, 23 * 60 + 30)]
    [DataRow("second", 30 * 60, (24 * 60 + 30) * 60, -(30 * 60 - 1), (23 * 60 + 30) * 60)]
    [DataRow("millisecond", 30 * 60 * 1000 + 1, (24 * 60 + 30) * 60 * 1000, -(30 * 60 * 1000 - 1), (23 * 60 + 30) * 60 * 1000)]
    public void CalculateAge_InTimeUnits_CountsFromMidnightAtTheRequestOffset(
        string precision, int eastLow, int eastHigh, int westLow, int westHigh)
    {
        var eastOperators = OperatorsAt(EastOfUtc);
        var westOperators = OperatorsAt(WestOfUtc);

        Assert.AreEqual(Range(eastLow, eastHigh), eastOperators.CalculateAge(eastOperators.ConvertDateToDateTime(BirthDate), precision));
        Assert.AreEqual(Range(westLow, westHigh), westOperators.CalculateAge(westOperators.ConvertDateToDateTime(BirthDate), precision));
    }

    [TestMethod]
    public void CalculateAge_InWeeks_CountsFromMidnightAtTheRequestOffset()
    {
        // Seven days and half an hour at +02:00; six days, 22 hours and a half at UTC.
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(Range(0, 1), operators.CalculateAge(operators.ConvertDateToDateTime(new CqlDate(2025, 5, 26)), "week"));
    }

    [TestMethod]
    public void CalculateAgeAt_WithAnExplicitAsOf_CountsFromMidnightAtTheRequestOffset()
    {
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(Range(0, 1), operators.CalculateAgeAt(operators.ConvertDateToDateTime(BirthDate), At(EastOfUtc), "day"));
    }

    [TestMethod]
    public void DurationBetween_ADateTimeConstructedWithoutTime_IsAtTheRequestOffset()
    {
        // DateTime(2025, 6, 1) has no offset either; the same rule applies to it.
        var operators = OperatorsAt(EastOfUtc);
        var constructed = operators.DateTime(2025, 6, 1, null, null, null, null, null);

        Assert.AreEqual(Range(0, 1), operators.DurationBetween(constructed, At(EastOfUtc), "day"));
    }

    [TestMethod]
    public void DurationBetween_YearsAndMonths_CountFromMidnightAtTheRequestOffset()
    {
        var operators = OperatorsAt(EastOfUtc);
        var low = operators.ConvertDateToDateTime(new CqlDate(2024, 6, 2));

        Assert.AreEqual(Range(0, 1), operators.DurationBetween(low, At(EastOfUtc), "year"));
        Assert.AreEqual(Range(11, 12), operators.DurationBetween(low, At(EastOfUtc), "month"));
    }

    [TestMethod]
    public void DurationBetween_TwoValuesWithoutOffset_IsTheSameAtEveryOffset()
    {
        var operators = OperatorsAt(EastOfUtc);

        Assert.AreEqual(Range(0, 1), operators.DurationBetween(
            operators.ConvertDateToDateTime(BirthDate), operators.ConvertDateToDateTime(new CqlDate(2025, 6, 2)), "day"));
    }

    [TestMethod]
    public void DifferenceBetween_InDays_ReadsEachValueOnItsOwnCalendar()
    {
        var east = OperatorsAt(EastOfUtc);
        var west = OperatorsAt(WestOfUtc);

        Assert.AreEqual(1, east.DifferenceBetween(east.ConvertDateToDateTime(BirthDate), At(EastOfUtc), "day"));
        Assert.AreEqual(0, west.DifferenceBetween(west.ConvertDateToDateTime(BirthDate), At(WestOfUtc), "day"));
    }

    [TestMethod]
    public void DifferenceBetween_InDays_DoesNotNormalizeOffsets()
    {
        // 23:00 on 1 June at -05:00 is 2 June at the request's +02:00, but 1 June on its own calendar.
        var operators = OperatorsAt(EastOfUtc);
        var lateInTheWest = At(new DateTimeOffset(2025, 6, 1, 23, 0, 0, TimeSpan.FromHours(-5)));

        Assert.AreEqual(0, operators.DifferenceBetween(operators.ConvertDateToDateTime(BirthDate), lateInTheWest, "day"));
    }

    [TestMethod]
    public void DifferenceBetween_InDays_CountsTheCalendarDatesOfTwoValuesWithOffset()
    {
        // 23:30 on 1 June and 00:30 on 2 June, both at the request's +02:00: one calendar day apart, although both lie
        // on 1 June at UTC.
        var operators = OperatorsAt(EastOfUtc);
        var low = At(new DateTimeOffset(2025, 6, 1, 23, 30, 0, TimeSpan.FromHours(2)));

        Assert.AreEqual(1, operators.DifferenceBetween(low, At(EastOfUtc), "day"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_CountsHourBoundariesAtAHalfHourOffset()
    {
        // At +05:30 the hour boundaries fall at half past the UTC hour: 10:20 and 10:40 at +05:30 lie within one hour,
        // although 04:50 and 05:10 UTC straddle a UTC hour. DateTime() gives the request's +05:30 to a value with an
        // hour.
        var operators = OperatorsAt(new DateTimeOffset(2025, 6, 1, 12, 0, 0, new TimeSpan(5, 30, 0)));
        var low = At(new DateTimeOffset(2025, 6, 1, 10, 20, 0, new TimeSpan(5, 30, 0)));
        var high = At(new DateTimeOffset(2025, 6, 1, 10, 40, 0, new TimeSpan(5, 30, 0)));

        Assert.AreEqual(0, operators.DifferenceBetween(low, high, "hour"));
        Assert.AreEqual(0, operators.DifferenceBetween(
            operators.DateTime(2025, 6, 1, 10, 20, null, null, null), operators.DateTime(2025, 6, 1, 10, 40, null, null, null), "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_ReadsTwoValuesAtTheSameOffsetAtThatOffset()
    {
        // Offsets are normalized only "if the timezone offsets are not the same" (Appendix H, "Difference
        // Calculations"). 04:50 and 05:10 UTC straddle a UTC hour, whatever the request's offset; 10:20 and 10:40 at
        // +05:30 do not, also when the request is at UTC.
        var atFiveThirty = OperatorsAt(new DateTimeOffset(2025, 6, 1, 12, 0, 0, new TimeSpan(5, 30, 0)));
        var atUtc = OperatorsAt(new DateTimeOffset(2025, 6, 1, 12, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(1, atFiveThirty.DifferenceBetween(
            At(new DateTimeOffset(2025, 6, 1, 4, 50, 0, TimeSpan.Zero)), At(new DateTimeOffset(2025, 6, 1, 5, 10, 0, TimeSpan.Zero)), "hour"));
        Assert.AreEqual(0, atUtc.DifferenceBetween(
            At(new DateTimeOffset(2025, 6, 1, 10, 20, 0, new TimeSpan(5, 30, 0))),
            At(new DateTimeOffset(2025, 6, 1, 10, 40, 0, new TimeSpan(5, 30, 0))),
            "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_NormalizesTwoDifferentOffsetsToTheRequestOffset()
    {
        // 10:20 at +05:30 is 04:50 UTC; with 05:10 UTC the offsets differ, so both are read at the request's +05:30,
        // 10:20 and 10:40, within one hour.
        var operators = OperatorsAt(new DateTimeOffset(2025, 6, 1, 12, 0, 0, new TimeSpan(5, 30, 0)));

        Assert.AreEqual(0, operators.DifferenceBetween(
            At(new DateTimeOffset(2025, 6, 1, 10, 20, 0, new TimeSpan(5, 30, 0))),
            At(new DateTimeOffset(2025, 6, 1, 5, 10, 0, TimeSpan.Zero)),
            "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_CountsFromMidnightAtTheRequestOffset()
    {
        var east = OperatorsAt(EastOfUtc);
        var west = OperatorsAt(WestOfUtc);

        Assert.AreEqual(Range(1, 24), east.DifferenceBetween(east.ConvertDateToDateTime(BirthDate), At(EastOfUtc), "hour"));
        Assert.AreEqual(Range(0, 23), west.DifferenceBetween(west.ConvertDateToDateTime(BirthDate), At(WestOfUtc), "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_YearsOnEachCalendar_HoursAtTheRequestOffset()
    {
        // 03:00 UTC on 1 January is 05:00 at the request's +02:00: no year boundary on either value's calendar, and
        // five hours after midnight at +02:00, which is the earliest that 1 January may be.
        var operators = OperatorsAt(EastOfUtc);
        var newYear = operators.ConvertDateToDateTime(new CqlDate(2025, 1, 1));
        var high = At(new DateTimeOffset(2025, 1, 1, 3, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(0, operators.DifferenceBetween(newYear, high, "year"));
        Assert.AreEqual(Range(-18, 5), operators.DifferenceBetween(newYear, high, "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_NormalizesToTheRequestOffset()
    {
        // Midnight on 1 June at -05:00 is 07:00 on 1 June at +02:00: two hours later is 09:00.
        var operators = OperatorsAt(WestOfUtc);
        var midnight = operators.ConvertDateToDateTime(BirthDate);
        var nineInTheEast = At(new DateTimeOffset(2025, 6, 1, 9, 0, 0, TimeSpan.FromHours(2)));

        Assert.AreEqual(Range(-21, 2), operators.DifferenceBetween(midnight, nineInTheEast, "hour"));
    }

    [TestMethod]
    public void DifferenceAndDuration_TwoValuesWithOffset_CountDaysOnEachValuesOwnCalendar()
    {
        // Midnight UTC on 1 June and 00:30 on 2 June at +02:00: 1 June and 2 June on their own calendars, a day and
        // half an hour apart as each states its date and time of day, although only 22 hours and a half elapse.
        var operators = OperatorsAt(EastOfUtc);
        var low = At(new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(1, operators.DifferenceBetween(low, At(EastOfUtc), "day"));
        Assert.AreEqual(1, operators.DurationBetween(low, At(EastOfUtc), "day"));
        Assert.AreEqual(22, operators.DurationBetween(low, At(EastOfUtc), "hour"));
    }

    /// <summary>
    /// "When computing the duration between DateTime values with different timezone offsets, implementations should
    /// normalize to the timezone offset of the evaluation request timestamp, but only when the comparison precision is
    /// hours, minutes, seconds, or milliseconds." (CQL 1.5.3, Appendix B, "Duration").
    /// </summary>
    [TestMethod]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-13T00:00:00-06:00", "day", 1)]
    [DataRow("2017-03-13T00:00:00-06:00", "2017-03-12T00:00:00-07:00", "day", -1)]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-13T00:00:00-06:00", "hour", 23)]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-12T23:59:59-06:00", "day", 0)]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-19T00:00:00-06:00", "week", 1)]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-18T23:59:59-06:00", "week", 0)]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-19T00:00:00-06:00", "day", 7)]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-19T00:00:00-06:00", "hour", 167)]
    // A day that is whole in elapsed time, but not between the dates and times of day the values state.
    [DataRow("2017-03-12T12:00:00+00:00", "2017-03-13T10:00:00-06:00", "day", 0)]
    [DataRow("2017-03-12T12:00:00+00:00", "2017-03-13T10:00:00-06:00", "hour", 28)]
    public void DurationBetween_ValuesAtDifferentOffsets_NormalizesOnlyForHoursAndFiner(string low, string high, string precision, int expected)
    {
        var operators = OperatorsAt(EastOfUtc);

        Assert.IsTrue(CqlDateTime.TryParse(low, out var lowValue));
        Assert.IsTrue(CqlDateTime.TryParse(high, out var highValue));
        Assert.AreEqual(expected, operators.DurationBetween(lowValue, highValue, precision));
    }

    [TestMethod]
    public void DurationBetween_InDays_ValueWithoutOffset_IsReadAsWritten()
    {
        // 23:30 UTC on 1 June and 00:00 on 3 June without an offset: a day and half an hour apart as written. At the
        // request's +02:00 the first is 01:30 on 2 June, less than a day before the second.
        var operators = OperatorsAt(EastOfUtc);
        var low = At(new DateTimeOffset(2025, 6, 1, 23, 30, 0, TimeSpan.Zero));
        var high = new CqlDateTime(2025, 6, 3, 0, 0, 0, 0, null, null);

        Assert.AreEqual(1, operators.DurationBetween(low, high, "day"));
        Assert.AreEqual(22, operators.DurationBetween(low, high, "hour"));
    }

    [TestMethod]
    public void DurationAndDifference_AtTheStartOfTheCalendar()
    {
        // Midnight on 1 January of year 1 at +02:00 lies before the first representable instant; the count is still
        // made from it.
        var operators = OperatorsAt(EastOfUtc);
        var first = operators.ConvertDateToDateTime(new CqlDate(1, 1, 1));
        var high = At(new DateTimeOffset(1, 1, 2, 12, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(Range(0, 1), operators.DurationBetween(first, high, "day"));
        Assert.AreEqual(Range(14, 38), operators.DurationBetween(first, high, "hour"));
        Assert.AreEqual(1, operators.DifferenceBetween(first, high, "day"));
        Assert.AreEqual(Range(15, 38), operators.DifferenceBetween(first, high, "hour"));
    }

    [TestMethod]
    public void DifferenceBetween_InHours_AtTheStartOfTheCalendar_WestOfUtc()
    {
        // 03:00 UTC on 1 January of year 1 is 22:00 on 31 December of year 0 at -05:00, before the first representable
        // instant; midnight on 2 January at -05:00 is 26 hours later.
        var operators = OperatorsAt(WestOfUtc);
        var low = At(new DateTimeOffset(1, 1, 1, 3, 0, 0, TimeSpan.Zero));
        var high = operators.ConvertDateToDateTime(new CqlDate(1, 1, 2));

        Assert.AreEqual(Range(26, 49), operators.DifferenceBetween(low, high, "hour"));
        Assert.AreEqual(1, operators.DifferenceBetween(low, high, "day"));
    }

    [TestMethod]
    public void DurationAndDifference_AtTheEndOfTheCalendar_ReadTheLastDayAtTheRequestOffset()
    {
        // Midnight on 31 December 9999 at -05:00 is 05:00 UTC, still within range.
        var operators = OperatorsAt(WestOfUtc);
        var last = operators.ConvertDateToDateTime(new CqlDate(9999, 12, 31));
        var low = At(new DateTimeOffset(9999, 12, 29, 12, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(Range(1, 2), operators.DurationBetween(low, last, "day"));
        Assert.AreEqual(Range(41, 64), operators.DifferenceBetween(low, last, "hour"));
    }

    [TestMethod]
    [DataRow(5, 0)]
    [DataRow(5, 30)]
    public void DifferenceBetween_InHours_AtTheEndOfTheCalendar_EastOfUtc(int offsetHours, int offsetMinutes)
    {
        // 23:00 UTC on 31 December 9999 lies in year 10000 at the request's offset; counted from midnight on
        // 31 December at that offset, 28 hour boundaries of that offset are crossed.
        var offset = new TimeSpan(offsetHours, offsetMinutes, 0);
        var operators = OperatorsAt(new DateTimeOffset(2025, 6, 2, 0, 30, 0, offset));
        var low = operators.ConvertDateToDateTime(new CqlDate(9999, 12, 31));
        var high = At(new DateTimeOffset(9999, 12, 31, 23, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(Range(5, 28), operators.DifferenceBetween(low, high, "hour"));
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
