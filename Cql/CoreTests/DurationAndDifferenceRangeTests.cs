/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// The range of a duration or a difference between values that leave components out. CQL 2.0.0, Language Semantics,
/// "Determining Difference and Duration": "The lower bound of that range is found by determining the duration between
/// the maximum possible value of the first comparand and the minimum possible value of the second comparand; and the
/// upper bound is determined using the minimum possible value of the first comparand and the maximum possible value of
/// the second".
/// <para>
/// A Date stands for whole days, so one that names the day is exact. A DateTime or a Time stands for every instant down
/// to the millisecond of what it names, which is the reading the conformance suite follows for
/// <c>DateTimeDurationBetweenUncertainAdd</c>, <c>DateTimeDurationBetweenUncertainInterval2</c>,
/// <c>DateTimeDurationBetweenYear</c> and <c>DateTimeUncertain</c>. A value that names the second is exact: "seconds
/// and milliseconds are considered a single precision with decimal semantics" (Appendix B, "Duration").
/// </para>
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class DurationAndDifferenceRangeTests
{
    private static readonly CqlContext Context = FhirCqlContext.WithDataSource();

    private static CqlDate Date(string value) =>
        CqlDate.TryParse(value, out var date) ? date! : throw new ArgumentException(value);

    private static CqlDateTime DateTime(string value) =>
        CqlDateTime.TryParse(value, out var dateTime) ? dateTime! : throw new ArgumentException(value);

    private static CqlTime Time(string value) =>
        CqlTime.TryParse(value, out var time) ? time! : throw new ArgumentException(value);

    [TestMethod]
    [DataRow("2014-01-15", "2014-02", "day", 17, 44, DisplayName = "Language Semantics: days between Date(2014, 1, 15) and Date(2014, 2)")]
    [DataRow("2012-01", "2012-02", "day", 1, 59, DisplayName = "Language Semantics: days between @2012-01 and @2012-02")]
    [DataRow("2014-01-15", "2014-02-01", "day", 17, 17, DisplayName = "two dates that name the day")]
    [DataRow("2014-02", "2014-01-15", "day", -44, -17, DisplayName = "the first example with its arguments exchanged")]
    [DataRow("2012-01-01", "2012-02-01", "month", 1, 1, DisplayName = "Appendix B: months between @2012-01-01 and @2012-02-01")]
    [DataRow("2005", "2010", "year", 4, 5, DisplayName = "two dates that name the year")]
    [DataRow("2014-01-15", "2014-02", "week", 2, 6, DisplayName = "weeks")]
    public void DurationBetweenDates(string low, string high, string precision, int expectedLow, int expectedHigh) =>
        Assert.AreEqual((expectedLow, expectedHigh), Date(low).WholeCalendarPeriodsRangeBetween(Date(high), precision));

    [TestMethod]
    [DataRow("2014-01-15", "2014-02", "day", 16, 44, DisplayName = "the operand of DateTimeDurationBetweenUncertainAdd, Multiply and Subtract")]
    [DataRow("2005", "2006-05", "month", 4, 16, DisplayName = "DateTimeDurationBetweenUncertainInterval2")]
    [DataRow("2005", "2010", "year", 4, 5, DisplayName = "DateTimeDurationBetweenYear")]
    [DataRow("2015-02-10", "2015-03", "day", 18, 49, DisplayName = "DateTimeUncertain")]
    [DataRow("2005-05", "2010-04", "year", 4, 4, DisplayName = "DateTimeDurationBetweenYearOffset")]
    [DataRow("2005", "2006-07", "month", 6, 18, DisplayName = "the operand of DateTimeDurationBetweenMonthUncertain")]
    [DataRow("2005", "2006-02", "month", 1, 13, DisplayName = "the operand of DateTimeDurationBetweenMonthUncertain2")]
    [DataRow("2017-08-07T17:00", "2017-08-14", "day", 6, 7, DisplayName = "Language Semantics: days between @2017-08-07T17:00 and @2017-08-14T")]
    [DataRow("2024-01-01", "2024-01-10", "day", 8, 9, DisplayName = "two date times that name the day")]
    [DataRow("2014-02", "2014-01-15", "day", -44, -16, DisplayName = "the first row with its arguments exchanged")]
    [DataRow("2010-10-12T12:05", "2008-08-15T08:08", "day", -788, -788, DisplayName = "DateTimeDurationBetweenDaysDiffYears")]
    [DataRow("2017-03-12T01:00:00-07:00", "2017-03-12T03:00:00-06:00", "hour", 1, 1, DisplayName = "DurationInHoursA: a value that names the second is exact")]
    [DataRow("2017-11-05T01:30:00-06:00", "2017-11-05T01:15:00-07:00", "minute", 45, 45, DisplayName = "DurationInMinutesA: a value that names the second is exact")]
    [DataRow("2012-03-10T22:05:09", "2012-03-10T22:05:10.500", "second", 1, 1, DisplayName = "seconds between a second and a millisecond value")]
    [DataRow("2012-03-10T22:05:09", "2012-03-10T22:05:10.500", "millisecond", 501, 1500, DisplayName = "milliseconds between a second and a millisecond value")]
    [DataRow("2012-03-10T10:00:05", "2012-03-10T10:01", "second", 55, 114, DisplayName = "seconds between a second and a minute value: only the minute value has a range")]
    [DataRow("2012-03-10T10:02", "2012-03-10T10:01:05", "second", -114, -55, DisplayName = "seconds between a minute and a second value: only the minute value has a range")]
    public void DurationBetweenDateTimes(string low, string high, string precision, int expectedLow, int expectedHigh) =>
        Assert.AreEqual(
            (expectedLow, expectedHigh),
            DateTime(low).WholeCalendarPeriodsRangeBetween(DateTime(high), precision, TimeSpan.Zero));

    [TestMethod]
    [DataRow("T06", "T07:00:00", "hour", 0, 1, DisplayName = "hours between @T06 and @T07:00:00")]
    [DataRow("T20:26:15.555", "T23:25:15.555", "hour", 2, 2, DisplayName = "TimeDurationBetweenHour")]
    [DataRow("T23:20", "T23:25:15.555", "minute", 4, 5, DisplayName = "a time that names the minute")]
    [DataRow("T23:25:10", "T23:25:15.555", "second", 5, 5, DisplayName = "a time that names the second is exact")]
    [DataRow("T10:00:05", "T10:01", "second", 55, 114, DisplayName = "seconds between a second and a minute time: only the minute time has a range")]
    [DataRow("T10:02", "T10:01:05", "second", -114, -55, DisplayName = "seconds between a minute and a second time: only the minute time has a range")]
    public void DurationBetweenTimes(string low, string high, string precision, int expectedLow, int expectedHigh) =>
        Assert.AreEqual((expectedLow, expectedHigh), Time(low).WholeCalendarPeriodsRangeBetween(Time(high), precision));

    [TestMethod]
    [DataRow("2012-03-10T22:05:09.000", "2013-03-10T22:05:09.000", "year")]
    [DataRow("2012-03-10T22:05:09", "2013-03-10T22:05:08", "year")]
    [DataRow("2012-03-10T22:05:09+02:00", "2012-04-10T22:05:09-05:00", "month")]
    [DataRow("2012-03-10T22:05:09.123", "2012-03-20T07:19:33.456", "week")]
    [DataRow("2017-03-12T00:00:00-07:00", "2017-03-13T00:00:00-06:00", "day")]
    [DataRow("2012-03-10T22:05:09.123+01:00", "2012-03-11T07:19:33.456", "hour")]
    [DataRow("2012-03-10T22:05:09.123", "2012-03-10T07:19:33.456", "minute")]
    [DataRow("2012-03-10T22:05:09.123", "2012-03-10T22:19:33.456", "second")]
    [DataRow("2012-03-10T22:05:09.123", "2012-03-10T22:05:10.456", "millisecond")]
    public void DurationBetweenExactDateTimes_IsTheOperatorsCount(string low, string high, string precision)
    {
        var count = Context.Operators.DurationBetween(DateTime(low), DateTime(high), precision);
        var offset = Context.Operators.Now()!.Value.DateTimeOffset.Offset;

        Assert.IsNotNull(count);
        Assert.IsTrue(count.Value.IsCertain);
        Assert.AreEqual(
            (count.Value.Low, count.Value.High),
            DateTime(low).WholeCalendarPeriodsRangeBetween(DateTime(high), precision, offset));
    }

    [TestMethod]
    [DataRow("2024-01-01", "2024-01-10", "day", 9, 9, DisplayName = "two date times that name the day")]
    [DataRow("2014-01-15", "2014-02", "day", 17, 44, DisplayName = "a date time that names the month")]
    [DataRow("2005", "2006-07", "month", 7, 18, DisplayName = "the operand of DateTimeDifferenceUncertain")]
    [DataRow("2012-03-10T22", "2012-03-11T02:30:00.000", "hour", 4, 4, DisplayName = "a date time that names the hour crosses the same hour boundaries")]
    [DataRow("2012-03-10", "2012-03-11T02:30:00.000", "hour", 3, 26, DisplayName = "a date time that names the day")]
    public void DifferenceBetweenDateTimes(string low, string high, string precision, int expectedLow, int expectedHigh) =>
        Assert.AreEqual(
            (expectedLow, expectedHigh),
            DateTime(low).BoundariesRangeBetween(DateTime(high), precision, TimeSpan.Zero));

    [TestMethod]
    [DataRow("2014-01-15", "2014-02", "day", 17, 44, DisplayName = "a date that names the month")]
    [DataRow("2005", "2006-07", "month", 7, 18, DisplayName = "a date that names the year")]
    [DataRow("2011-12-31", "2012-01-01", "year", 1, 1, DisplayName = "two dates that name the day")]
    public void DifferenceBetweenDates(string low, string high, string precision, int expectedLow, int expectedHigh) =>
        Assert.AreEqual((expectedLow, expectedHigh), Date(low).BoundariesRangeBetween(Date(high), precision));

    [TestMethod]
    [DataRow("T20", "T23:25:15.555", "hour", 3, 3, DisplayName = "TimeDifferenceHour")]
    [DataRow("T20", "T23:25:15.555", "minute", 146, 205, DisplayName = "a time that names the hour")]
    public void DifferenceBetweenTimes(string low, string high, string precision, int expectedLow, int expectedHigh) =>
        Assert.AreEqual((expectedLow, expectedHigh), Time(low).BoundariesRangeBetween(Time(high), precision));

    [TestMethod]
    public void AValueOfTheLastYear_RangesToTheLastRepresentableInstant()
    {
        Assert.AreEqual((0, 364), Date("9999-01-01").WholeCalendarPeriodsRangeBetween(Date("9999"), "day"));
        Assert.AreEqual(
            (0, 364),
            DateTime("9999-01-01T00:00:00.000").WholeCalendarPeriodsRangeBetween(DateTime("9999"), "day", TimeSpan.Zero));
    }
}
