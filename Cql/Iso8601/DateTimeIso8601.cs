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
    /// Represents an instant in time according to ISO 8601, with components isolated and with supplied precision level retained.
    /// </summary>
    public class DateTimeIso8601 : IEquatable<DateTimeIso8601>
    {

        // Note: integer types used here because C# promotes smaller types to 4 byte ints for all math.
        // That conversion ad nauseum is more expensive than superfluous memory use.

        /// <summary>
        /// Gets the year component of this date time.
        /// </summary>
        public int Year { get; }
        /// <summary>
        /// Gets the month component of this date time.
        /// </summary>
        public int? Month { get; }
        /// <summary>
        /// Gets the day component of this date time.
        /// </summary>
        public int? Day { get; }
        /// <summary>
        /// Gets the hour component of this date time.
        /// </summary>
        public int? Hour { get; }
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
        /// The timezone offset written on a date time that stops at the day, such as <c>2026-01-01T+12:00</c>;
        /// <see langword="null"/> when none was written or when the value has an hour, whose offset is
        /// <see cref="OffsetHour"/> and <see cref="OffsetMinute"/>.
        /// </summary>
        internal TimeSpan? DayOffset { get; }

        /// <summary>
        /// Gets the precision of this date time.
        /// </summary>
        public DateTimePrecision Precision { get; }

        /// <summary>
        /// Gets this date time represented as a <see cref="DateTimeOffset"/>.
        /// </summary>
        public DateTimeOffset DateTimeOffset { get; }

        /// <summary>
        /// Gets this date time represented as a <see cref="DateTimeOffset"/> in UTC.
        /// </summary>
        public DateTimeOffset DateTimeOffsetUtc { get; set; }

        // Formatted lazily: most instances - the intermediates of date arithmetic, comparisons and
        // FHIR-to-CQL conversions - are never rendered as text, and eager formatting (a StringBuilder and
        // one small string per component) dominated construction cost. Parsing still stores the original
        // literal, keeping parse/format roundtrips byte-identical. The ??= race is benign: both threads
        // compute the same string.
        private string? _string;

        private string String => _string ??=
            Format(Year, Month, Day, Hour, Minute, Second, Millisecond, OffsetHour, OffsetMinute, DayOffset);

        /// <summary>
        /// The regular expression used to parse ISO 8601 date times.
        /// </summary>
        public static readonly Regex Expression = new(@"(?'year'\d\d\d\d)(-(?'month'\d\d)(-(?'day'\d\d)(T(?'hour'\d\d)?(:(?'minute'\d\d)?(:(?'second'\d\d)(\.(?'ms'\d+))?)?)?(?'timezone'([\+\-]?(?'tzhour'\d\d)(:(?'tzminute'\d\d))?)|Z)?)?)?)?", RegexOptions.Compiled);

        /// <summary>
        /// Local now expressed as a <see cref="DateTimeOffset"/>.
        /// </summary>
        public static DateTimeIso8601 Now => new(DateTimeOffset.Now, DateTimePrecision.Millisecond);
        /// <summary>
        /// UTC now expressed as a <see cref="DateTimeOffset"/>.
        /// </summary>
        public static DateTimeIso8601 UtcNow => new(DateTimeOffset.UtcNow, DateTimePrecision.Millisecond);

        /// <summary>
        /// Creates an instance.
        /// </summary>
        /// <param name="year">The year component of the date.</param>
        /// <param name="month">The month component of the date, or <see langword ="null"/>.</param>
        /// <param name="day">The day component of the date, or <see langword ="null"/>.</param>
        /// <param name="hour">The hour component of the date, or <see langword ="null"/>.</param>
        /// <param name="minute">The minute component of the date, or <see langword ="null"/>.</param>
        /// <param name="second">The second component of the date, or <see langword ="null"/>.</param>
        /// <param name="ms">The millisecond component of the date, or <see langword ="null"/>.</param>
        /// <param name="osHour">The hour component of the date, or <see langword ="null"/>.</param>
        /// <param name="osMinute">The minute component of the date, or <see langword ="null"/>.</param>
        /// <param name="strict">If <see langword ="true"/>, validates the ranges of all parameters to ensure only real dates.</param>
        public DateTimeIso8601(int year, int? month, int? day, int? hour, int? minute, int? second, int? ms, int? osHour, int? osMinute, bool strict = false) :
            this(null,
                year, month, day, hour, minute, second, ms, osHour, Iso8601Offset.NormalizeMinute(osHour, osMinute), strict,
                dayOffset: DayOffsetOf(hour, osHour, osMinute))
        {
        }

        /// <summary>
        /// Creates a new instance, initializing fields from the values specified in <paramref name="dto"/>
        /// up to and including <paramref name="precision"/>, leaving all others <see langword="null"/>.
        /// </summary>
        /// <param name="dto">The date time represented by a <see cref="DateTimeOffset"/>.</param>
        /// <param name="precision">The precision of the date time. <see cref="DateTimePrecision.Unknown"/> keeps every component.</param>
        /// <param name="strict">If <see langword ="true"/>, validates the ranges of all parameters to ensure only real date times.</param>
        public DateTimeIso8601(DateTimeOffset dto, DateTimePrecision precision, bool strict = false) :
            this(null,
                dto.Year, dto.Month, dto.Day, dto.Hour, dto.Minute, dto.Second, dto.Millisecond, dto.Offset.Hours, Iso8601Offset.NormalizeMinute(dto.Offset.Hours, dto.Offset.Minutes), strict, precision)
        {
        }

        /// <summary>
        /// Creates a new instance, initializing fields from the values specified in <paramref name="date"/>
        /// and <paramref name="time"/>.
        /// </summary>
        /// <param name="date">The date portion of the date time represented by a <see cref="DateIso8601"/>.</param>
        /// <param name="time">The time portion represented by a <see cref="TimeIso8601"/>.</param>
        /// <param name="strict">If <see langword ="true"/>, validates the ranges of all parameters to ensure only real date times.</param>
        public DateTimeIso8601(DateIso8601 date, TimeIso8601? time = null, bool strict = false) :
            this(date.Year, date.Month, date.Day, time?.Hour, time?.Minute, time?.Second, time?.Millisecond, time?.OffsetHour, time?.OffsetMinute, strict)
        {
        }

        /// <summary>
        /// Creates a new instance as <see cref="DateTimeIso8601(DateTimeOffset, DateTimePrecision, bool)"/> does, and
        /// gives a value that stops at the day the <paramref name="dayOffset"/>.
        /// </summary>
        internal DateTimeIso8601(DateTimeOffset dto, DateTimePrecision precision, TimeSpan? dayOffset) :
            this(null,
                dto.Year, dto.Month, dto.Day, dto.Hour, dto.Minute, dto.Second, dto.Millisecond, dto.Offset.Hours, Iso8601Offset.NormalizeMinute(dto.Offset.Hours, dto.Offset.Minutes), false, precision, dayOffset)
        {
        }

        internal DateTimeIso8601(string? @string, int year, int? month, int? day, int? hour, int? minute, int? second, int? ms, int? osHour, int? osMinute,
            bool strict = false, DateTimePrecision precision = DateTimePrecision.Unknown, TimeSpan? dayOffset = null)
        {
            if (year == 0)
            {
                throw new ArgumentException("Year 0 is not valid.", nameof(year));
            }
            if (strict)
            {
                if (month.HasValue)
                {
                    if (month.Value < 1 || month.Value > 12)
                        throw new ArgumentException("Month must between [1,12]", nameof(month));
                    if (day.HasValue)
                    {
                        if (day.Value < 1 || day.Value > 31)
                            throw new ArgumentException("Day must between [1,31]", nameof(day));
                        else if ((month.Value == 4 || month.Value == 6 || month.Value == 9 || month.Value == 11)
                            && day.Value > 30)
                            throw new ArgumentException("This month has only 30 days", nameof(day));
                        else if (month.Value == 2)
                        {
                            if (day > 28 && (year % 4) != 0)
                                throw new ArgumentException("Only leap years have 29 days in February", nameof(day));
                            else if (day > 30)
                                throw new ArgumentException("February only has 29 days during leap years", nameof(day));
                        }
                        if (hour.HasValue)
                        {
                            if (hour.Value < 0 || hour.Value > 23)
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
                                    throw new ArgumentException("If second is not specified, then all following values must also not be specified.", nameof(day));
                                else
                                    Precision = DateTimePrecision.Minute;

                            }
                            else if (second.HasValue || ms.HasValue)
                                throw new ArgumentException("If minute is not specified, then all following values must also not be specified.", nameof(day));
                            else
                                Precision = DateTimePrecision.Hour;

                            if (osHour.HasValue)
                            {
                                if (osHour.Value < -14 || osHour.Value > 14)
                                    throw new ArgumentException("Offset hours must between [-14,14]", nameof(osHour));
                                if (osMinute.HasValue)
                                {
                                    var abs = Math.Abs(osMinute.Value);
                                    if (abs > 59)
                                        throw new ArgumentException("Offset minutes must between [-59,59]", nameof(osMinute));
                                }
                            }
                            else if (osMinute.HasValue)
                                throw new ArgumentException("If offset hour is not specified, then all following values must also not be specified.", nameof(day));
                        }
                        else if (minute.HasValue || second.HasValue || ms.HasValue)
                            throw new ArgumentException("If hour is not specified, then all following values must also not be specified.", nameof(day));
                        else
                            Precision = DateTimePrecision.Day;

                    }
                    else if (hour.HasValue || minute.HasValue || second.HasValue || ms.HasValue || osHour.HasValue || osMinute.HasValue)
                        throw new ArgumentException("If day is not specified, then all following values must also not be specified.", nameof(day));
                    else
                        Precision = DateTimePrecision.Month;

                }
                else if (day.HasValue || hour.HasValue || minute.HasValue || second.HasValue || ms.HasValue || osHour.HasValue || osMinute.HasValue)
                    throw new ArgumentException("If month is not specified, then all following values must also not be specified.", nameof(day));
                else
                    Precision = DateTimePrecision.Year;

            }
            else if (precision == DateTimePrecision.Unknown)
            {
                if (ms.HasValue)
                    Precision = DateTimePrecision.Millisecond;
                else if (second.HasValue)
                    Precision = DateTimePrecision.Second;
                else if (minute.HasValue)
                    Precision = DateTimePrecision.Minute;
                else if (hour.HasValue)
                    Precision = DateTimePrecision.Hour;
                else if (day.HasValue)
                    Precision = DateTimePrecision.Day;
                else if (month.HasValue)
                    Precision = DateTimePrecision.Month;
                else
                    Precision = DateTimePrecision.Year;
            }

            // A requested precision decides how much of the value is kept, whether or not the components were validated.
            if (precision != DateTimePrecision.Unknown)
                Precision = precision;

            if (Precision > DateTimePrecision.Unknown)
            {
                Year = year;
                if (Precision > DateTimePrecision.Year)
                {
                    Month = month;
                    if (Precision > DateTimePrecision.Month)
                    {
                        Day = day;
                        if (Precision > DateTimePrecision.Day)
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
                            // set the timezone if time precision is desired
                            OffsetHour = osHour;
                            osMinute = Iso8601Offset.NormalizeMinute(osHour, osMinute);
                            OffsetMinute = osMinute;

                        }
                    }
                }
            }
            else throw new ArgumentException("Unknown precision is not supported", nameof(precision));

            var offset = new TimeSpan(OffsetHour ?? 0, OffsetMinute ?? 0, 0);
            DateTimeOffset = new DateTimeOffset(Year,
                Month ?? 1,
                Day ?? 1,
                Hour ?? 0,
                Minute ?? 0,
                Second ?? 0,
                Millisecond ?? 0,
                new TimeSpan(OffsetHour ?? 0, OffsetMinute ?? 0, 0));
            DateTimeOffsetUtc = DateTimeOffset.ToUniversalTime();
            if (OffsetHour != null)
                RationalOffset = (decimal)offset.TotalHours;
            if (Precision == DateTimePrecision.Day)
                DayOffset = dayOffset;
            _string = @string;
        }

        public override string ToString() => String;

        /// <summary>
        /// Whether <paramref name="other"/> has the same components at the same precision, the offset included:
        /// two date times that name the same instant with different offsets are different.
        /// </summary>
        /// <param name="other">The date time to compare with.</param>
        public bool Equals(DateTimeIso8601? other) =>
            other is not null
            && other.GetType() == GetType()
            && Year == other.Year
            && Month == other.Month
            && Day == other.Day
            && Hour == other.Hour
            && Minute == other.Minute
            && Second == other.Second
            && Millisecond == other.Millisecond
            && OffsetHour == other.OffsetHour
            && OffsetMinuteOfValue == other.OffsetMinuteOfValue
            && DayOffset == other.DayOffset;

        // The minutes of the offset count only together with its hours, and an offset without minutes has zero of them.
        private int OffsetMinuteOfValue => OffsetHour is null ? 0 : OffsetMinute ?? 0;

        /// <inheritdoc/>
        public override bool Equals(object? obj) => Equals(obj as DateTimeIso8601);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(Year);
            hash.Add(Month);
            hash.Add(Day);
            hash.Add(Hour);
            hash.Add(Minute);
            hash.Add(Second);
            hash.Add(Millisecond);
            hash.Add(OffsetHour);
            hash.Add(OffsetMinuteOfValue);
            hash.Add(DayOffset);
            return hash.ToHashCode();
        }

        internal static DateTimeIso8601 Parse(string stringValue)
        {
            if (TryParse(stringValue, out var dateTime))
                return dateTime!;
            else throw new ArgumentException($"Unable to parse value {stringValue} as an ISO 8601 datetime");
        }

        /// <summary>
        /// Tries to parse <paramref name="stringValue"/> as an ISO 8601 date time.
        /// </summary>
        /// <param name="stringValue">The string to parse</param>
        /// <param name="dateTimeValue">The parsed result, or <see langword ="null"/> if unparseable.</param>
        /// <returns><see langword ="true"/> if the string is a valid ISO 8601 date and parsing is successful; otherwise <see langword ="false"/>.</returns>

        public static bool TryParse(string stringValue, out DateTimeIso8601? dateTimeValue)
        {
            if (ParseComponents(stringValue) is not { } c || !IsWithinUtcRange(c))
            {
                dateTimeValue = null;
                return false;
            }

            dateTimeValue = new DateTimeIso8601(stringValue, c.Year, c.Month, c.Day, c.Hour, c.Minute, c.Second, c.Millisecond, c.OffsetHour, c.OffsetMinute,
                dayOffset: DayOffsetOf(c.Hour, c.OffsetHour, c.OffsetMinute));
            return true;
        }

        /// <summary>
        /// Tries to parse <paramref name="stringValue"/> as an ISO 8601 date time and gives its date: the year, month
        /// and day as written, to the precision given. Unlike <see cref="TryParse"/>, it accepts a date time whose
        /// instant lies outside the range of <see cref="DateTime"/> once its offset is applied, since the date it gives
        /// does not depend on the offset.
        /// </summary>
        internal static bool TryParseDate(string stringValue, [NotNullWhen(true)] out DateIso8601? dateValue)
        {
            if (ParseComponents(stringValue) is not { } c)
            {
                dateValue = null;
                return false;
            }

            dateValue = new DateIso8601(c.Year, c.Month, c.Day);
            return true;
        }

        private readonly record struct Components(int Year, int? Month, int? Day, int? Hour, int? Minute, int? Second, int? Millisecond, int? OffsetHour, int? OffsetMinute);

        /// <summary>
        /// The components of <paramref name="stringValue"/> when it is an ISO 8601 date time whose components are each
        /// in range; otherwise <see langword="null"/>.
        /// </summary>
        private static Components? ParseComponents(string stringValue)
        {
            var parts = Expression.Match(stringValue);
            if (!parts.Success || parts.Captures.Count != 1 || parts.Captures[0].Length != stringValue.Length)
                return null;

            int? year, month = null, day = null, hour = null, minute = null, second = null, ms = null, osMinute = null;
            int? osHour = null;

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

            var yearGroup = parts.Groups["year"];
            var monthGroup = parts.Groups["month"];
            var dayGroup = parts.Groups["day"];

            // Default year is 0001-01-01:00:00:00.000, so subtract 1 from year/day/month
            // but not from hour/min/sec/ms
            if (yearGroup.Success)
            {
                year = int.Parse(yearGroup.Value, CultureInfo.InvariantCulture);
                if (monthGroup.Success)
                {
                    month = int.Parse(monthGroup.Value, CultureInfo.InvariantCulture);
                    if (dayGroup.Success)
                    {
                        day = int.Parse(dayGroup.Value, CultureInfo.InvariantCulture);
                    }
                }
            }
            else
                return null;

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

            if (!DateIso8601.IsRepresentable(year!.Value, month, day)
                || !TimeIso8601.IsRepresentable(hour, minute, second, osHour, osMinute))
                return null;

            return new Components(year!.Value, month, day, hour, minute, second, ms, osHour, osMinute);
        }

        // The offset of a value without an hour; the constructor keeps it only for a value that stops at the day.
        private static TimeSpan? DayOffsetOf(int? hour, int? offsetHour, int? offsetMinute) =>
            hour is null && offsetHour is { } hours
                ? new TimeSpan(hours, Iso8601Offset.NormalizeMinute(hours, offsetMinute) ?? 0, 0)
                : null;

        /// <summary>
        /// This value read as the start of its day at <see cref="DayOffset"/> and written at UTC, to the same
        /// precision; <see langword="null"/> when the value has no <see cref="DayOffset"/> or that moment lies
        /// outside the range of a date time.
        /// </summary>
        internal DateTimeIso8601? StartOfDayAtUtc()
        {
            if (DayOffset is not { } dayOffset)
                return null;

            var utcTicks = DateTimeOffset.Ticks - dayOffset.Ticks;
            return utcTicks >= DateTime.MinValue.Ticks && utcTicks <= DateTime.MaxValue.Ticks
                ? new DateTimeIso8601(new DateTimeOffset(utcTicks, TimeSpan.Zero), Precision)
                : null;
        }

        /// <summary>
        /// Whether the instant that in-range components name lies within the range of <see cref="DateTime"/> once
        /// its offset is applied. As in the constructor, the offset applies only when an hour is given.
        /// </summary>
        private static bool IsWithinUtcRange(Components c)
        {
            if (c.Hour is not { } hour)
                return true;

            var local = new DateTime(c.Year, c.Month ?? 1, c.Day ?? 1, hour, c.Minute ?? 0, c.Second ?? 0, c.Millisecond ?? 0);
            var utcTicks = local.Ticks - new TimeSpan(c.OffsetHour ?? 0, c.OffsetMinute ?? 0, 0).Ticks;
            return utcTicks >= DateTime.MinValue.Ticks && utcTicks <= DateTime.MaxValue.Ticks;
        }

        private static string Format(int year, int? month, int? day, int? hour, int? minute, int? second, int? ms, int? osHour, int? osMinute, TimeSpan? dayOffset)
        {
            var sb = new StringBuilder();
            sb.Append(year.ToString("D4", CultureInfo.InvariantCulture));
            if (month.HasValue)
            {
                sb.Append('-');
                sb.Append(month.Value.ToString("D2", CultureInfo.InvariantCulture));
                if (day.HasValue)
                {
                    sb.Append('-');
                    sb.Append(day.Value.ToString("D2", CultureInfo.InvariantCulture));
                    if (hour.HasValue)
                    {
                        sb.Append('T');
                        sb.Append(hour.Value.ToString("D2", CultureInfo.InvariantCulture));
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
                            sb.Append(FormatKnownOffset(osHour.Value, osMinute ?? 0));
                    }
                    else if (dayOffset is { } offset)
                    {
                        // A value that stops at the day writes its offset after a bare T, the form the parser reads.
                        sb.Append('T');
                        sb.Append(FormatKnownOffset(offset.Hours, offset.Minutes));
                    }
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Formats a known (non-null) timezone offset as an ISO 8601 offset string, rendering a
        /// zero offset as <c>Z</c> and a non-zero offset as <c>±hh:mm</c>. Either component can
        /// carry the sign; the offset is signed as a whole.
        /// </summary>
        internal static string FormatKnownOffset(int offsetHour, int offsetMinute)
        {
            if (offsetHour == 0 && offsetMinute == 0)
                return "Z";
            return FormattableString.Invariant(
                $"{(offsetHour < 0 || offsetMinute < 0 ? '-' : '+')}{Math.Abs(offsetHour):D2}:{Math.Abs(offsetMinute):D2}");
        }

    }
}
