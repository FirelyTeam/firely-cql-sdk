/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Iso8601;

namespace Hl7.Cql.Primitives
{
    internal static class CqlDateTimeMath
    {
        public const int DaysPerWeek = 7;
        public const double DaysPerWeekDouble = 7.0d;

        // The conversions below are the ones the "Equivalent" section of "Comparison Operators"
        // (CQL Appendix B – Reference) lists after: "calendar-time duration unit conversions shall be
        // performed according to calendar duration semantics:", each quoted on its constant.

        /// <summary>The number of months in a calendar year: "1 year ~ 12 months".</summary>
        public const int MonthsPerYear = 12;

        /// <summary>The number of days in a calendar year: "1 year ~ 365 days".</summary>
        public const int DaysPerYear = 365;

        /// <summary>The number of days in a calendar month: "1 month ~ 30 days".</summary>
        public const int DaysPerMonth = 30;

        /// <summary>The number of hours in a day: "1 day = 24 hours".</summary>
        public const int HoursPerDay = 24;

        /// <summary>The number of minutes in an hour: "1 hour = 60 minutes".</summary>
        public const int MinutesPerHour = 60;

        /// <summary>The number of seconds in a minute: "1 minute = 60 seconds".</summary>
        public const int SecondsPerMinute = 60;

        /// <summary>The number of milliseconds in a second: "1 second = 1000 milliseconds".</summary>
        public const int MillisecondsPerSecond = 1000;

        private const long MillisecondsPerMinute = (long)SecondsPerMinute * MillisecondsPerSecond;
        private const long MillisecondsPerHour = MinutesPerHour * MillisecondsPerMinute;
        private const long MillisecondsPerDay = HoursPerDay * MillisecondsPerHour;

        /// <summary>
        /// Returns the number of boundaries of the specified precision between the two values: the count of whole
        /// units of the second value, truncated to the precision, minus that of the first.
        /// If the first value is after the second, the result is negative.
        /// </summary>
        /// <remarks>
        /// This method is primarily used by the "difference between" operator, which counts boundaries crossed.
        /// </remarks>
        /// <seealso href="https://cql.hl7.org/09-b-cqlreference.html#difference"/>
        internal static int? BoundariesBetween(DateTimeOffset? low, DateTimeOffset? high, string? precision)
        {
            if (low is not {} firstDto || high is not {} secondDto || precision is null)
                return null;

            switch (precision)
            {
                // https://cql.hl7.org/09-b-cqlreference.html#difference
                // UCUM units not supported here

                case "year":
                    var yearDiff = (secondDto.Year - firstDto.Year);
                    return yearDiff;

                case "month":
                    var monthDiff = (12 * (secondDto.Year - firstDto.Year) + secondDto.Month - firstDto.Month);
                    return monthDiff;

                // The count of boundaries is the number of whole units on the clock of each value, subtracted: integer
                // arithmetic on the truncated values, the same in both directions.

                case "week":
                    // "Sunday is considered to be the first day of the week" (Appendix B, "Difference"). Day 0 of the
                    // clock, 1 January of year 1, is a Monday.
                    return boundaries(TimeSpan.TicksPerDay * DaysPerWeek, TimeSpan.TicksPerDay);

                case "day":
                    return boundaries(TimeSpan.TicksPerDay);

                case "hour":
                    return boundaries(TimeSpan.TicksPerHour);

                case "minute":
                    return boundaries(TimeSpan.TicksPerMinute);

                case "second":
                    return boundaries(TimeSpan.TicksPerSecond);

                case "millisecond":
                    return boundaries(TimeSpan.TicksPerMillisecond);

                default: throw new ArgumentException($"Unit '{precision}' is not supported.");
            }

            // A count outside the range of Integer cannot be represented.
            int? boundaries(long ticksPerUnit, long ticksBeforeFirstBoundary = 0)
            {
                var count = (secondDto.Ticks + ticksBeforeFirstBoundary) / ticksPerUnit
                            - (firstDto.Ticks + ticksBeforeFirstBoundary) / ticksPerUnit;
                return count is >= int.MinValue and <= int.MaxValue ? (int)count : null;
            }
        }

        /// <summary>
        /// Returns the number of whole calendar periods for the specified precision between the arguments.
        /// If <paramref name="low"/> is after <paramref name="high"/>, the result is negative.
        /// </summary>
        /// <remarks>
        /// A year or a month that ends on the anniversary date is whole once the time of day of the start has been
        /// reached (CQL Appendix H – Time Interval Calculations, "Calculating Duration in Years" and "Calculating
        /// Duration in Months"). The anniversary date is the day of the start, or the last day of the ending month when
        /// that month has no such day. The times of day are compared to <paramref name="timeOfDayPrecision"/>, the finest
        /// precision both arguments specify; at day precision or coarser they are not compared.
        /// <para>
        /// For years and months, when one argument specifies the time of day further than the other, the result is
        /// therefore the count at the coarser precision: times of day that agree as far as both go count as the same.
        /// The specification defines such a duration as an uncertainty wherever the components only one argument
        /// specifies can change the count (CQL Language Semantics, "Determining Difference and Duration"). The callers
        /// that give one count at the first and one at the last instant an argument can stand for as its two ends.
        /// </para>
        /// </remarks>
        /// <seealso href="https://cql.hl7.org/09-b-cqlreference.html#duration"/>
        internal static int? WholeCalendarPeriodsBetween(
            DateTimeOffset? low,
            DateTimeOffset? high,
            string? precision,
            DateTimePrecision timeOfDayPrecision = DateTimePrecision.Unknown)
        {
            if (low is not {} firstDto || high is not {} secondDto  || precision == null)
                return null;

            var calendar = new GregorianCalendar();
            switch (precision)
            {
                // https://cql.hl7.org/09-b-cqlreference.html#difference
                // UCUM units not supported here

                case "year":
                    var yearDiff = secondDto.Year - firstDto.Year;
                    var firstDayInYear = firstDto.DayOfYear;
                    var secondDayInYear = secondDto.DayOfYear;
                    var timeOfDayOrder = CompareTimeOfDay(secondDto, firstDto, timeOfDayPrecision);

                    var firstIsLeapDay = calendar.IsLeapDay(firstDto.Year, firstDto.Month, firstDto.Day);
                    var secondIsLeapDay = calendar.IsLeapDay(secondDto.Year, secondDto.Month, secondDto.Day);

                    // Counted back from or to 29 February, the whole years are the negative of those counted forwards from
                    // the earlier date to the later one, so 28 February is the anniversary of 29 February in a year
                    // without one in both directions. The calendar dates are compared each in its own offset, as the
                    // count reads them, and the leap-day cases below only count forwards.
                    if ((firstIsLeapDay || secondIsLeapDay) && secondDto.Date < firstDto.Date)
                        return -WholeCalendarPeriodsBetween(secondDto, firstDto, precision, timeOfDayPrecision);

                    // born on leap day
                    if (firstIsLeapDay)
                    {
                        if (DateTime.IsLeapYear(secondDto.Year))
                        {
                            // born 2-29-2020
                            // age as of 2-28-2024 = 3
                            // day is before 2/29
                            if (secondDto.DayOfYear < 60)
                                return yearDiff - 1;

                            // On 29 February, the anniversary date itself, the time of day decides.
                            if (secondDto.DayOfYear == 60 && yearDiff > 0 && timeOfDayOrder < 0)
                                return yearDiff - 1;

                            // equals or is after
                            return yearDiff;
                        }

                        // In a year without a leap day the anniversary of 29 February is 28 February, the year's 59th day,
                        // which is also where adding a year to the leap day lands. On the anniversary date itself the
                        // year is whole once the start's time of day has been reached.
                        // born 2-29-2020
                        // age as of 2-28-2025 = 5
                        if (secondDayInYear > 59)
                            return yearDiff;
                        if (secondDayInYear == 59 && timeOfDayOrder >= 0)
                            return yearDiff;

                        return yearDiff - 1;
                    }

                    // born on 3/1/2015
                    // as of 2/29/2024
                    if (secondIsLeapDay)
                    {
                        if (DateTime.IsLeapYear(firstDto.Year))
                        {
                            // first date is leap year (not leap day)
                            // first date is not leap day per the logic but if after leap day then year-1
                            if (firstDto.DayOfYear > 59)
                                return yearDiff - 1;

                            return yearDiff;
                        }

                        if (firstDayInYear < 60)
                            return yearDiff;

                        return yearDiff - 1;
                    }

                    // In 2020 (leap year), 2-29 is day 60 and 3-1 is day 61.
                    // In 2021 (non-leap )year, 3-1 is day 60.
                    // Subtract 2-29 out of the equation for leap years
                    // for leap years, this normalizes 3-1 from being day 61 back to day 60.
                    if (DateTime.IsLeapYear(firstDto.Year) && firstDayInYear > 60)
                        firstDayInYear -= 1;
                    if (DateTime.IsLeapYear(secondDto.Year) && secondDayInYear > 60)
                        secondDayInYear -= 1;

                    // On the anniversary date the time of day decides.
                    var dayInYearOrder = secondDayInYear.CompareTo(firstDayInYear);
                    if (dayInYearOrder == 0)
                        dayInYearOrder = timeOfDayOrder;
                    if (yearDiff > 0 && dayInYearOrder < 0)
                        yearDiff -= 1;
                    else if (yearDiff < 0 && dayInYearOrder > 0)
                        yearDiff += 1;
                    return yearDiff;

                case "month":
                    var monthDiff = (12 * (secondDto.Year - firstDto.Year) + secondDto.Month - firstDto.Month);

                    // Counted back, the whole months are the negative of those counted forwards from the earlier
                    // month to the later one.
                    if (monthDiff < 0)
                        return -WholeCalendarPeriodsBetween(secondDto, firstDto, precision, timeOfDayPrecision);

                    // The anniversary date is the day of the start in the ending month, or the last day of that
                    // month when it has no such day. On the anniversary date the time of day decides.
                    var anniversaryDay = Math.Min(firstDto.Day, DateTime.DaysInMonth(secondDto.Year, secondDto.Month));
                    var dayInMonthOrder = secondDto.Day.CompareTo(anniversaryDay);
                    if (dayInMonthOrder == 0)
                        dayInMonthOrder = CompareTimeOfDay(secondDto, firstDto, timeOfDayPrecision);
                    if (monthDiff > 0 && dayInMonthOrder < 0)
                        monthDiff -= 1;
                    return monthDiff;

                // A count outside the range of Integer cannot be represented.
                case "week":        return OverflowGuard.ToInt32(secondDto.Subtract(firstDto).TotalDays / DaysPerWeekDouble);
                case "day":
                                    return OverflowGuard.ToInt32(secondDto.Subtract(firstDto).TotalDays);
                case "hour":        return OverflowGuard.ToInt32(secondDto.Subtract(firstDto).TotalHours);
                case "minute":      return OverflowGuard.ToInt32(secondDto.Subtract(firstDto).TotalMinutes);
                case "second":      return OverflowGuard.ToInt32(secondDto.Subtract(firstDto).TotalSeconds);
                case "millisecond": return OverflowGuard.ToInt32(secondDto.Subtract(firstDto).TotalMilliseconds);
                default:            throw new ArgumentException($"Unit '{precision}' is not supported.");
            }
        }

        /// <summary>
        /// Compares the times of day of <paramref name="x"/> and <paramref name="y"/>, each in its own timezone offset,
        /// to <paramref name="precision"/>.
        /// </summary>
        /// <remarks>
        /// At day precision or coarser a value specifies no time of day, so the result is 0. Seconds and milliseconds
        /// compare as one precision: the "Duration" section of "Date and Time Operators" (CQL Appendix B – Reference)
        /// states "when calculating duration, just like date and time comparison calculations, seconds and
        /// milliseconds are considered a single precision with decimal semantics."
        /// <para>
        /// Each time of day is read in its own timezone offset, because this comparison decides a count of years or
        /// months, and the same section says to normalize offsets "only when the comparison precision is hours,
        /// minutes, seconds, or milliseconds." So <c>years between @2012-03-10T22:05:09+00:00 and
        /// @2013-03-10T22:05:09+01:00</c> is 1, although <c>@2013-03-10T22:05:09+01:00 = @2013-03-10T22:05:09+00:00</c>,
        /// which compares at second precision and so normalizes, is false: in UTC that end falls an hour short of the
        /// start's time of day.
        /// </para>
        /// </remarks>
        /// <returns>Less than zero if the time of day of <paramref name="x"/> is earlier, zero if it is the same,
        /// and greater than zero if it is later.</returns>
        private static int CompareTimeOfDay(DateTimeOffset x, DateTimeOffset y, DateTimePrecision precision) =>
            precision switch
            {
                DateTimePrecision.Hour   => x.Hour.CompareTo(y.Hour),
                DateTimePrecision.Minute => (x.Hour, x.Minute).CompareTo((y.Hour, y.Minute)),
                DateTimePrecision.Second
                    or DateTimePrecision.Millisecond => x.TimeOfDay.CompareTo(y.TimeOfDay),
                _                        => 0,
            };

        /// <summary>
        /// Two moments given as ticks, as <see cref="DateTimeOffset"/> values at offset zero. When one of them lies
        /// outside the range of <see cref="DateTime"/>, which reading a value at an offset can cause by up to that
        /// offset, both are moved by one day into it. That moves neither the time between them nor where their hour,
        /// minute, second and millisecond boundaries fall.
        /// </summary>
        /// <returns>The two moments, or <see langword="null"/> when no such move brings both into range.</returns>
        internal static (DateTimeOffset Low, DateTimeOffset High)? InRange(long lowTicks, long highTicks)
        {
            var earliest = Math.Min(lowTicks, highTicks);
            var latest = Math.Max(lowTicks, highTicks);
            var shift = earliest < DateTime.MinValue.Ticks ? TimeSpan.TicksPerDay
                : latest > DateTime.MaxValue.Ticks ? -TimeSpan.TicksPerDay
                : 0;

            if (earliest + shift < DateTime.MinValue.Ticks || latest + shift > DateTime.MaxValue.Ticks)
                return null;

            return (new DateTimeOffset(new DateTime(lowTicks + shift), TimeSpan.Zero),
                new DateTimeOffset(new DateTime(highTicks + shift), TimeSpan.Zero));
        }

        /// <summary>
        /// The last instant a value of <paramref name="precision"/> can stand for, given its first instant.
        /// </summary>
        /// <remarks>
        /// A value that leaves components out is "an uncertainty over the range at the first unspecified precision"
        /// (CQL Author's Guide, "Comparing Dates and Times"): <c>@2014-02</c> is some day of February 2014, and
        /// <c>DateTime(2014, 1, 15)</c> some instant of that day. The range reaches down to <paramref name="finest"/>,
        /// the finest precision of the value's type: the day for a Date, the millisecond for a DateTime or a Time.
        /// <para>
        /// With <paramref name="secondsAreExact"/>, a value that ends at seconds is exact, because "seconds and
        /// milliseconds are considered a single precision with decimal semantics" (CQL Appendix B, "Duration") and "if
        /// milliseconds are not specified, the calculation should be performed as though milliseconds had been
        /// specified as 0" (Author's Guide, "Comparing Dates and Times").
        /// </para>
        /// <para>
        /// A range that would end after the last representable instant ends at that instant.
        /// </para>
        /// </remarks>
        internal static DateTimeOffset LatestInstant(
            DateTimeOffset earliest,
            DateTimePrecision precision,
            DateTimePrecision finest,
            bool secondsAreExact)
        {
            if (precision == DateTimePrecision.Unknown
                || precision >= finest
                || (precision == DateTimePrecision.Second && secondsAreExact))
                return earliest;

            var step = finest == DateTimePrecision.Day ? TimeSpan.FromDays(1) : TimeSpan.FromMilliseconds(1);
            try
            {
                var next = precision switch
                {
                    DateTimePrecision.Year   => earliest.AddYears(1),
                    DateTimePrecision.Month  => earliest.AddMonths(1),
                    DateTimePrecision.Day    => earliest.AddDays(1),
                    DateTimePrecision.Hour   => earliest.AddHours(1),
                    DateTimePrecision.Minute => earliest.AddMinutes(1),
                    _                        => earliest.AddSeconds(1),
                };
                return next.Subtract(step);
            }
            catch (ArgumentOutOfRangeException)
            {
                // The clock reading must stay in range, and so must the moment it names at the value's offset.
                var lastTicks = DateTime.MaxValue.Ticks + Math.Min(0L, earliest.Offset.Ticks);
                return new DateTimeOffset(lastTicks - lastTicks % step.Ticks, earliest.Offset);
            }
        }

        /// <summary>
        /// The range from <paramref name="low"/> to <paramref name="high"/>, or <see langword="null"/> when either
        /// count cannot be represented.
        /// </summary>
        internal static (int Low, int High)? RangeOf(int? low, int? high) =>
            low is { } l && high is { } h ? (l, h) : null;

        /// <summary>
        /// The range of a count that is certain, or <see langword="null"/> when the count cannot be represented.
        /// </summary>
        internal static (int Low, int High)? RangeOf(int? count) => RangeOf(count, count);

        internal static readonly IDictionary<DateTimePrecision, CqlQuantity> UnitDateTimeQuantity = new Dictionary<DateTimePrecision, CqlQuantity>
        {
            { DateTimePrecision.Day, new CqlQuantity(1m, "day") },
            { DateTimePrecision.Hour, new CqlQuantity(1m, "hour") },
            { DateTimePrecision.Millisecond, new CqlQuantity(1m, "millisecond") },
            { DateTimePrecision.Minute, new CqlQuantity(1m, "minute") },
            { DateTimePrecision.Month, new CqlQuantity(1m, "month") },
            { DateTimePrecision.Second, new CqlQuantity(1m, "second") },
            { DateTimePrecision.Year, new CqlQuantity(1m, "year") },
        };

        /// <summary>
        /// Converts a time-valued quantity that is more precise than <paramref name="precision"/> to the unit of
        /// <paramref name="precision"/>, truncating any resulting decimal portion toward zero.
        /// A quantity at or above <paramref name="precision"/> is returned unchanged.
        /// </summary>
        /// <remarks>
        /// The "Add" section of "Date and Time Operators" (CQL Appendix B – Reference) states:
        /// "For partial date/time values where the time-valued quantity is more precise than the partial date/time,
        /// the operation is performed by converting the time-based quantity to the most precise value specified in
        /// first argument (truncating any resulting decimal portion) and then adding it to the first argument."
        /// The "Subtract" section of the same chapter states the same rule for subtraction.
        /// <para>
        /// A conversion through more than one unit composes the calendar duration conversions: months convert to
        /// years by <see cref="MonthsPerYear"/>; weeks and finer units convert through days, and from days to years
        /// and months by <see cref="DaysPerYear"/> and <see cref="DaysPerMonth"/>.
        /// </para>
        /// </remarks>
        /// <param name="value">The quantity value.</param>
        /// <param name="unit">The quantity unit.</param>
        /// <param name="precision">The precision of the date or date time the quantity is applied to.</param>
        /// <param name="finestSupportedUnit">
        /// The finest unit the caller supports. A quantity in a finer unit, or in a unit that is not a calendar
        /// duration finer than a year, is returned unchanged so that the caller can reject it.
        /// </param>
        /// <returns>The value and unit to apply, or <see langword="null"/> when the conversion leaves the decimal range.</returns>
        internal static (decimal Value, string Unit)? ConvertToPrecision(
            decimal value,
            string unit,
            DateTimePrecision precision,
            DateTimePrecision finestSupportedUnit)
        {
            // A week is coarser than a day but finer than a month, so it compares as a day here.
            var (unitPrecision, unitMilliseconds) = unit switch
            {
                "month" or "months"                     => (DateTimePrecision.Month, 0L),
                "wk" or "week" or "weeks"               => (DateTimePrecision.Day, DaysPerWeek * MillisecondsPerDay),
                "d" or "day" or "days"                  => (DateTimePrecision.Day, MillisecondsPerDay),
                "h" or "hour" or "hours"                => (DateTimePrecision.Hour, MillisecondsPerHour),
                "min" or "minute" or "minutes"          => (DateTimePrecision.Minute, MillisecondsPerMinute),
                "s" or "second" or "seconds"            => (DateTimePrecision.Second, (long)MillisecondsPerSecond),
                "ms" or "millisecond" or "milliseconds" => (DateTimePrecision.Millisecond, 1L),
                _                                       => (DateTimePrecision.Unknown, 0L),
            };

            if (precision == DateTimePrecision.Unknown || unitPrecision <= precision || unitPrecision > finestSupportedUnit)
                return (value, unit);

            // Here precision is coarser than unitPrecision, which is at most Millisecond, so precision is at most Second.
            var (precisionUnit, precisionMilliseconds) = precision switch
            {
                DateTimePrecision.Year   => ("years", DaysPerYear * MillisecondsPerDay),
                DateTimePrecision.Month  => ("months", DaysPerMonth * MillisecondsPerDay),
                DateTimePrecision.Day    => ("days", MillisecondsPerDay),
                DateTimePrecision.Hour   => ("hours", MillisecondsPerHour),
                DateTimePrecision.Minute => ("minutes", MillisecondsPerMinute),
                _                        => ("seconds", (long)MillisecondsPerSecond),
            };

            // Months are only more precise than years. The division cannot overflow, so only the multiplication is guarded.
            decimal? converted = unitPrecision == DateTimePrecision.Month
                ? value / MonthsPerYear
                : OverflowGuard.Multiply(value, (decimal)unitMilliseconds) / precisionMilliseconds;

            return converted is { } whole ? (decimal.Truncate(whole), precisionUnit) : null;
        }
    }
}
