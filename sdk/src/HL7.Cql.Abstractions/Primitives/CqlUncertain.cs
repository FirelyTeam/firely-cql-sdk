/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Primitives
{
    /// <summary>
    /// An uncertainty: some value between <see cref="Low"/> and <see cref="High"/>, both included.
    /// </summary>
    /// <remarks>
    /// "Formally, an uncertainty is a closed interval over a given point type, with specific semantics defined for
    /// comparison operators." (CQL Language Semantics, "Uncertainty"). It is what a duration or a difference between
    /// date and time values is when a value leaves out a component the count depends on. An uncertainty of width
    /// zero "must be treated as equivalent to the point value", and a point value converts implicitly to one.
    /// <para>
    /// The comparisons of CQL are the three-valued methods <see cref="Equal"/>, <see cref="Less"/> and
    /// <see cref="LessOrEqual"/> and their counterparts. The equality of .NET, <c>==</c> and
    /// <see cref="IEquatable{T}.Equals(T)"/>, compares the two ends and tells whether two uncertainties are the same
    /// range, which is not whether the values they stand for are equal.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The point type.</typeparam>
    public readonly record struct CqlUncertain<T>
        where T : struct, INumber<T>
    {
        internal CqlUncertain(T low, T high)
        {
            if (low > high)
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The low end {low} is greater than the high end {high}."), nameof(low));

            Low = low;
            High = high;
        }

        /// <summary>The least value this uncertainty can stand for.</summary>
        public T Low { get; }

        /// <summary>The greatest value this uncertainty can stand for.</summary>
        public T High { get; }

        /// <summary>Whether this uncertainty has width zero, and so stands for one value.</summary>
        public bool IsCertain => Low == High;

        /// <summary>The value this uncertainty stands for when it has width zero, otherwise <see langword="null"/>.</summary>
        public T? CertainValue => IsCertain ? Low : null;

        /// <summary>Converts a point value to the uncertainty of width zero that stands for it.</summary>
        public static implicit operator CqlUncertain<T>(T value) => new(value, value);

        /// <summary>
        /// Whether the two values are equal: <see langword="true"/> when both are certain and the same,
        /// <see langword="false"/> when the ranges do not overlap, otherwise <see langword="null"/>.
        /// </summary>
        public static bool? Equal(CqlUncertain<T> left, CqlUncertain<T> right) =>
            left.Low <= right.High && left.High >= right.Low
                ? left.IsCertain && right.IsCertain ? true : null
                : false;

        /// <summary>
        /// Whether <paramref name="left"/> is less than <paramref name="right"/>: <see langword="true"/> when every
        /// value of the one is less than every value of the other, <see langword="false"/> when none is, otherwise
        /// <see langword="null"/>.
        /// </summary>
        public static bool? Less(CqlUncertain<T> left, CqlUncertain<T> right) =>
            left.High < right.Low ? true
            : left.Low >= right.High ? false
            : null;

        /// <summary>
        /// Whether <paramref name="left"/> is less than or equal to <paramref name="right"/>: <see langword="true"/>
        /// when every value of the one is less than or equal to every value of the other, <see langword="false"/> when
        /// none is, otherwise <see langword="null"/>.
        /// </summary>
        public static bool? LessOrEqual(CqlUncertain<T> left, CqlUncertain<T> right) =>
            left.High <= right.Low ? true
            : left.Low > right.High ? false
            : null;

        /// <summary>Whether <paramref name="left"/> is greater than <paramref name="right"/>, as <see cref="Less"/> with the arguments exchanged.</summary>
        public static bool? Greater(CqlUncertain<T> left, CqlUncertain<T> right) => Less(right, left);

        /// <summary>Whether <paramref name="left"/> is greater than or equal to <paramref name="right"/>, as <see cref="LessOrEqual"/> with the arguments exchanged.</summary>
        public static bool? GreaterOrEqual(CqlUncertain<T> left, CqlUncertain<T> right) => LessOrEqual(right, left);

        /// <summary>
        /// The sum: the range from the sum of the low ends to the sum of the high ends, or <see langword="null"/>
        /// when an end is outside the range of <typeparamref name="T"/>.
        /// </summary>
        public static CqlUncertain<T>? Add(CqlUncertain<T> left, CqlUncertain<T> right) =>
            between(OverflowGuard.Add(left.Low, right.Low), OverflowGuard.Add(left.High, right.High));

        /// <summary>
        /// The difference: the range from the low end less the other high end to the high end less the other low end,
        /// or <see langword="null"/> when an end is outside the range of <typeparamref name="T"/>.
        /// </summary>
        public static CqlUncertain<T>? Subtract(CqlUncertain<T> left, CqlUncertain<T> right) =>
            between(OverflowGuard.Subtract(left.Low, right.High), OverflowGuard.Subtract(left.High, right.Low));

        /// <summary>
        /// The product: the range from the least to the greatest product of an end of the one and an end of the
        /// other, or <see langword="null"/> when a product is outside the range of <typeparamref name="T"/>.
        /// </summary>
        public static CqlUncertain<T>? Multiply(CqlUncertain<T> left, CqlUncertain<T> right)
        {
            if (OverflowGuard.Multiply(left.Low, right.Low) is not { } lowLow
                || OverflowGuard.Multiply(left.Low, right.High) is not { } lowHigh
                || OverflowGuard.Multiply(left.High, right.Low) is not { } highLow
                || OverflowGuard.Multiply(left.High, right.High) is not { } highHigh)
                return null;

            return new(
                T.Min(T.Min(lowLow, lowHigh), T.Min(highLow, highHigh)),
                T.Max(T.Max(lowLow, lowHigh), T.Max(highLow, highHigh)));
        }

        /// <summary>
        /// The negation: the range from the negated high end to the negated low end, or <see langword="null"/> when
        /// an end is outside the range of <typeparamref name="T"/>.
        /// </summary>
        public static CqlUncertain<T>? Negate(CqlUncertain<T> value) =>
            between(OverflowGuard.Negate(value.High), OverflowGuard.Negate(value.Low));

        /// <summary>The value when certain, otherwise both ends, as <c>uncertainty[low, high]</c>.</summary>
        public override string ToString() =>
            IsCertain
                ? string.Create(CultureInfo.InvariantCulture, $"{Low}")
                : string.Create(CultureInfo.InvariantCulture, $"uncertainty[{Low}, {High}]");

        private static CqlUncertain<T>? between(T? low, T? high) =>
            low is { } lowEnd && high is { } highEnd ? new(lowEnd, highEnd) : null;
    }
}
