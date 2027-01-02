/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Numerics;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Comparers;

partial class CqlComparers
{
    /// <summary>
    /// Compares an uncertainty with another uncertainty or with a point value of the same point type.
    /// </summary>
    /// <remarks>
    /// An uncertainty of width zero "must be treated as equivalent to the point value" (CQL 1.5.3 Errata 2, Language
    /// Semantics, "Uncertainty"), so two values that are both certain are compared, tested for equivalence and hashed
    /// as their point values, by the comparer registered for the point type. When either is wider, the comparison
    /// methods of <see cref="CqlUncertain{T}"/> decide. A single order cannot tell that ranges which touch at one end
    /// are known to be less than or equal, so the comparison of such ranges is unknown, and the comparison operators
    /// ask <see cref="UncertainComparison"/>.
    /// </remarks>
    private class CqlUncertainCqlComparer<T>(CqlComparers pointComparer) :
        CqlComparer<object>
        where T : struct, INumber<T>
    {
        /// <summary>The same range twice is not known to be the same value.</summary>
        protected override bool DefaultEqualityImpliesEquality => false;

        /// <inheritdoc />
        public override bool IsKnownToEqualItself(object value) =>
            value is not CqlUncertain<T> { IsCertain: false };

        /// <inheritdoc cref="DefaultEqualityImpliesEquality"/>
        protected override bool DefaultEqualityImpliesEquivalence => false;

        /// <inheritdoc />
        protected override bool CanCompare(object x, object y) =>
            x is CqlUncertain<T> or T && y is CqlUncertain<T> or T;

        /// <inheritdoc />
        protected override int? CompareValues(object x, object y, string? precision)
        {
            if (!CanCompare(x, y))
                return null;

            var (left, right) = (ToUncertain(x), ToUncertain(y));
            if (left.CertainValue is { } leftPoint && right.CertainValue is { } rightPoint)
                return pointComparer.Compare(leftPoint, rightPoint, precision);

            return UncertainComparison.Compare(left, right);
        }

        /// <inheritdoc />
        protected override bool? EqualsValues(object x, object y, string? precision) =>
            CanCompare(x, y) ? CqlComparisonToEquals(CompareValues(x, y, precision)) : false;

        /// <summary>
        /// Values are equivalent when both are certain and their point values are equivalent. A value that is not
        /// certain is not known to be the same as any other.
        /// </summary>
        protected override bool EquivalentValues(object x, object y, string? precision) =>
            CanCompare(x, y)
            && ToUncertain(x).CertainValue is { } left
            && ToUncertain(y).CertainValue is { } right
            && pointComparer.Equivalent(left, right, precision);

        /// <summary>
        /// A certain value has the hash code of its point value. A wider one equals no value, so any hash code agrees with
        /// equality; that of its range keeps different ranges apart. The hash code of the instance would not do, since a
        /// tuple boxes its element again each time it is read, which gives one tuple a different hash code every time.
        /// </summary>
        protected override int GetHashCodeValue(object value)
        {
            var uncertain = ToUncertain(value);
            return uncertain.CertainValue is { } point
                ? pointComparer.GetHashCode(point)
                : HashCode.Combine(uncertain.Low, uncertain.High);
        }

        private static CqlUncertain<T> ToUncertain(object value) =>
            value is CqlUncertain<T> uncertain ? uncertain : (T)value;
    }
}
