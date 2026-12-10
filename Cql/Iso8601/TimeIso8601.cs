#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Iso8601
{
    /// <summary>
    /// Represents a time according to ISO 8601, with components isolated and with supplied precision level retained.
    /// </summary>
    public class TimeIso8601 : IEquatable<TimeIso8601>
    {
        // Note: integer types used here because C# promotes smaller types to 4 byte ints for all math.
        // That conversion ad nauseum is more expensive than superfluous memory use.

        /// <summary>
        /// Gets the hour component of this date time.
        /// </summary>
        public int Hour { get; }
        /// <summary>
        /// Gets the minute component of this date time.
        /// </summary>
        public int? Minute { get; }
        /// <summary>
        /// Gets the second component of this date time.
        /// </summary>
        public int? Second { get; }
        /// <summary>
        /// Gets the millisecond component of this date time.
        /// </summary>
        public int? Millisecond { get; }
        /// <summary>
        /// Gets the offset hour component of this date time.
        /// </summary>
        public int? OffsetHour { get; }
        /// <summary>
        /// Gets the offset minute component of this date time.
        /// </summary>
        public int? OffsetMinute { get; }
        /// <summary>
        /// Gets the offset component expressed as rational hours, for example an offset of 01:30 would be expressed as 1.5.
        /// </summary>
        public decimal? RationalOffset { get; }

        /// <summary>
        /// Gets the precision of this time.
        /// </summary>
        public DateTimePrecision Precision { get; }

        /// <summary>
        /// Gets this time represented as a <see cref="TimeSpan"/>.
        /// </summary>
        public TimeSpan TimeSpan { get; }
        /// <summary>
        /// Gets this time's offset represented as a <see cref="TimeSpan"/>.
        /// </summary>
        public TimeSpan Offset { get; }

        /// <summary>
        /// Gets this time represented as a <see cref="DateTimeOffset"/>.
        /// This value is the result of adding <see cref="TimeSpan"/> to <see cref="BaseDateTime"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The rationale for using <see cref="BaseDateTime"/> instead of <see cref="DateTimeOffset.MinValue"/> (<c>default"</c>) is that
        /// underflow exceptions would be thrown by subtracting quantities from this time.
        /// </para>
        /// <para>
        /// <see cref="BaseDateTime"/> is expressed in local time.
        /// </para>
        /// <para>
        /// If this value isn't useful, you can produce a new offset value by adding <see cref="TimeSpan"/> to the date of your choice.
        /// </para>
        /// </remarks>
        public DateTimeOffset DateTimeOffset { get; }

        /// <summary>
        /// Gets this time represented as a <see cref="DateTimeOffset"/> in UTC.
        /// </summary>
        /// <remarks>
        /// This value is produced by converting <see cref="DateTimeOffset"/> to UTC, which is different than
        /// expressing <see cref="BaseDateTime"/> as UTC (rather than converting from) and then adding <see cref="TimeSpan"/>.
        /// For example, if <see cref="DateTimeOffset"/> is 08:00:00 EDT, then this value will be 13:00:00 UTC.
        /// </remarks>
        /// <seealso cref="DateTimeOffset"/>
        public DateTimeOffset DateTimeOffsetUtc { get; set; }

        /// <summary>
        /// Gets the base date to which <see cref="TimeSpan"/> is added to produce <see cref="DateTimeOffset"/> and <see cref="DateTimeOffsetUtc"/>/
        /// <para>
        /// This value is 1000-01-01T00:00:00.000 in offset time (as specified in <see cref="Offset"/>.
        /// </para>
        /// </summary>
        public DateTimeOffset BaseDateTime { get; }

        // Formatted lazily: most instances - the intermediates of date arithmetic, comparisons and
        // FHIR-to-CQL conversions - are never rendered as text, and eager formatting (a StringBuilder and
        // one small string per component) dominated construction cost. Parsing still stores the original
        // literal, keeping parse/format roundtrips byte-identical. The ??= race is benign: both threads
        // compute the same string.
        private string? _string;

        private string String => _string ??=
            Format(Hour, Minute, Second, Millisecond, OffsetHour, OffsetMinute);

        /// <summary>
        /// The regular expression used to parse ISO 8601 date times.
        /// </summary>
        public static readonly Regex Expression = new(@"T?(?'hour'\d\d)?(:(?'minute'\d\d)?(:(?'second'\d\d)(\.(?'ms'\d+))?)?)?(?'timezone'([\+\-]?(?'tzhour'\d\d)(:(?'tzminute'\d\d))?)|Z)?", RegexOptions.Compiled);

        /// <summary>
        /// Creates an instance.
        /// </summary>
        /// <param name="hour">The hour component of the time</param>
        /// <param name="minute">The minute component of the time, or <see langword ="null"/>.</param>
        /// <param name="second">The second component of the time, or <see langword ="null"/>.</param>
        /// <param name="ms">The millisecond component of the time, or <see langword ="null"/>.</param>
        /// <param name="osHours">The hour component of the time, or <see langword ="null"/>.</param>
        /// <param name="osMinutes">The minute component of the time, or <see langword ="null"/>.</param>
        /// <param name="strict">If <see langword ="true"/>, validates the ranges of all parameters to ensure only real dates.</param>
        public TimeIso8601(int hour, int? minute, int? second, int? ms, int? osHours, int? osMinutes, bool strict = false) :
            this(null,
               hour, minute, second, ms, osHours, Iso8601Offset.NormalizeMinute(osHours, osMinutes), strict)
        {
        }

        /// <summary>
        /// Creates a new instance, initializing fields from the values specified in <paramref name="span"/>
        /// up to and including <paramref name="precision"/>, leaving all others <see langword="null"/>.
        /// </summary>
        /// <param name="span">The span to represent in ISO 8601.</param>
        /// <param name="offsetHours">The timezone offset in hours, or <see langword="null"/>.</param>
        /// <param name="offsetMinutes">The timezone offset in minutes, or <see langword="null"/>.</param>
        /// <param name="precision">The precision of the time. <see cref="DateTimePrecision.Unknown"/> keeps every component,
        /// and a precision coarser than <see cref="DateTimePrecision.Hour"/> keeps the hour.</param>
        /// <param name="strict">If <see langword ="true"/>, validates the ranges of all parameters to ensure only real date times.</param>
        public TimeIso8601(TimeSpan span, int? offsetHours, int? offsetMinutes, DateTimePrecision precision, bool strict = false) :
            this(null,
                span.Hours, span.Minutes, span.Seconds, span.Milliseconds, offsetHours, Iso8601Offset.NormalizeMinute(offsetHours, offsetMinutes), strict, precision)
        {
        }

        internal TimeIso8601(string? @string, int hour, int? minute, int? second, int? ms, int? osHour, int? osMinute,
            bool strict = false, DateTimePrecision precision = DateTimePrecision.Unknown)
        {
            if (strict)
            {
                if (hour < 0 || hour > 23)
                    throw new ArgumentException("Hour must between [0,23]", nameof(hour));
                if (minute.HasValue)
                {
                    if (minute.Value < 0 || minute.Value > 59)
                        throw new ArgumentException("Minute must between [0,59]", nameof(minute));

                    if (second.HasValue)
                    {
                        if (second.Value < 0 || second.Value > 59)
                            throw new ArgumentException("Second must between [0,59]", nameof(second));
                        if (ms.HasValue)
                        {
                            if (ms.Value < 0 || ms.Value > 999)
                                throw new ArgumentException("Millsecond must between [0,999]", nameof(ms));
                            Precision = DateTimePrecision.Millisecond;
                        }
                        else
                            Precision = DateTimePrecision.Second;

                    }
                    else if (ms.HasValue)
                        throw new ArgumentException("If second is not specified, then all following values must also not be specified.", nameof(ms));
                    else
                        Precision = DateTimePrecision.Minute;

                }
                else if (second.HasValue || ms.HasValue)
                    throw new ArgumentException("If minute is not specified, then all following values must also not be specified.", nameof(second));
                else
                    Precision = DateTimePrecision.Hour;
                if (osHour.HasValue)
                {
                    if (osHour.Value < -14 || osHour.Value > 14)
                        throw new ArgumentException("Offset hours must between [-14,14]", nameof(osHour));
                    if (osMinute.HasValue)
                    {
                        if (Math.Abs(osMinute.Value) > 59)
                            throw new ArgumentException("Offset minutes must between [-59,59]", nameof(osMinute));
                    }
                }
                else if (osMinute.HasValue)
                    throw new ArgumentException("If offset hour is not specified, then all following values must also not be specified.", nameof(minute));

            }
            else if (precision == DateTimePrecision.Unknown)
            {
                if (ms.HasValue)
                    Precision = DateTimePrecision.Millisecond;
                else if (second.HasValue)
                    Precision = DateTimePrecision.Second;
                else if (minute.HasValue)
                    Precision = DateTimePrecision.Minute;
                else
                    Precision = DateTimePrecision.Hour;
            }

            // A requested precision decides how much of the value is kept, whether or not the components were validated.
            // A time has no component before the hour, so a coarser precision is the hour.
            if (precision != DateTimePrecision.Unknown)
                Precision = precision < DateTimePrecision.Hour ? DateTimePrecision.Hour : precision;

            if (Precision > DateTimePrecision.Unknown)
            {
                Hour = hour;
                if (Precision > DateTimePrecision.Hour)
                {
                    Minute = minute;
                    if (Precision > DateTimePrecision.Minute)
                    {
                        Second = second;
                        if (Precision > DateTimePrecision.Second)
                        {
                            Millisecond = ms;
                        }
                    }
                }
            }
            else throw new ArgumentException("Unknown precision is not supported", nameof(precision));

            TimeSpan = new TimeSpan(days: 0,
                hours: hour,
                minutes: minute ?? 0,
                seconds: second ?? 0,
                milliseconds: ms ?? 0);
            OffsetHour = osHour;
            // The sign of an offset applies to the whole offset, not just its hour component:
            // -05:30 is -(5h + 30m), not -5h + 30m. Store the minutes signed so that composing
            // the two components yields the right TimeSpan.
            osMinute = Iso8601Offset.NormalizeMinute(osHour, osMinute);
            OffsetMinute = osMinute;
            Offset = new TimeSpan(OffsetHour ?? 0, OffsetMinute ?? 0, 0);

            if (OffsetHour != null)
                RationalOffset = (decimal)Offset.TotalHours;
            BaseDateTime = new DateTimeOffset(1000, 1, 1, 0, 0, 0, Offset);

            DateTimeOffset = BaseDateTime.Add(TimeSpan);
            DateTimeOffsetUtc = DateTimeOffset.ToUniversalTime();

            _string = @string;
        }

        public override string ToString() => String;

        /// <summary>
        /// Whether <paramref name="other"/> has the same components at the same precision, the offset included:
        /// two times that name the same instant with different offsets are different.
        /// </summary>
        /// <param name="other">The time to compare with.</param>
        public bool Equals(TimeIso8601? other) =>
            other is not null
            && other.GetType() == GetType()
            && Hour == other.Hour
            && Minute == other.Minute
            && Second == other.Second
            && Millisecond == other.Millisecond
            && OffsetHour == other.OffsetHour
            && OffsetMinuteOfValue == other.OffsetMinuteOfValue;

        // The minutes of the offset count only together with its hours, and an offset without minutes has zero of them.
        private int OffsetMinuteOfValue => OffsetHour is null ? 0 : OffsetMinute ?? 0;

        /// <inheritdoc/>
        public override bool Equals(object? obj) => Equals(obj as TimeIso8601);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(Hour, Minute, Second, Millisecond, OffsetHour, OffsetMinuteOfValue);

        /// <summary>
        /// Tries to parse <paramref name="stringValue"/> as an ISO 8601 time.
        /// </summary>
        /// <param name="stringValue">The string to parse</param>
        /// <param name="timeValue">The parsed result, or <see langword ="null"/> if unparseable.</param>
        /// <returns><see langword ="true"/> if the string is a valid ISO 8601 time and parsing is successful; otherwise <see langword ="false"/>.</returns>
        public static bool TryParse(string stringValue, out TimeIso8601? timeValue)
        {
            var parts = Expression.Match(stringValue);
            if (!parts.Success || parts.Captures.Count != 1 || parts.Captures[0].Length != stringValue.Length)
            {
                timeValue = null;
                return false;
            }


            int hour;
            int? minute = null, second = null, ms = null, osHour = null, osMinute = null;

            var timezone = parts.Groups["timezone"];
            var tzh = parts.Groups["tzhour"];
            var tzm = parts.Groups["tzminute"];
            if (timezone.Success)
            {
                if (string.Equals(timezone.Value, "Z", StringComparison.OrdinalIgnoreCase))
                {
                    osHour = 0;
                    osMinute = 0;
                }
                else
                {
                    if (tzh.Success)
                    {
                        int hourValue = int.Parse(tzh.Value, CultureInfo.InvariantCulture);
                        if (timezone.Value[0] == '-')
                            osHour = -hourValue;
                        else osHour = hourValue;
                    }

                    if (tzm.Success)
                    {
                        var minuteValue = int.Parse(tzm.Value, CultureInfo.InvariantCulture);
                        // Carry the sign on the minutes as well; for offsets like -00:30 the hour
                        // component is zero and cannot hold it.
                        osMinute = timezone.Value[0] == '-' ? -minuteValue : minuteValue;
                    }
                }
            }

            var hourGroup = parts.Groups["hour"];
            var minuteGroup = parts.Groups["minute"];
            var secondGroup = parts.Groups["second"];
            var millisecondGroup = parts.Groups["ms"];
            if (hourGroup.Success)
            {
                hour = int.Parse(hourGroup.Value, CultureInfo.InvariantCulture);
                if (minuteGroup.Success)
                {
                    minute = int.Parse(minuteGroup.Value, CultureInfo.InvariantCulture);
                    if (secondGroup.Success)
                    {
                        second = int.Parse(secondGroup.Value, CultureInfo.InvariantCulture);
                        if (millisecondGroup.Success)
                        {
                            // A fractional second: pad to milliseconds, and truncate digits past them (CQL 1.5.3 §5, Timing Calculations: quantize to the millisecond).
                            var fraction = millisecondGroup.Value;
                            ms = int.Parse(fraction.Length >= 3 ? fraction[..3] : fraction.PadRight(3, '0'), CultureInfo.InvariantCulture);
                        }
                    }
                }
            }
            else
            {
                timeValue = null;
                return false;
            }

            if (!IsRepresentable(hour, minute, second, osHour, osMinute))
            {
                timeValue = null;
                return false;
            }

            timeValue = new TimeIso8601(hour, minute, second, ms, osHour, osMinute);
            return true;
        }

        /// <summary>
        /// Whether an hour, minute and second name a time of day, and an offset hour and minute an offset in the range
        /// Table 5-H of the CQL specification gives the timezone offset: from 13 hours behind UTC to 14 hours ahead.
        /// </summary>
        internal static bool IsRepresentable(int? hour, int? minute, int? second, int? offsetHour, int? offsetMinute) =>
            hour is null or (>= 0 and <= 23)
            && minute is null or (>= 0 and <= 59)
            && second is null or (>= 0 and <= 59)
            && offsetMinute is null or (>= -59 and <= 59)
            && (offsetHour ?? 0) * 60 + (offsetMinute ?? 0) is >= -13 * 60 and <= 14 * 60;

        private static string Format(int hour, int? minute, int? second, int? ms, int? osHour, int? osMinute)
        {
            var sb = new StringBuilder();
            sb.Append(hour.ToString("D2", CultureInfo.InvariantCulture));
            if (minute.HasValue)
            {
                sb.Append(':');
                sb.Append(minute.Value.ToString("D2", CultureInfo.InvariantCulture));
                if (second.HasValue)
                {
                    sb.Append(':');
                    sb.Append(second.Value.ToString("D2", CultureInfo.InvariantCulture));
                    if (ms.HasValue)
                    {
                        sb.Append('.');
                        sb.Append(ms.Value.ToString("D3", CultureInfo.InvariantCulture));
                    }
                }
            }
            if (osHour.HasValue)
                sb.Append(DateTimeIso8601.FormatKnownOffset(osHour.Value, osMinute ?? 0));
            return sb.ToString();
        }

    }
}
