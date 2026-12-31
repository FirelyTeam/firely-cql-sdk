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
    /// Implements the System Time type.
    /// </summary>
    /// <see href="https://cql.hl7.org/09-b-cqlreference.html#time"/>
    [CqlPrimitiveType(CqlPrimitiveType.Time)]
    public class CqlTime :
        ICqlComparable<CqlTime>,
        IEquatable<CqlTime>,
        IEquivalentable<CqlTime>,
        IAdditionOperators<CqlTime?, CqlQuantity?, CqlTime?>,
        ISubtractionOperators<CqlTime?, CqlQuantity?, CqlTime?>
    {
        /// <summary>
        /// Defines the minimum value for System times (00:00:00.000Z)
        /// </summary>
        public static readonly CqlTime MinValue = new(0, 0, 0, 0, 0, 0);

        /// <summary>
        /// Defines the maximum value for System times (23:59:59.999Z)
        /// </summary>
        public static readonly CqlTime MaxValue = new(23, 59, 59, 999, 0, 0);

        /// <summary>
        /// Gets the value of this time.
        /// </summary>
        public TimeIso8601 Value { get; }

        /// <summary>
        /// Gets the value of this time in UTC.
        /// </summary>
        public TimeIso8601 InUtc { get; }

        /// <summary>
        /// Gets the precision in which this time is specified.
        /// </summary>
        public DateTimePrecision Precision => Value.Precision;

        /// <summary>
        /// Creates an instance.
        /// </summary>
        /// <param name="hour">The hour component, or <see langword="null"/> to indicate hour precision.</param>
        /// <param name="minute">The minute component, or <see langword="null"/> to indicate minute precision.</param>
        /// <param name="second">The second component, or <see langword="null"/> to indicate second precision.</param>
        /// <param name="millisecond">The day component, or <see langword="null"/> to indicate millisecond precision.</param>
        /// <param name="offsetHour">The time zone offset hours component, or <see langword="null"/> to indicate UTC.</param>
        /// <param name="offsetMinute">The time zone offset minutes component, or <see langword="null"/> to indicate UTC.</param>
        public CqlTime(
            int hour,
            int? minute,
            int? second,
            int? millisecond,
            int? offsetHour,
            int? offsetMinute) :
            this(new TimeIso8601(hour, minute, second, millisecond, offsetHour, offsetMinute)) { }

        /// <summary>
        /// Creates an instance for the given ISO time.
        /// </summary>
        /// <param name="time">The time value.</param>
        public CqlTime(TimeIso8601 time)
        {
            Value = time;
            if (Value.RationalOffset.HasValue)
                InUtc = new TimeIso8601(time.TimeSpan.Add(time.Offset), 0, 0, time.Precision);
            else
                InUtc = new TimeIso8601(time.TimeSpan, 0, 0, time.Precision);
        }

        /// <summary>
        /// Tries to parse an ISO 8601 string as a time.
        /// </summary>
        /// <remarks>
        /// A CQL Time has no timezone offset: "Only DateTime values may specify a timezone offset" (CQL Author's Guide,
        /// "Date, DateTime, and Time Values"). A string with an offset, <c>Z</c> included, is therefore not a time.
        /// </remarks>
        /// <param name="s">The string value</param>
        /// <param name="time">The resulting time.</param>
        /// <returns><see langword="true"/> if successfully parsed; otherwise, <see langword="false"/>.</returns>
        public static bool TryParse(string s, out CqlTime? time)
        {
            if (TimeIso8601.TryParse(s, out var isoTime) && isoTime is { OffsetHour: null })
            {
                time = new CqlTime(isoTime);
                return true;
            }
            else
            {
                time = null;
                return false;
            }
        }

        /// <summary>
        /// Adds the given quantity to this time.
        /// </summary>
        /// <param name="quantity">The quantity to add.</param>
        /// <returns>A new time with <paramref name="quantity"/> added to it, or <see langword="null"/> if the result would fall outside the day.</returns>
        /// <exception cref="CqlException{TError}">If the quantity is not expressed in supported units.</exception>
        public CqlTime? Add(CqlQuantity? quantity)
        {
            if (quantity is not { value: { } value, unit: { } unit })
                return null;

            var shifted = unit switch
            {
                UCUMUnits.Minute or "minute" or "minutes" => OverflowGuard.Shift(Value.TimeSpan, value, static (s, v) => s.Add(TimeSpan.FromMinutes(Math.Truncate((double)v)))),
                UCUMUnits.Millisecond or "millisecond" or "milliseconds" => OverflowGuard.Shift(Value.TimeSpan, value, static (s, v) => s.Add(TimeSpan.FromMilliseconds(Math.Truncate((double)v)))),
                UCUMUnits.Day or "day" or "days" => OverflowGuard.Shift(Value.TimeSpan, value, static (s, v) => s.Add(TimeSpan.FromDays(Math.Truncate((double)v)))),
                UCUMUnits.Week or "week" or "weeks" => OverflowGuard.Shift(Value.TimeSpan, value, static (s, v) => s.Add(TimeSpan.FromDays(Math.Truncate((double)v) * CqlDateTimeMath.DaysPerWeekDouble))),
                UCUMUnits.Hour or "hour" or "hours" => OverflowGuard.Shift(Value.TimeSpan, value, static (s, v) => s.Add(TimeSpan.FromHours(Math.Truncate((double)v)))),
                UCUMUnits.Second or "second" or "seconds" => OverflowGuard.Shift(Value.TimeSpan, value, static (s, v) => s.Add(TimeSpan.FromSeconds(Math.Truncate((double)v)))),
                _ => throw new CqlUnsupportedTemporalUnitError(unit, "Time").ToException(),
            };

            // A time-of-day outside 00:00:00.000 to 23:59:59.999 cannot be represented, so the
            // result is null rather than a wrapped-around time; a quantity too large for a TimeSpan
            // lands outside the day just the same.
            if (shifted is not { } span || span < TimeSpan.Zero || span >= TimeSpan.FromDays(1))
                return null;

            var newIsoTime = new TimeIso8601(span, Value.OffsetHour, Value.OffsetMinute, Value.Precision);
            var result = new CqlTime(newIsoTime);
            return result;
        }

        /// <summary>
        /// Subtracts the given quantity from this time.
        /// </summary>
        /// <param name="quantity">The quantity to subtract.</param>
        /// <returns>A new time with <paramref name="quantity"/> subtracted from it, or <see langword="null"/> if the result would fall outside the day.</returns>
        /// <exception cref="CqlException{TError}">If the quantity is not expressed in supported units.</exception>
        public CqlTime? Subtract(CqlQuantity? quantity) => Add(-quantity);

        /// <summary>
        /// Gets the component of this time.
        /// </summary>
        /// <param name="precision">The CQL or UCUM unit precision.</param>
        /// <returns>The individual component at the specified precision, or <see langword="null"/> if this date is not expressed in those units.</returns>
        public int? Component(string precision) =>
            precision switch
            {
                "hour"        => Value.Hour,
                "minute"      => Value.Minute,
                "second"      => Value.Second,
                "millisecond" => Value.Millisecond,
                _             => null
            };

        /// <summary>
        /// Gets the number of distinct boundaries in <paramref name="precision"/> between this time and <paramref name="high"/>.
        /// </summary>
        /// <param name="high">The high time bound against which to calculate.</param>
        /// <param name="precision">The boundary precision to count.</param>
        /// <returns>The number of <paramref name="precision"/> boundaries crossed between this time and <paramref name="high"/>.</returns>
        public int? BoundariesBetween(CqlTime high, string precision) =>
            CqlDateTimeMath.BoundariesBetween(Value.DateTimeOffset, high.Value.DateTimeOffset, precision);

        /// <summary>
        /// Gets the number of whole calendar periods in <paramref name="precision"/> between this time and <paramref name="high"/>.
        /// </summary>
        /// <param name="high">The high time bound against which to calculate.</param>
        /// <param name="precision">The calendar precision to count.</param>
        /// <returns>The number of <paramref name="precision"/> whole calendar periods between this time and <paramref name="high"/>.</returns>
        public int? WholeCalendarPointsBetween(CqlTime high, string precision) =>
            CqlDateTimeMath.WholeCalendarPeriodsBetween(Value.DateTimeOffset, high.Value.DateTimeOffset, precision);

        /// <summary>
        /// Gets the lowest and the highest number of whole calendar periods in <paramref name="precision"/> between this time and
        /// <paramref name="high"/>, over every value the two can stand for.
        /// </summary>
        /// <remarks>
        /// "The lower bound of that range is found by determining the duration between the maximum possible value of
        /// the first comparand and the minimum possible value of the second comparand; and the upper bound is
        /// determined using the minimum possible value of the first comparand and the maximum possible value of the
        /// second" (CQL Language Semantics, "Determining Difference and Duration"). A Time stands for
        /// every instant of the hour or the minute it names. A Time that names the second is exact, except when
        /// milliseconds are counted.
        /// </remarks>
        /// <returns>The range, with equal ends when the count is certain, or <see langword="null"/> when a count
        /// cannot be represented.</returns>
        internal (int Low, int High)? WholeCalendarPeriodsRangeBetween(CqlTime high, string precision) =>
            IsOneInstant(precision) && high.IsOneInstant(precision)
                ? CqlDateTimeMath.RangeOf(CqlDateTimeMath.WholeCalendarPeriodsBetween(Value.DateTimeOffset, high.Value.DateTimeOffset, precision))
            : CqlDateTimeMath.RangeOf(
                CqlDateTimeMath.WholeCalendarPeriodsBetween(LatestInstant(precision), high.Value.DateTimeOffset, precision),
                CqlDateTimeMath.WholeCalendarPeriodsBetween(Value.DateTimeOffset, high.LatestInstant(precision), precision));

        /// <summary>
        /// Gets the lowest and the highest number of boundaries in <paramref name="precision"/> between this time and
        /// <paramref name="high"/>, over every value the two can stand for.
        /// </summary>
        /// <remarks>
        /// "The lower bound of that range is found by determining the duration between the maximum possible value of
        /// the first comparand and the minimum possible value of the second comparand; and the upper bound is
        /// determined using the minimum possible value of the first comparand and the maximum possible value of the
        /// second" (CQL Language Semantics, "Determining Difference and Duration"). A Time stands for
        /// every instant of the hour or the minute it names. A Time that names the second is exact, except when
        /// milliseconds are counted.
        /// </remarks>
        /// <returns>The range, with equal ends when the count is certain, or <see langword="null"/> when a count
        /// cannot be represented.</returns>
        internal (int Low, int High)? BoundariesRangeBetween(CqlTime high, string precision) =>
            IsOneInstant(precision) && high.IsOneInstant(precision)
                ? CqlDateTimeMath.RangeOf(CqlDateTimeMath.BoundariesBetween(Value.DateTimeOffset, high.Value.DateTimeOffset, precision))
            : CqlDateTimeMath.RangeOf(
                CqlDateTimeMath.BoundariesBetween(LatestInstant(precision), high.Value.DateTimeOffset, precision),
                CqlDateTimeMath.BoundariesBetween(Value.DateTimeOffset, high.LatestInstant(precision), precision));

        private bool IsOneInstant(string precision) =>
            Precision == DateTimePrecision.Millisecond || (Precision == DateTimePrecision.Second && precision is not "millisecond");

        private DateTimeOffset LatestInstant(string precision) =>
            CqlDateTimeMath.LatestInstant(
                Value.DateTimeOffset,
                Precision,
                DateTimePrecision.Millisecond,
                secondsAreExact: precision is not "millisecond");

        /// <summary>
        /// Gets the immediate predecessor of this value in its precision.
        /// </summary>
        /// <remarks>
        /// For example, if <see cref="Precision"/> is in <see cref="DateTimePrecision.Year"/>, this method will return the preceding year.
        /// </remarks>
        /// <returns>The immediate predecessor value, or <see langword="null"/> if this value is the minimum time.</returns>
        public CqlTime? Predecessor() => Subtract(CqlDateTimeMath.UnitDateTimeQuantity[Value.Precision]);

        /// <summary>
        /// Gets the immediate successor of this value in its precision.
        /// </summary>
        /// <remarks>
        /// For example, if <see cref="Precision"/> is in <see cref="DateTimePrecision.Year"/>, this method will return the following year.
        /// </remarks>
        /// <returns>The immediate successor value, or <see langword="null"/> if this value is the maximum time.</returns>
        public CqlTime? Successor() => Add(CqlDateTimeMath.UnitDateTimeQuantity[Value.Precision]);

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
        public int? CompareToValue(CqlTime other, string? precision = null) =>
            CompareValues(Value, InUtc, other.Value, otherInUtc: other.InUtc, precision);

        private static int? CompareValues(
            TimeIso8601 self,
            TimeIso8601 selfInUtc,
            TimeIso8601 other,
            TimeIso8601 otherInUtc,
            string? precision)
        {
            DateTimePrecision dtp;
            if (precision == null)
                dtp = (DateTimePrecision)Math.Max((byte)self.Precision, (byte)other.Precision);
            else
            {
                dtp = precision.ToDateTimePrecision() ?? DateTimePrecision.Unknown;
            }

            if (dtp == DateTimePrecision.Unknown)
                throw new ArgumentException($"Invalid precision {precision}", nameof(precision));
            switch (dtp)
            {

                case DateTimePrecision.Hour:
                {
                    var left = selfInUtc;
                    var right = otherInUtc;
                    if (self.RationalOffset.HasValue ^ other.RationalOffset.HasValue)
                    {
                        left = self;
                        right = other;
                    }

                    var hourComparison = CompareTemporalIntegers(left.Hour, right.Hour);
                    return hourComparison;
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

                    var hourComparison = CompareTemporalIntegers(left.Hour, right.Hour);
                    if (hourComparison == 0)
                    {
                        var minuteComparison = CompareTemporalIntegers(left.Minute, right.Minute);
                        return minuteComparison;
                    }
                    else return hourComparison;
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
                case DateTimePrecision.Millisecond:
                {
                    var left = selfInUtc;
                    var right = otherInUtc;
                    if (self.RationalOffset.HasValue ^ other.RationalOffset.HasValue)
                    {
                        left = self;
                        right = other;
                    }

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
                case DateTimePrecision.Unknown:
                case DateTimePrecision.Year:
                case DateTimePrecision.Month:
                case DateTimePrecision.Day:
                default:
                    throw new ArgumentException($"Invalid precision {precision}", nameof(precision));
            }
        }

        /// <summary>
        /// Compares this object to <paramref name="other"/> for equivalence.
        /// </summary>
        /// <param name="other">The object to compare.</param>
        /// <param name="precision">The precision to use in this comparison, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if this object is equivalent to <paramref name="other"/>, else <see langword="false"/>.</returns>
        public bool EquivalentToValue(CqlTime other, string? precision) =>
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
        public bool Equals(CqlTime? other) =>
            other is not null
            && other.GetType() == GetType()
            && Value.Equals(other.Value);

        /// <summary>
        /// Compares this object to <paramref name="obj"/> for equality.
        /// </summary>
        /// <param name="obj">The object to compare against this value.</param>
        /// <returns><see langword="true"/> if equal.</returns>
        public override bool Equals(object? obj) => Equals(obj as CqlTime);

        /// <summary>
        /// Gets the value of <see cref="DateTimeIso8601.GetHashCode"/> for <see cref="Value"/>.
        /// </summary>
        public override int GetHashCode() => Value.GetHashCode();

        /// <summary>
        /// Adds a specified quantity to a CqlTime value, returning a new CqlTime that represents the result.
        /// </summary>
        /// <param name="left">The CqlTime value to which the quantity will be added. May be null.</param>
        /// <param name="right">The CqlQuantity representing the amount of time to add. May be null.</param>
        /// <returns>A new CqlTime that is the result of adding the specified quantity to the given time. Returns null if either
        /// parameter is null.</returns>
        public static CqlTime? operator +(CqlTime? left, CqlQuantity? right) => left?.Add(right);

        /// <summary>
        /// Subtracts the specified quantity from the given time value, returning a new time that is offset by the
        /// quantity.
        /// </summary>
        /// <param name="left">The time value from which to subtract the quantity. May be null.</param>
        /// <param name="right">The quantity to subtract from the time value. May be null.</param>
        /// <returns>A new <see cref="CqlTime"/> representing the result of subtracting <paramref name="right"/> from <paramref
        /// name="left"/>. Returns null if <paramref name="left"/> is null.</returns>
        public static CqlTime? operator -(CqlTime? left, CqlQuantity? right) => left?.Subtract(right);
    }
}
