#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Iso8601;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Operators
{
    internal partial class CqlOperators
    {
        #region Children

        public IEnumerable<object> Children(object o) => throw new NotSupportedException();

        #endregion

        // See: https://cql.hl7.org/09-b-cqlreference.html#convert
        #region Convert

        public static string? ConversionFunctionName(Type from, Type to)
        {
            if (TypeToConvertToken.TryGetValue(from, out var fromToken))
            {
                if (TypeToConvertToken.TryGetValue(to, out var toToken))
                {
                    var methodName = $"Convert{fromToken}To{toToken}";
                    return methodName;
                }
                else return null;
            }
            else return null;

        }
        protected static readonly IDictionary<Type, string> TypeToConvertToken = new Dictionary<Type, string>
        {
            { typeof(bool?), "Boolean" },
            { typeof(bool), "Boolean" },
            { typeof(int?), "Integer" },
            { typeof(int), "Integer" },
            { typeof(long), "Long" },
            { typeof(long?), "Long" },
            { typeof(decimal), "Decimal" },
            { typeof(decimal?), "Decimal" },
            { typeof(string), "String" },
            { typeof(CqlQuantity), "Quantity" },
            { typeof(CqlRatio), "Ratio" },
            { typeof(CqlDate), "Date" },
            { typeof(CqlDateTime), "DateTime" },
            { typeof(CqlTime), "Time" },
            { typeof(CqlCode), "Code" },
            { typeof(CqlConcept), "Concept" },
            { typeof(IEnumerable<CqlCode>), "ListOfCodes" },
        };

        public int? ConvertBooleanToInteger(bool? b) => b == null ? null : (b.Value ? 1 : 0);
        public long? ConvertBooleanToLong(bool? b) => b == null ? null : (b.Value ? 1 : 0);
        public decimal? ConvertBooleanToDecimal(bool? b) => b == null ? null : (b.Value ? 1m : 0m);
        public string? ConvertBooleanToString(bool? b) => b?.ToString()?.ToLower(CultureInfo.InvariantCulture);


        // CQL 1.5.3, Appendix B - CQL Reference, Type Operators, ToBoolean: "If the input is an Integer or Long, the
        // result is true if the integer is 1, false if the integer is 0. If the input is a Decimal, the result is true if
        // the decimal is 1.0, false if the decimal is 0.0." Any other number "cannot be interpreted as a valid Boolean
        // value", so the result is null.
        public bool? ConvertIntegerToBoolean(int? i) => i switch { 1 => true, 0 => false, _ => null };
        public long? ConvertIntegerToLong(int? i) => i;
        public decimal? ConvertIntegerToDecimal(int? i) => i;
        public CqlQuantity? ConvertIntegerToQuantity(int? i) => i == null ? null : new CqlQuantity(i, "1");
        public string? ConvertIntegerToString(int? i) => i?.ToString(CultureInfo.InvariantCulture);

        public bool? ConvertLongToBoolean(long? i) => i switch { 1L => true, 0L => false, _ => null };

        // CQL 1.5.3, Appendix B - CQL Reference, Type Operators, ToInteger: "If the input is a Long value that can be
        // represented within the range of Integer values, the result is the Integer value; otherwise, the result is null."
        public int? ConvertLongToInteger(long? i) => i is >= int.MinValue and <= int.MaxValue ? (int)i.Value : null;
        public decimal? ConvertLongToDecimal(long? i) => i;
        public CqlQuantity? ConvertLongToQuantity(long? i) => i == null ? null : new CqlQuantity(i, "1");
        public string? ConvertLongToString(long? i) => i?.ToString(CultureInfo.InvariantCulture);

        public bool? ConvertDecimalToBoolean(decimal? d) => d switch { 1m => true, 0m => false, _ => null };
        public CqlQuantity? ConvertDecimalToQuantity(decimal? d) => d == null ? null : new CqlQuantity(d, "1");
        public string? ConvertDecimalToString(decimal? d) => d?.ToString(CultureInfo.InvariantCulture);

        public string? ConvertQuantityToString(CqlQuantity? q) => q?.ToString();

        public string? ConvertRatioToString(CqlRatio? r) => r?.ToString();

        // CQL 1.5.3, Appendix B - CQL Reference, Type Operators, ToQuantity: "For the Ratio overload, the operator
        // is equivalent to dividing the numerator of the ratio by the denominator."
        public CqlQuantity? ConvertRatioToQuantity(CqlRatio? r) => r is null ? null : Divide(r.numerator, r.denominator);

        public bool? ConvertStringToBoolean(string? s) => ConvertStringToBooleanImpl(s);

        internal static bool? ConvertStringToBooleanImpl(string? s)
        {
            if (s == null) return null;
            
            // Optimize for common cases first, avoid allocating a lowercase string
            switch (s.Length)
            {
                case 1:
                    switch (s[0])
                    {
                        case 't':
                        case 'T':
                        case 'y':
                        case 'Y':
                        case '1':
                            return true;
                        case 'f':
                        case 'F':
                        case 'n':
                        case 'N':
                        case '0':
                            return false;
                        default:
                            return null;
                    }
                case 2:
                    if (s.Equals("no", StringComparison.OrdinalIgnoreCase))
                        return false;
                    return null;
                case 3:
                    if (s.Equals("yes", StringComparison.OrdinalIgnoreCase))
                        return true;
                    return null;
                case 4:
                    if (s.Equals("true", StringComparison.OrdinalIgnoreCase))
                        return true;
                    return null;
                case 5:
                    if (s.Equals("false", StringComparison.OrdinalIgnoreCase))
                        return false;
                    return null;
                default:
                    return null;
            }
        }

        // CQL 1.5.3, Appendix B - CQL Reference, Type Operators: ToInteger and ToLong accept "(+|-)?#0", ToDecimal
        // "(+|-)?#0(.0#)?"; "If the input string is not formatted correctly, or cannot be interpreted as a valid [...]
        // value, the result is null."
        public int? ConvertStringToInteger(string? s) => ConvertStringToIntegerImpl(s);

        internal static int? ConvertStringToIntegerImpl(string? s) =>
            s is not null && CqlNumberFormat.TryParseInteger(s, out var value) ? value : null;

        public long? ConvertStringToLong(string? s) => ConvertStringToLongImpl(s);

        internal static long? ConvertStringToLongImpl(string? s) =>
            s is not null && CqlNumberFormat.TryParseLong(s, out var value) ? value : null;

        public decimal? ConvertStringToDecimal(string? s) => ConvertStringToDecimalImpl(s);

        internal static decimal? ConvertStringToDecimalImpl(string? s) =>
            s is not null && CqlNumberFormat.TryParseDecimal(s, out var value) ? value : null;

        public CqlQuantity? ConvertStringToQuantity(string? s) => ConvertStringToQuantityImpl(s);

        internal static CqlQuantity? ConvertStringToQuantityImpl(string? s)
        {
            if (s == null)
                return null;
            else if (CqlQuantity.TryParse(s, out CqlQuantity? value))
                return value;
            else return null;
        }

        public CqlRatio? ConvertStringToRatio(string? s) => ConvertStringToRatioImpl(s);

        internal static CqlRatio? ConvertStringToRatioImpl(string? s)
        {
            if (s == null)
                return null;
            else if (CqlRatio.TryParse(s, out CqlRatio? value) == true)
                return value;
            else return null;
        }

        // CQL 1.5.3, Appendix B - CQL Reference, Type Operators, ToDate: "Note that the operator can take datetime
        // formatted strings and will ignore the time portions." Each component of the time portion must still be in
        // range, but the instant it names need not be: the result is the date as written, whatever the offset.
        public CqlDate? ConvertStringToDate(string? s) => ConvertStringToDateImpl(s);

        internal static CqlDate? ConvertStringToDateImpl(string? s)
        {
            if (s == null)
                return null;
            else if (CqlDate.TryParse(s, out CqlDate? value))
                return value;
            else if (!HasTimeDesignatorWithoutHour(s) && DateTimeIso8601.TryParseDate(s, out DateIso8601? date))
                return new CqlDate(date);
            else return null;
        }

        // In ISO 8601 the time designator T begins a time, which has at least an hour. A date followed by a T and no
        // hour, as in '2014-01-01T' or '2014-01-01T-05:00', is a CQL DateTime literal but not an ISO 8601 string, so
        // ToDate and ToDateTime, which expect ISO 8601, give null for it.
        private static bool HasTimeDesignatorWithoutHour(string s) =>
            s.IndexOf('T') is var t && t >= 0 && (t + 1 >= s.Length || !char.IsAsciiDigit(s[t + 1]));

        public CqlDateTime? ConvertStringToDateTime(string? s) => WithEvaluationRequestOffset(ConvertStringToDateTimeImpl(s));

        // An absent offset is defaulted to the evaluation request's offset whenever an hour is present, as
        // CqlOperators.DateTime does for the DateTime constructor.
        private CqlDateTime? WithEvaluationRequestOffset(CqlDateTime? value)
        {
            if (value is null || value.Value.Precision <= DateTimePrecision.Day || value.Value.OffsetHour.HasValue)
                return value;
            var v = value.Value;
            return new CqlDateTime(v.Year, v.Month, v.Day, v.Hour, v.Minute, v.Second, v.Millisecond,
                EvaluationRequestOffset.Hours, EvaluationRequestOffset.Minutes);
        }

        internal static CqlDateTime? ConvertStringToDateTimeImpl(string? s)
        {
            if (s == null)
                return null;
            else if (!HasTimeDesignatorWithoutHour(s) && CqlDateTime.TryParse(s, out CqlDateTime? value))
                return value;
            else return null;
        }

        public CqlTime? ConvertStringToTime(string? s) => ConvertStringToTimeImpl(s);

        internal static CqlTime? ConvertStringToTimeImpl(string? s)
        {
            if (s == null)
                return null;
            else if (CqlTime.TryParse(s, out CqlTime? value))
                return value;
            else return null;
        }


        public string? ConvertDateToString(CqlDate? d) => d?.ToString();
        public CqlDateTime? ConvertDateToDateTime(CqlDate? d) => d == null ? null : new CqlDateTime(d!);


        // §9.B ToString gives a DateTime as YYYY-MM-DDThh:mm:ss.fff(+|-)hh:mm, cut off at the precision of the value.
        // The text is built from the components of the value, because the ISO 8601 text of a DateTime writes a zero
        // offset as Z, and a DateTime read from a string keeps that string as its text.
        public string? ConvertDateTimeToString(CqlDateTime? d)
        {
            if (d is null)
                return null;

            var value = d.Value;
            var text = new StringBuilder(29);
            text.Append(CultureInfo.InvariantCulture, $"{value.Year:D4}");
            if (value.Month is not { } month)
                return text.ToString();
            text.Append(CultureInfo.InvariantCulture, $"-{month:D2}");
            if (value.Day is not { } day)
                return text.ToString();
            text.Append(CultureInfo.InvariantCulture, $"-{day:D2}");
            if (value.Hour is not { } hour)
                return text.ToString();
            text.Append(CultureInfo.InvariantCulture, $"T{hour:D2}");
            if (value.Minute is { } minute)
            {
                text.Append(CultureInfo.InvariantCulture, $":{minute:D2}");
                if (value.Second is { } second)
                {
                    text.Append(CultureInfo.InvariantCulture, $":{second:D2}");
                    if (value.Millisecond is { } millisecond)
                        text.Append(CultureInfo.InvariantCulture, $".{millisecond:D3}");
                }
            }

            // The offset is signed as a whole: either component can carry the sign, and a zero offset is positive.
            if (value.OffsetHour is { } offsetHour)
            {
                var offsetMinute = value.OffsetMinute ?? 0;
                var sign = offsetHour < 0 || offsetMinute < 0 ? '-' : '+';
                text.Append(CultureInfo.InvariantCulture, $"{sign}{Math.Abs(offsetHour):D2}:{Math.Abs(offsetMinute):D2}");
            }

            return text.ToString();
        }
        public CqlDate? ConvertDateTimeToDate(CqlDateTime? d) => d == null ? null : new CqlDate(d!);


        public string? ConvertTimeToString(CqlTime? t) => t?.ToString();

        public CqlConcept? ConvertCodeToConcept(CqlCode? c) => c == null ? null : new CqlConcept([c], c.display);

        public IEnumerable<CqlCode>? ConvertConceptToListOfCodes(CqlConcept? c) => c?.codes;


        public CqlConcept? ConvertConceptToListOfCodes(IEnumerable<CqlCode>? c) => c == null ? null : new CqlConcept([.. c], null);

        #endregion

        #region Uncertainties

        public int? CertainValue(CqlUncertain<int>? argument) => argument?.CertainValue;

        /// <summary>
        /// The values of the list, or <see langword="null"/> when one of them is not certain. An aggregate that needs the
        /// value of every element reads its list through this: an element without a value would otherwise count as a null,
        /// which aggregates skip.
        /// </summary>
        public IEnumerable<int?>? CertainValues(IEnumerable<CqlUncertain<int>?>? argument)
        {
            if (argument == null)
                return null;

            var values = argument.TryGetNonEnumeratedCount(out var count) ? new List<int?>(count) : new List<int?>();
            foreach (var element in argument)
            {
                if (element is { IsCertain: false })
                    return null;

                values.Add(element?.Low);
            }

            return values;
        }

        /// <summary>
        /// The value, or <see langword="null"/> when it is, or is a list or tuple that holds, an uncertainty of more than
        /// one value. An operator that needs one value reads a value of a structured or an open type through this.
        /// </summary>
        public T? CertainOrNull<T>(T? argument)
        {
            return holdsWideUncertainty(argument) ? default : argument;

            static bool holdsWideUncertainty(object? value) =>
                value switch
                {
                    CqlUncertain<int> uncertain                       => !uncertain.IsCertain,
                    ITuple tuple                                      => Enumerable.Range(0, tuple.Length).Any(i => holdsWideUncertainty(tuple[i])),
                    // A FHIR object enumerates its elements, which are no uncertainties.
                    string or IEnumerable<KeyValuePair<string, object>> => false,
                    IEnumerable list                                  => list.Cast<object?>().Any(holdsWideUncertainty),
                    _                                                 => false,
                };
        }

        /// <summary>
        /// Whether an element of the list is null, which no list is never. An aggregate skips a null, so generated code
        /// asks this first when an element can be null because it was calculated from an uncertainty of more than one value.
        /// </summary>
        public bool? ContainsNull<T>(IEnumerable<T>? argument) => argument?.Any(element => element is null) is true;

        /// <summary>
        /// The value that stands for an uncertainty where any type is expected: the Integer itself when it is certain, so
        /// that it is the same value as one that never was an uncertainty, and the uncertainty when it is not.
        /// </summary>
        public object? UncertainToAny(CqlUncertain<int>? argument) =>
            argument is { IsCertain: true, Low: var value } ? (object)value : argument;

        /// <summary>
        /// Reads what <see cref="UncertainToAny"/> gives: an Integer or an uncertainty as an uncertainty, and
        /// <see langword="null"/> for a value of any other type, as <c>as Integer</c> gives.
        /// </summary>
        public CqlUncertain<int>? AnyToUncertain(object? argument) =>
            argument switch
            {
                int value                   => value,
                CqlUncertain<int> uncertain => uncertain,
                _                           => null,
            };

        #endregion

        #region Descendents

        public IEnumerable<object?>? Descendents(object? argument) => argument == null ? null : throw new NotSupportedException();

        #endregion

        #region CanConvertQuantity

        public bool? CanConvertQuantity(CqlQuantity? argument, string? unit)
        {
            if (argument == null || argument.value == null || unit == null) return null;
            return UnitConverter.ChangeUnits(argument, unit) is not null;
        }

        #endregion

        #region ConvertQuantity

        public CqlQuantity? ConvertQuantity(CqlQuantity? argument, string? unit)
        {
            if (argument == null || argument.value == null || unit == null)
                return null;

            // "If the unit of the input quantity can be converted to the target unit, the result is an equivalent
            // Quantity with the target unit. Otherwise, the result is null." (CQL 1.5.3 Errata 2, Appendix B - CQL
            // Reference, section "Type Operators", "ConvertQuantity").
            if (UnitConverter.ChangeUnits(argument, unit) is { } converted)
                return converted;

            Message(new { argument, unit }, "CqlOperators.TypeOperators.ConvertQuantity", "Warning", $"Could not convert {argument} to unit '{unit}', returned null.");
            return null;
        }

        #endregion

        // Each ConvertsTo* operator is true when its argument already is of the target type, or when the matching To*
        // operator returns a non-null result for it; false for any other argument; and null for null.

        #region ConvertsToBoolean

        public bool? ConvertsToBoolean(object? o) => o switch
        {
            null => null,
            bool => true,
            int i => ConvertIntegerToBoolean(i) is not null,
            long l => ConvertLongToBoolean(l) is not null,
            decimal d => ConvertDecimalToBoolean(d) is not null,
            string s => ConvertStringToBoolean(s) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToDate

        public bool? ConvertsToDate(object? o) => o switch
        {
            null => null,
            CqlDate => true,
            CqlDateTime dt => ConvertDateTimeToDate(dt) is not null,
            string s => ConvertStringToDate(s) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToDateTime

        public bool? ConvertsToDateTime(object? o) => o switch
        {
            null => null,
            CqlDateTime => true,
            CqlDate d => ConvertDateToDateTime(d) is not null,
            string s => ConvertStringToDateTime(s) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToDecimal

        public bool? ConvertsToDecimal(object? o) => o switch
        {
            null => null,
            decimal => true,
            bool b => ConvertBooleanToDecimal(b) is not null,
            int i => ConvertIntegerToDecimal(i) is not null,
            long l => ConvertLongToDecimal(l) is not null,
            string s => ConvertStringToDecimal(s) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToLong

        public bool? ConvertsToLong(object? o) => o switch
        {
            null => null,
            long => true,
            bool b => ConvertBooleanToLong(b) is not null,
            int i => ConvertIntegerToLong(i) is not null,
            string s => ConvertStringToLong(s) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToInteger

        public bool? ConvertsToInteger(object? o) => o switch
        {
            null => null,
            int => true,
            bool b => ConvertBooleanToInteger(b) is not null,
            long l => ConvertLongToInteger(l) is not null,
            string s => ConvertStringToInteger(s) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToQuantity

        public bool? ConvertsToQuantity(object? o) => o switch
        {
            null => null,
            CqlQuantity => true,
            int i => ConvertIntegerToQuantity(i) is not null,
            long l => ConvertLongToQuantity(l) is not null,
            decimal d => ConvertDecimalToQuantity(d) is not null,
            CqlRatio r => ConvertRatioToQuantity(r) is not null,
            string s => ConvertStringToQuantity(s) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToRatio

        // CQL 1.5.3, Appendix B - CQL Reference, Type Operators, ConvertsToRatio: "The ConvertsToRatio operator
        // returns true if its argument is or can be converted to a Ratio value. [...] If the input string is not
        // formatted correctly, or cannot be interpreted as a valid Ratio value, the result is false."
        public bool? ConvertsToRatio(object? o) =>
            o switch
            {
                null       => null,
                CqlRatio   => true,
                string s   => CqlRatio.TryParse(s, out _) == true,
                _          => false,
            };

        #endregion

        #region ConvertsToString

        public bool? ConvertsToString(object? o) => o switch
        {
            null => null,
            string => true,
            bool b => ConvertBooleanToString(b) is not null,
            int i => ConvertIntegerToString(i) is not null,
            long l => ConvertLongToString(l) is not null,
            decimal d => ConvertDecimalToString(d) is not null,
            CqlQuantity q => ConvertQuantityToString(q) is not null,
            CqlRatio r => ConvertRatioToString(r) is not null,
            CqlDate d => ConvertDateToString(d) is not null,
            CqlDateTime dt => ConvertDateTimeToString(dt) is not null,
            CqlTime t => ConvertTimeToString(t) is not null,
            _ => false,
        };

        #endregion

        #region ConvertsToTime

        public bool? ConvertsToTime(object? o) => o switch
        {
            null => null,
            CqlTime => true,
            string s => ConvertStringToTime(s) is not null,
            _ => false,
        };

        #endregion

        #region Quantity

        public CqlQuantity? Quantity(decimal? value, string? unit)
        {
            if (value == null || unit == null)
                return null;
            else return new CqlQuantity(value, unit);
        }

        #endregion

        // See: https://cql.hl7.org/09-b-cqlreference.html#as
        #region As

        // Casts the argument to a list of T. A list that was created with another element type, such as the
        // List<Any> of { null } or a List<Choice<Integer, String>>, is a list of T when every element that is not
        // null is a T, and then the result is a list of T with the same elements. That includes a list with no
        // elements or with only null elements, which can be cast to any list type, as null can be cast to any type.
        public IEnumerable<T>? AsList<T>(object? argument) =>
            argument switch
            {
                null => null,
                IEnumerable<T> list => list,
                _ => ListOfElementType(argument, typeof(T), TypeResolver) as IEnumerable<T>,
            };

        public IEnumerable<T>? CastAsList<T>(object? argument) =>
            argument is null
                ? null
                : AsList<T>(argument)
                  ?? throw new InvalidCastException($"Unable to cast a value of type '{argument.GetType()}' to type '{typeof(IEnumerable<T>)}'.");

        // An array of the element type with the elements of the list, or null when the value is not a list or has
        // an element that is not of the element type. An element that is itself a list is converted the same way.
        private static Array? ListOfElementType(object value, Type elementType, TypeResolver typeResolver)
        {
            if (value is not IEnumerable elements || !IsCqlList(value.GetType(), typeResolver))
                return null;

            List<object?> converted = [];
            foreach (var element in elements)
            {
                if (element is null || elementType.IsInstanceOfType(element))
                    converted.Add(element);
                else if (GenericArgumentOf(elementType, typeof(IEnumerable<>)) is { } nestedElementType
                         && ListOfElementType(element, nestedElementType, typeResolver) is { } nestedList)
                    converted.Add(nestedList);
                else
                    return null;
            }

            var result = Array.CreateInstance(elementType, converted.Count);
            for (var i = 0; i < converted.Count; i++)
                result.SetValue(converted[i], i);
            return result;
        }

        #endregion

        // See: https://cql.hl7.org/09-b-cqlreference.html#is
        #region Is

        // Tests the run-time value of the argument against T under the CQL subtype rules (Developer's Guide, Types,
        // Subtyping): every type is a subtype of Any, and List and Interval are covariant in their element and point
        // types. A .NET type test cannot decide this for a generic type, because a CqlInterval<int?> is not a
        // CqlInterval<object>, nor a List<int?> an IEnumerable<object>.
        // A list is tested by its elements, not by the type it was created with, which is the type its expression
        // declares, such as List<Choice<Integer, String>>, and not the type of the values it holds.
        public bool? Is<T>(object? argument)
        {
            if (argument is null)
                return false;

            var subtypes = CqlSubtypesOf<T>.For(TypeResolver);
            return subtypes.TestedElementType is { } elementType
                ? HasOnlyElementsOf(argument, elementType, TypeResolver)
                : subtypes.Contains(argument.GetType());
        }

        // Whether the value is a list with at least one element that is not null, where every such element is of the
        // element type. Null elements say nothing about the type of a list, so a list with no elements, or with only
        // null elements, is a List<Any> and of no more specific list type.
        private static bool HasOnlyElementsOf(object value, Type elementType, TypeResolver typeResolver)
        {
            if (value is not IEnumerable elements || !IsCqlList(value.GetType(), typeResolver))
                return false;

            var hasElement = false;
            foreach (var element in elements)
            {
                if (element is null)
                    continue;
                if (!IsValueOf(element, elementType, typeResolver))
                    return false;
                hasElement = true;
            }

            return hasElement;
        }

        private static bool IsValueOf(object value, Type type, TypeResolver typeResolver) =>
            TestedElementTypeOf(type) is { } elementType
                ? HasOnlyElementsOf(value, elementType, typeResolver)
                : CqlElementSubtypes.For(typeResolver).Contains(value.GetType(), type);

        // The element type of a list type whose elements decide the test. A list type that is tested for is always
        // an IEnumerable<T>. Every list is a List<Any>, whatever it holds, so that type has no such element type.
        private static Type? TestedElementTypeOf(Type type) =>
            GenericArgumentOf(type, typeof(IEnumerable<>)) is { } elementType && elementType != typeof(object)
                ? elementType
                : null;

        // The answers for the elements of a list, whose types are only known at run time. As with CqlSubtypesOf<T>,
        // there is one set of answers per type resolver.
        private sealed class CqlElementSubtypes(TypeResolver typeResolver)
        {
            private static readonly ConditionalWeakTable<TypeResolver, CqlElementSubtypes> ByTypeResolver = new();

            private readonly ConcurrentDictionary<(Type Subtype, Type Supertype), bool> _answers = new();

            public static CqlElementSubtypes For(TypeResolver typeResolver) =>
                ByTypeResolver.GetValue(typeResolver, static typeResolver => new(typeResolver));

            public bool Contains(Type subtype, Type supertype) =>
                _answers.GetOrAdd(
                    (subtype, supertype),
                    static (types, typeResolver) => IsCqlSubtype(types.Subtype, types.Supertype, typeResolver),
                    typeResolver);
        }

        // The run-time types that are subtypes of T, as far as they have been asked for. The answers depend on the type
        // resolver, which decides what a list is, so there is one set of answers per type resolver, shared by every
        // context that has that type resolver.
        private sealed class CqlSubtypesOf<T>(TypeResolver typeResolver)
        {
            private static readonly ConditionalWeakTable<TypeResolver, CqlSubtypesOf<T>> ByTypeResolver = new();

            private readonly ConcurrentDictionary<Type, bool> _answers = new();

            // The element type when T is a list type whose elements decide the test.
            public Type? TestedElementType { get; } = TestedElementTypeOf(typeof(T));

            public static CqlSubtypesOf<T> For(TypeResolver typeResolver) =>
                ByTypeResolver.GetValue(typeResolver, static typeResolver => new(typeResolver));

            public bool Contains(Type type)
            {
                if (_answers.TryGetValue(type, out var isSubtype))
                    return isSubtype;

                isSubtype = IsCqlSubtype(type, typeof(T), typeResolver);
                _answers.TryAdd(type, isSubtype);
                return isSubtype;
            }
        }

        private static bool IsCqlSubtype(Type subtype, Type supertype, TypeResolver typeResolver)
        {
            subtype = Nullable.GetUnderlyingType(subtype) ?? subtype;
            supertype = Nullable.GetUnderlyingType(supertype) ?? supertype;
            // An uncertainty is a run-time result of an expression of its point type.
            if (subtype.IsGenericType && subtype.GetGenericTypeDefinition() == typeof(CqlUncertain<>))
                subtype = subtype.GetGenericArguments()[0];
            if (supertype == typeof(object))
                return true;
            if (GenericArgumentOf(supertype, typeof(CqlInterval<>)) is { } superPoint)
                return GenericArgumentOf(subtype, typeof(CqlInterval<>)) is { } subPoint
                       && IsCqlSubtype(subPoint, superPoint, typeResolver);
            if (GenericArgumentOf(supertype, typeof(IEnumerable<>)) is { } superElement)
                return IsCqlList(subtype, typeResolver)
                       && EnumerableElementTypes(subtype).Any(subElement => IsCqlSubtype(subElement, superElement, typeResolver));
            return supertype.IsAssignableFrom(subtype);
        }

        // Whether a value of the type is a CQL list. The type resolver decides which enumerable types are lists, as it
        // does for the compiler: a string, a sequence of characters to .NET, is not one, nor is a FHIR type. Nor are
        // a byte array, the .NET value of a FHIR base64Binary, which CQL sees as a String, and a dictionary, a sequence
        // of key-value pairs, which no CQL value is.
        private static bool IsCqlList(Type type, TypeResolver typeResolver) =>
            type != typeof(byte[])
            && !EnumerableElementTypes(type).Any(element => element.IsGenericType && element.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
            && typeResolver.IsListType(type);

        private static Type? GenericArgumentOf(Type type, Type genericTypeDefinition) =>
            type.IsGenericType && type.GetGenericTypeDefinition() == genericTypeDefinition
                ? type.GetGenericArguments()[0]
                : null;

        private static IEnumerable<Type> EnumerableElementTypes(Type type) =>
            (type.IsInterface ? type.GetInterfaces().Append(type) : type.GetInterfaces())
            .Select(@interface => GenericArgumentOf(@interface, typeof(IEnumerable<>)))
            .OfType<Type>();

        #endregion

        #region ToList

        public IEnumerable<T> ToList<T>(T item)
        {
            yield return item;
        }

        #endregion

    }
}