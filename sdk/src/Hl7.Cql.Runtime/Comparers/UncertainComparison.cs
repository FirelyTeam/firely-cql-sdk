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

/// <summary>
/// Compares an uncertainty with another one or with an Integer, for two values that the comparer gives no order. Ranges
/// that touch at one end have none, and still <c>[5, 10] &lt;= 10</c> is true and <c>[17, 44] &gt; 44</c> is false.
/// </summary>
/// <remarks>
/// The comparison methods of <see cref="CqlUncertain{T}"/> decide, as they do for the comparer. The result is
/// <see langword="null"/> when they leave it unknown, for two certain values, whose order is that of the comparer
/// registered for Integer, and for any other values.
/// </remarks>
internal static class UncertainComparison
{
    /// <summary>Whether <paramref name="left"/> is less than <paramref name="right"/>.</summary>
    public static bool? Less(object left, object right) =>
        Operands(left, right) is var (l, r) ? CqlUncertain<int>.Less(l, r) : null;

    /// <summary>Whether <paramref name="left"/> is less than or equal to <paramref name="right"/>.</summary>
    public static bool? LessOrEqual(object left, object right) =>
        Operands(left, right) is var (l, r) ? CqlUncertain<int>.LessOrEqual(l, r) : null;

    /// <summary>Whether <paramref name="left"/> is greater than <paramref name="right"/>.</summary>
    public static bool? Greater(object left, object right) => Less(right, left);

    /// <summary>Whether <paramref name="left"/> is greater than or equal to <paramref name="right"/>.</summary>
    public static bool? GreaterOrEqual(object left, object right) => LessOrEqual(right, left);

    /// <summary>
    /// The order of the two ranges, by their low ends and then by their high ends, or <see langword="null"/> when there
    /// is no uncertainty to order. A range whose every value is less than those of another one comes before it.
    /// </summary>
    public static int? CompareRanges(object left, object right) =>
        Operands(left, right) is var (l, r) ? (l.Low, l.High).CompareTo((r.Low, r.High)) : null;

    /// <summary>
    /// The order of two values: negative when <paramref name="left"/> is known to be less, positive when it is known to be
    /// greater, zero when both are certain and equal, otherwise <see langword="null"/>.
    /// </summary>
    public static int? Compare<T>(CqlUncertain<T> left, CqlUncertain<T> right)
        where T : struct, INumber<T> =>
        CqlUncertain<T>.Less(left, right) == true ? -1
        : CqlUncertain<T>.Greater(left, right) == true ? 1
        : CqlUncertain<T>.Equal(left, right) == true ? 0
        : null;

    /// <summary>
    /// Whether one of the values is an uncertainty and the other an Integer, and both of them as uncertainties.
    /// </summary>
    public static bool AreUncertaintyAndPoint(object x, object y, out CqlUncertain<int> left, out CqlUncertain<int> right)
    {
        (left, right) = (default, default);
        if (x is CqlUncertain<int> uncertainLeft && y is int pointRight)
            (left, right) = (uncertainLeft, pointRight);
        else if (x is int pointLeft && y is CqlUncertain<int> uncertainRight)
            (left, right) = (pointLeft, uncertainRight);
        else
            return false;

        return true;
    }

    private static (CqlUncertain<int> Left, CqlUncertain<int> Right)? Operands(object left, object right) =>
        AsUncertain(left) is { } l && AsUncertain(right) is { } r && !(l.IsCertain && r.IsCertain) ? (l, r) : null;

    private static CqlUncertain<int>? AsUncertain(object value) =>
        value switch
        {
            CqlUncertain<int> uncertain => uncertain,
            int point                   => point,
            _                           => null,
        };
}
