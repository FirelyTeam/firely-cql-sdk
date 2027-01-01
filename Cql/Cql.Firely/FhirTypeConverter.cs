/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Conversion;
using Hl7.Cql.Iso8601;
using Hl7.Cql.Primitives;
using Hl7.Cql.Operators;
using Hl7.Fhir.Introspection;
using Hl7.Fhir.Utility;
using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Fhir.Model;
using M = Hl7.Fhir.Model;
using FhirSystemDate = Hl7.Fhir.ElementModel.Types.Date;
using FhirSystemDateTime = Hl7.Fhir.ElementModel.Types.DateTime;
using FhirSystemTime = Hl7.Fhir.ElementModel.Types.Time;

namespace Hl7.Cql.Fhir
{
    /// <summary>
    /// Defines conversions between Cql and FHIR data models
    /// </summary>
    public static class FhirTypeConverter
    {
        internal static bool DisableReuseForBenchmarks = false;
        private static readonly Lazy<TypeConverter> DefaultLazy = new(() => CreateImpl(M.ModelInfo.ModelInspector));

        /// <summary>
        /// Singleton for the default configuration of this TypeConverter
        /// </summary>
        public static TypeConverter Default => DefaultLazy.Value;

        private static readonly ConcurrentDictionary<(ModelInspector, (int, int)?, bool), WeakReference<TypeConverter>> ConverterCache = new ();

        // Converters over the default model are held strongly, keyed by what distinguishes them, the default
        // timezone offset and whether converted date and time values are held on their elements: building
        // one reflects over every FHIR enum, and a service creating a context per request on a host that is
        // not on UTC would otherwise rebuild it whenever a garbage collection clears the weak cache. The
        // offsets in play come from host timezones, so the live set is a few entries; the bound keeps an
        // unusual caller from pinning memory, and anything past it falls back to the weak cache. A
        // caller-supplied ModelInspector stays weakly cached — the user's model is never pinned.
        private const int MaxStronglyCachedConverters = 64;
        private static readonly ConcurrentDictionary<((int Hours, int Minutes)? DefaultTimezoneOffset, bool HoldConvertedDateTimeValues), TypeConverter> DefaultModelConverterCache = new();

        /// <summary>
        /// Allows for the creation of a converter with the specified model
        /// </summary>
        /// <param name="model">the model</param>
        /// <returns>the type converter</returns>
        public static TypeConverter Create(ModelInspector model) =>
            Create(model, defaultTimezoneOffset: null);

        /// <summary>
        /// Allows for the creation of a converter with the specified model and default timezone offset.
        /// </summary>
        /// <param name="model">the model</param>
        /// <param name="defaultTimezoneOffset">the timezone offset used when a CQL value without one has to be
        /// emitted as a FHIR <c>dateTime</c> carrying a time component, which FHIR requires to have an offset;
        /// <see langword="null"/> means UTC. Per the CQL specification (§2 Author's Guide) this is the timezone
        /// offset of the evaluation request. It must be a whole number of minutes within ±14:00, and never applies
        /// to a FHIR <c>time</c> (which forbids an offset) or to a date-only <c>dateTime</c>.</param>
        /// <returns>the type converter</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="defaultTimezoneOffset"/> is not a whole
        /// number of minutes within ±14:00.</exception>
        public static TypeConverter Create(ModelInspector model, TimeSpan? defaultTimezoneOffset) =>
            Create(model, defaultTimezoneOffset, holdConvertedDateTimeValues: false);

        /// <summary>
        /// Allows for the creation of a converter with the specified model and default timezone offset, which
        /// holds converted date and time values on their FHIR elements when asked to.
        /// </summary>
        /// <param name="model">the model</param>
        /// <param name="defaultTimezoneOffset">the timezone offset used when a CQL value without one has to be
        /// emitted as a FHIR <c>dateTime</c> carrying a time component; <see langword="null"/> means UTC. See
        /// <see cref="Create(ModelInspector,Nullable{TimeSpan})"/>.</param>
        /// <param name="holdConvertedDateTimeValues">when <see langword="true"/>, the first conversion of a FHIR
        /// <c>date</c>, <c>dateTime</c>, <c>instant</c> or <c>time</c> element to a <see cref="CqlDate"/>,
        /// <see cref="CqlDateTime"/> or <see cref="CqlTime"/> leaves the CQL value on that element as an annotation,
        /// and a later conversion of the same element returns it. See
        /// <see cref="FhirCqlContextOptions.HoldConvertedDateTimeValues"/> for when to use it.</param>
        /// <returns>the type converter</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="defaultTimezoneOffset"/> is not a whole
        /// number of minutes within ±14:00.</exception>
        public static TypeConverter Create(ModelInspector model, TimeSpan? defaultTimezoneOffset, bool holdConvertedDateTimeValues)
        {
            var offset = NormalizeDefaultTimezoneOffset(defaultTimezoneOffset);

            if (DisableReuseForBenchmarks)
                return CreateImpl(model, offset, holdConvertedDateTimeValues);

            return (model == M.ModelInfo.ModelInspector, offset, holdConvertedDateTimeValues) switch
            {
                (true, null, false) => Default,
                (true, _, _)        => GetOrCreateDefaultModelConverter(offset, holdConvertedDateTimeValues),
                _                   => GetOrCreateConverter(model, offset, holdConvertedDateTimeValues)
            };

            static TypeConverter GetOrCreateDefaultModelConverter((int Hours, int Minutes)? defaultTimezoneOffset, bool holdConvertedDateTimeValues)
            {
                var key = (defaultTimezoneOffset, holdConvertedDateTimeValues);
                if (DefaultModelConverterCache.TryGetValue(key, out var converter))
                    return converter;

                if (DefaultModelConverterCache.Count >= MaxStronglyCachedConverters)
                    return GetOrCreateConverter(M.ModelInfo.ModelInspector, defaultTimezoneOffset, holdConvertedDateTimeValues);

                // Racing callers may both build; the loser's converter is simply discarded, exactly as
                // in the weak cache below.
                return DefaultModelConverterCache.GetOrAdd(key,
                    static k => CreateImpl(M.ModelInfo.ModelInspector, k.DefaultTimezoneOffset, k.HoldConvertedDateTimeValues));
            }

            static TypeConverter GetOrCreateConverter(ModelInspector model, (int Hours, int Minutes)? defaultTimezoneOffset, bool holdConvertedDateTimeValues)
            {
                var key = (model, ((int, int)?)defaultTimezoneOffset, holdConvertedDateTimeValues);
                if (ConverterCache.TryGetValue(key, out var weakRef) && weakRef.TryGetTarget(out var converter))
                {
                    return converter;
                }

                // A miss is where the entries left behind by collected converters get dropped, so the
                // cache holds at most one tombstone per key between misses instead of accumulating one
                // per key ever asked for. TryRemove(KeyValuePair) only removes an entry still holding
                // the reference just observed to be dead, so a concurrent re-add survives.
                foreach (var entry in ConverterCache)
                {
                    if (!entry.Value.TryGetTarget(out _))
                        ConverterCache.TryRemove(entry);
                }

                var newConverter = CreateImpl(model, defaultTimezoneOffset, holdConvertedDateTimeValues);
                ConverterCache[key] = new WeakReference<TypeConverter>(newConverter);
                return newConverter;
            }
        }

        // The widest timezone offset FHIR and ISO 8601 admit.
        private static readonly TimeSpan MaxTimezoneOffset = TimeSpan.FromHours(14);

        /// <summary>
        /// The single rule every default timezone offset has to satisfy, wherever it enters the SDK: a whole
        /// number of minutes within ±14:00. <paramref name="paramName"/> names the parameter or property the
        /// caller supplied it through, so the failure points at that instead of at an internal parameter.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> is not a whole number of
        /// minutes within ±14:00.</exception>
        internal static TimeSpan? ValidateDefaultTimezoneOffset(TimeSpan? offset, string paramName)
        {
            if (offset is not { } value)
                return null;

            if (value.Ticks % TimeSpan.TicksPerMinute != 0)
                throw new ArgumentOutOfRangeException(paramName, offset,
                    "A timezone offset must be a whole number of minutes.");

            if (value < -MaxTimezoneOffset || value > MaxTimezoneOffset)
                throw new ArgumentOutOfRangeException(paramName, offset,
                    "A timezone offset must be within ±14:00.");

            return offset;
        }

        // A zero offset renders as 'Z', exactly like an absent default does, so it normalizes to "no default"
        // and keeps the shared singletons and cache entries of the default configuration in play.
        private static (int Hours, int Minutes)? NormalizeDefaultTimezoneOffset(TimeSpan? defaultTimezoneOffset)
        {
            if (ValidateDefaultTimezoneOffset(defaultTimezoneOffset, nameof(defaultTimezoneOffset)) is not { } offset
                || offset == TimeSpan.Zero)
                return null;

            return (offset.Hours, offset.Minutes);
        }

        private static TypeConverter CreateImpl(
            ModelInspector model,
            (int Hours, int Minutes)? defaultTimezoneOffset = null,
            bool holdConvertedDateTimeValues = false)
        {
            var converter = TypeConverter
                            .Create()
                            .ConvertDataTypeChoices()
                            .CreateQuantityConversions()
                            .ConvertSystemTypes()
                            .ConvertFhirToCqlPrimitives(holdConvertedDateTimeValues)
                            .ConvertCqlPrimitivesToFhir(defaultTimezoneOffset)
                            .ConvertCodeTypes(model)
                            .ConvertEnumToStrings()
                            .ConvertSubtypeRelationships()
                ;
            return converter;
        }

        internal static TypeConverter CreateQuantityConversions(this TypeConverter converter)
        {
            converter.AddConversion<M.Quantity, M.Age>(q =>
            {
                var a = new M.Age();
                q.CopyTo(a);
                return a;
            });
            return converter;
        }

        internal static TypeConverter ConvertFhirToCqlPrimitives(this TypeConverter converter, bool holdConvertedDateTimeValues = false)
        {
            HashSet<Type> toTypes = new();

            add((M.Integer p) => p.Value);
            add((M.FhirString p) => p.Value);
            add((M.FhirBoolean p) => p.Value);
            add((M.FhirDecimal p) => p.Value);
            add((M.Markdown p) => p.Value);
            add((M.Instant p) => p.Value);
            add((M.Instant p) => InstantToCqlDateTime(p, holdConvertedDateTimeValues));
            add((M.FhirUrl p) => p.Value);
            add((M.Integer c) => new M.UnsignedInt(c.Value));
            add((M.Integer c) => new M.PositiveInt(c.Value));
            add((M.Code c) => c.Value);
            add((M.Code c) => new CqlCode { code = c.Value });
            add((M.Date f) => FhirDateToCqlDate(f, holdConvertedDateTimeValues));
            add((M.Date f) => FhirDateToCqlDateTime(f, holdConvertedDateTimeValues));
            add((M.Date f) => f.ToString());
            add((M.Time f) => FhirTimeToCqlTime(f, holdConvertedDateTimeValues));
            add((M.Time f) => f.ToString());
            add((M.FhirDateTime f) => FhirDateTimeToCqlDateTime(f, holdConvertedDateTimeValues));
            add((M.FhirDateTime f) => f.ToString());
            add((M.FhirDateTime f) => FhirDateTimeToCqlDateTime(f, holdConvertedDateTimeValues)?.DateOnly);
            add((M.Quantity f) => new CqlQuantity(f.Value, f.Unit));
            add((M.Quantity f) => f.Value);
            add((M.Quantity f) => (int?)f.Value);
            // Like the Quantity->int? conversion above, a fractional value is truncated towards zero
            // (the C# decimal->long conversion), and a value outside the range of long throws an OverflowException.
            add((M.Quantity f) => (long?)f.Value);
            // CQL 1.5.3, Appendix B - CQL Reference, Types, Ratio: "The numerator and denominator elements
            // must be present (i.e. can not be null)." A FHIR Ratio lacking either part, or holding a part
            // without a value (which FHIRHelpers.ToQuantity maps to null), converts to null.
            add((M.Ratio f) => f is { Numerator.Value: not null, Denominator.Value: not null }
                ? new CqlRatio(converter.Convert<CqlQuantity>(f.Numerator), converter.Convert<CqlQuantity>(f.Denominator))
                : null);
            add((M.Period f) => PeriodToInterval(f, converter.Convert<CqlDateTime>));
            add((M.Period f) => PeriodToInterval(f, converter.Convert<CqlDate>));
            add((M.Period f) => PeriodToInterval(f, boundary => TimeOfDay(converter.Convert<CqlDateTime>(boundary))));
            add((M.Range f) => QuantityRangeToInterval(f, converter.Convert<CqlQuantity>));
            add((M.Range f) => RangeToInterval(f, converter.Convert<decimal?>));
            add((M.Range f) => RangeToInterval(f, converter.Convert<int?>));
            add((M.Range f) => RangeToInterval(f, converter.Convert<long?>));

            add((M.Id id) => id.Value);

            // Mirror the FHIRHelpers ToCode/ToConcept conversions, which the CQL type system
            // treats as implicit FHIR-to-System conversions.
            add((M.Coding c) => new CqlCode(c.Code, c.System, c.Version, c.Display));
            add((M.CodeableConcept cc) => new CqlConcept(
                cc.Coding?.Select(c => new CqlCode(c.Code, c.System, c.Version, c.Display)).ToList(),
                cc.Text));

            add((M.PositiveInt pi) => new M.Integer(pi.Value));
            add((M.PositiveInt pi) => pi.ToString());
            add((M.UnsignedInt ui) => new M.Integer(ui.Value));
            add((M.UnsignedInt ui) => ui.ToString());
            add((M.DataType dt) => ConvertChoiceTypeToString(dt));

            add((M.Canonical c) => c.ToString());

            addParametersToCqlPrimitivesConverters(toTypes);
            return converter;

            // Add a basic Fhir primitive->Cql primitive conversion
            void add<I, O>(Func<I, O> tos)
            {
                converter.AddConversion(tos);
                toTypes.Add(typeof(O));
            }

            // Add a ParameterComponent->Cql primitive via the now registered basic conversion.
            void addParametersToCqlPrimitivesConverters(IEnumerable<Type> tos)
            {
                foreach (Type t in tos) converter.AddConversion(typeof(M.Parameters.ParameterComponent), t,
                    f => converter.Convert(((M.Parameters.ParameterComponent)f).Value, t)!);
            }

            // This is our implementation of FHIRHelpers.ToString() for the basic datatypes,
            // since the ELM->CQL generator does not always insert a ToString() where we would
            // need it (i.e. when it know that a choice type is a string, but we don't).
            string? ConvertChoiceTypeToString(M.DataType dt)
            {
                return dt switch
                {
                    M.FhirString fs => fs.Value,
                    M.PrimitiveType { JsonValue: string os } => os,
                    M.PrimitiveType pt => pt.JsonValue?.ToString(),
                    _ => throw new InvalidCastException($"Cannot cast a FHIR value of type {dt.TypeName} to a string")
                };
            }
        }

        private class DataTypeSubTypeConverter(TypeConverter converter) : ITypeConverterEntry
        {
            public bool Handles(Type from, Type to) => from == typeof(M.DataType);

            public object? Convert(object? instance, Type to)
            {
                var toIsDataType = to.IsAssignableTo(typeof(M.DataType));
                return (instance, toIsDataType) switch
                {
                    (M.DataType, true) => instance,
                    (M.DataType dt, false) => converter.Convert(instance, to),
                    _ => null
                };
            }
        }

        internal static TypeConverter ConvertDataTypeChoices(this TypeConverter converter)
        {
            converter.AddConverter(new DataTypeSubTypeConverter(converter));
            return converter;
        }

        private class EnumToStringTypeConverterEntry : ITypeConverterEntry
        {
            public bool Handles(Type from, Type to)
            {
                var shouldHandle = IsFhirEnum(from)
                    && to == typeof(string);
                return shouldHandle;
            }

            public object? Convert(object? instance, Type to) =>
                instance is Enum e ? e.GetLiteral() : null;
        }

        internal static bool IsFhirEnum(Type from) =>
            (from.IsNullable(out var nonNullableType) || true)
            &&
            nonNullableType.IsEnum
            && nonNullableType.GetCustomAttribute<FhirEnumerationAttribute>() is { };

        internal static TypeConverter ConvertEnumToStrings(this TypeConverter converter)
        {
            converter.AddConverter(new EnumToStringTypeConverterEntry());
            return converter;
        }

        internal static TypeConverter ConvertCqlPrimitivesToFhir(
            this TypeConverter converter,
            (int Hours, int Minutes)? defaultTimezoneOffset = null)
        {
            // A FHIR dateTime carrying a time component SHALL carry an offset, so a CQL value without one is
            // emitted with the default — rendered once here, since it is fixed for the converter's lifetime.
            var dateTimeOffsetWhenAbsent = defaultTimezoneOffset is { } offset
                ? new DefaultOffset(DateTimeIso8601.FormatKnownOffset(offset.Hours, offset.Minutes),
                    offset.Hours * 60 + offset.Minutes)
                : new DefaultOffset(Utc, 0);

            converter.AddConversion((CqlDate f) => new M.Date(f.ToString()));
            converter.AddConversion((CqlDateTime f) => CqlDateTimeToFhirDateTime(f, dateTimeOffsetWhenAbsent));
            converter.AddConversion((CqlDate f) => new M.FhirDateTime(f.ToString()));
            converter.AddConversion((CqlTime f) => CqlTimeToFhirTime(f));
            converter.AddConversion((CqlQuantity f) => f.value is not null ? new M.Quantity(f.value.Value, f.unit ?? "1", Hl7.Fhir.ElementModel.Types.Quantity.UCUM) : null);
            converter.AddConversion((CqlInterval<CqlQuantity>? interval) => interval is null
                ? null
                : QuantityIntervalToRange(interval));
            converter.AddConversion((CqlInterval<decimal?> interval) => interval is null
                ? null
                : NumericIntervalToRange(interval.low, interval.high, interval.lowClosed, interval.highClosed, CqlOperators.MinDecimalPrecisionValue, CqlOperators.MinDecimalValue, CqlOperators.MaxDecimalValue));
            converter.AddConversion((CqlInterval<int?> interval) => interval is null
                ? null
                : NumericIntervalToRange(interval.low, interval.high, interval.lowClosed, interval.highClosed, 1m, int.MinValue, int.MaxValue));
            converter.AddConversion((CqlInterval<long?> interval) => interval is null
                ? null
                : NumericIntervalToRange(interval.low, interval.high, interval.lowClosed, interval.highClosed, 1m, long.MinValue, long.MaxValue));
            // The CQL interval itself keeps an exclusive boundary (the Interval selector does not normalize it
            // away), because operators comparing at a coarser precision need the original one.
            converter.AddConversion((CqlInterval<CqlDateTime> interval) => interval is null
                ? null
                : IntervalToPeriod(interval, CqlDateTime.MinValue, PeriodBoundary, boundary => CqlDateTimeToFhirDateTime(boundary, dateTimeOffsetWhenAbsent)));
            converter.AddConversion((CqlInterval<CqlDate> interval) => interval is null
                ? null
                : IntervalToPeriod(interval, CqlDate.MinValue, PeriodBoundary, boundary => new M.FhirDateTime(boundary.ToString())));
            converter.AddConversion((CqlInterval<CqlTime> interval) => interval is null
                ? null
                : IntervalToPeriod(interval, CqlTime.MinValue, PeriodBoundary, CqlTimeToFhirDateTime));
            converter.AddConversion((CqlRatio f) => (f.denominator is not null && f.numerator is not null) ?
                new M.Ratio(converter.Convert<M.Quantity>(f.numerator)!, converter.Convert<M.Quantity>(f.denominator)!) : null);
            converter.AddConversion((CqlCode f) => new M.Coding(f.system, f.code, f.display) { Version = f.version });
            converter.AddConversion((CqlCode f) => new M.Code(f.code));
            // In FHIR R4 the CQL Long type maps to a FHIR string (see CqlTypeToFhirTypeMapper);
            // FHIR R5 hosts can convert to integer64 once that mapping is enabled.
            converter.AddConversion<long, M.FhirString>(l => new M.FhirString(l.ToString(CultureInfo.InvariantCulture)));
            converter.AddConversion((CqlConcept f) => new M.CodeableConcept
            {
                Coding = f.codes?.Select(c => new M.Coding(c.system, c.code, c.display) { Version = c.version }).ToList() ?? [],
                Text = f.display
            });

            return converter;
        }

        /// <summary>
        /// The extension conveying the actual precision of a time or dateTime value whose trailing time
        /// components were zero-padded to satisfy FHIR's lexical rules, used by the CQL IG's FHIR type
        /// mapping for partial-precision System.Time and System.DateTime values. Its value is a UCUM
        /// time-duration code: "h", "min", "s" or "ms". This converter only ever pads (and therefore
        /// emits) hour- and minute-precision values — second precision and finer is natively valid
        /// FHIR — but all four codes are honored when reading values produced by other emitters.
        /// </summary>
        internal const string TimePrecisionExtensionUrl = "http://hl7.org/fhir/StructureDefinition/time-precision";

        // FHIR time requires all of hh:mm:ss, and FHIR dateTime requires minutes and seconds once hours
        // are present, but CQL permits hour- and minute-precision values. Values at second precision or
        // finer round-trip through their ISO 8601 string unchanged; coarser values get their missing
        // components zero-padded, with the original precision recorded in the time-precision extension.
        // FHIR time forbids a timezone offset (R4: "A time zone SHALL NOT be present"), so any offset
        // on a CqlTime — which is vestigial and unreachable from CQL source because CQL's Time type has
        // no timezone concept — is unconditionally dropped.
        private static M.Time CqlTimeToFhirTime(CqlTime time)
        {
            var t = time.Value;
            if (t.Precision >= DateTimePrecision.Second)
            {
                // Build a TimeIso8601 without offset to prevent any vestigial offset from leaking into
                // the FHIR value.
                var noOffset = new TimeIso8601(t.Hour, t.Minute, t.Second, t.Millisecond, null, null);
                return new M.Time(noOffset.ToString());
            }

            var fhirTime = new M.Time(FormatPaddedTime(t.Hour, t.Minute, null, null, offsetWhenAbsent: NoOffset));
            AddTimePrecisionExtension(fhirTime, t.Precision);
            return fhirTime;
        }

        // The offset rendered in place of an absent one: none at all for a FHIR time, and UTC for a FHIR
        // dateTime whose converter was given no default timezone offset.
        private const string NoOffset = "";
        private const string Utc = "Z";

        // The converter's default timezone offset in the two forms emission needs: the text it renders as,
        // and the whole minutes it amounts to, which decide whether a value at the edge of the representable
        // instant range can carry it at all. Both components of a negative offset are negative, so the
        // minute total carries the sign.
        private readonly record struct DefaultOffset(string Rendered, int TotalMinutes);

        // FHIR R4 requires a timezone offset on every dateTime that carries a time component ("if hours
        // and minutes are specified, a time zone SHALL be populated"), while a CQL value may have none.
        // Per the CQL specification (§2 Author's Guide) an absent offset is the evaluation request's
        // timezone offset, which reaches this converter as defaultOffset (FhirCqlContext passes the
        // 'now' argument's offset, or the caller's FhirCqlContextOptions override). UTC applies when
        // neither was supplied, matching the UTC evaluation timestamp CqlOperators synthesizes then, and
        // for the handful of values that cannot carry the default at all (see ResolveOffsetWhenAbsent).
        // The remaining deviation from the specification is construction-side and outside this converter:
        // CqlOperators.DateTimeOperators leaves the offset of an offset-less value null rather than
        // defaulting it, so 'timezoneoffset from X' still returns null (tracked in #1507).
        private static M.FhirDateTime CqlDateTimeToFhirDateTime(CqlDateTime dateTime, DefaultOffset defaultOffset)
        {
            var dt = dateTime.Value;

            // A date-only value stays offset-free: FHIR forbids an offset without a time. The date is written from
            // the components, because the text of a CQL value that stops at the day can carry an offset.
            if (dt.Precision < DateTimePrecision.Hour)
                return new M.FhirDateTime(new DateIso8601(dt.Year, dt.Month, dt.Day).ToString());

            var offsetWhenAbsent = ResolveOffsetWhenAbsent(dt, defaultOffset);

            // Hour and minute precision need the seconds (and, at hour precision, the minutes) padded,
            // and the precision they lose recorded in the time-precision extension.
            if (dt.Precision is DateTimePrecision.Hour or DateTimePrecision.Minute)
            {
                var padded = FormattableString.Invariant($"{dt.Year:D4}-{dt.Month!.Value:D2}-{dt.Day!.Value:D2}T")
                    + FormatPaddedTime(dt.Hour!.Value, dt.Minute, dt.OffsetHour, dt.OffsetMinute, offsetWhenAbsent);
                var fhirDateTime = new M.FhirDateTime(padded);
                AddTimePrecisionExtension(fhirDateTime, dt.Precision);
                return fhirDateTime;
            }

            // Second precision and finer is already lexically valid FHIR apart from the offset, which
            // the ISO 8601 string may leave out.
            return new M.FhirDateTime(dateTime.ToString() + FormatOffsetOmittedFromIso8601(dt.OffsetHour, dt.OffsetMinute, offsetWhenAbsent));
        }

        // A value whose rendering under the default offset would leave the representable instant range
        // keeps UTC instead: a FHIR dateTime is read back as a DateTimeOffset, whose UTC instant SHALL lie
        // between DateTime.MinValue and DateTime.MaxValue, and 0001-01-01T00:30:00+02:00 and
        // 9999-12-31T23:30:00-05:00 do not — FhirDateTime.IsValidValue rejects both, as does this SDK's own
        // FHIR-to-CQL conversion. Only the two extreme dates can be pushed out, and only their hour and
        // minute components decide it: the default offset is a whole number of minutes, so a value's
        // seconds and milliseconds move its instant strictly inside the minute those two components already
        // select. Below 0001-01-01T00:00 a time of day short of the offset stays short of it whatever
        // sub-minute remainder it carries, and above 9999-12-31 the last representable tick is
        // 23:59:59.9999999, which lies inside minute 23:59, so any remainder within the minute reached is
        // still representable.
        private static string ResolveOffsetWhenAbsent(DateTimeIso8601 dt, DefaultOffset defaultOffset)
        {
            var timeOfDayMinutes = dt.Hour!.Value * 60 + (dt.Minute ?? 0);
            var representable = (dt.Year, dt.Month, dt.Day, defaultOffset.TotalMinutes) switch
            {
                (1, 1, 1, > 0)      => timeOfDayMinutes >= defaultOffset.TotalMinutes,
                (9999, 12, 31, < 0) => timeOfDayMinutes - defaultOffset.TotalMinutes < 24 * 60,
                _                   => true
            };
            return representable ? defaultOffset.Rendered : Utc;
        }

        private static string FormatPaddedTime(int hour, int? minute, int? offsetHour, int? offsetMinute, string offsetWhenAbsent) =>
            FormattableString.Invariant($"{hour:D2}:{minute ?? 0:D2}:00{FormatOffset(offsetHour, offsetMinute, offsetWhenAbsent)}");

        // DateTimeIso8601 and TimeIso8601 render an offset only when its hour component is present, so
        // the offset of a value carrying minutes alone — constructible because neither type validates
        // that pairing outside strict mode — is missing from their string and has to be appended, as
        // does the default standing in for an entirely absent offset.
        private static string FormatOffsetOmittedFromIso8601(int? offsetHour, int? offsetMinute, string offsetWhenAbsent) =>
            offsetHour is null ? FormatOffset(offsetHour, offsetMinute, offsetWhenAbsent) : "";

        // offsetWhenAbsent is the already-rendered offset standing in for a CQL value that has none: the
        // converter's default (UTC absent one) for a FHIR dateTime, which SHALL carry an offset once it
        // has hours and minutes, and nothing for a FHIR time, which SHALL NOT carry one.
        // An offset counts as absent only when both of its components are: a minutes-only offset is a
        // real offset against a zero hour component, and carries its own sign.
        // A zero offset is always rendered as 'Z', the form ISO 8601 uses for it as well.
        private static string FormatOffset(int? offsetHour, int? offsetMinute, string offsetWhenAbsent) =>
            (offsetHour, offsetMinute) switch
            {
                (null, null) => offsetWhenAbsent,
                var (oh, om) => DateTimeIso8601.FormatKnownOffset(oh ?? 0, om ?? 0)
            };

        private static void AddTimePrecisionExtension(M.PrimitiveType element, DateTimePrecision precision) =>
            element.Extension.Add(new M.Extension(TimePrecisionExtensionUrl,
                new M.Code(precision switch
                {
                    DateTimePrecision.Hour => "h",
                    DateTimePrecision.Minute => "min",
                    DateTimePrecision.Second => "s",
                    DateTimePrecision.Millisecond => "ms",
                    _ => throw new ArgumentOutOfRangeException(nameof(precision), precision,
                        "Only time-component precisions can be conveyed by the time-precision extension.")
                })));

        /// <summary>
        /// Reads the precision declared by a <see cref="TimePrecisionExtensionUrl"/> extension, or
        /// <see langword="null"/> when the extension is absent or carries a code that does not describe
        /// a time component (coarser precisions are natively representable and never need the extension).
        /// </summary>
        private static DateTimePrecision? GetDeclaredTimePrecision(M.PrimitiveType element)
        {
            // The first extension with the URL decides, as it does for GetExtensionValue. The loop reads the
            // list in place, because this runs on every conversion of the element.
            var extensions = element.Extension;
            for (var i = 0; i < extensions.Count; i++)
            {
                var extension = extensions[i];
                if (extension.Url != TimePrecisionExtensionUrl)
                    continue;

                return (extension.Value as M.Code)?.Value switch
                {
                    "h" => DateTimePrecision.Hour,
                    "min" => DateTimePrecision.Minute,
                    "s" => DateTimePrecision.Second,
                    "ms" => DateTimePrecision.Millisecond,
                    _ => null
                };
            }

            return null;
        }

        // The inverse of CqlTimeToFhirTime: a time-precision extension marks zero-padded components,
        // so drop them to restore the value's original partial precision.
        private static CqlTime? FhirTimeToCqlTime(M.Time f, bool hold)
        {
            if (!f.TryToSystemTime(out var time))
                return null;

            return HeldValue<ParsedValue<FhirSystemTime>, CqlTime>.GetOrConvert(
                hold,
                f,
                new ParsedValue<FhirSystemTime>(time!, GetDeclaredTimePrecision(f)),
                static source =>
                {
                    var time = source.Value;
                    var hours = time.Hours!.Value;
                    return source.DeclaredPrecision switch
                    {
                        DateTimePrecision.Hour => new CqlTime(hours, null, null, null, null, null),
                        DateTimePrecision.Minute => new CqlTime(hours, time.Minutes, null, null, null, null),
                        DateTimePrecision.Second => new CqlTime(hours, time.Minutes, time.Seconds, null, null, null),
                        _ => new CqlTime(hours, time.Minutes, time.Seconds, time.Millis, null, null)
                    };
                });
        }

        // The conversion registered for FhirDateTime: the precision a time-precision extension declares,
        // when there is one, is part of the resulting value, so it is read per value.
        private static CqlDateTime? FhirDateTimeToCqlDateTime(M.FhirDateTime f, bool hold) =>
            f.Value is null ? null : FhirDateTimeToCqlDateTime(f, GetDeclaredTimePrecision(f), hold);

        // The inverse of CqlDateTimeToFhirDateTime; declaredPrecision comes from the time-precision
        // extension and truncates the zero-padded components it marks.
        private static CqlDateTime? FhirDateTimeToCqlDateTime(M.FhirDateTime f, DateTimePrecision? declaredPrecision, bool hold)
        {
            if (!f.TryToSystemDateTime(out var dt))
                return null;

            return HeldValue<ParsedValue<FhirSystemDateTime>, CqlDateTime>.GetOrConvert(
                hold,
                f,
                new ParsedValue<FhirSystemDateTime>(dt!, declaredPrecision),
                static source =>
                {
                    var dt = source.Value;
                    var offsetHours = dt.HasOffset ? dt.Offset!.Value.Hours : (int?)null;
                    var offsetMinutes = dt.HasOffset ? dt.Offset!.Value.Minutes : (int?)null;
                    return source.DeclaredPrecision switch
                    {
                        DateTimePrecision.Hour => new CqlDateTime(dt.Years!.Value, dt.Months, dt.Days, dt.Hours, null, null, null, offsetHours, offsetMinutes),
                        DateTimePrecision.Minute => new CqlDateTime(dt.Years!.Value, dt.Months, dt.Days, dt.Hours, dt.Minutes, null, null, offsetHours, offsetMinutes),
                        DateTimePrecision.Second => new CqlDateTime(dt.Years!.Value, dt.Months, dt.Days, dt.Hours, dt.Minutes, dt.Seconds, null, offsetHours, offsetMinutes),
                        _ => new CqlDateTime(dt.Years!.Value, dt.Months, dt.Days, dt.Hours, dt.Minutes, dt.Seconds, dt.Millis, offsetHours, offsetMinutes)
                    };
                });
        }

        private static CqlDate? FhirDateToCqlDate(M.Date f, bool hold) =>
            f.TryToSystemDate(out var date)
                ? HeldValue<ParsedValue<FhirSystemDate>, CqlDate>.GetOrConvert(
                    hold,
                    f,
                    new ParsedValue<FhirSystemDate>(date!, DeclaredPrecision: null),
                    static source => new CqlDate(source.Value.Years!.Value, source.Value.Months, source.Value.Days))
                : null;

        private static CqlDateTime? FhirDateToCqlDateTime(M.Date f, bool hold) =>
            f.TryToSystemDate(out var date)
                ? HeldValue<ParsedValue<FhirSystemDate>, CqlDateTime>.GetOrConvert(
                    hold,
                    f,
                    new ParsedValue<FhirSystemDate>(date!, DeclaredPrecision: null),
                    static source => new CqlDateTime(source.Value.Years!.Value, source.Value.Months, source.Value.Days, 0, 0, 0, 0, 0, 0))
                : null;

        private static CqlDateTime? InstantToCqlDateTime(M.Instant p, bool hold) =>
            p.Value is { } dto
                ? HeldValue<ExactInstant, CqlDateTime>.GetOrConvert(
                    hold,
                    p,
                    new ExactInstant(dto),
                    static source =>
                    {
                        var dto = source.Value;
                        return new CqlDateTime(dto.Year, dto.Month, dto.Day, dto.Hour, dto.Minute, dto.Second, dto.Millisecond, dto.Offset.Hours, dto.Offset.Minutes);
                    })
                : null;

        /// <summary>
        /// The value the Firely SDK parsed from a FHIR date, dateTime or time element, together with the
        /// precision its <see cref="TimePrecisionExtensionUrl"/> extension declares: all that a conversion
        /// of that element to a CQL value reads.
        /// </summary>
        /// <remarks>
        /// Two instances are equal only when they hold the same parsed object. The Firely SDK keeps that
        /// object on the element and replaces it whenever the value of the element is set, so an element
        /// that was changed never equals what was read from it before.
        /// </remarks>
        internal readonly record struct ParsedValue<T>(T Value, DateTimePrecision? DeclaredPrecision)
            where T : class
        {
            public bool Equals(ParsedValue<T> other) =>
                ReferenceEquals(Value, other.Value) && DeclaredPrecision == other.DeclaredPrecision;

            public override int GetHashCode() =>
                HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Value), DeclaredPrecision);
        }

        /// <summary>
        /// The value of a FHIR instant element. Two instances are equal only when they have both the same
        /// point in time and the same offset, because the converted CQL value carries the offset.
        /// </summary>
        internal readonly record struct ExactInstant(DateTimeOffset Value)
        {
            public bool Equals(ExactInstant other) => Value.EqualsExact(other.Value);

            public override int GetHashCode() => HashCode.Combine(Value.UtcTicks, Value.Offset);
        }

        /// <summary>
        /// An annotation on a FHIR element that holds the CQL value converted from it, together with the
        /// source that value was converted from.
        /// </summary>
        /// <remarks>
        /// An instance is immutable. The held value is returned only for a source equal to the one it was
        /// converted from, so an element whose value changed is converted again.
        /// </remarks>
        internal sealed class HeldValue<TSource, TValue>(TSource source, TValue value)
            where TSource : struct, IEquatable<TSource>
            where TValue : class
        {
            private readonly TSource _source = source;

            /// <summary>
            /// The CQL value converted from the source.
            /// </summary>
            internal TValue Value { get; } = value;

            /// <summary>
            /// Returns the value <paramref name="element"/> holds for <paramref name="source"/>. When it holds
            /// none, converts <paramref name="source"/> and leaves the result on the element.
            /// </summary>
            /// <param name="hold">When <see langword="false"/>, converts <paramref name="source"/> and neither
            /// reads nor changes what <paramref name="element"/> holds.</param>
            /// <param name="element">The FHIR element that <paramref name="source"/> was read from.</param>
            /// <param name="source">Everything <paramref name="convert"/> reads.</param>
            /// <param name="convert">The conversion. Its result must depend on <paramref name="source"/> only.</param>
            public static TValue GetOrConvert(bool hold, M.Base element, TSource source, Func<TSource, TValue> convert)
            {
                if (!hold)
                    return convert(source);

                var held = Find(element.Annotations(typeof(HeldValue<TSource, TValue>)), source, out var heldCount);
                if (held is null)
                    held = new HeldValue<TSource, TValue>(source, convert(source));
                else if (heldCount == 1)
                    return held.Value;

                // An element keeps one held value. More are present after its value changed, and after
                // several threads converted it at the same time: each of those adds one, all for the same
                // source and with equal values.
                if (heldCount > 0)
                    element.RemoveAnnotations(typeof(HeldValue<TSource, TValue>));

                element.AddAnnotation(held);
                return held.Value;
            }

            /// <summary>
            /// Returns the first of <paramref name="annotations"/> that holds a value for
            /// <paramref name="source"/>, or <see langword="null"/> when there is none.
            /// </summary>
            /// <param name="annotations">The annotations of this type on an element.</param>
            /// <param name="source">The source the held value must have been converted from.</param>
            /// <param name="heldCount">The number of held values among <paramref name="annotations"/>, for any source.</param>
            internal static HeldValue<TSource, TValue>? Find(IEnumerable<object> annotations, TSource source, out int heldCount)
            {
                HeldValue<TSource, TValue>? found = null;
                heldCount = 0;

                // The Firely SDK hands out a list. Reading it by index allocates nothing.
                if (annotations is IReadOnlyList<object> list)
                {
                    for (var i = 0; i < list.Count; i++)
                        examine(list[i], ref heldCount);
                }
                else
                {
                    foreach (var annotation in annotations)
                        examine(annotation, ref heldCount);
                }

                return found;

                void examine(object annotation, ref int count)
                {
                    if (annotation is not HeldValue<TSource, TValue> held)
                        return;

                    count++;
                    if (found is null && held._source.Equals(source))
                        found = held;
                }
            }
        }

        // CQL Time values have no date component; anchor them on the minimum FHIR date
        // (0001-01-01) so they can be represented within a Period.
        // Unlike a FHIR time, the resulting dateTime must carry an offset, and an offset-less time
        // takes UTC — never the converter's default timezone offset. The anchor date leaves no room
        // below it, so any positive default would put every time of day earlier than that offset
        // before DateTime.MinValue in UTC terms (0001-01-01T00:30:00+02:00 is not a value FHIR or
        // .NET can read back), while UTC keeps the whole 00:00-23:59 range representable. It is also
        // what the specification asks for: the evaluation request's offset is the default for a
        // DateTime whose offset is absent, and a Time has no offset to default — CQL's Time type has
        // no timezone concept at all, and this anchor date is synthetic.
        // The value is composed from the time's ISO 8601 string rather than built from a
        // DateTimeOffset, so that the string keeps the time's original precision.
        // Hour- and minute-precision times are zero-padded and marked with the time-precision
        // extension, like in CqlTimeToFhirTime. Any vestigial explicit offset on the CqlTime is
        // dropped — CQL's Time type has no timezone concept, and passing a non-UTC offset through
        // can produce an instant before year 1 (e.g. 0001-01-01T00:30:00+02:00) which
        // FhirDateTime.IsValidValue rejects; the anchor always carries Z.
        private static M.FhirDateTime CqlTimeToFhirDateTime(CqlTime time)
        {
            var t = time.Value;
            // The offset-free rebuild is what strips a vestigial offset from the second-or-finer
            // string; the padded path composes its own text and must not pay for it.
            var timePart = t.Precision >= DateTimePrecision.Second
                ? new TimeIso8601(t.Hour, t.Minute, t.Second, t.Millisecond, null, null).ToString() + Utc
                : FormatPaddedTime(t.Hour, t.Minute, null, null, Utc);
            var fhirDateTime = new M.FhirDateTime("0001-01-01T" + timePart);
            if (t.Precision < DateTimePrecision.Second)
                AddTimePrecisionExtension(fhirDateTime, t.Precision);
            return fhirDateTime;
        }

        /// <summary>
        /// Converts a <see cref="CqlCode"/> to the most appropriate FHIR type: a bare <see cref="M.Code"/>
        /// when only the code element is populated, otherwise a <see cref="M.Coding"/>.
        /// </summary>
        /// <param name="converter">the type converter</param>
        /// <param name="code">the CQL code to convert, or <see langword="null"/></param>
        /// <returns>a <see cref="M.Code"/> or <see cref="M.Coding"/>, or <see langword="null"/> when <paramref name="code"/> is
        /// <see langword="null"/> or has no elements populated at all</returns>
        public static M.DataType? ConvertCqlCodeToFhir(this TypeConverter converter, CqlCode? code) =>
            code switch
            {
                null => null,
                { system: null, version: null, display: null, code: null or "" } => null,
                { system: null, version: null, display: null } => converter.Convert<M.Code>(code),
                _ => converter.Convert<M.Coding>(code)
            };

        /// <summary>
        /// Converts a FHIR <see cref="M.Period"/> to a CQL interval, using the CQL type name
        /// (typically the cqf-cqlType extension value from a Library parameter, e.g. "Interval&lt;System.Date&gt;" or
        /// "Interval&lt;System.DateTime&gt;")
        /// to disambiguate the otherwise ambiguous Period mapping.
        /// </summary>
        /// <param name="converter">the type converter</param>
        /// <param name="period">the period to convert, or <see langword="null"/></param>
        /// <param name="cqlPointTypeName">the CQL type name; "Interval&lt;Date&gt;" and "Interval&lt;Time&gt;" (and
        /// the bare point type names for callers that already strip the wrapper) yield an Interval&lt;Date&gt; and an
        /// Interval&lt;Time&gt;, anything else an Interval&lt;DateTime&gt;. The point type name can carry the
        /// "System." qualifier.</param>
        /// <returns>a <see cref="CqlInterval{T}"/> of <see cref="CqlDate"/>, <see cref="CqlTime"/> or
        /// <see cref="CqlDateTime"/>, or <see langword="null"/> when <paramref name="period"/> is <see langword="null"/></returns>
        /// <remarks>
        /// A boundary that is present is closed. An absent <c>start</c> is unknown, an open null boundary. An absent
        /// <c>end</c> means that the period continues indefinitely, a closed null boundary; an <c>end</c> without a
        /// value that has a data-absent-reason of <c>unknown</c> is an open null boundary. An Interval&lt;Time&gt;
        /// takes the time of day of each boundary as written, and ignores its date and timezone offset.
        /// </remarks>
        /// <exception cref="InvalidCastException">An Interval&lt;Time&gt; is asked for, and a boundary has a date without
        /// a time of day.</exception>
        public static object? ConvertPeriodToCqlInterval(this TypeConverter converter, M.Period? period, string? cqlPointTypeName) =>
            GetCqlIntervalPointTypeName(cqlPointTypeName) switch
            {
                nameof(CqlPrimitiveType.Date) => converter.Convert<CqlInterval<CqlDate>>(period),
                nameof(CqlPrimitiveType.Time) => converter.Convert<CqlInterval<CqlTime>>(period),
                _ => converter.Convert<CqlInterval<CqlDateTime>>(period)
            };

        /// <summary>
        /// Converts a FHIR <see cref="M.Range"/> to a CQL interval, using the CQL type name
        /// (typically the cqf-cqlType extension value from a Library parameter, e.g. "Interval&lt;System.Integer&gt;" or
        /// "Interval&lt;System.Long&gt;")
        /// to disambiguate the otherwise ambiguous Range mapping.
        /// </summary>
        /// <param name="converter">the type converter</param>
        /// <param name="range">the range to convert, or <see langword="null"/></param>
        /// <param name="cqlPointTypeName">the CQL type name; "Interval&lt;Integer&gt;", "Interval&lt;Decimal&gt;" and
        /// "Interval&lt;Long&gt;" (and the corresponding bare point type names for callers that already strip the wrapper)
        /// yield an Interval&lt;Integer&gt;, Interval&lt;Decimal&gt; and Interval&lt;Long&gt; of the Range's unit-less Quantity
        /// values, anything else - including an absent hint - the widest reading, an Interval&lt;Quantity&gt;. The point
        /// type name can carry the "System." qualifier.</param>
        /// <returns>a <see cref="CqlInterval{T}"/> of <see cref="int"/>, <see cref="decimal"/>, <see cref="long"/> or
        /// <see cref="CqlQuantity"/>, or <see langword="null"/> when <paramref name="range"/> is <see langword="null"/></returns>
        /// <remarks>
        /// A bound that is present is a closed boundary. A bound that is absent or has no value is unknown, an open
        /// null boundary. In an Interval&lt;Quantity&gt;, a low bound at the minimum Decimal or a high bound at the maximum
        /// is a closed null boundary, which is the same point whatever the unit.
        /// </remarks>
        public static object? ConvertRangeToCqlInterval(this TypeConverter converter, M.Range? range, string? cqlPointTypeName) =>
            GetCqlIntervalPointTypeName(cqlPointTypeName) switch
            {
                nameof(CqlPrimitiveType.Integer) => converter.Convert<CqlInterval<int?>>(range),
                nameof(CqlPrimitiveType.Decimal) => converter.Convert<CqlInterval<decimal?>>(range),
                nameof(CqlPrimitiveType.Long) => converter.Convert<CqlInterval<long?>>(range),
                _ => converter.Convert<CqlInterval<CqlQuantity>>(range)
            };

        private static string? GetCqlIntervalPointTypeName(string? cqlPointTypeName)
        {
            if (cqlPointTypeName is null)
                return null;

            var trimmed = cqlPointTypeName.Trim();
            const string intervalPrefix = "Interval<";
            const string systemPrefix = "System.";

            var pointTypeName = trimmed.StartsWith(intervalPrefix, StringComparison.Ordinal)
                && trimmed.EndsWith('>')
                ? trimmed[intervalPrefix.Length..^1].Trim()
                : trimmed;

            return pointTypeName.StartsWith(systemPrefix, StringComparison.Ordinal)
                ? pointTypeName[systemPrefix.Length..]
                : pointTypeName;
        }

        // The boundaries of a CQL interval in a FHIR Range or Period, by Using CQL with FHIR (continuous build),
        // Conformance Requirement 4.3, "Interval Boundaries". A boundary that is present is closed, so an open one
        // with a value is written as the closed boundary next to it. An absent boundary is an open null, except
        // that an absent Period.end is a closed null. The two nulls those leave over are written out: a closed null
        // as the minimum or maximum of the point type, and an open null Period.end as an end without a value that
        // has a data-absent-reason of unknown.

        /// <summary>
        /// The extension saying why an element has no value.
        /// </summary>
        internal const string DataAbsentReasonExtensionUrl = "http://hl7.org/fhir/StructureDefinition/data-absent-reason";

        private static M.Period IntervalToPeriod<T>(
            CqlInterval<T> interval,
            T minimum,
            Func<T, bool?, bool, T> periodBoundary,
            Func<T, M.FhirDateTime> toFhirDateTime)
            where T : class
        {
            var period = new M.Period();
            if (interval.low is { } low)
                period.StartElement = toFhirDateTime(periodBoundary(low, interval.lowClosed, true));
            else if (interval.lowClosed ?? false)
                period.StartElement = toFhirDateTime(minimum);

            if (interval.high is { } high)
                period.EndElement = toFhirDateTime(periodBoundary(high, interval.highClosed, false));
            else if (!(interval.highClosed ?? false))
                period.EndElement = new M.FhirDateTime { Extension = [new M.Extension(DataAbsentReasonExtensionUrl, new M.Code("unknown"))] };

            return period;
        }

        private static CqlInterval<T> PeriodToInterval<T>(M.Period period, Func<M.FhirDateTime?, T?> toPoint)
            where T : class
        {
            // An end without a value is an absent one, unless it says that the end is unknown.
            var endIsUnknown = period.EndElement is { JsonValue: null } end
                && end.Extension.Any(e => e is { Url: DataAbsentReasonExtensionUrl, Value: M.Code { Value: "unknown" } });
            return new CqlInterval<T>(
                toPoint(period.StartElement),
                toPoint(period.EndElement),
                lowClosed: period.StartElement is { JsonValue: not null },
                highClosed: !endIsUnknown);
        }

        private static CqlInterval<T> RangeToInterval<T>(M.Range range, Func<M.Quantity, T?> toPoint)
        {
            var low = range.Low is { Value: not null } lowBound ? toPoint(lowBound) : default;
            var high = range.High is { Value: not null } highBound ? toPoint(highBound) : default;
            return new CqlInterval<T>(low, high, lowClosed: low is not null, highClosed: high is not null);
        }

        // QuantityIntervalToRange gives the minimum or maximum the unit of the other boundary, and a comparison with a
        // quantity of a smaller unit cannot convert a value that large. The closed null it stands for is the same point
        // in every unit.
        private static CqlInterval<CqlQuantity> QuantityRangeToInterval(M.Range range, Func<M.Quantity, CqlQuantity?> toPoint)
        {
            var interval = RangeToInterval(range, toPoint);
            var low = interval.low?.value is CqlOperators.MinDecimalValue ? null : interval.low;
            var high = interval.high?.value is CqlOperators.MaxDecimalValue ? null : interval.high;
            return new CqlInterval<CqlQuantity>(low, high, interval.lowClosed, interval.highClosed);
        }

        // The inverse of CqlTimeToFhirDateTime. A CQL Time has no timezone, so the offset is left out rather than
        // applied.
        private static CqlTime? TimeOfDay(CqlDateTime? dateTime) => dateTime?.Value switch
        {
            null => null,
            { Hour: { } hour } value => new CqlTime(hour, value.Minute, value.Second, value.Millisecond, null, null),
            _ => throw new InvalidCastException($"Cannot cast the Period boundary {dateTime} to a Time, because it has no time of day.")
        };

        /// <summary>
        /// The extension conveying the number of digits after the decimal point of a Quantity's value, used by
        /// the CQL IG's FHIR type mapping to make the precision of a value explicit.
        /// </summary>
        internal const string QuantityPrecisionExtensionUrl = "http://hl7.org/fhir/StructureDefinition/quantity-precision";

        /// <summary>
        /// The inclusive equivalent of a CQL interval boundary, for conversion to a FHIR Period: a closed
        /// boundary unchanged, an exclusive one stepped inward by one unit of its own precision - the same
        /// value the CQL Start and End operators report for that boundary.
        /// </summary>
        /// <remarks>
        /// That step is not always representable. The specification has it produce null at the ends of the
        /// type range ("If the result of the operation cannot be represented (i.e. would result in an
        /// overflow), the result is null", Appendix B - CQL Reference, sections "Successor" and
        /// "Predecessor" of CQL 1.5.3 Errata 2), and <see cref="CqlDate"/>/<see cref="CqlDateTime"/> return
        /// null there. When the step is not representable the boundary is emitted unstepped: it is off by a
        /// single unit of its own precision, but it stays a valid FHIR value, whereas omitting the boundary
        /// would turn a boundary with a value into an unknown or unbounded one. Such an interval is degenerate to begin
        /// with - its own Start or End operator is null for the same reason - so no faithful Period exists.
        /// </remarks>
        private static CqlDateTime PeriodBoundary(CqlDateTime boundary, bool? closed, bool isLow)
        {
            if (closed ?? false)
                return boundary;

            CqlDateTime? stepped = isLow ? boundary.Successor() : boundary.Predecessor();
            if (stepped is null)
                return boundary;

            // Stepping goes through DateTimeOffset arithmetic, which gives an offset-less value an explicit
            // UTC offset. An offset-less boundary stays offset-less once stepped, so that it takes the
            // default timezone offset, as the closed boundary of the same interval does.
            var v = stepped.Value;
            return boundary.Value is { OffsetHour: null, OffsetMinute: null }
                ? new CqlDateTime(v.Year, v.Month, v.Day, v.Hour, v.Minute, v.Second, v.Millisecond, null, null)
                : stepped;
        }

        /// <inheritdoc cref="PeriodBoundary(CqlDateTime, bool?, bool)"/>
        private static CqlDate PeriodBoundary(CqlDate boundary, bool? closed, bool isLow)
        {
            if (closed ?? false)
                return boundary;

            CqlDate? stepped = isLow ? boundary.Successor() : boundary.Predecessor();
            return stepped ?? boundary;
        }

        /// <inheritdoc cref="PeriodBoundary(CqlDateTime, bool?, bool)"/>
        private static CqlTime PeriodBoundary(CqlTime boundary, bool? closed, bool isLow)
        {
            if (closed ?? false)
                return boundary;

            CqlTime? stepped = isLow ? boundary.Successor() : boundary.Predecessor();
            return stepped ?? boundary;
        }

        /// <summary>
        /// Converts an interval of Integer, Decimal or Long to a FHIR Range of unit-less Quantities (FHIR-56226).
        /// FHIR Range bounds are always inclusive, so an open endpoint is emitted as its closed equivalent, i.e.
        /// the successor of an open low bound and the predecessor of an open high bound, stepping by <paramref name="step"/> -
        /// the same minimum precision value the engine's ToClosed() applies for the interval's point type. A closed
        /// null endpoint is emitted as <paramref name="minimum"/> or <paramref name="maximum"/>, and an open null
        /// endpoint is left out.
        /// </summary>
        /// <remarks>
        /// The step is applied in <c>decimal</c> arithmetic. This intentionally diverges from the engine's
        /// <c>Successor</c>/<c>Predecessor</c> for Integer and Long, which give <see langword="null"/> at
        /// <c>int.MaxValue</c>/<c>long.MaxValue</c>. FHIR <c>Quantity</c> values are <c>decimal</c>-based, so
        /// <c>int.MaxValue + 1</c> is representable as 2147483648, whereas a bound left out would be unknown.
        /// These boundary values are practically unreachable in real CQL expressions.
        /// </remarks>
        private static M.Range NumericIntervalToRange(decimal? low, decimal? high, bool? lowClosed, bool? highClosed, decimal step, decimal minimum, decimal maximum)
        {
            var range = new M.Range();
            if (RangeBound(low, lowClosed, step, minimum) is { } l)
                range.Low = UnitlessQuantity(l);

            if (RangeBound(high, highClosed, -step, maximum) is { } h)
                range.High = UnitlessQuantity(h);

            return range;
        }

        /// <summary>
        /// Converts an interval of Quantity to a FHIR Range, by the rules of <see cref="NumericIntervalToRange"/> for
        /// Decimal. An endpoint keeps its own unit; the minimum or maximum that a closed null endpoint is emitted as
        /// takes the unit of the other endpoint, and <c>1</c> when there is none.
        /// </summary>
        private static M.Range QuantityIntervalToRange(CqlInterval<CqlQuantity> interval)
        {
            const decimal step = CqlOperators.MinDecimalPrecisionValue;
            var limitUnit = (interval.low?.value is not null ? interval.low : interval.high)?.unit ?? "1";
            var range = new M.Range();
            if (RangeBound(interval.low?.value, interval.lowClosed, step, CqlOperators.MinDecimalValue) is { } low)
                range.Low = new M.Quantity(low, interval.low?.value is null ? limitUnit : interval.low.unit ?? "1");

            if (RangeBound(interval.high?.value, interval.highClosed, -step, CqlOperators.MaxDecimalValue) is { } high)
                range.High = new M.Quantity(high, interval.high?.value is null ? limitUnit : interval.high.unit ?? "1");

            return range;
        }

        /// <summary>
        /// The value of the inclusive Range bound for an interval endpoint, or <see langword="null"/> when the Range
        /// leaves it out.
        /// </summary>
        private static decimal? RangeBound(decimal? endpoint, bool? closed, decimal inwardStep, decimal limit) =>
            (endpoint, closed ?? false) switch
            {
                ({ } value, true)  => value,
                ({ } value, false) => value + inwardStep,
                (null, true)       => limit,
                (null, false)      => null
            };

        /// <summary>
        /// Creates the unit-less (UCUM <c>1</c>) Quantity used for the bounds of a Range converted from an interval
        /// of Integer, Decimal or Long. The <see cref="QuantityPrecisionExtensionUrl"/> extension is always added, so
        /// that the number of digits after the decimal point does not depend on a serializer preserving trailing zeros.
        /// </summary>
        private static M.Quantity UnitlessQuantity(decimal value)
        {
            var quantity = new M.Quantity(value, "1");
            // The extension's value is the bound's number of digits after the decimal point, which is exactly
            // Decimal.Scale (so 1.50m yields 2, and the trailing zero survives even if the serializer drops it).
            quantity.Extension.Add(new M.Extension(QuantityPrecisionExtensionUrl, new M.Integer(value.Scale)));
            return quantity;
        }

        internal static TypeConverter ConvertSystemTypes(this TypeConverter converter)
        {
            // The model info declares FHIR.base64Binary.value as System.String: the base64 text of the content,
            // whereas Base64Binary.Value holds the decoded bytes.
            converter.AddConversion<byte[], string>(binary => System.Convert.ToBase64String(binary));
            converter.AddConversion<DateTimeOffset?, CqlDateTime?>(dto => dto == null ? null : new CqlDateTime(dto.Value, Iso8601.DateTimePrecision.Millisecond));
            converter.AddConversion<DateTimeOffset, CqlDateTime>(dto => new CqlDateTime(dto, Iso8601.DateTimePrecision.Millisecond));
            
            // TODO: this is a performance problem
            // The CQL To* conversions of a string, which give null for a string outside the format the matching To*
            // operator accepts. Each calls the operator's own implementation, so a string converts alike whether a host
            // converts it or a CQL expression does. Only a .NET string reaches them: a FHIR primitive converts through
            // its own conversion in ConvertFhirToCqlPrimitives, from the value it holds rather than from its text.
            converter.AddConversion<string, bool?>(s => CqlOperators.ConvertStringToBooleanImpl(s));
            converter.AddConversion<string, int?>(s => CqlOperators.ConvertStringToIntegerImpl(s));
            converter.AddConversion<string, long?>(s => CqlOperators.ConvertStringToLongImpl(s));
            converter.AddConversion<string, decimal?>(s => CqlOperators.ConvertStringToDecimalImpl(s));
            converter.AddConversion<string, CqlQuantity?>(s => CqlOperators.ConvertStringToQuantityImpl(s));
            converter.AddConversion<string, CqlRatio?>(s => CqlOperators.ConvertStringToRatioImpl(s));
            converter.AddConversion<string, CqlDate?>(s => CqlOperators.ConvertStringToDateImpl(s));
            converter.AddConversion<string, CqlDateTime?>(s => CqlOperators.ConvertStringToDateTimeImpl(s));
            converter.AddConversion<string, CqlTime?>(s => CqlOperators.ConvertStringToTimeImpl(s));
            
            converter.AddConversion<string, M.FhirUri>(str => new M.FhirUri(str));
            converter.AddConversion<string, M.FhirString>(str => new M.FhirString(str));
            converter.AddConversion<M.FhirUri, string?>(uri => uri.Value);
            converter.AddConversion<M.FhirUri, M.FhirString?>(uri => new M.FhirString(uri.Value));

            return converter;
        }

        internal static TypeConverter ConvertCodeTypes(this TypeConverter converter, ModelInspector model)
        {
            var enumTypes = model.EnumMappings
                .Select(map => map.NativeType)
                .Concat(model.ClassMappings
                    .SelectMany(map => map.NativeType
                        .GetNestedTypes()
                        .Where(t => t.GetCustomAttribute<FhirEnumerationAttribute>() != null)))
                .Distinct()
                .ToArray();

            foreach (var enumType in enumTypes)
            {
                addEnumConversion(enumType);
            }

            void addEnumConversion(Type enumType)
            {
                var codeOfEnumType = typeof(M.Code<>).MakeGenericType(enumType);
                var nullableEnumType = typeof(Nullable<>).MakeGenericType(enumType);

                converter.AddConversion(codeOfEnumType, typeof(CqlCode), code =>
                {
                    var systemAndCode = ((ICoded)code).ToCodings().Single();
                    return new CqlCode(systemAndCode.Code, systemAndCode.System);
                });
                converter.AddConversion(codeOfEnumType, nullableEnumType,
                    CodeEnumValueDefinition.MakeGenericMethod(enumType).CreateDelegate<Func<object, object>>());
                converter.AddConversion(codeOfEnumType, typeof(string), code =>
                {
                    var systemAndCode = ((ICoded)code).ToCodings().Single();
                    return systemAndCode.Code!;
                });

                converter.AddConversion(nullableEnumType, codeOfEnumType, enumValue => Activator.CreateInstance(codeOfEnumType, enumValue)!);
                converter.AddConversion(nullableEnumType, typeof(string), (@enum) => Enum.GetName(nullableEnumType, @enum) ?? throw new InvalidOperationException($"Did not find enum member {@enum} on type {nullableEnumType}."));

                converter.AddConversion(enumType, codeOfEnumType, enumValue => Activator.CreateInstance(codeOfEnumType, enumValue)!);
            }
            return converter;
        }

        private static readonly MethodInfo CodeEnumValueDefinition =
            ReflectionUtility.GenericMethodDefinitionOf(() => CodeEnumValue<M.AdministrativeGender>(default!));

        /// <summary>
        /// Reads the enum value of a <see cref="M.Code{T}"/>, boxed as <typeparamref name="TEnum"/>, or <see langword="null"/>
        /// when the code has no value.
        /// </summary>
        private static object CodeEnumValue<TEnum>(object code) where TEnum : struct, Enum =>
            ((M.Code<TEnum>)code).Value!;

        /// <summary>
        /// Adds conversions for types which the ELM model defines a type relationship that does not exist in the POCOs
        /// </summary>
        internal static TypeConverter ConvertSubtypeRelationships(this TypeConverter converter)
        {
            converter.AddConversion<M.Id, M.FhirString>(id => new M.FhirString(id.Value));
            converter.AddConversion<M.Code, M.FhirString>(code => new M.FhirString(code.Value));
            // The model info declares canonical as a subtype of uri; the .NET model does not.
            converter.AddConversion<M.Canonical, M.FhirUri>(canonical => new M.FhirUri(canonical.Value));
            return converter;
        }
    }
}