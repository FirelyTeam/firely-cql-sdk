/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Comparers;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Iso8601;
using Hl7.Cql.Primitives.Errors;

namespace Hl7.Cql.Primitives
{
    /// <summary>
    /// Implements the System DateTime type.
    /// </summary>
    /// <see href="https://cql.hl7.org/09-b-cqlreference.html#datetime"/>
    [CqlPrimitiveType(CqlPrimitiveType.DateTime)]
    public class CqlDateTime :
        ICqlComparable<CqlDateTime>,
        IEquatable<CqlDateTime>,
        IEquivalentable<CqlDateTime>,
        IAdditionOperators<CqlDateTime?, CqlQuantity?, CqlDateTime?>,
        ISubtractionOperators<CqlDateTime?, CqlQuantity?, CqlDateTime?>
    {
        /// <summary>
        /// Defines the minimum value for System date times (@0001-01-01T00:00:00.000Z).
        /// </summary>
        public static readonly CqlDateTime MinValue = new(1, 1, 1, 0, 0, 0, 0, 0, 0);
        /// <summary>
        /// Defines the maximum value for System date times (@9999-12-31T23:59:59.999Z).
        /// </summary>
        public static readonly CqlDateTime MaxValue = new(9999, 12, 31, 23, 59, 59, 999, 0, 0);

        /// <summary>
        /// Gets the value of this date time.
        /// </summary>
        public DateTimeIso8601 Value { get; }
        /// <summary>
        /// Gets the value of this date time in UTC time.
        /// </summary>
        public DateTimeIso8601 InUtc { get; }
        /// <summary>
        /// Gets the precision in which this date time is specified.
        /// </summary>
        public DateTimePrecision Precision => Value.Precision;

        /// <summary>
        /// Gets the <see cref="CqlDate"/> component of this date time.
        /// </summary>
        public CqlDate DateOnly { get; }

        /// <summary>
        /// Gets the <see cref="CqlTime"/> component of this date time.
        /// </summary>
        public CqlTime? TimeOnly { get; }

        /// <summary>
        /// Creates an instance in at most <see cref="DateTimePrecision.Day"/> precision from the provided value.
        /// </summary>
        /// <param name="date">The date value.</param>
        public CqlDateTime(CqlDate date) :
            this(date.Value.Year, date.Value.Month, date.Value.Day, null, null, null, null, null, null)
        {
        }

        /// <summary>
        /// Creates an instance.
        /// </summary>
        /// <param name="year">The year component.</param>
        /// <param name="month">The month component, or <see langword="null"/> to indicate year precision.</param>
        /// <param name="day">The day component, or <see langword="null"/> to indicate month precision.</param>
        /// <param name="hour">The hour component, or <see langword="null"/> to indicate hour precision.</param>
        /// <param name="minute">The minute component, or <see langword="null"/> to indicate minute precision.</param>
        /// <param name="second">The second component, or <see langword="null"/> to indicate second precision.</param>
        /// <param name="millisecond">The day component, or <see langword="null"/> to indicate millisecond precision.</param>
        /// <param name="offsetHours">The time zone offset hours component, or <see langword="null"/> to indicate UTC.</param>
        /// <param name="offsetMinutes">The time zone offset minutes component, or <see langword="null"/> to indicate UTC.</param>
        public CqlDateTime(int year, int? month, int? day, int? hour, int? minute, int? second, int? millisecond, int? offsetHours, int? offsetMinutes) :
            this(new DateTimeIso8601(year, month, day, hour, minute, second, millisecond, offsetHours, offsetMinutes, true))
        {
        }

        /// <summary>
        /// Creates an instance for the given ISO date time.
        /// </summary>
        /// <param name="dateTime">The date time value.</param>
        public CqlDateTime(DateTimeIso8601 dateTime)
        {
            Value = dateTime;
            DateOnly = new CqlDate(new DateIso8601(dateTime.Year, dateTime.Month, dateTime.Day));
            if (dateTime.Precision > DateTimePrecision.Day)
            {
                TimeOnly = new CqlTime(new TimeIso8601(dateTime.Hour!.Value, dateTime.Minute, dateTime.Second, dateTime.Millisecond, dateTime.OffsetHour, dateTime.OffsetMinute));
                if (Value.RationalOffset == 0m)
                    InUtc = Value;
                else
                    InUtc = new DateTimeIso8601(Value.DateTimeOffsetUtc, Value.Precision);
            }
            else
                InUtc = Value;
        }

        /// <summary>
        /// Creates an instance with the given date time offset in the given precision.
        /// </summary>
        /// <param name="dto">The date time offset.</param>
        /// <param name="precision">The precision in which to store this date time.</param>
        public CqlDateTime(DateTimeOffset dto, DateTimePrecision precision) : this(new DateTimeIso8601(dto, precision))
        {
        }

        /// <summary>
        /// Implicitly converts a <see cref="DateTimeIso8601"/> to a <see cref="CqlDateTime"/>.
        /// </summary>
        /// <param name="dateTime">The date time to convert.</param>
        public static implicit operator CqlDateTime(DateTimeIso8601 dateTime) => new(dateTime);
        /// <summary>
        /// Implicitly converts a <see cref="CqlDateTime"/> to a <see cref="DateTimeIso8601"/>.
        /// </summary>
        /// <param name="dateTime">The date time to convert.</param>
        public static implicit operator DateTimeIso8601(CqlDateTime dateTime) => dateTime.Value;

        /// <summary>
        /// Tries to parse an ISO 8601 string as a date time.
        /// </summary>
        /// <param name="s">The string value</param>
        /// <param name="cqlDateTime">The resulting date time.</param>
        /// <returns><see langword="true"/> if successfully parsed; otherwise, <see langword="false"/>.</returns>
        public static bool TryParse(string s, out CqlDateTime? cqlDateTime)
        {
            if (DateTimeIso8601.TryParse(s, out var isoDateTime))
            {
                cqlDateTime = new CqlDateTime(isoDateTime!);
                return true;
            }
            else
            {
                cqlDateTime = null;
                return false;
            }
        }

        /// <summary>
        /// Adds the given quantity to this date time.
        /// </summary>
        /// <param name="quantity">The quantity to add.</param>
        /// <returns>A new date time with <paramref name="quantity"/> added to it, or <see langword="null"/> if the operation would result in an overflow.</returns>
        /// <exception cref="CqlException{TError}">If the quantity is not expressed in supported units.</exception>
        public CqlDateTime? Add(CqlQuantity? quantity)
        {
            if (quantity is not { value: { } value, unit: { } unit })
                return null;

            var dto = Value.DateTimeOffset;
            
            // A quantity in a unit finer than the value's precision is applied at that precision; one whose conversion
            // leaves the decimal range cannot be applied.
            if (CqlDateTimeMath.ConvertToPrecision(value, unit, Value.Precision, DateTimePrecision.Millisecond) is not { } converted)
                return null;
            (value, unit) = converted;

            var shifted = unit switch
            {
                UCUMUnits.Year                          => throw new CqlUcumYearArithmeticError().ToException(),
                "year" or "years"                       => OverflowGuard.Shift(dto, value, static (d, v) => d.AddYears(decimal.ToInt32(v))),
                UCUMUnits.Month                         => throw new CqlUcumMonthArithmeticError().ToException(),
                "month" or "months"                     => OverflowGuard.Shift(dto, value, static (d, v) => d.AddMonths(decimal.ToInt32(v))),
                "wk" or "week" or "weeks"               => OverflowGuard.Shift(dto, value, static (d, v) => d.AddDays(decimal.ToInt32(v * CqlDateTimeMath.DaysPerWeek))),
                "d" or "day" or "days"                  => OverflowGuard.Shift(dto, value, static (d, v) => d.AddDays(decimal.ToInt32(v))),
                "h" or "hour" or "hours"                => OverflowGuard.Shift(dto, value, static (d, v) => d.AddHours(Math.Truncate((double)v))),
                "min" or "minute" or "minutes"          => OverflowGuard.Shift(dto, value, static (d, v) => d.AddMinutes(Math.Truncate((double)v))),
                "s" or "second" or "seconds"            => OverflowGuard.Shift(dto, value, static (d, v) => d.AddSeconds(Math.Truncate((double)v))),
                "ms" or "millisecond" or "milliseconds" => OverflowGuard.Shift(dto, value, static (d, v) => d.AddMilliseconds(Math.Truncate((double)v))),
                _                                       => throw new CqlUnsupportedTemporalUnitError(unit, "DateTime").ToException(),
            };

            // A result outside the range of a date time cannot be represented.
            if (shifted is not { } result)
                return null;

            var newIsoDate = new DateTimeIso8601(result, Value.Precision, Value.DayOffset);
            return new CqlDateTime(newIsoDate);
        }

        /// <summary>
        /// Subtracts the given quantity from this date time.
        /// </summary>
        /// <param name="quantity">The quantity to subtract.</param>
        /// <returns>A new date time with <paramref name="quantity"/> subtracted from it, or <see langword="null"/> if the operation would result in an overflow.</returns>
        /// <exception cref="CqlException{TError}">If the quantity is not expressed in supported units.</exception>
        public CqlDateTime? Subtract(CqlQuantity? quantity) => Add(-quantity);

        /// <summary>
        /// Gets the component of this date time.
        /// </summary>
        /// <param name="precision">The CQL or UCUM unit precision.</param>
        /// <returns>The individual component at the specified precision, or <see langword="null"/> if this date is not expressed in those units.</returns>
        public int? Component(string precision) =>
            precision switch
            {
                "year"        => Value.Year,
                "month"       => Value.Month,
                "day"         => Value.Day,
                "hour"        => Value.Hour,
                "minute"      => Value.Minute,
                "second"      => Value.Second,
                "millisecond" => Value.Millisecond,
                _             => null
            };

        /// <summary>
        /// Gets the number of distinct boundaries in <paramref name="precision"/> between this date time and <paramref name="high"/>.
        /// </summary>
        /// <param name="high">The high date time bound against which to calculate.</param>
        /// <param name="precision">The boundary precision to count.</param>
        /// <returns>The number of <paramref name="precision"/> boundaries crossed between this date time and <paramref name="high"/>.</returns>
        public int? BoundariesBetween(CqlDateTime? high, string? precision) => CqlDateTimeMath.BoundariesBetween(Value.DateTimeOffsetUtc, high?.Value?.DateTimeOffsetUtc, precision);

        /// <summary>
        /// The number of <paramref name="precision"/> boundaries between two readings, as the CQL <c>difference between</c>
        /// operator counts them.
        /// </summary>
        /// <remarks>
        /// "When difference is calculated for hours or finer units, timezone offsets should be normalized prior to
        /// truncation to correctly consider real (actual elapsed) time. When difference is calculated for days or
        /// coarser units, however, the time components (including timezone offset) should be truncated without
        /// normalization to correctly reflect the difference in calendar days, months, and years." (CQL Appendix H,
        /// "Difference Calculations"). Normalization there is "adjustment of one or both of the two datetime values used in
        /// the difference calculation, if the timezone offsets are not the same, to a common timezone offset (namely, the
        /// timezone offset of the evaluation request timestamp)". So at days and coarser each value is read on its own
        /// calendar; at hours and finer two values at the same offset are read at that offset, and two values at
        /// different offsets at <paramref name="requestOffset"/>, the offset of the evaluation request. A value without
        /// an offset is at <paramref name="requestOffset"/>. When the two values span nearly the whole range of
        /// <see cref="DateTime"/>, so that they cannot both be read at the request's offset, they are counted at UTC.
        /// </remarks>
        private static int? Boundaries(Reading low, Reading high, string precision, TimeSpan requestOffset)
        {
            if (precision is "year" or "month" or "week" or "day" || offsetOf(low) == offsetOf(high))
                return CqlDateTimeMath.BoundariesBetween(wallClock(low), wallClock(high), precision);

            return CqlDateTimeMath.InRange(atRequestOffset(low), atRequestOffset(high)) is (var lowMoment, var highMoment)
                ? CqlDateTimeMath.BoundariesBetween(lowMoment, highMoment, precision)
                : CqlDateTimeMath.BoundariesBetween(low.Clock.ToUniversalTime(), high.Clock.ToUniversalTime(), precision);

            TimeSpan offsetOf(Reading reading) => reading.HasOffset ? reading.Clock.Offset : requestOffset;

            // The calendar date and time of day of the reading at its own offset, or as written when it has none.
            static DateTimeOffset wallClock(Reading reading) => new(reading.Clock.DateTime, TimeSpan.Zero);

            // Ticks of the wall clock at the request's offset.
            long atRequestOffset(Reading reading) => UtcTicks(reading, requestOffset) + requestOffset.Ticks;
        }

        /// <summary>
        /// Gets the number of whole calendar periods in <paramref name="precision"/> between this date time and <paramref name="high"/>.
        /// </summary>
        /// <param name="high">The high date time bound against which to calculate.</param>
        /// <param name="precision">The calendar precision to count.</param>
        /// <returns>The number of <paramref name="precision"/> whole calendar periods between this date time and <paramref name="high"/>.</returns>
        /// <remarks>
        /// For years and months, the times of day on the anniversary date are compared only as far as both values
        /// specify them, so when one value specifies the time of day further than the other, the result is the count at
        /// the coarser precision. The specification defines such a duration as an uncertainty wherever the components only
        /// one value specifies can change the count (CQL Language Semantics, "Determining Difference and Duration"), and
        /// that is what the CQL <c>duration</c> and age operators give. This count is one end of it.
        /// </remarks>
        public int? WholeCalendarPeriodsBetween(CqlDateTime high, string precision) =>
            high is null
                ? null
                : WholeCalendarPeriods(
                    Earliest,
                    high.Earliest,
                    precision,
                    TimeSpan.Zero,
                    (DateTimePrecision)Math.Min((byte)Precision, (byte)high.Precision));

        /// <summary>
        /// The number of whole calendar periods in <paramref name="precision"/> between two readings, reading a value
        /// without an offset at <paramref name="absentOffset"/>, with the times of day on an anniversary date compared to
        /// <paramref name="timeOfDayPrecision"/>.
        /// </summary>
        /// <remarks>
        /// "When computing the duration between DateTime values with different timezone offsets, implementations should
        /// normalize to the timezone offset of the evaluation request timestamp, but only when the comparison precision
        /// is hours, minutes, seconds, or milliseconds." (CQL 1.5.3, Appendix B, "Duration"). So years, months, weeks and days are counted on each value's own calendar: the date
        /// and time of day each value states at its own offset, as <see cref="WholeCalendarPeriodsBetween(CqlDateTime, string)"/>
        /// describes for years and months. Hours and finer are elapsed time between the two moments. When the two values
        /// span nearly the whole range of <see cref="DateTime"/>, so that they cannot both be read with
        /// <paramref name="absentOffset"/>, a value without an offset is read at UTC.
        /// </remarks>
        private static int? WholeCalendarPeriods(
            Reading low,
            Reading high,
            string precision,
            TimeSpan absentOffset,
            DateTimePrecision timeOfDayPrecision)
        {
            var (lowMoment, highMoment) = precision switch
            {
                "year" or "month" => (low.Clock, high.Clock),
                "week" or "day" => (wallClock(low), wallClock(high)),
                _ => CqlDateTimeMath.InRange(UtcTicks(low, absentOffset), UtcTicks(high, absentOffset))
                    ?? (low.Clock, high.Clock),
            };

            return CqlDateTimeMath.WholeCalendarPeriodsBetween(lowMoment, highMoment, precision, timeOfDayPrecision);

            // The calendar date and time of day of the reading at its own offset, or as written when it has none.
            static DateTimeOffset wallClock(Reading reading) => new(reading.Clock.DateTime, TimeSpan.Zero);
        }

        /// <summary>
        /// Gets the lowest and the highest number of whole calendar periods in <paramref name="precision"/> between this date time and
        /// <paramref name="high"/>, over every value the two can stand for.
        /// </summary>
        /// <remarks>
        /// "The lower bound of that range is found by determining the duration between the maximum possible value of
        /// the first comparand and the minimum possible value of the second comparand; and the upper bound is
        /// determined using the minimum possible value of the first comparand and the maximum possible value of the
        /// second" (CQL Language Semantics, "Determining Difference and Duration"). A DateTime stands
        /// for every instant of the year, month, day, hour or minute it names. A DateTime that names the second is
        /// exact, except when milliseconds are counted. Offsets are read as
        /// <see cref="WholeCalendarPeriods"/> reads them.
        /// </remarks>
        /// <returns>The range, with equal ends when the count is certain, or <see langword="null"/> when a count
        /// cannot be represented.</returns>
        internal (int Low, int High)? WholeCalendarPeriodsRangeBetween(CqlDateTime high, string precision, TimeSpan absentOffset) =>
            IsOneInstant(precision) && high.IsOneInstant(precision)
                ? CqlDateTimeMath.RangeOf(WholeCalendarPeriods(Earliest, high.Earliest, precision, absentOffset, DateTimePrecision.Millisecond))
            : CqlDateTimeMath.RangeOf(
                WholeCalendarPeriods(Latest(precision), high.Earliest, precision, absentOffset, DateTimePrecision.Millisecond),
                WholeCalendarPeriods(Earliest, high.Latest(precision), precision, absentOffset, DateTimePrecision.Millisecond));

        /// <summary>
        /// Gets the lowest and the highest number of boundaries in <paramref name="precision"/> between this date time and
        /// <paramref name="high"/>, over every value the two can stand for.
        /// </summary>
        /// <remarks>
        /// "The lower bound of that range is found by determining the duration between the maximum possible value of
        /// the first comparand and the minimum possible value of the second comparand; and the upper bound is
        /// determined using the minimum possible value of the first comparand and the maximum possible value of the
        /// second" (CQL Language Semantics, "Determining Difference and Duration"). A DateTime stands
        /// for every instant of the year, month, day, hour or minute it names. A DateTime that names the second is
        /// exact, except when milliseconds are counted. Offsets are read as
        /// <see cref="Boundaries"/> reads them.
        /// </remarks>
        /// <returns>The range, with equal ends when the count is certain, or <see langword="null"/> when a count
        /// cannot be represented.</returns>
        internal (int Low, int High)? BoundariesRangeBetween(CqlDateTime high, string precision, TimeSpan requestOffset) =>
            IsOneInstant(precision) && high.IsOneInstant(precision)
                ? CqlDateTimeMath.RangeOf(Boundaries(Earliest, high.Earliest, precision, requestOffset))
            : CqlDateTimeMath.RangeOf(
                Boundaries(Latest(precision), high.Earliest, precision, requestOffset),
                Boundaries(Earliest, high.Latest(precision), precision, requestOffset));

        // A clock reading at an offset, and whether the value states that offset.
        private readonly record struct Reading(DateTimeOffset Clock, bool HasOffset);

        private Reading Earliest => new(Value.DateTimeOffset, Value.OffsetHour.HasValue);

        private bool IsOneInstant(string precision) =>
            Precision == DateTimePrecision.Millisecond || (Precision == DateTimePrecision.Second && precision is not "millisecond");

        private Reading Latest(string precision) =>
            new(CqlDateTimeMath.LatestInstant(
                    Value.DateTimeOffset,
                    Precision,
                    DateTimePrecision.Millisecond,
                    secondsAreExact: precision is not "millisecond"),
                Value.OffsetHour.HasValue);

        // The moment of the reading as ticks of UTC, reading a value without an offset at absentOffset. The result can
        // lie outside the range of DateTime by up to the offset.
        private static long UtcTicks(Reading reading, TimeSpan absentOffset) =>
            reading.HasOffset ? reading.Clock.UtcTicks : reading.Clock.Ticks - absentOffset.Ticks;

        /// <summary>
        /// Gets the immediate predecessor of this value in its precision.
        /// </summary>
        /// <remarks>
        /// For example, if <see cref="Precision"/> is in <see cref="DateTimePrecision.Year"/>, this method will return the preceding year.
        /// </remarks>
        /// <returns>The immediate predecessor value.</returns>
        public CqlDateTime Predecessor() => Subtract(CqlDateTimeMath.UnitDateTimeQuantity[Value.Precision])!;

        /// <summary>
        /// Gets the immediate successor of this value in its precision.
        /// </summary>
        /// <remarks>
        /// For example, if <see cref="Precision"/> is in <see cref="DateTimePrecision.Year"/>, this method will return the following year.
        /// </remarks>
        /// <returns>The immediate predecessor value.</returns>
        public CqlDateTime Successor() => Add(CqlDateTimeMath.UnitDateTimeQuantity[Value.Precision])!;

        /// <summary>
        /// Compares the current instance with another object of the same type and returns an integer that indicates whether the current instance precedes, follows, or occurs in the same position in the sort order as the other object.
        /// </summary>
        /// <param name="other">An object to compare with this instance.</param>
        /// <param name="precision">The specified precision, or <see langword="null"/>.</param>
        /// <returns>
        /// A value that indicates the relative order of the objects being compared.
        /// If the value is less than zero, this object is less than <paramref name="other"/>.
        /// If the value is zero, this object is equal to <paramref name="other"/>.
        /// If the value is greater than zero, this object is greater than <paramref name="other"/>.
        /// If the value is <see langword="null"/>, this comparison is uncertain because of <paramref name="precision"/>.
        /// </returns>
        public int? CompareToValue(CqlDateTime other, string? precision) =>
            CompareValues(Value, InUtc, other.Value, other.InUtc, precision);

        private static int? CompareValues(
            DateTimeIso8601 self,
            DateTimeIso8601 selfInUtc,
            DateTimeIso8601 other,
            DateTimeIso8601 otherInUtc,
            string? precision)
        {
            DateTimePrecision dtp = DateTimePrecision.Unknown;
            if (precision == null)
            {
                dtp = (DateTimePrecision)Math.Max((byte)self.Precision, (byte)other.Precision);
                // A comparison that asks for no precision is a comparison to the millisecond, so "implementations
                // should normalize to the timezone offset of the evaluation request timestamp" (CQL 1.5.3,
                // Author's Guide, Comparing Dates and Times) also holds for two values that both stop at the day.
                // Each is read as the start of its day at its own offset and compared at UTC, as the arms for hours
                // and finer do. A comparison that asks for the day or coarser compares the components as written.
                if (self.DayOffset != other.DayOffset
                    && self.StartOfDayAtUtc() is { } selfStart
                    && other.StartOfDayAtUtc() is { } otherStart)
                {
                    self = selfStart;
                    other = otherStart;
                }
            }
            else
            {
                // weeks isn't part of the precision enumeration
                if (precision == "week" || precision == "weeks")
                {
                    var yearComparison = CompareTemporalIntegers(self.Year, other.Year);
                    if (yearComparison == 0)
                    {
                        var monthComparison = CompareTemporalIntegers(self.Month, other.Month);
                        if (monthComparison == 0)
                        {
                            if (self.Day != null && other.Day != null)
                            {
                                var thisWeeks = (int)(self.Day / CqlDateTimeMath.DaysPerWeek);
                                var otherWeeks = (int)(other.Day / CqlDateTimeMath.DaysPerWeek);
                                return CompareTemporalIntegers(thisWeeks, otherWeeks);
                            }
                            else return 1;
                        }
                        else return monthComparison;
                    }
                    else return yearComparison;
                }
                dtp = precision.ToDateTimePrecision() ?? DateTimePrecision.Unknown;
            }
            if (dtp == DateTimePrecision.Unknown)
                throw new ArgumentException($"Invalid precision {precision}", nameof(precision));
            switch (dtp)
            {
                default:
                case DateTimePrecision.Unknown:
                    throw new ArgumentException($"Invalid precision {precision}", nameof(precision));
                case DateTimePrecision.Year:
                    return CompareTemporalIntegers(self.Year, other.Year);
                case DateTimePrecision.Month:
                    {
                        var yearComparison = CompareTemporalIntegers(self.Year, other.Year);
                        if (yearComparison == 0)
                        {
                            var monthComparison = CompareTemporalIntegers(self.Month, other.Month);
                            return monthComparison;
                        }
                        else return yearComparison;
                    }
                case DateTimePrecision.Day:
                    {
                        var yearComparison = CompareTemporalIntegers(self.Year, other.Year);
                        if (yearComparison == 0)
                        {
                            var monthComparison = CompareTemporalIntegers(self.Month, other.Month);
                            if (monthComparison == 0)
                            {
                                var dayComparison = CompareTemporalIntegers(self.Day, other.Day);
                                return dayComparison;
                            }
                            else return monthComparison;
                        }
                        else return yearComparison;
                    }
                // When comparing DateTime values with different timezone offsets, implementations should normalize
                // to the timezone offset of the evaluation request timestamp, but only when the comparison precision is hours, minutes, seconds, or milliseconds.
                // https://cql.hl7.org/09-b-cqlreference.html#before
                // It doesn't actually have to be the request timezone; the dates just have to be in the same (any) timezone.
                // CqlOperators.DateTime and ConvertStringToDateTime default an absent offset to the evaluation request's offset whenever an hour is
                // present, so DateTimes constructed by CQL always carry an offset at these precisions and take the
                // normalized path. Exactly one side lacks an offset only for values built outside CQL evaluation, which
                // cannot see the evaluation request here; for those, comparing wall-clock components is the only
                // choice that does not invent an offset, so the four arms below keep doing that.
                case DateTimePrecision.Hour:
                    {
                        var left = selfInUtc;
                        var right = otherInUtc;
                        if (self.RationalOffset.HasValue ^ other.RationalOffset.HasValue)
                        {
                            left = self;
                            right = other;
                        }
                        var yearComparison = CompareTemporalIntegers(left.Year, right.Year);
                        if (yearComparison == 0)
                        {
                            var monthComparison = CompareTemporalIntegers(left.Month, right.Month);

                            if (monthComparison == 0)
                            {
                                var dayComparison = CompareTemporalIntegers(left.Day, right.Day);

                                if (dayComparison == 0)
                                {
                                    var hourComparison = CompareTemporalIntegers(left.Hour, right.Hour);
                                    return hourComparison;
                                }
                                else return dayComparison;
                            }
                            else return monthComparison;
                        }
                        else return yearComparison;
                    }
                case DateTimePrecision.Minute:
                    {
                        var left = selfInUtc;
                        var right = otherInUtc;
                        if (self.RationalOffset.HasValue ^ other.RationalOffset.HasValue)
                        {
                            left = self;
                            right = other;
                        }
                        var yearComparison = CompareTemporalIntegers(left.Year, right.Year);
                        if (yearComparison == 0)
                        {
                            var monthComparison = CompareTemporalIntegers(left.Month, right.Month);
                            if (monthComparison == 0)
                            {
                                var dayComparison = CompareTemporalIntegers(left.Day, right.Day);
                                if (dayComparison == 0)
                                {
                                    var hourComparison = CompareTemporalIntegers(left.Hour, right.Hour);
                                    if (hourComparison == 0)
                                    {
                                        var minuteComparison = CompareTemporalIntegers(left.Minute, right.Minute);
                                        return minuteComparison;
                                    }
                                    else return hourComparison;
                                }
                                else return dayComparison;
                            }
                            else return monthComparison;
                        }
                        else return yearComparison;
                    }
                case DateTimePrecision.Second:
                    {
                        var left = selfInUtc;
                        var right = otherInUtc;
                        if (self.RationalOffset.HasValue ^ other.RationalOffset.HasValue)
                        {
                            left = self;
                            right = other;
                        }
                        var yearComparison = CompareTemporalIntegers(left.Year, right.Year);
                        if (yearComparison == 0)
                        {
                            var monthComparison = CompareTemporalIntegers(left.Month, right.Month);

                            if (monthComparison == 0)
                            {
                                var dayComparison = CompareTemporalIntegers(left.Day, right.Day);

                                if (dayComparison == 0)
                                {
                                    var hourComparison = CompareTemporalIntegers(left.Hour, right.Hour);
                                    if (hourComparison == 0)
                                    {
                                        var minuteComparison = CompareTemporalIntegers(left.Minute, right.Minute);
                                        if (minuteComparison == 0)
                                        {
                                            var secondComparison = CompareTemporalIntegers(left.Second, right.Second);
                                            return secondComparison;
                                        }
                                        else return minuteComparison;
                                    }
                                    else return hourComparison;
                                }
                                else return dayComparison;
                            }
                            else return monthComparison;
                        }
                        else return yearComparison;
                    }
                case DateTimePrecision.Millisecond:
                    {
                        var left = selfInUtc;
                        var right = otherInUtc;
                        if (self.RationalOffset.HasValue ^ other.RationalOffset.HasValue)
                        {
                            left = self;
                            right = other;
                        }
                        var yearComparison = CompareTemporalIntegers(left.Year, right.Year);
                        if (yearComparison == 0)
                        {
                            var monthComparison = CompareTemporalIntegers(left.Month, right.Month);

                            if (monthComparison == 0)
                            {
                                var dayComparison = CompareTemporalIntegers(left.Day, right.Day);

                                if (dayComparison == 0)
                                {
                                    var hourComparison = CompareTemporalIntegers(left.Hour, right.Hour);
                                    if (hourComparison == 0)
                                    {
                                        var minuteComparison = CompareTemporalIntegers(left.Minute, right.Minute);
                                        if (minuteComparison == 0)
                                        {
                                            var secondComparison = CompareTemporalIntegers(left.Second, right.Second);
                                            if (secondComparison == 0)
                                            {
                                                // Seconds and milliseconds are one precision in a comparison: without a requested precision,
                                                // a value that ends at the second counts as having 0 milliseconds.
                                                var milliComparison = precision is null
                                                    ? CompareTemporalIntegers(left.Millisecond ?? 0, right.Millisecond ?? 0)
                                                    : CompareTemporalIntegers(left.Millisecond, right.Millisecond);
                                                return milliComparison;
                                            }
                                            return secondComparison;
                                        }
                                        else return minuteComparison;
                                    }
                                    else return hourComparison;
                                }
                                else return dayComparison;
                            }
                            else return monthComparison;
                        }
                        else return yearComparison;
                    }
            }
        }

        /// <summary>
        /// Compares this object to <paramref name="other"/> for equivalence.
        /// </summary>
        /// <param name="other">The object to compare.</param>
        /// <param name="precision">The precision to use in this comparison, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if this object is equivalent to <paramref name="other"/>, else <see langword="false"/>.</returns>
        public bool EquivalentToValue(CqlDateTime other, string? precision) =>
            CqlComparisonToEquivalence(CompareToValue(other, precision));

        /// <summary>
        /// Returns <see cref="DateTimeIso8601.ToString"/> for <see cref="Value"/>.
        /// </summary>
        public override string ToString() => Value.ToString();

        /// <summary>
        /// Whether <paramref name="other"/> holds the same <see cref="Value"/>. This is the equality of .NET, which
        /// sets and dictionaries use; it is not the CQL <c>=</c> operator.
        /// </summary>
        /// <param name="other">The value to compare with.</param>
        /// <returns><see langword="true"/> if equal.</returns>
        public bool Equals(CqlDateTime? other) =>
            other is not null
            && other.GetType() == GetType()
            && Value.Equals(other.Value);

        /// <summary>
        /// Compares this object to <paramref name="obj"/> for equality.
        /// </summary>
        /// <param name="obj">The object to compare against this value.</param>
        /// <returns><see langword="true"/> if equal.</returns>
        public override bool Equals(object? obj) => Equals(obj as CqlDateTime);

        /// <summary>
        /// Gets the value of <see cref="DateTimeIso8601.GetHashCode"/> for <see cref="Value"/>.
        /// </summary>
        public override int GetHashCode() => Value.GetHashCode();

        /// <summary>
        /// Adds a specified quantity to a CqlDateTime value, returning a new CqlDateTime that represents the result.
        /// </summary>
        /// <param name="left">The CqlDateTime value to which the quantity will be added. May be null.</param>
        /// <param name="right">The CqlQuantity representing the amount to add to the date and time. May be null.</param>
        /// <returns>A new CqlDateTime that is the result of adding the specified quantity to the original value, or null if
        /// either operand is null.</returns>
        public static CqlDateTime? operator +(CqlDateTime? left, CqlQuantity? right) => left?.Add(right);

        /// <summary>
        /// Subtracts a specified quantity from a CqlDateTime value, returning a new CqlDateTime that represents the
        /// result.
        /// </summary>
        /// <param name="left">The CqlDateTime value from which to subtract. May be null.</param>
        /// <param name="right">The CqlQuantity value to subtract from the CqlDateTime. May be null.</param>
        /// <returns>A new CqlDateTime representing the result of subtracting the specified quantity from the original date and
        /// time, or null if either operand is null.</returns>
        public static CqlDateTime? operator -(CqlDateTime? left, CqlQuantity? right) => left?.Subtract(right);
    }
}
