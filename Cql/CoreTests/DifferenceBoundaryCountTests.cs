/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Iso8601;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// <c>difference between</c> counts the boundaries crossed between two values. CQL 1.5.3 Errata 2, Appendix B,
/// "Difference": "The difference between operator returns the number of boundaries crossed for the specified precision
/// between the first and second arguments. If the first argument is after the second argument, the result is negative."
/// For weeks, "Sunday is considered to be the first day of the week for the purposes of determining the number of
/// boundaries crossed." Appendix H, "Difference Calculations", truncates both values to the unit and subtracts, so
/// exchanging the arguments changes the sign of the count and nothing else.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class DifferenceBoundaryCountTests
{
    private static readonly CqlContext Context = FhirCqlContext.WithDataSource();

    private static CqlDate Date(string value) =>
        CqlDate.TryParse(value, out var date) ? date! : throw new ArgumentException(value);

    private static CqlDateTime DateTime(string value) =>
        CqlDateTime.TryParse(value, out var dateTime) ? dateTime! : throw new ArgumentException(value);

    private static CqlTime Time(string value) =>
        CqlTime.TryParse(value, out var time) ? time! : throw new ArgumentException(value);

    [TestMethod]
    [DataRow("2024-01-01T12:00:00.000", "2024-01-10T06:00:00.000", "day", 9, DisplayName = "days, the later value earlier in its day")]
    [DataRow("2024-01-01T06:00:00.000", "2024-01-10T12:00:00.000", "day", 9, DisplayName = "days, the later value later in its day")]
    [DataRow("2024-01-01T23:59:59.999", "2024-01-10T00:00:00.000", "day", 9, DisplayName = "days, from the last millisecond of a day to midnight")]
    [DataRow("2024-01-01T23:59:59.999", "2024-01-02T00:00:00.000", "day", 1, DisplayName = "days, one millisecond across midnight")]
    [DataRow("2024-01-01T00:00:00.000", "2024-01-01T23:59:59.999", "day", 0, DisplayName = "days, within one day")]
    [DataRow("2024-01-10T02:45:00.000", "2024-01-10T06:30:00.000", "hour", 4, DisplayName = "hours")]
    [DataRow("2024-01-10T02:59:59.999", "2024-01-10T03:00:00.000", "hour", 1, DisplayName = "hours, one millisecond across the hour")]
    [DataRow("2024-01-10T06:27:40.000", "2024-01-10T06:30:20.000", "minute", 3, DisplayName = "minutes")]
    [DataRow("2024-01-10T06:27:59.999", "2024-01-10T06:28:00.000", "minute", 1, DisplayName = "minutes, one millisecond across the minute")]
    [DataRow("2024-01-10T06:27:40.900", "2024-01-10T06:27:43.100", "second", 3, DisplayName = "seconds")]
    [DataRow("2024-01-10T06:27:40.999", "2024-01-10T06:27:41.000", "second", 1, DisplayName = "seconds, one millisecond across the second")]
    [DataRow("2024-01-10T06:27:40.900", "2024-01-10T06:27:43.100", "millisecond", 2200, DisplayName = "milliseconds")]
    [DataRow("2024-01-06T01:00:00.000", "2024-01-06T23:00:00.000", "week", 0, DisplayName = "weeks, within a Saturday")]
    [DataRow("2024-01-06T23:00:00.000", "2024-01-07T01:00:00.000", "week", 1, DisplayName = "weeks, Saturday into Sunday")]
    [DataRow("2024-01-07T00:00:00.000", "2024-01-13T23:59:59.999", "week", 0, DisplayName = "weeks, Sunday to the end of Saturday")]
    [DataRow("2024-01-06T12:00:00.000", "2024-01-21T12:00:00.000", "week", 3, DisplayName = "weeks, three Sundays")]
    [DataRow("2024-01-08T12:00:00.000", "2024-01-20T12:00:00.000", "week", 1, DisplayName = "weeks, Monday to the Saturday of the next week")]
    [DataRow("2024-01-01T23:00:00.000+10:00", "2024-01-02T01:00:00.000-10:00", "day", 1, DisplayName = "days, two different offsets")]
    [DataRow("2024-01-01T23:00:00.000+10:00", "2024-01-02T01:00:00.000-10:00", "hour", 22, DisplayName = "hours, two different offsets")]
    [DataRow("2023-12-31T23:59:59.999", "2024-01-01T00:00:00.000", "month", 1, DisplayName = "months")]
    [DataRow("2023-12-31T23:59:59.999", "2024-01-01T00:00:00.000", "year", 1, DisplayName = "years")]
    public void BetweenDateTimes_IsTheSameCountInBothDirections(string low, string high, string precision, int expected)
    {
        Assert.AreEqual(expected, Context.Operators.DifferenceBetween(DateTime(low), DateTime(high), precision));
        Assert.AreEqual(-expected, Context.Operators.DifferenceBetween(DateTime(high), DateTime(low), precision));
        Assert.AreEqual(expected, DateTime(low).BoundariesBetween(DateTime(high), precision));
        Assert.AreEqual(-expected, DateTime(high).BoundariesBetween(DateTime(low), precision));
    }

    [TestMethod]
    [DataRow("2024-01-01", "2024-01-10", "day", 9, DisplayName = "days")]
    [DataRow("2024-02-28", "2024-03-01", "day", 2, DisplayName = "days, across 29 February")]
    [DataRow("2024-01-06", "2024-01-07", "week", 1, DisplayName = "weeks, Saturday to Sunday")]
    [DataRow("2024-01-07", "2024-01-13", "week", 0, DisplayName = "weeks, Sunday to Saturday")]
    [DataRow("2024-01-08", "2024-01-06", "week", -1, DisplayName = "weeks, Monday back to Saturday")]
    [DataRow("2023-12-31", "2024-01-01", "month", 1, DisplayName = "months")]
    public void BetweenDates_IsTheSameCountInBothDirections(string low, string high, string precision, int expected)
    {
        Assert.AreEqual(expected, Context.Operators.DifferenceBetween(Date(low), Date(high), precision));
        Assert.AreEqual(-expected, Context.Operators.DifferenceBetween(Date(high), Date(low), precision));
    }

    [TestMethod]
    [DataRow("T02:45:00.000", "T06:30:00.000", "hour", 4, DisplayName = "hours")]
    [DataRow("T06:27:40.000", "T06:30:20.000", "minute", 3, DisplayName = "minutes")]
    [DataRow("T06:27:40.900", "T06:27:43.100", "second", 3, DisplayName = "seconds")]
    [DataRow("T06:27:40.900", "T06:27:43.100", "millisecond", 2200, DisplayName = "milliseconds")]
    public void BetweenTimes_IsTheSameCountInBothDirections(string low, string high, string precision, int expected)
    {
        Assert.AreEqual(expected, Context.Operators.DifferenceBetween(Time(low), Time(high), precision));
        Assert.AreEqual(-expected, Context.Operators.DifferenceBetween(Time(high), Time(low), precision));
    }

    [TestMethod]
    public void BetweenDateTimes_AgreesWithTheTruncatedValuesOverASweep()
    {
        // Every pair from a grid of instants around midnight, the hour, the minute, the second and a Sunday.
        DateTimeOffset[] instants =
        [
            .. from day in new[] { 5, 6, 7, 8, 14 }
               from time in new[]
               {
                   TimeSpan.Zero, new TimeSpan(0, 0, 0, 0, 1), new TimeSpan(0, 2, 59, 59, 999), new TimeSpan(3, 0, 0),
                   new TimeSpan(0, 12, 30, 30, 500), new TimeSpan(0, 23, 59, 59, 999)
               }
               select new DateTimeOffset(2024, 1, day, 0, 0, 0, TimeSpan.Zero) + time
        ];

        foreach (var low in instants)
            foreach (var high in instants)
            {
                var first = new CqlDateTime(low, DateTimePrecision.Millisecond);
                var second = new CqlDateTime(high, DateTimePrecision.Millisecond);

                assert("day", (high.Date - low.Date).Days);
                assert("hour", (int)(truncate(high, TimeSpan.TicksPerHour) - truncate(low, TimeSpan.TicksPerHour)).TotalHours);
                assert("minute", (int)(truncate(high, TimeSpan.TicksPerMinute) - truncate(low, TimeSpan.TicksPerMinute)).TotalMinutes);
                assert("second", (int)(truncate(high, TimeSpan.TicksPerSecond) - truncate(low, TimeSpan.TicksPerSecond)).TotalSeconds);
                assert("week", (sundayOnOrBefore(high) - sundayOnOrBefore(low)).Days / 7);

                void assert(string precision, int expected) =>
                    Assert.AreEqual(expected, first.BoundariesBetween(second, precision), $"{precision} between {low:o} and {high:o}");
            }

        static DateTimeOffset truncate(DateTimeOffset value, long ticksPerUnit) => value.AddTicks(-(value.Ticks % ticksPerUnit));

        static DateTime sundayOnOrBefore(DateTimeOffset value) => value.Date.AddDays(-(int)value.DayOfWeek);
    }

    [TestMethod]
    public void InMilliseconds_OutsideTheRangeOfInteger_IsNull()
    {
        Assert.IsNull(Context.Operators.DifferenceBetween(DateTime("1900-01-01T00:00:00.000"), DateTime("2024-01-01T00:00:00.000"), "millisecond"));
        Assert.IsNull(Context.Operators.DifferenceBetween(DateTime("2024-01-01T00:00:00.000"), DateTime("1900-01-01T00:00:00.000"), "millisecond"));
    }
}
