#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Fhir.Metrics;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Comparers;
using Hl7.Cql.Conversion;
using Hl7.Cql.Primitives;
using System.Numerics;

namespace Hl7.Cql.Operators
{
    internal partial class CqlOperators
    {
        /// <summary>
        /// The minimum precision value for the Decimal type (10^-8), which <see cref="Successor(decimal?)"/> adds to,
        /// and <see cref="Predecessor(decimal?)"/> subtracts from, its argument (CQL spec §9.B).
        /// </summary>
        internal const decimal MinDecimalPrecisionValue = 0.00000001m;

        /// <summary>
        /// The maximum Decimal value, (10^28 - 1) / 10^8: what <see cref="MaxValue{T}"/> returns and a closed null
        /// high boundary of a Decimal interval stands for (CQL spec §9.B, section "Maximum"). A Decimal can hold a
        /// larger value; <see cref="Successor(decimal?)"/> has no result from this value on.
        /// </summary>
        internal const decimal MaxDecimalValue = 99999999999999999999.99999999m;

        /// <summary>
        /// The minimum Decimal value, (-10^28 + 1) / 10^8, the counterpart of <see cref="MaxDecimalValue"/>
        /// (CQL spec §9.B, section "Minimum").
        /// </summary>
        internal const decimal MinDecimalValue = -MaxDecimalValue;

        // HighBoundary and LowBoundary use the greatest precision of the input's type when no precision is given.
        // CQL spec §9.B, sections "HighBoundary" and "LowBoundary": "If no precision is specified, the greatest
        // precision of the type of the input value is used (i.e. at least 8 for Decimal, 4 for Date, at least 17
        // for DateTime, and at least 9 for Time)." The greatest precision of a Date is its day (8 digits, YYYYMMDD);
        // DateTime and Time hold milliseconds at most (17 and 9 digits). At that greatest precision the boundary
        // keeps every component the input has and fills only the missing ones: "The HighBoundary function returns
        // the greatest possible value of the input to the specified precision", and LowBoundary the least.
        private const int MaxDecimalBoundaryPrecision = 8;
        private const int MaxDateBoundaryPrecision = 8;
        private const int MaxDateTimeBoundaryPrecision = 17;
        private const int MaxTimeBoundaryPrecision = 9;

        /// <summary>
        /// The null result of an operation whose result cannot be represented, reported as a warning in the evaluation
        /// log. <paramref name="operation"/> names what overflowed, as in "type integer addition".
        /// </summary>
        private T? Overflowed<T>(object source, string code, string operation)
        {
            Message(source, code, "Warning", $"Ignored overflow errors from {operation}, returned null.");
            return default;
        }

        /// <summary>
        /// The result of a Decimal operation, or <see langword="null"/> when it underflows: when it is not zero but
        /// closer to zero than <see cref="MinDecimalPrecisionValue"/>, the smallest step between Decimal values that
        /// comparison, <see cref="Successor(decimal?)"/> and <see cref="Predecessor(decimal?)"/> distinguish. CQL
        /// 1.5.3 Errata 2, Appendix B - CQL Reference, section "Arithmetic Operators": "operations that cause
        /// arithmetic overflow or underflow, or otherwise cannot be performed (such as division by 0) will result in
        /// null, rather than a run-time error". Such a result compares as equal to zero, so returning it would give
        /// a zero where the specification asks for null.
        /// </summary>
        private static decimal? NullWhenUnderflowed(decimal? result) =>
            result is { } value && value != 0m && Math.Abs(value) < MinDecimalPrecisionValue ? null : result;

        /// <summary>
        /// As <see cref="NullWhenUnderflowed(decimal?)"/>, for an operation whose computation gives zero for a result
        /// too close to zero to hold. A zero is the result only when <paramref name="isZero"/> says that the exact
        /// result is zero; any other zero underflowed and is <see langword="null"/>.
        /// </summary>
        private static decimal? NullWhenUnderflowed(decimal? result, bool isZero) =>
            result == 0m && !isZero ? null : NullWhenUnderflowed(result);

        /// <summary>A quantity of <paramref name="value"/>, or <see langword="null"/> when the value could not be computed.</summary>
        private static CqlQuantity? QuantityOrNull(decimal? value, string? unit) =>
            value is null ? null : new CqlQuantity(value, unit);

        #region Abs

        public int? Abs(int? argument)
        {
            if (argument == null) return null;
            else if (argument > 0) return argument;
            else return OverflowGuard.Negate(argument.Value) ?? Overflowed<int?>(new { argument }, "CqlOperators.ArithmeticOperators.Abs", "type integer absolute value");
        }

        public long? Abs(long? argument)
        {
            if (argument == null) return null;
            else if (argument > 0) return argument;
            else return OverflowGuard.Negate(argument.Value) ?? Overflowed<long?>(new { argument }, "CqlOperators.ArithmeticOperators.Abs", "type long absolute value");
        }

        public decimal? Abs(decimal? argument)
        {
            if (argument == null) return null;
            else if (argument > 0) return argument;
            else return argument * -1;
        }

        public CqlQuantity? Abs(CqlQuantity? argument)
        {
            if (argument == null)
                return null;
            else if (argument.value == null)
                return null;
            else
                return new CqlQuantity(Abs(argument.value), argument.unit);
        }

        #endregion

        #region Add

        public int? Add(int? left, int? right)
        {
            if (left == null || right == null) return null;
            return OverflowGuard.Add(left.Value, right.Value) ?? Overflowed<int?>(new { left, right }, "CqlOperators.ArithmeticOperators.Add", "type integer addition");
        }

        public long? Add(long? left, long? right)
        {
            if (left == null || right == null) return null;
            return OverflowGuard.Add(left.Value, right.Value) ?? Overflowed<long?>(new { left, right }, "CqlOperators.ArithmeticOperators.Add", "type long addition");
        }
        public decimal? Add(decimal? left, decimal? right)
        {
            if (left == null || right == null) return null;
            return OverflowGuard.Add(left.Value, right.Value) ?? Overflowed<decimal?>(new { left, right }, "CqlOperators.ArithmeticOperators.Add", "type decimal addition");
        }

        public CqlQuantity? Add(CqlQuantity? left, CqlQuantity? right)
        {
            if (left == null || right == null)
                return null;
            else if (left.value == null || right.value == null)
                return null;
            else if (left.unit != right.unit)
            {
                string leftUnit = left.unit ?? string.Empty;
                string rightUnit = right.unit ?? string.Empty;

                // CQL treats singular/plural calendar duration units as equivalent (e.g. day/days)
                if (UcumConversionExtensions.AreSameCqlCalendarUnit(leftUnit, rightUnit))
                    return QuantityOrNull(Add(left.value, right.value), left.unit);

                return TryUcumBinaryOp(
                    left.value.Value,
                    leftUnit,
                    right.value.Value,
                    rightUnit,
                    MetricServiceExtensions.TryAdd,
                    "Add",
                    preferMostGranularResultUnit: true);
            }
            else
                return QuantityOrNull(Add(left.value, right.value), left.unit);
        }

        #endregion

        #region Ceiling

        public int? Ceiling(decimal? argument) =>
            argument == null ? null : OverflowGuard.ToInt32(Math.Ceiling(argument.Value)) ?? Overflowed<int?>(new { argument }, "CqlOperators.ArithmeticOperators.Ceiling", "type integer ceiling");
        public int? Ceiling(int? argument) => argument;
        public long? Ceiling(long? argument) => argument;

        #endregion

        #region Divide

        public decimal? Divide(decimal? left, decimal? right)
        {
            if (left == null || right == null) return null;
            if (right == 0m)
                return null;
            else return NullWhenUnderflowed(OverflowGuard.Divide(left.Value, right.Value), isZero: left == 0m) ?? Overflowed<decimal?>(new { left, right }, "CqlOperators.ArithmeticOperators.Divide", "type decimal division");
        }

        public CqlQuantity? Divide(CqlQuantity? left, CqlQuantity? right)
        {
            if (left == null || right == null) return null;
            else if (left.value == null || right.value == null) return null;
            else if (right.value == 0m) return null;
            else if (left.unit == null || right.unit == null) return null;
            else if (left.unit == right.unit)
                return QuantityOrNull(Divide(left.value, right.value), UCUMUnits.Default);
            else if (right.unit == UCUMUnits.Default)
                return QuantityOrNull(Divide(left.value, right.value), left.unit);
            else
            {
                return TryUcumBinaryOp(left.value.Value, left.unit, right.value.Value, right.unit, MetricServiceExtensions.TryDivide, "Divide");
            }
        }

        #endregion

        #region Floor

        public int? Floor(decimal? argument) =>
            argument == null ? null : OverflowGuard.ToInt32(Math.Floor(argument.Value)) ?? Overflowed<int?>(new { argument }, "CqlOperators.ArithmeticOperators.Floor", "type integer floor");

        public int? Floor(int? argument) => argument;
        public long? Floor(long? argument) => argument;

        #endregion

        #region Exp

        public decimal? Exp(decimal? argument)
        {
            if (argument == null) return null;
            else return NullWhenUnderflowed(OverflowGuard.ToDecimal(Math.Exp((double)argument)), isZero: false) ?? Overflowed<decimal?>(new { argument }, "CqlOperators.ArithmeticOperators.Exp", "type decimal exponentiation");
        }

        #endregion

        #region HighBoundary

        public decimal? HighBoundary(decimal? input, int? precision) => DecimalBoundary(input, precision, greatest: true);

        /// <summary>
        /// The greatest or least Decimal value the input can stand for at the requested number of decimals.
        /// A Decimal with <c>s</c> decimals stands for every value within half a unit of its last decimal, so
        /// <c>1.587</c> is from <c>1.5865</c> to <c>1.5875</c>. At a precision that holds that half step the boundary
        /// is written out in full; at a coarser one the least value is rounded down and the greatest value up
        /// (CQL 2.0 Reference, sections "HighBoundary" and "LowBoundary": <c>LowBoundary(1.587, 8) // 1.58650000</c>,
        /// <c>HighBoundary(1.587, 2) // 1.59</c>, <c>HighBoundary(1.587, 0) // 2</c>). The greatest precision a
        /// Decimal has is <see cref="MaxDecimalBoundaryPrecision"/> decimals; a precision beyond it has no answer.
        /// </summary>
        private decimal? DecimalBoundary(decimal? input, int? precision, bool greatest)
        {
            if (input is not { } value)
                return null;
            var requested = precision ?? MaxDecimalBoundaryPrecision;
            if (requested is < 0 or > MaxDecimalBoundaryPrecision)
                return null;
            var scale = (byte)requested;

            decimal? boundary;
            int exactScale;
            if (value.Scale < scale)
            {
                // The requested precision holds the half step, so nothing is rounded.
                exactScale = value.Scale + 1;
                var halfStep = new decimal(5, 0, 0, false, (byte)exactScale);
                boundary = OverflowGuard.Add(value, greatest ? halfStep : -halfStep);
            }
            else
            {
                // The half step lies below the requested precision. Rounding the input itself down or up gives the
                // same answer, unless the input has no decimals beyond that precision: then the half step carries
                // the boundary to the next value at that precision.
                exactScale = scale;
                var rounded = decimal.Round(value, scale, greatest ? MidpointRounding.ToPositiveInfinity : MidpointRounding.ToNegativeInfinity);
                var step = rounded == value ? UnitAtScale(scale) : ZeroAtScale(scale);
                boundary = OverflowGuard.Add(rounded, greatest ? step : -step);
            }
            if (boundary is not { } exact)
                return Overflowed<decimal?>(new { input, precision, greatest }, "CqlOperators.ArithmeticOperators.DecimalBoundary", "a decimal boundary");
            // Decimal keeps at most 28 to 29 significant digits. Where the boundary needs more, the addition
            // rounds and drops decimals instead of throwing, so a result that lost decimals is not the boundary;
            // only values beyond the CQL Decimal range (whose whole part has at most 20 digits) get here.
            if (exact.Scale != exactScale)
                return null;
            var result = exact + ZeroAtScale(scale);
            return result.Scale == scale ? result : null;
        }

        /// <summary>The value 1 at the given number of decimals (10 to the power of minus <paramref name="scale"/>), e.g. a scale of 2 yields 0.01.</summary>
        private static decimal UnitAtScale(int scale) => new(1, 0, 0, false, (byte)scale);

        /// <summary>The value 0 at the given number of decimals; adding it sets a result's scale.</summary>
        private static decimal ZeroAtScale(byte scale) => new(0, 0, 0, false, scale);

        public CqlDate? HighBoundary(CqlDate? input, int? precision)
        {
            if (input == null)
                return null;
            precision ??= MaxDateBoundaryPrecision;
            switch (precision)
            {
                case 4: return new CqlDate(9999, null, null);
                case 6: return new CqlDate(input.Value.Year, 12, null);
                case 8:
                    {
                        var month = input.Value.Month ?? 12;
                        var day = input.Value.Day ?? System.DateTime.DaysInMonth(input.Value.Year, month);
                        return new CqlDate(input.Value.Year, month, day);
                    }
                default:
                    return null;
            }
        }

        public CqlDateTime? HighBoundary(CqlDateTime? input, int? precision)
        {
            if (input == null)
                return null;
            precision ??= MaxDateTimeBoundaryPrecision;
            var offsetHour = input.Value.OffsetHour;
            var offsetMinute = input.Value.OffsetMinute;

            switch (precision)
            {
                case 4: return new CqlDateTime(9999, null, null, null, null, null, null, null, null);
                case 6: return new CqlDateTime(input.Value.Year, 12, null, null, null, null, null, null, null);
                case 8:
                    {
                        var month = input.Value.Month ?? 12;
                        switch (month)
                        {
                            case 1:
                            case 3:
                            case 5:
                            case 7:
                            case 8:
                            case 10:
                            case 12:
                                return new CqlDateTime(input.Value.Year, month, 31, null, null, null, null, null, null);
                            case 4:
                            case 6:
                            case 9:
                            case 11:
                                return new CqlDateTime(input.Value.Year, month, 30, null, null, null, null, null, null);
                            case 2:
                                return System.DateTime.IsLeapYear(input.Value.Year)
                                    ? new CqlDateTime(input.Value.Year, month, 29, null, null, null, null, null, null)
                                    : new CqlDateTime(input.Value.Year, month, 28, null, null, null, null, null, null);
                            default:
                                return null;
                        }
                    }
                case 10: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 12, input.Value.Day ?? 31, 23, null, null, null, offsetHour, offsetMinute);
                case 12: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 12, input.Value.Day ?? 31, input.Value.Hour ?? 23, 59, null, null, offsetHour, offsetMinute);
                case 14: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 12, input.Value.Day ?? 31, input.Value.Hour ?? 23, input.Value.Minute ?? 59, 59, null, offsetHour, offsetMinute);
                case 17:
                    {
                        var month = input.Value.Month ?? 12;
                        var day = input.Value.Day ?? System.DateTime.DaysInMonth(input.Value.Year, month);
                        return new CqlDateTime(input.Value.Year, month, day, input.Value.Hour ?? 23, input.Value.Minute ?? 59, input.Value.Second ?? 59, input.Value.Millisecond ?? 999, offsetHour, offsetMinute);
                    }
                default:
                    return null;
            }
        }

        public CqlTime? HighBoundary(CqlTime? input, int? precision)
        {
            if (input == null)
                return null;
            precision ??= MaxTimeBoundaryPrecision;
            var offsetHour = input.Value.OffsetHour;
            var offsetMinute = input.Value.OffsetMinute;
            switch (precision)
            {
                case 2: return new CqlTime(23, null, null, null, offsetHour, offsetMinute);
                case 4: return new CqlTime(input.Value.Hour, 59, null, null, offsetHour, offsetMinute);
                case 6: return new CqlTime(input.Value.Hour, input.Value.Minute ?? 59, 59, null, offsetHour, offsetMinute);
                case 9: return new CqlTime(input.Value.Hour, input.Value.Minute ?? 59, input.Value.Second ?? 59, input.Value.Millisecond ?? 999, offsetHour, offsetMinute);
                default:
                    return null;
            }
        }

        #endregion

        #region Log

        public decimal? Log(decimal? argument, decimal? @base)
        {
            if (argument == null || @base == null)
                return null;
            else
            {
                if (argument == 1m && @base == 1m)
                    return null;
                var result = Math.Log((double)argument, (double)@base);
                if (double.IsNaN(result) || double.IsInfinity(result))
                    return null;
                return NullWhenUnderflowed((decimal)result, isZero: argument == 1m) ?? Overflowed<decimal?>(new { argument, @base }, "CqlOperators.ArithmeticOperators.Log", "type decimal logarithm");
            }
        }

        #endregion

        #region LowBoundary

        public decimal? LowBoundary(decimal? input, int? precision) => DecimalBoundary(input, precision, greatest: false);

        public CqlDate? LowBoundary(CqlDate? input, int? precision)
        {
            if (input == null)
                return null;
            precision ??= MaxDateBoundaryPrecision;
            switch (precision)
            {
                case 4: return new CqlDate(1, null, null);
                case 6: return new CqlDate(input.Value.Year, 1, null);
                case 8: return new CqlDate(input.Value.Year, input.Value.Month ?? 1, input.Value.Day ?? 1);
                default:
                    return null;
            }
        }

        public CqlDateTime? LowBoundary(CqlDateTime? input, int? precision)
        {
            if (input == null)
                return null;
            precision ??= MaxDateTimeBoundaryPrecision;
            var offsetHour = input.Value.OffsetHour;
            var offsetMinute = input.Value.OffsetMinute;

            switch (precision)
            {
                case 4: return new CqlDateTime(9999, null, null, null, null, null, null, null, null);
                case 6: return new CqlDateTime(input.Value.Year, 1, null, null, null, null, null, null, null);
                case 8: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 1, 1, null, null, null, null, null, null);
                case 10: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 1, input.Value.Day ?? 1, 0, null, null, null, offsetHour, offsetMinute);
                case 12: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 1, input.Value.Day ?? 1, input.Value.Hour ?? 0, 0, null, null, offsetHour, offsetMinute);
                case 14: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 1, input.Value.Day ?? 1, input.Value.Hour ?? 0, input.Value.Minute ?? 0, 0, null, offsetHour, offsetMinute);
                case 17: return new CqlDateTime(input.Value.Year, input.Value.Month ?? 1, input.Value.Day ?? 1, input.Value.Hour ?? 0, input.Value.Minute ?? 0, input.Value.Second ?? 0, input.Value.Millisecond ?? 0, offsetHour, offsetMinute);
                default:
                    return null;
            }
        }

        public CqlTime? LowBoundary(CqlTime? input, int? precision)
        {
            if (input == null)
                return null;
            precision ??= MaxTimeBoundaryPrecision;
            var offsetHour = input.Value.OffsetHour;
            var offsetMinute = input.Value.OffsetMinute;
            switch (precision)
            {
                case 2: return new CqlTime(0, null, null, null, offsetHour, offsetMinute);
                case 4: return new CqlTime(input.Value.Hour, 0, null, null, offsetHour, offsetMinute);
                case 6: return new CqlTime(input.Value.Hour, input.Value.Minute ?? 0, 0, null, offsetHour, offsetMinute);
                case 9: return new CqlTime(input.Value.Hour, input.Value.Minute ?? 0, input.Value.Second ?? 0, input.Value.Millisecond ?? 0, offsetHour, offsetMinute);
                default:
                    return null;
            }
        }

        #endregion

        #region Ln

        public decimal? Ln(decimal? argument)
        {
            if (argument == null) return null;
            if (argument < 0)
                return null;
            else
                return NullWhenUnderflowed(OverflowGuard.ToDecimal(Math.Log10((double)argument) / 0.4342944819), isZero: argument == 1m) ?? Overflowed<decimal?>(new { argument }, "CqlOperators.ArithmeticOperators.Ln", "type decimal natural logarithm");
        }

        #endregion

        #region MaxValue

        private static readonly Dictionary<Type, object> MaxValues = new()
        {
            { typeof(int?), int.MaxValue },
            { typeof(int), int.MaxValue },
            { typeof(long?), long.MaxValue },
            { typeof(long), long.MaxValue },
            { typeof(decimal), MaxDecimalValue },
            { typeof(decimal?), MaxDecimalValue },
            { typeof(CqlQuantity), new CqlQuantity(MaxDecimalValue, "1") },
            { typeof(CqlDate), CqlDate.MaxValue },
            { typeof(CqlDateTime), CqlDateTime.MaxValue },
            { typeof(CqlTime), CqlTime.MaxValue },
        };
        public T MaxValue<T>() =>
            MaxValues.TryGetValue(typeof(T), out var value) ? (T)value
            : typeof(T) == typeof(object) ? (T)(object)AnyExtreme.Maximum
            : throw new KeyNotFoundException($"The type {typeof(T)} has no maximum value.");

        #endregion

        #region MinValue

        private static readonly Dictionary<Type, object> MinValues = new()
        {
            { typeof(int), int.MinValue },
            { typeof(int?), int.MinValue },
            { typeof(long), long.MinValue },
            { typeof(long?), long.MinValue },
            { typeof(decimal), MinDecimalValue },
            { typeof(decimal?), MinDecimalValue },
            { typeof(CqlQuantity), new CqlQuantity(MinDecimalValue, "1")},
            { typeof(CqlDate), CqlDate.MinValue },
            { typeof(CqlDateTime), CqlDateTime.MinValue },
            { typeof(CqlTime), CqlTime.MinValue },
        };

        // An interval over Any carries only null boundaries, so the extremes of Any stand in for its Start and End.
        public T MinValue<T>() =>
            MinValues.TryGetValue(typeof(T), out var value) ? (T)value
            : typeof(T) == typeof(object) ? (T)(object)AnyExtreme.Minimum
            : throw new KeyNotFoundException($"The type {typeof(T)} has no minimum value.");

        #endregion

        #region Modulo

        // Every value is a whole multiple of -1, so the remainder is 0; the remainder instruction itself overflows
        // for the minimum value, whose quotient by -1 cannot be represented.
        public int? Modulo(int? left, int? right)
        {
            if (left == null || right == null) return null;
            else if (right.Value == 0) return null;
            else if (right.Value == -1) return 0;
            else return left.Value % right.Value;
        }

        public long? Modulo(long? left, long? right)
        {
            if (left == null || right == null) return null;
            else if (right.Value == 0) return null;
            else if (right.Value == -1) return 0;
            else return left.Value % right.Value;
        }

        public decimal? Modulo(decimal? left, decimal? right)
        {
            if (left == null || right == null) return null;
            else if (right.Value == 0) return null;
            else return left.Value % right.Value;
        }

        public CqlQuantity? Modulo(CqlQuantity left, CqlQuantity right)
        {
            if (left == null || right == null)
                return null;
            else if (left.value == null || right.value == null)
                return null;
            else if (right.value == 0m)
                return null;
            else if (left.unit != right.unit)
            {
                string leftUnit = left.unit ?? string.Empty;
                string rightUnit = right.unit ?? string.Empty;
                if (UcumConversionExtensions.AreSameCqlCalendarUnit(leftUnit, rightUnit))
                    return new CqlQuantity(Modulo(left.value, right.value), left.unit);

                // A right operand without a unit divides the left operand as a plain number, as in TruncatedDivide.
                if (rightUnit == UCUMUnits.Default)
                    return new CqlQuantity(Modulo(left.value, right.value), left.unit);

                // The remainder is in the most granular unit of the operands, as the results of Add and Subtract are.
                if (TryGetMostGranularUnit(leftUnit, rightUnit, out var resultUnit)
                    && TryGetValueInUnit(left, resultUnit, out var leftValue)
                    && TryGetValueInUnit(right, resultUnit, out var rightValue))
                {
                    return new CqlQuantity(Modulo(leftValue, rightValue), resultUnit);
                }

                return null;
            }
            else
                return new CqlQuantity(Modulo(left.value, right.value), left.unit);

            bool TryGetValueInUnit(CqlQuantity quantity, string unit, out decimal value)
            {
                value = default;
                if (quantity.unit == unit)
                    value = quantity.value!.Value;
                else if (quantity.TryConvert(unit, MetricService, out var converted) && converted?.value is { } convertedValue)
                    value = convertedValue;
                else
                    return false;

                return true;
            }
        }
        #endregion

        #region Multiply
        public int? Multiply(int? left, int? right)
        {
            if (left == null || right == null) return null;
            else return OverflowGuard.Multiply(left.Value, right.Value) ?? Overflowed<int?>(new { left, right }, "CqlOperators.ArithmeticOperators.Multiply", "type integer multiplication");
        }

        public long? Multiply(long? left, long? right)
        {
            if (left == null || right == null) return null;
            else return OverflowGuard.Multiply(left.Value, right.Value) ?? Overflowed<long?>(new { left, right }, "CqlOperators.ArithmeticOperators.Multiply", "type long multiplication");
        }
        public decimal? Multiply(decimal? left, decimal? right)
        {
            if (left == null || right == null) return null;
            else return NullWhenUnderflowed(OverflowGuard.Multiply(left.Value, right.Value), isZero: left == 0m || right == 0m) ?? Overflowed<decimal?>(new { left, right }, "CqlOperators.ArithmeticOperators.Multiply", "type decimal multiplication");
        }

        public CqlQuantity? Multiply(CqlQuantity? left, CqlQuantity? right)
        {
            if (left == null || right == null)
                return null;
            else if (left.value == null || right.value == null)
                return null;
            else if (left.unit == null || right.unit == null)
                return null;
            else if (left.unit == UCUMUnits.Default && right.unit == UCUMUnits.Default)
                return QuantityOrNull(Multiply(left.value, right.value), UCUMUnits.Default);
            else if (left.unit == UCUMUnits.Default)
                return QuantityOrNull(Multiply(left.value, right.value), right.unit);
            else if (right.unit == UCUMUnits.Default)
                return QuantityOrNull(Multiply(left.value, right.value), left.unit);
            else
                return TryUcumBinaryOp(left.value.Value, left.unit, right.value.Value, right.unit, MetricServiceExtensions.TryMultiply, "Multiply");
        }
        #endregion

        #region Negate

        public int? Negate(int? argument)
        {
            if (argument == null)
                return null;
            return OverflowGuard.Negate(argument.Value) ?? Overflowed<int?>(new { argument }, "CqlOperators.ArithmeticOperators.Negate", "type integer negation");
        }

        public long? Negate(long? argument)
        {
            if (argument == null)
                return null;
            return OverflowGuard.Negate(argument.Value) ?? Overflowed<long?>(new { argument }, "CqlOperators.ArithmeticOperators.Negate", "type long negation");
        }
        public decimal? Negate(decimal? argument)
        {
            if (argument == null) return null;
            return argument.Value * -1;
        }

        public CqlQuantity? Negate(CqlQuantity? argument)
        {
            if (argument == null)
                return null;
            else if (argument.value == null)
                return null;
            else
                return new CqlQuantity(Negate(argument.value), argument.unit);
        }
        #endregion

        #region Precision

        public int? Precision(decimal? argument)
        {
            if (argument == null) return null;
            else
            {
                string val = argument.Value.ToString(CultureInfo.InvariantCulture);
                int ret = val.Length - (val.IndexOf(".") + 1);
                if (ret <= 0) return 0;
                else return ret;
            }
        }

        public int? Precision(CqlDate? argument)
        {
            if (argument == null)
                return null;
            switch (argument.Value.Precision)
            {

                case Iso8601.DateTimePrecision.Year:
                    return 4;
                case Iso8601.DateTimePrecision.Month:
                    return 6;
                case Iso8601.DateTimePrecision.Day:
                    return 8;
                case Iso8601.DateTimePrecision.Unknown:
                default:
                    return null;

            }
        }
        public int? Precision(CqlDateTime? argument)
        {
            if (argument == null)
                return null;
            switch (argument.Value.Precision)
            {
                case Iso8601.DateTimePrecision.Year:
                    return 4;
                case Iso8601.DateTimePrecision.Month:
                    return 6;
                case Iso8601.DateTimePrecision.Day:
                    return 8;
                case Iso8601.DateTimePrecision.Hour:
                    return 10;
                case Iso8601.DateTimePrecision.Minute:
                    return 12;
                case Iso8601.DateTimePrecision.Second:
                    return 14;
                case Iso8601.DateTimePrecision.Millisecond:
                    return 17;
                case Iso8601.DateTimePrecision.Unknown:
                default:
                    return null;

            }
        }
        public int? Precision(CqlTime? argument)
        {
            if (argument == null)
                return null;
            switch (argument.Value.Precision)
            {

                case Iso8601.DateTimePrecision.Hour:
                    return 2;
                case Iso8601.DateTimePrecision.Minute:
                    return 4;
                case Iso8601.DateTimePrecision.Second:
                    return 6;
                case Iso8601.DateTimePrecision.Millisecond:
                    return 9;
                case Iso8601.DateTimePrecision.Unknown:
                case Iso8601.DateTimePrecision.Year:
                case Iso8601.DateTimePrecision.Month:
                case Iso8601.DateTimePrecision.Day:
                default:
                    return null;
            }
        }

        #endregion

        #region Predecessor

        public int? Predecessor(int? argument)
        {
            // The predecessor of the minimum value cannot be represented, so it is null.
            if (argument == null || argument == int.MinValue)
                return null;
            else return argument - 1;
        }

        public long? Predecessor(long? argument)
        {
            if (argument == null || argument == long.MinValue)
                return null;
            else return argument - 1;
        }
        public decimal? Predecessor(decimal? argument)
        {
            // At or below the minimum there is no predecessor; above the maximum a value can be too large to hold
            // the step, and a result that is not smaller is no predecessor either.
            if (argument == null || argument <= MinDecimalValue)
                return null;
            else return argument - MinDecimalPrecisionValue is { } result && result < argument ? result : null;
        }
        public CqlQuantity? Predecessor(CqlQuantity? argument)
        {
            if (argument == null)
                return null;
            else if (argument.value == null)
                return null;
            else
                // A null value means the predecessor cannot be represented, so the quantity is null too.
                return Predecessor(argument.value) is { } value ? new CqlQuantity(value, argument.unit) : null;
        }

        public CqlDate? Predecessor(CqlDate? argument) => argument == null ? null : argument!.Predecessor();

        public CqlDateTime? Predecessor(CqlDateTime? argument) => argument == null ? null : argument!.Predecessor();

        public CqlTime? Predecessor(CqlTime? argument) => argument == null ? null : argument!.Predecessor();

        #endregion

        #region Power

        public int? Power(int? argument, int? exponent)
        {
            if (argument == null || exponent == null) return null;
            return WholeNumberPower(argument.Value, exponent.Value) ?? Overflowed<int?>(new { argument, exponent }, "CqlOperators.ArithmeticOperators.Power", "type integer power");
        }

        public long? Power(long? argument, long? exponent)
        {
            if (argument == null || exponent == null) return null;
            return WholeNumberPower(argument.Value, exponent.Value) ?? Overflowed<long?>(new { argument, exponent }, "CqlOperators.ArithmeticOperators.Power", "type long power");
        }

        public decimal? Power(decimal? argument, decimal? exponent)
        {
            if (argument == null || exponent == null) return null;

            // A whole number raised to a whole number of zero or more is multiplied out, so that a result of more
            // than 15 digits keeps them. Math.Pow computes in double.
            if (exponent >= 0 && decimal.IsInteger(argument.Value) && decimal.IsInteger(exponent.Value))
                return RaiseToWholeNumber(decimal.Truncate(argument.Value), new BigInteger(exponent.Value))
                       ?? Overflowed<decimal?>(new { argument, exponent }, "CqlOperators.ArithmeticOperators.Power", "type decimal power");

            var result = Math.Pow((double)argument, (double)exponent);
            return NullWhenUnderflowed(OverflowGuard.ToDecimal(result), isZero: argument == 0m) ?? Overflowed<decimal?>(new { argument, exponent, result }, "CqlOperators.ArithmeticOperators.Power", "type decimal power");
        }

        /// <summary>
        /// <paramref name="argument"/> raised to <paramref name="exponent"/>, computed in <typeparamref name="T"/>
        /// without rounding. The result is <see langword="null"/> when <typeparamref name="T"/> cannot hold it: when
        /// it is outside the range of <typeparamref name="T"/>, or when <paramref name="exponent"/> is negative and
        /// the result is a fraction or a division by zero. CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section
        /// "Power": "If the result of the operation cannot be represented, the result is null."
        /// </summary>
        private static T? WholeNumberPower<T>(T argument, T exponent) where T : struct, IBinaryInteger<T> =>
            T.IsNegative(exponent)
                // 1 / argument^n is a whole number only for 1 and -1.
                ? argument == T.One ? T.One
                    : argument == -T.One ? T.IsOddInteger(exponent) ? argument : T.One
                    : null
                : RaiseToWholeNumber(argument, exponent);

        /// <summary>
        /// <paramref name="argument"/> raised to <paramref name="exponent"/>, which is zero or more, by repeated
        /// squaring. The result is <see langword="null"/> when it is outside the range of <typeparamref name="T"/>.
        /// </summary>
        private static T? RaiseToWholeNumber<T, TExponent>(T argument, TExponent exponent)
            where T : struct, INumber<T>
            where TExponent : struct, IBinaryInteger<TExponent>
        {
            var result = T.One;
            var factor = argument;
            var remaining = exponent;
            while (true)
            {
                if (TExponent.IsOddInteger(remaining))
                {
                    if (OverflowGuard.Multiply(result, factor) is not { } product) return null;
                    result = product;
                }

                remaining >>= 1;
                if (TExponent.IsZero(remaining)) return result;

                // A higher bit of the exponent is set, so the result holds this square as a factor: when the
                // square is out of range, the result is too.
                if (OverflowGuard.Multiply(factor, factor) is not { } square) return null;
                factor = square;
            }
        }

        #endregion

        #region Round

        /// <summary>The most decimals a <see cref="decimal"/> holds; rounding to more leaves every value unchanged.</summary>
        private const int MaxDecimalScale = 28;

        public decimal? Round(decimal? argument, int? precision)
        {
            if (argument == null) return null;
            var decimals = precision ?? 0;
            // A negative number of decimals has no rounding defined for it, so the operation cannot be performed.
            if (decimals < 0) return null;
            if (decimals > MaxDecimalScale) return argument;
            return Math.Round(argument.Value, decimals, MidpointRounding.AwayFromZero);
        }

        #endregion

        #region Subtract

        public int? Subtract(int? left, int? right)
        {
            if (left == null || right == null) return null;
            return OverflowGuard.Subtract(left.Value, right.Value) ?? Overflowed<int?>(new { left, right }, "CqlOperators.ArithmeticOperators.Subtract", "type integer subtraction");
        }

        public long? Subtract(long? left, long? right)
        {
            if (left == null || right == null) return null;
            return OverflowGuard.Subtract(left.Value, right.Value) ?? Overflowed<long?>(new { left, right }, "CqlOperators.ArithmeticOperators.Subtract", "type long subtraction");
        }
        public decimal? Subtract(decimal? left, decimal? right)
        {
            if (left == null || right == null) return null;
            return OverflowGuard.Subtract(left.Value, right.Value) ?? Overflowed<decimal?>(new { left, right }, "CqlOperators.ArithmeticOperators.Subtract", "type decimal subtraction");
        }

        public CqlQuantity? Subtract(CqlQuantity? left, CqlQuantity? right)
        {
            if (left == null || right == null)
                return null;
            else if (left.value == null || right.value == null)
                return null;
            else if (left.unit != right.unit)
            {
                string leftUnit = left.unit ?? string.Empty;
                string rightUnit = right.unit ?? string.Empty;

                // CQL treats singular/plural calendar duration units as equivalent (e.g. day/days)
                if (UcumConversionExtensions.AreSameCqlCalendarUnit(leftUnit, rightUnit))
                    return QuantityOrNull(Subtract(left.value, right.value), left.unit);

                return TryUcumBinaryOp(
                    left.value.Value,
                    leftUnit,
                    right.value.Value,
                    rightUnit,
                    MetricServiceExtensions.TrySubtract,
                    "Subtract",
                    preferMostGranularResultUnit: true);
            }
            else return QuantityOrNull(Subtract(left.value, right.value), left.unit);
        }

        private delegate bool MetricBinaryOp(
            IMetricService service,
            (decimal value, string unit, string? codesystem) q1,
            (decimal value, string unit, string? codesystem) q2,
            out (decimal value, string unit, string? codesystem)? result);

        private CqlQuantity? TryUcumBinaryOp(
            decimal leftValue, string leftUnit,
            decimal rightValue, string rightUnit,
            MetricBinaryOp tryOp,
            string opName,
            bool preferMostGranularResultUnit = false)
        {
            try
            {
                if (tryOp(MetricService,
                        (leftValue, leftUnit, UcumConversionExtensions.UcumSystemUrl),
                        (rightValue, rightUnit, UcumConversionExtensions.UcumSystemUrl),
                        out var result))
                {
                    if (preferMostGranularResultUnit
                        && TryExpressResultInMostGranularUnit(result!.Value, leftUnit, rightUnit, out var granularResult))
                    {
                        result = granularResult;
                    }

                    return new CqlQuantity(result!.Value.Item1, result.Value.Item2);
                }
            }
            catch (NotImplementedException)
            {
                throw new NotSupportedException(
                    $"The configured IMetricService does not implement {opName} for units {leftUnit} and {rightUnit}. Inject a full IMetricService implementation to enable cross-unit arithmetic.");
            }
            catch (OverflowException)
            {
                // The metric service scales each value to its unit's base, which can leave the range of Decimal; the
                // overflow happens inside the service, so it cannot be ruled out up front.
                return Overflowed<CqlQuantity>(new { leftValue, leftUnit, rightValue, rightUnit }, $"CqlOperators.ArithmeticOperators.{opName}", "type quantity unit conversion");
            }

            return null;
        }

        private bool TryExpressResultInMostGranularUnit(
            (decimal value, string unit, string? codesystem) result,
            string leftUnit,
            string rightUnit,
            out (decimal value, string unit, string? codesystem) convertedResult)
        {
            convertedResult = result;

            if (leftUnit == rightUnit || !TryGetMostGranularUnit(leftUnit, rightUnit, out var targetUnit))
                return false;

            if (MetricServiceExtensions.TryConvertTo(MetricService, result, targetUnit, out var converted))
            {
                convertedResult = converted!.Value;
                return true;
            }

            return false;
        }

        private bool TryGetMostGranularUnit(string leftUnit, string rightUnit, [NotNullWhen(true)] out string? mostGranularUnit)
        {
            mostGranularUnit = null;

            if (!MetricServiceExtensions.TryCanonicalize(MetricService, (1m, leftUnit, UcumConversionExtensions.UcumSystemUrl), out var canonicalLeft)
                || !MetricServiceExtensions.TryCanonicalize(MetricService, (1m, rightUnit, UcumConversionExtensions.UcumSystemUrl), out var canonicalRight)
                || canonicalLeft!.Value.Item2 != canonicalRight!.Value.Item2)
            {
                return false;
            }

            mostGranularUnit = canonicalLeft.Value.Item1 <= canonicalRight.Value.Item1 ? leftUnit : rightUnit;
            return true;
        }

        #endregion

        #region Successor

        public int? Successor(int? argument)
        {
            // The successor of the maximum value cannot be represented, so it is null.
            if (argument == null || argument == int.MaxValue)
                return null;
            else return argument + 1;
        }

        public long? Successor(long? argument)
        {
            if (argument == null || argument == long.MaxValue)
                return null;
            else return argument + 1;
        }
        public decimal? Successor(decimal? argument)
        {
            // At or above the maximum there is no successor; below the minimum a value can be too large to hold
            // the step, and a result that is not greater is no successor either.
            if (argument == null || argument >= MaxDecimalValue)
                return null;
            else return argument + MinDecimalPrecisionValue is { } result && result > argument ? result : null;
        }
        public CqlQuantity? Successor(CqlQuantity? argument)
        {
            if (argument == null)
                return null;
            else if (argument.value == null)
                return null;
            else
                // A null value means the successor cannot be represented, so the quantity is null too.
                return Successor(argument.value) is { } value ? new CqlQuantity(value, argument.unit) : null;
        }

        public CqlDate? Successor(CqlDate? argument) => argument == null ? null : argument.Successor();

        public CqlDateTime? Successor(CqlDateTime? argument) => argument == null ? null : argument.Successor();

        public CqlTime? Successor(CqlTime? argument) => argument == null ? null : argument.Successor();

        #endregion

        #region Truncate

        public int? Truncate(int? argument) => argument;
        public long? Truncate(long? argument) => argument;

        public int? Truncate(decimal? argument)
        {
            if (argument == null)
                return null;
            else
                return OverflowGuard.ToInt32(argument.Value) ?? Overflowed<int?>(new { argument }, "CqlOperators.ArithmeticOperators.Truncate", "type integer truncation");
        }

        #endregion

        #region Truncated Divide

        public int? TruncatedDivide(int? left, int? right)
        {
            if (left == null || right == null || right == 0)
                return null;
            else
                return OverflowGuard.TruncatedDivide(left.Value, right.Value) ?? Overflowed<int?>(new { left, right }, "CqlOperators.ArithmeticOperators.TruncatedDivide", "type integer division");
        }
        public long? TruncatedDivide(long? left, long? right)
        {
            if (left == null || right == null || right == 0)
                return null;
            else
                return OverflowGuard.TruncatedDivide(left.Value, right.Value) ?? Overflowed<long?>(new { left, right }, "CqlOperators.ArithmeticOperators.TruncatedDivide", "type long division");
        }
        public decimal? TruncatedDivide(decimal? left, decimal? right)
        {
            if (left == null || right == null || right == 0m)
                return null;
            else if (Math.Abs(left.Value) < Math.Abs(right.Value))
            {
                // A quotient below one in magnitude truncates to zero, also when it is too small to represent.
                return 0m;
            }
            else
                return OverflowGuard.Divide(left.Value, right.Value) is { } quotient
                    ? Math.Truncate(quotient)
                    : Overflowed<decimal?>(new { left, right }, "CqlOperators.ArithmeticOperators.TruncatedDivide", "type decimal division");
        }
        public CqlQuantity? TruncatedDivide(CqlQuantity? left, CqlQuantity? right)
        {
            if (left == null || right == null)
                return null;
            else if (left.value == null || right.value == null || right.value == 0m)
                return null;
            else if (left.unit == null || right.unit == null)
                return null;
            else if (left.unit == right.unit)
                return QuantityOrNull(TruncatedDivide(left.value.Value, right.value.Value), UCUMUnits.Default);
            else if (right.unit == UCUMUnits.Default)
                return QuantityOrNull(TruncatedDivide(left.value.Value, right.value.Value), left.unit);
            else
            {
                var divided = TryUcumBinaryOp(left.value.Value, left.unit, right.value.Value, right.unit, MetricServiceExtensions.TryDivide, "TruncatedDivide");
                if (divided?.value == null)
                    return null;

                return new CqlQuantity(Math.Truncate(divided.value.Value), divided.unit);
            }
        }
        #endregion

        #region Uncertainty

        public CqlUncertain<int>? Abs(CqlUncertain<int>? argument)
        {
            if (argument is not { } value || value.Low >= 0)
                return argument;

            if (CqlUncertain<int>.Negate(value) is not { } negated)
                return Overflowed<CqlUncertain<int>?>(new { argument }, "CqlOperators.ArithmeticOperators.Abs", "type uncertain integer absolute value");

            // A range across zero has zero for its least absolute value.
            return value.High <= 0 ? negated : new CqlUncertain<int>(0, Math.Max(negated.High, value.High));
        }

        public CqlUncertain<int>? Add(CqlUncertain<int>? left, CqlUncertain<int>? right)
        {
            if (left == null || right == null) return null;
            return CqlUncertain<int>.Add(left.Value, right.Value) ?? Overflowed<CqlUncertain<int>?>(new { left, right }, "CqlOperators.ArithmeticOperators.Add", "type uncertain integer addition");
        }

        /// <summary>
        /// The remainder of the two values, or null when either is not certain. The remainders of a range are not a range
        /// in general.
        /// </summary>
        public int? Modulo(CqlUncertain<int>? left, CqlUncertain<int>? right) =>
            Modulo(left?.CertainValue, right?.CertainValue);

        public CqlUncertain<int>? Multiply(CqlUncertain<int>? left, CqlUncertain<int>? right)
        {
            if (left == null || right == null) return null;
            return CqlUncertain<int>.Multiply(left.Value, right.Value) ?? Overflowed<CqlUncertain<int>?>(new { left, right }, "CqlOperators.ArithmeticOperators.Multiply", "type uncertain integer multiplication");
        }

        public CqlUncertain<int>? Negate(CqlUncertain<int>? argument)
        {
            if (argument == null) return null;
            return CqlUncertain<int>.Negate(argument.Value) ?? Overflowed<CqlUncertain<int>?>(new { argument }, "CqlOperators.ArithmeticOperators.Negate", "type uncertain integer negation");
        }

        public CqlUncertain<int>? Subtract(CqlUncertain<int>? left, CqlUncertain<int>? right)
        {
            if (left == null || right == null) return null;
            return CqlUncertain<int>.Subtract(left.Value, right.Value) ?? Overflowed<CqlUncertain<int>?>(new { left, right }, "CqlOperators.ArithmeticOperators.Subtract", "type uncertain integer subtraction");
        }

        /// <summary>
        /// The range from the least to the greatest quotient, or null when the divisor can be zero. For a divisor of one
        /// sign, the quotient only rises or only falls with either operand, so the least and the greatest are quotients
        /// of the ends.
        /// </summary>
        public CqlUncertain<int>? TruncatedDivide(CqlUncertain<int>? left, CqlUncertain<int>? right)
        {
            if (left is not { } l || right is not { } r || r is { Low: <= 0, High: >= 0 })
                return null;

            if (OverflowGuard.TruncatedDivide(l.Low, r.Low) is not { } lowLow
                || OverflowGuard.TruncatedDivide(l.Low, r.High) is not { } lowHigh
                || OverflowGuard.TruncatedDivide(l.High, r.Low) is not { } highLow
                || OverflowGuard.TruncatedDivide(l.High, r.High) is not { } highHigh)
                return Overflowed<CqlUncertain<int>?>(new { left, right }, "CqlOperators.ArithmeticOperators.TruncatedDivide", "type uncertain integer division");

            return new CqlUncertain<int>(
                Math.Min(Math.Min(lowLow, lowHigh), Math.Min(highLow, highHigh)),
                Math.Max(Math.Max(lowLow, lowHigh), Math.Max(highLow, highHigh)));
        }

        #endregion
    }
}
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
