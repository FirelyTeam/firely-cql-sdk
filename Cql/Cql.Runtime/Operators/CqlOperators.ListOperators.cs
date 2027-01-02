#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2023, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Numerics;
using System.Runtime.InteropServices;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Comparers;
using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;
using Hl7.Cql.ValueSets;

namespace Hl7.Cql.Operators
{
    internal partial class CqlOperators
    {
        #region AnyRelated

        /// <summary>
        /// Evaluates the <c>such that</c> condition of a query relationship clause against its
        /// related list: returns <see langword="true"/> when <paramref name="suchThat"/> is
        /// <see langword="true"/> for at least one element of <paramref name="related"/>, and
        /// <see langword="false"/> otherwise. A <c>with</c> clause keeps a source element exactly
        /// when this is <see langword="true"/>, a <c>without</c> clause exactly when it is
        /// <see langword="false"/>. Never returns <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A null element of <paramref name="related"/> is an element like any other: it is passed
        /// to <paramref name="suchThat"/> and satisfies the clause whenever that returns
        /// <see langword="true"/>. ELM logical specification, "With": <i>"The With clause restricts
        /// the elements of a given source to only those elements that have elements in the related
        /// source that satisfy the suchThat condition."</i> This is where the operator differs from
        /// <c>Exists(Where(related, suchThat))</c> and its fused form <see cref="WhereAny{T}"/>,
        /// which implement <c>exists (X where c)</c> and therefore ignore null elements.
        /// </para>
        /// <para>
        /// A null <paramref name="related"/> list has no elements, so nothing satisfies the clause
        /// and the result is <see langword="false"/>.
        /// </para>
        /// <para>
        /// <paramref name="suchThat"/> is evaluated for every element, with no early exit after the
        /// first match, so its <see cref="ICqlOperators.Message{T}"/> side effects are those of
        /// <c>Where</c> over the whole related list.
        /// </para>
        /// </remarks>
        public bool? AnyRelated<T>(IEnumerable<T>? related, Func<T, bool?> suchThat)
        {
            if (related == null)
                return false;

            var any = false;
            foreach (var element in related)
            {
                // No early exit: the predicate runs for every element, as Where would run it.
                if (suchThat(element) == true)
                    any = true;
            }
            return any;
        }

        #endregion

        #region Contains
        public bool? Contains<T>(IEnumerable<T?>? list, T? item)
        {
            if (list == null)
                return false;

            if (item is null)
            {
                foreach (var i in list)
                    if (i is null)
                        return true;
                return false;
            }

            foreach (var i in list.Cast<object?>())
                if (Comparer.Compare(item, i, null) == 0)
                    return true;
            return false;
        }
        #endregion

        #region Distinct

        /// <summary>
        /// The longest list whose duplicates are found by comparing hash codes pair by pair. A longer list goes
        /// through a hash set.
        /// </summary>
        private const int DistinctShortListLength = 16;

        public IEnumerable<T>? Distinct<T>(IEnumerable<T> source)
        {
            if (source == null)
                return null;

            // A list or an array that holds no duplicates is its own result.
            switch (source)
            {
                case T[] array when array.Length <= DistinctShortListLength:
                    return DistinctOfShortList(source, array);
                case List<T> list when list.Count <= DistinctShortListLength:
                    return DistinctOfShortList(source, CollectionsMarshal.AsSpan(list));
            }

            var result = new List<object?>();
            var seen = new HashSet<object>(EqualityComparer);
            var nullAdded = false;
            foreach (object? item in source)
            {
                if (item == null)
                {
                    if (!nullAdded)
                    {
                        result.Add(null);
                        nullAdded = true;
                    }
                }
                else if (seen.Add(item))
                {
                    result.Add(item);
                }
            }
            return result.CastToArray<object?, T>();
        }

        /// <summary>
        /// Removes the duplicates of a short list. Two elements are compared only when their hash codes are the
        /// same, as a hash set does, and the result is <paramref name="source"/> itself when it holds no duplicate.
        /// </summary>
        /// <remarks>
        /// Where the comparer has a quick hash code for an element, that one is computed first, and the full hash
        /// code only for the elements whose quick hash codes are the same.
        /// </remarks>
        /// <param name="source">The list or the array that <paramref name="items"/> are the elements of.</param>
        /// <param name="items">The elements, at most <see cref="DistinctShortListLength"/> of them.</param>
        private IEnumerable<T> DistinctOfShortList<T>(IEnumerable<T> source, ReadOnlySpan<T> items)
        {
            if (items.Length <= 1)
                return source;

            var equalityComparer = EqualityComparer;
            var quickHashCodes = Comparer as IQuickHashCodeProvider;
            Span<int> quick = stackalloc int[DistinctShortListLength];
            Span<int> full = stackalloc int[DistinctShortListLength];
            uint hasFull = 0;    // Bit i is set when full[i] holds the full hash code of items[i].
            uint duplicates = 0; // Bit i is set when items[i] is a duplicate of an earlier element.
            uint nulls = 0;      // Bit i is set when items[i] is null.

            for (var i = 0; i < items.Length; i++)
            {
                object? item = items[i];
                if (item == null)
                {
                    if (nulls != 0)
                        duplicates |= 1u << i;
                    nulls |= 1u << i;
                    continue;
                }

                // An element without a quick hash code takes its full hash code in its place.
                var isFull = true;
                var quickHashCode = quickHashCodes is null
                    ? equalityComparer.GetHashCode(item)
                    : quickHashCodes.GetQuickHashCode(item, out isFull);
                if (isFull)
                {
                    full[i] = quickHashCode;
                    hasFull |= 1u << i;
                }
                quick[i] = quickHashCode;

                var skipped = duplicates | nulls;
                for (var j = 0; j < i; j++)
                {
                    if (quick[j] != quickHashCode || (skipped & (1u << j)) != 0)
                        continue;

                    if ((hasFull & (1u << i)) == 0)
                    {
                        full[i] = equalityComparer.GetHashCode(item);
                        hasFull |= 1u << i;
                    }
                    if ((hasFull & (1u << j)) == 0)
                    {
                        full[j] = equalityComparer.GetHashCode(items[j]!);
                        hasFull |= 1u << j;
                    }

                    if (full[j] == full[i] && equalityComparer.Equals(items[j], item))
                    {
                        duplicates |= 1u << i;
                        break;
                    }
                }
            }

            if (duplicates == 0)
                return source;

            var result = new T[items.Length - BitOperations.PopCount(duplicates)];
            var next = 0;
            for (var i = 0; i < items.Length; i++)
            {
                if ((duplicates & (1u << i)) == 0)
                    result[next++] = items[i];
            }
            return result;
        }

        #endregion

        #region Equal

        // bool? ListEqual<T>(IEnumerable<T>? left, IEnumerable<T>? right) is located in CqlOperators.EqualityAndEquivalence.cs

        #endregion

        #region Equivalent

        // bool? Equivalent<T>(IEnumerable<T>? left, IEnumerable<T>? right) is located in CqlOperators.EqualityAndEquivalence.cs

        #endregion

        #region Except
        public IEnumerable<T>? Except<T>(IEnumerable<T>? left, IEnumerable<T>? right)
        {
            if (left == null)
                return null;

            // A null second list is treated as an empty one; Except still removes duplicates from the first.
            right ??= [];
            var except = left
                .Cast<object>()
                .Except(right.Cast<object>(), EqualityComparer)
                .Cast<T>()
                .ToList();
            return except;
        }

        #endregion

        #region Exists


        /// <summary>
        ///  The exists operator returns true if the list contains any non-null elements.
        ///  If the argument is null, the result is false.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="list"></param>
        /// <returns></returns>
        public bool? Exists<T>(IEnumerable<T> list)
        {
            if (list == null) return false;

            foreach (var elem in list)
            {
                if (elem != null)
                    return true;
            }

            return false;
        }


        #endregion

        #region Expand

        public IEnumerable<CqlInterval<CqlDate?>>? Expand(IEnumerable<CqlInterval<CqlDate?>?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            // An interval whose closed form lacks a boundary would contribute the whole domain, so it is left out before collapsing.
            var collapsed = Collapse(argument.Where(HasKnownBoundaries).ToList(), null)!;

            var expanded = new List<CqlInterval<CqlDate?>>();
            foreach (var item in collapsed)
            {
                if (item != null)
                {
                    // low is null and not closed or high is null and not closed
                    // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
                    // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
                    // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
                    // expensive to compute, and implementations are allowed to not return results for such an interval.
                    if ((item.low == null && !(item.lowClosed ?? false)) || (item.high == null && !(item.highClosed ?? false)))
                        continue;

                    var interval = ToClosed(item)!;

                    // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
                    if (per?.unit == null)
                        per = CoarsestPer(interval.low!.Precision, interval.high!.Precision);

                    var listItem = interval.low;
                    var highInterval = interval.high;
                    var perPrecision = PerUnitPrecision(per.unit);

                    if (perPrecision is { } precision)
                    {
                        // A Date has no time-of-day component, so a time-based per contributes nothing.
                        // ex: Interval[@2023-01-01, @2023-12-31] per minute
                        if (precision > Iso8601.DateTimePrecision.Day)
                            continue;

                        // Adding a per finer than the lower boundary's precision is null, so the interval contributes nothing.
                        if (interval.low!.Precision < precision)
                            continue;

                        listItem = TruncateToPrecision(interval.low!, precision);
                        highInterval = TruncateToPrecision(interval.high!, precision);
                    }

                    while (true)
                    {
                        Units.DatePrecisionToCqlUnits.TryGetValue(listItem!.Precision.ToString(), out var cqlunits);

                        // high is one less than next grouping using the smallest precision of the interval
                        // expand { Interval[@2022-01-01, @2024-03-01] } per 2 years returns { [2022-01-01, 2023-12-31] }
                        var onePrior = new CqlQuantity(1, cqlunits);
                        var next = listItem.Add(per);

                        // Adding a per drops its decimal portion, so a per below one unit of its precision adds nothing: the
                        // partitions never advance and, as for a per of zero, no expansion can be computed.
                        if (next is not null && Comparer.Compare(next, listItem, null) <= 0)
                            return null;

                        // The partition ends one step before the next start. When that start cannot be represented, the end is
                        // reached directly as start + (per - one step), so a partition ending at the type's maximum is still found.
                        var high = next is not null ? next.Subtract(onePrior) : listItem.Add(PerLessOneStep(per, cqlunits));

                        // Only intervals of size per that end on or before the upper boundary are contributed.
                        var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highInterval!, null) <= 0;
                        if (!endsOnOrBeforeHigh)
                            break;

                        var listInterval = new CqlInterval<CqlDate?>(listItem, high, true, true);
                        expanded.Add(listInterval);
                        if (next is null)
                            break;
                        listItem = next;
                    }
                }
            }
            return expanded;
        }
        public IEnumerable<CqlInterval<CqlDateTime?>>? Expand(IEnumerable<CqlInterval<CqlDateTime?>?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            // An interval whose closed form lacks a boundary would contribute the whole domain, so it is left out before collapsing.
            var collapsed = Collapse(argument.Where(HasKnownBoundaries).ToList(), null)!;

            var expanded = new List<CqlInterval<CqlDateTime?>>();
            foreach (var item in collapsed)
            {
                if (item != null)
                {
                    // low is null and not closed or high is null and not closed
                    // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
                    // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
                    // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
                    // expensive to compute, and implementations are allowed to not return results for such an interval.
                    if ((item.low == null && !(item.lowClosed ?? false)) || (item.high == null && !(item.highClosed ?? false)))
                        continue;

                    var interval = ToClosed(item)!;

                    // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
                    if (per?.unit == null)
                        per = CoarsestPer(interval.low!.Precision, interval.high!.Precision);

                    var listItem = interval.low!;
                    var highInterval = interval.high!;
                    var perPrecision = PerUnitPrecision(per.unit);

                    if (perPrecision is { } precision)
                    {
                        // Adding a per finer than the lower boundary's precision is null, so the interval contributes nothing.
                        if (interval.low!.Precision < precision)
                            continue;

                        listItem = TruncateToPrecision(interval.low!, precision);
                        highInterval = TruncateToPrecision(interval.high!, precision);
                    }

                    while (true)
                    {
                        Units.DatePrecisionToCqlUnits.TryGetValue(listItem!.Precision.ToString(), out var cqlunits);

                        // high is one less than next grouping using the smallest precision of the interval
                        var onePrior = new CqlQuantity(1, cqlunits);
                        var next = listItem.Add(per);

                        // Adding a per drops its decimal portion, so a per below one unit of its precision adds nothing: the
                        // partitions never advance and, as for a per of zero, no expansion can be computed.
                        if (next is not null && Comparer.Compare(next, listItem, null) <= 0)
                            return null;

                        // The partition ends one step before the next start. When that start cannot be represented, the end is
                        // reached directly as start + (per - one step), so a partition ending at the type's maximum is still found.
                        var high = next is not null ? next.Subtract(onePrior) : listItem.Add(PerLessOneStep(per, cqlunits));

                        // Only intervals of size per that end on or before the upper boundary are contributed.
                        var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highInterval, null) <= 0;
                        if (!endsOnOrBeforeHigh)
                            break;

                        var listInterval = new CqlInterval<CqlDateTime?>(listItem, high, true, true);
                        expanded.Add(listInterval);
                        if (next is null)
                            break;
                        listItem = next;
                    }
                }
            }

            return expanded;
        }
        public IEnumerable<CqlInterval<CqlTime?>>? Expand(IEnumerable<CqlInterval<CqlTime?>?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            // An interval whose closed form lacks a boundary would contribute the whole domain, so it is left out before collapsing.
            var collapsed = Collapse(argument.Where(HasKnownBoundaries).ToList(), null)!;

            var expanded = new List<CqlInterval<CqlTime?>>();
            foreach (var item in collapsed)
            {
                if (item != null)
                {
                    // low is null and not closed or high is null and not closed
                    // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
                    // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
                    // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
                    // expensive to compute, and implementations are allowed to not return results for such an interval.
                    if ((item.low == null && !(item.lowClosed ?? false)) || (item.high == null && !(item.highClosed ?? false)))
                        continue;

                    var interval = ToClosed(item)!;

                    // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
                    if (per?.unit == null)
                        per = CoarsestPer(interval.low!.Precision, interval.high!.Precision);

                    var listItem = interval.low;
                    var highInterval = interval.high;
                    var perPrecision = PerUnitPrecision(per.unit);

                    if (perPrecision is { } precision)
                    {
                        // A Time has no date component, so a date-based per contributes nothing.
                        // ex: Interval[@T10, @T10] per month
                        if (precision < Iso8601.DateTimePrecision.Hour)
                            continue;

                        // Adding a per finer than the lower boundary's precision is null, so the interval contributes nothing.
                        if (interval.low!.Precision < precision)
                            continue;

                        listItem = TruncateToPrecision(interval.low!, precision);
                        highInterval = TruncateToPrecision(interval.high!, precision);
                    }

                    while (true)
                    {
                        Units.DatePrecisionToCqlUnits.TryGetValue(listItem!.Precision.ToString(), out var cqlunits);

                        // high is one less than next grouping using the smallest precision of the interval
                        var onePrior = new CqlQuantity(1, cqlunits);
                        var next = listItem.Add(per);

                        // Adding a per drops its decimal portion, so a per below one unit of its precision adds nothing: the
                        // partitions never advance and, as for a per of zero, no expansion can be computed.
                        if (next is not null && Comparer.Compare(next, listItem, null) <= 0)
                            return null;

                        // The partition ends one step before the next start. When that start cannot be represented, the end is
                        // reached directly as start + (per - one step), so a partition ending at the type's maximum is still found.
                        var high = next is not null ? next.Subtract(onePrior) : listItem.Add(PerLessOneStep(per, cqlunits));

                        // Only intervals of size per that end on or before the upper boundary are contributed.
                        var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highInterval!, null) <= 0;
                        if (!endsOnOrBeforeHigh)
                            break;

                        var listInterval = new CqlInterval<CqlTime?>(listItem, high, true, true);
                        expanded.Add(listInterval);
                        if (next is null)
                            break;
                        listItem = next;
                    }
                }
            }

            return expanded;
        }
        public IEnumerable<CqlInterval<decimal?>>? Expand(IEnumerable<CqlInterval<decimal?>?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            // An interval whose closed form lacks a boundary would contribute the whole domain, so it is left out before collapsing.
            var collapsed = Collapse(argument.Where(HasKnownBoundaries).ToList(), null)!;

            var expanded = new List<CqlInterval<decimal?>>();
            foreach (var item in collapsed)
            {
                if (item != null)
                {
                    // low is null and not closed or high is null and not closed
                    // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
                    // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
                    // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
                    // expensive to compute, and implementations are allowed to not return results for such an interval.
                    if ((item.low == null && !(item.lowClosed ?? false)) || (item.high == null && !(item.highClosed ?? false)))
                        continue;

                    var interval = ToClosed(item)!;

                    // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
                    if (per == null)
                        per = new CqlQuantity(1, "1");
                    else
                    {
                        // If the per quantity is a datetime, bypass the expansion of input interval of type decimal
                        if (per.unit is not null && Units.DatePrecisionToCqlUnits.Values.Contains(per.unit))
                            continue;
                    }

                    var listItem = interval.low!.Value;
                    var highBoundary = interval.high!.Value;
                    var perValue = per.value ?? 1m;
                    var usesDefaultDecimalUnit = string.IsNullOrEmpty(per.unit) || per.unit == UCUMUnits.Unary;
                    var perScale = perValue.Scale;

                    // Boundaries more precise than per are truncated to per's scale, which may broaden the input range.
                    var needsTruncation = usesDefaultDecimalUnit
                        && (listItem.Scale > perScale || highBoundary.Scale > perScale);

                    if (needsTruncation)
                    {
                        listItem = TruncateToScale(listItem, perScale);
                        highBoundary = TruncateToScale(highBoundary, perScale);
                    }

                    while (true)
                    {
                        // Where the next start lies beyond the range of Decimal, the last partition can still end within it, at
                        // the start plus per less one unit of per's scale.
                        if (OverflowGuard.Add(listItem, perValue) is not { } next)
                        {
                            if (usesDefaultDecimalUnit
                                && OverflowGuard.Add(listItem, perValue - UnitAtScale(perScale)) is { } lastHigh
                                && lastHigh <= highBoundary)
                                expanded.Add(new CqlInterval<decimal?>(listItem, lastHigh, true, true));
                            break;
                        }

                        // Adding a per too small for the magnitude of the start rounds it away, so the partitions never advance
                        // and, as for a per of zero, no expansion can be computed.
                        if (next <= listItem)
                            return null;

                        // The boundaries of the result have the precision of per, so the interval ends one unit of per's
                        // scale below the next start (10.4 before 10.5 for a per of 0.5), not at the decimal epsilon predecessor.
                        var high = usesDefaultDecimalUnit ? decimal.Subtract(next, UnitAtScale(perScale)) : Predecessor(next);

                        // Only intervals of size per that end on or before the upper boundary are contributed.
                        var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highBoundary, null) <= 0;
                        if (!endsOnOrBeforeHigh)
                            break;

                        var listInterval = new CqlInterval<decimal?>(listItem, high, true, true);
                        expanded.Add(listInterval);
                        listItem = next;
                    }
                }
            }

            return expanded;
        }
        public IEnumerable<CqlInterval<int?>>? Expand(IEnumerable<CqlInterval<int?>?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            // An interval whose closed form lacks a boundary would contribute the whole domain, so it is left out before collapsing.
            var collapsed = Collapse(argument.Where(HasKnownBoundaries).ToList(), null)!;

            var expanded = new List<CqlInterval<int?>>();
            foreach (var item in collapsed)
            {
                if (item != null)
                {
                    // low is null and not closed or high is null and not closed
                    // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
                    // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
                    // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
                    // expensive to compute, and implementations are allowed to not return results for such an interval.
                    if ((item.low == null && !(item.lowClosed ?? false)) || (item.high == null && !(item.highClosed ?? false)))
                        continue;

                    var interval = ToClosed(item)!;

                    // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
                    if (per == null)
                        per = new CqlQuantity(1, "1");
                    else
                    {
                        // If the per quantity is a datetime, bypass the expansion of input interval of type integer
                        if (per.unit is not null && Units.DatePrecisionToCqlUnits.Values.Contains(per.unit))
                            continue;
                    }

                    var perValue = per.value ?? 1;

                    // A fractional per makes the spec produce intervals of Decimal, which this Integer overload cannot represent.
                    if (decimal.Truncate(perValue) != perValue)
                        throw new CqlExpandFractionalPerError(perValue, per.unit, "Integer").ToException();

                    var listItem = interval.low!.Value;
                    while (true)
                    {
                        // Only a partition of size per that ends on or before the upper boundary is contributed. The end
                        // is computed in a wider type so a partition reaching the type's maximum is still emitted,
                        // after which there is no next start; an end beyond even that type lies beyond the upper boundary.
                        if (OverflowGuard.Add((decimal)listItem, perValue - 1) is not { } end || end > interval.high!.Value)
                            break;

                        var listInterval = new CqlInterval<int?>(listItem, (int)end, true, true);
                        expanded.Add(listInterval);

                        if (end == int.MaxValue)
                            break;
                        listItem = (int)(end + 1);
                    }
                }
            }

            return expanded;
        }
        public IEnumerable<CqlInterval<long?>>? Expand(IEnumerable<CqlInterval<long?>?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            // An interval whose closed form lacks a boundary would contribute the whole domain, so it is left out before collapsing.
            var collapsed = Collapse(argument.Where(HasKnownBoundaries).ToList(), null)!;

            var expanded = new List<CqlInterval<long?>>();
            foreach (var item in collapsed)
            {
                if (item != null)
                {
                    // low is null and not closed or high is null and not closed
                    // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
                    // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
                    // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
                    // expensive to compute, and implementations are allowed to not return results for such an interval.
                    if ((item.low == null && !(item.lowClosed ?? false)) || (item.high == null && !(item.highClosed ?? false)))
                        continue;

                    var interval = ToClosed(item)!;

                    // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
                    if (per == null)
                        per = new CqlQuantity(1, "1");
                    else
                    {
                        // If the per quantity is a datetime, bypass the expansion of input interval of type long
                        if (per.unit is not null && Units.DatePrecisionToCqlUnits.Values.Contains(per.unit))
                            continue;
                    }

                    var perValue = per.value ?? 1;

                    // A fractional per makes the spec produce intervals of Decimal, which this Long overload cannot represent.
                    if (decimal.Truncate(perValue) != perValue)
                        throw new CqlExpandFractionalPerError(perValue, per.unit, "Long").ToException();

                    var listItem = interval.low!.Value;
                    while (true)
                    {
                        // Only a partition of size per that ends on or before the upper boundary is contributed. The end
                        // is computed in a wider type so a partition reaching the type's maximum is still emitted,
                        // after which there is no next start; an end beyond even that type lies beyond the upper boundary.
                        if (OverflowGuard.Add((decimal)listItem, perValue - 1) is not { } end || end > interval.high!.Value)
                            break;

                        var listInterval = new CqlInterval<long?>(listItem, (long)end, true, true);
                        expanded.Add(listInterval);

                        if (end == long.MaxValue)
                            break;
                        listItem = (long)(end + 1);
                    }
                }
            }

            return expanded;
        }

        // Expand helpers, shared with the single interval overloads in CqlOperators.IntervalOperators.cs.

        /// <summary>
        /// A per of one unit of the coarser of the two boundary precisions, used when no per is supplied.
        /// </summary>
        private static CqlQuantity CoarsestPer(Iso8601.DateTimePrecision low, Iso8601.DateTimePrecision high)
        {
            var coarsest = low < high ? low : high;
            Units.DatePrecisionToCqlUnits.TryGetValue(coarsest.ToString(), out var cqlUnits);
            return new CqlQuantity(1, cqlUnits);
        }

        /// <summary>
        /// The per quantity shortened by one step of the boundary unit and expressed in that unit. A weekly per is
        /// the only case where per and the boundary step differ in unit, since weeks align to day precision.
        /// </summary>
        private static CqlQuantity? PerLessOneStep(CqlQuantity per, string? stepUnit)
        {
            var value = per.value ?? 1;
            if (per.unit is "week" or "weeks" or UCUMUnits.Week)
            {
                // A per whose number of days lies beyond the range of Decimal cannot be represented, and neither can
                // the end of a partition that long.
                if (OverflowGuard.Multiply(value, CqlDateTimeMath.DaysPerWeek) is not { } days)
                    return null;
                value = days;
            }
            return new CqlQuantity(value - 1, stepUnit);
        }

        /// <summary>
        /// The precision an expansion of the given per unit aligns to, or <see langword="null" /> when the unit is not
        /// a temporal one. A per of weeks aligns to days, because there is no week precision.
        /// </summary>
        private static Iso8601.DateTimePrecision? PerUnitPrecision(string? unit) =>
            unit switch
            {
                "year" or "years" or UCUMUnits.Year => Iso8601.DateTimePrecision.Year,
                "month" or "months" or UCUMUnits.Month => Iso8601.DateTimePrecision.Month,
                "week" or "weeks" or UCUMUnits.Week
                    or "day" or "days" or UCUMUnits.Day => Iso8601.DateTimePrecision.Day,
                "hour" or "hours" or UCUMUnits.Hour => Iso8601.DateTimePrecision.Hour,
                "minute" or "minutes" or UCUMUnits.Minute => Iso8601.DateTimePrecision.Minute,
                "second" or "seconds" or UCUMUnits.Second => Iso8601.DateTimePrecision.Second,
                "millisecond" or "milliseconds" or UCUMUnits.Millisecond => Iso8601.DateTimePrecision.Millisecond,
                _ => null
            };

        // The CQL specification (§9.B, expand) truncates boundaries more precise than per to per's precision before
        // laying down the per-sized intervals, which is why the result may be broader than the input range. Boundaries
        // less precise than per are left alone: broadening them is uncertain, not truncation.

        private static CqlDate TruncateToPrecision(CqlDate value, Iso8601.DateTimePrecision precision)
        {
            if (value.Precision <= precision)
                return value;

            var date = value.Value;
            return precision switch
            {
                Iso8601.DateTimePrecision.Year => new CqlDate(date.Year, null, null),
                Iso8601.DateTimePrecision.Month => new CqlDate(date.Year, date.Month, null),
                _ => new CqlDate(date.Year, date.Month, date.Day)
            };
        }

        private static CqlDateTime TruncateToPrecision(CqlDateTime value, Iso8601.DateTimePrecision precision)
        {
            if (value.Precision <= precision)
                return value;

            var dateTime = value.Value;
            var offsetHour = dateTime.OffsetHour;
            var offsetMinute = dateTime.OffsetMinute;

            // An offset only has meaning from the hour precision onwards, and Iso8601 rejects a coarser value carrying one.
            return precision switch
            {
                Iso8601.DateTimePrecision.Year =>
                    new CqlDateTime(dateTime.Year, null, null, null, null, null, null, null, null),
                Iso8601.DateTimePrecision.Month =>
                    new CqlDateTime(dateTime.Year, dateTime.Month, null, null, null, null, null, null, null),
                Iso8601.DateTimePrecision.Day =>
                    new CqlDateTime(dateTime.Year, dateTime.Month, dateTime.Day, null, null, null, null, null, null),
                Iso8601.DateTimePrecision.Hour =>
                    new CqlDateTime(dateTime.Year, dateTime.Month, dateTime.Day, dateTime.Hour, null, null, null, offsetHour, offsetMinute),
                Iso8601.DateTimePrecision.Minute =>
                    new CqlDateTime(dateTime.Year, dateTime.Month, dateTime.Day, dateTime.Hour, dateTime.Minute, null, null, offsetHour, offsetMinute),
                _ =>
                    new CqlDateTime(dateTime.Year, dateTime.Month, dateTime.Day, dateTime.Hour, dateTime.Minute, dateTime.Second, null, offsetHour, offsetMinute)
            };
        }

        private static CqlTime TruncateToPrecision(CqlTime value, Iso8601.DateTimePrecision precision)
        {
            if (value.Precision <= precision)
                return value;

            var time = value.Value;
            return precision switch
            {
                Iso8601.DateTimePrecision.Hour =>
                    new CqlTime(time.Hour, null, null, null, time.OffsetHour, time.OffsetMinute),
                Iso8601.DateTimePrecision.Minute =>
                    new CqlTime(time.Hour, time.Minute, null, null, time.OffsetHour, time.OffsetMinute),
                _ =>
                    new CqlTime(time.Hour, time.Minute, time.Second, null, time.OffsetHour, time.OffsetMinute)
            };
        }

        private static decimal TruncateToScale(decimal value, int scale) =>
            Math.Round(value, scale, MidpointRounding.ToZero);

        #endregion

        #region Flatten


        /// <summary>
        /// The flatten operator flattens a list of lists into a single list.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="argument"></param>
        /// <returns></returns>
        public IEnumerable<T>? Flatten<T>(IEnumerable<IEnumerable<T>> argument)
        {
            if (argument == null) return null;
            else
            {
                var flat = argument
                    .Where(i => i != null)
                    .SelectMany(i => i)
                    .ToList();
                return flat;
            }
        }

        public IEnumerable<object>? FlattenLateBoundList(IEnumerable<object> argument)
        {
            if (argument == null) return null;
            else
            {
                var flat = argument
                    .Select(i => i as IEnumerable<object>)
                    .Where(i => i != null)
                    .SelectMany(i => i!)
                    .ToList();
                return flat;

            }
        }

        #endregion

        #region First

        public T? First<T>(IEnumerable<T> enumerable)
        {
            if (enumerable == null)
            {
                return (T?)(object?)null;
            }
            else if (enumerable is IList<T> list)
            {
                if (list.Count == 0)
                {
                    return (T)(object)null!;
                }
                return list[0];
            }
            else
            {
                return enumerable.FirstOrDefault();
            }
        }

        #endregion

        #region In
        public bool? In<T>(T? element, IEnumerable<T?>? argument) => Contains(argument, element);

        public bool? CodeInList(CqlCode? element, IEnumerable<CqlCode>? argument)
        {
            if (element is null)
            {
                if (argument is null or IValueSetFacade)
                    return false;
                return argument.Any(t => t is null);
            }

            return argument switch
            {
                null => false,
                IValueSetFacade facade => facade.IsCodeInValueSet(element),
                _ => argument.Any(t => Comparer.Compare(element, t, null) == 0)
            };
        }

        #endregion

        #region Includes

        public bool? ListIncludesList<T>(IEnumerable<T>? left, IEnumerable<T>? right)
        {
            if (left == null || right == null) return null;

            foreach (var element in right)
            {
                var found = false;
                foreach (var t in left)
                {
                    if (EqualityComparer.Equals(element!, t!))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                    return false;
            }
            return true;
        }

        public bool? ListIncludesElement<T>(IEnumerable<T>? left, T right) => Contains(left, right);


        #endregion

        #region Included In

        public bool? ListIncludedInList<T>(IEnumerable<T>? left, IEnumerable<T>? right) => ListIncludesList(right, left);

        public bool? ElementIncludedInList<T>(T left, IEnumerable<T>? right) =>
            ListIncludesElement(right, left);


        #endregion

        #region AtIndex

        public T? Indexer<T>(IEnumerable<T>? source, int? index)
        {
            if (source == null || index == null)
                return default;

            if (index.Value < 0)
                return default;

            if (source is IList<T> list)
            {
                if (index >= list.Count)
                    return default;

                return list[index.Value];
            }

            return source.ElementAtOrDefault(index.Value);
        }


        #endregion

        #region IndexOf

        public int? IndexOf<T>(IEnumerable<T>? list, T element)
        {
            if (list == null || element == null)
                return null;

            int i = 0;
            foreach (T t in list)
            {
                if (EqualityComparer.Equals(t!, element))
                    return i;
                i++;
            }
            return -1;
        }

        #endregion

        #region Intersect
        public IEnumerable<T>? Intersect<T>(IEnumerable<T>? left, IEnumerable<T>? right)
        {
            if (left == null || right == null)
                return null;
            else
            {
                var result = left
                    .Cast<object>()
                    .Intersect(right.Cast<object>(), EqualityComparer)
                    .Cast<T>()
                    .ToList();
                return result;
            }
        }
        #endregion

        #region Last

        public T? Last<T>(IEnumerable<T> enumerable)
        {
            if (enumerable == null)
            {
                return (T?)(object?)null;
            }
            if (enumerable is IList<T> list)
            {
                if (list.Count == 0)
                    return (T)(object)null!;
                return list[list.Count - 1];
            }
            else
            {
                return enumerable.LastOrDefault();
            }
        }

        #endregion

        #region Length

        public int? Length(string argument)
        {
            var length = argument switch
            {
                null => default(int?), // tested by LengthNullString
                _    => argument.Length
            };
            return length;
        }

        public int? Length<T>(IEnumerable<T>? list)
        {
            int? length = list switch
            {
                null                                                 => 0, // tested by LengthNullList
                string s                                             => Length(s),
                { } l when l.TryGetNonEnumeratedCount(out var count) => count,
                _                                                    => list.Count()
            };
            return length;
        }

        #endregion

        #region Properly Includes

        /// <summary>
        /// "For the singleton-list overload, this operator returns true if the list contains (i.e. includes) the
        /// element, and it is not the only element in the list." (CQL 1.5.3 Errata 2, Appendix B - CQL Reference,
        /// List Operators, section "Properly Includes"). A null list contains nothing, as for <c>contains</c>: "If the
        /// second argument is null, the result is false." (section "In"); only the list-list overload is null for a
        /// null argument.
        /// </summary>
        public bool? ListProperlyIncludesElement<T>(IEnumerable<T>? left, T right) =>
            left is null ? false : ListProperlyIncludesList(left, new T[] { right });

        public bool? ListProperlyIncludesList<T>(IEnumerable<T>? left, IEnumerable<T>? right)
        {
            if (left is null || right is null) return null;

            var includes = ListIncludedInList(right, left);
            if (includes != true) return includes;

            return left.Count() > right.Count();
        }

        #endregion

        #region Properly Included In

        public bool? ListProperlyIncludedInList<T>(IEnumerable<T>? left, IEnumerable<T>? right) => ListProperlyIncludesList(right, left);


        public bool? ElementProperlyIncludedInList<T>(T left, IEnumerable<T> right) =>
            ListProperlyIncludesElement(right, left);


        #endregion

        #region Singleton From

        public T? SingletonFrom<T>(IEnumerable<T>? source)
        {
            if (source == null)
                return (T?)(object?)null;

            using var enumerator = source.GetEnumerator();
            if (!enumerator.MoveNext())
                return default;

            var element = enumerator.Current;
            if (!enumerator.MoveNext())
                return element;

            if (!source.TryGetNonEnumeratedCount(out var elementCount))
            {
                elementCount = 2;
                while (enumerator.MoveNext())
                    elementCount++;
            }
            throw new CqlException<CqlSingletonFromMultipleElementsError>(new(elementCount, typeof(T)));
        }


        #endregion

        #region Slice, skip, take, tail

        public IEnumerable<T>? Slice<T>(IEnumerable<T>? source, int? startIndex, int? endIndex)
        {
            if (source == null)
                return null;

            if (startIndex == null && endIndex == null)
                return source;

            if (startIndex < 0 || endIndex <= 0)
                return Enumerable.Empty<T>();

            if (endIndex == null)
            {
                return source.Skip(startIndex ?? 0).ToList();
            }
            else
            {
                return source.Skip(startIndex ?? 0).Take(endIndex.Value - (startIndex ?? 0)).ToList();
            }
        }

        public IEnumerable<T>? ListSkip<T>(IEnumerable<T> argument, int? number)
        {
            if (number == null) return argument;

            if (argument == null) return null;
            else return argument
                    .Skip(number.Value)
                    .ToList();
        }

        public IEnumerable<T>? Tail<T>(IEnumerable<T> argument)
        {
            if (argument == null)
                return null;
            else if (argument.Count() == 0)
                return new List<T>();
            else
                return ListSkip(argument, 1);
        }

        public IEnumerable<T>? ListTake<T>(IEnumerable<T> argument, int? number)
        {
            if (number == null) return new List<T>();

            if (argument == null) return null;
            else return argument
                    .Take(number.Value)
                    .ToList();
        }

        #endregion

        #region Union

        public IEnumerable<T>? Union<T>(IEnumerable<T>? left, IEnumerable<T>? right)
        {
            if (left == null)
                return right;
            else if (right == null)
                return left;
            else
            {
                var union = left
                    .Cast<object>()
                    .Union(right.Cast<object>(), EqualityComparer)
                    .Cast<T>()
                    .ToList();
                return union;
            }
        }

		public IEnumerable<CqlCode>? ValueSetUnion(IEnumerable<CqlCode>? left, IEnumerable<CqlCode>? right)
        {
            if (left == null || right == null)
                return null;
            else
                return left.Union(right);
        }

        #endregion

        #region Sort


        public IEnumerable<T>? ListSort<T>(IEnumerable<T>? source, ListSortDirection order)
        {
            if (source == null)
                return null;
            if (order is not (ListSortDirection.Ascending or ListSortDirection.Descending))
                throw new NotSupportedException($"Unknown sort order {order}");

            return new SortedSequence<T>(() => SortElements(source, order));
        }

        public IEnumerable<T>? SortBy<T>(IEnumerable<T>? source, Func<T, object> sortByExpr, ListSortDirection order)
        {
            if (source == null)
                return null;
            if (order is not (ListSortDirection.Ascending or ListSortDirection.Descending))
                throw new NotSupportedException($"Unknown sort order {order}");

            return new SortedSequence<T>(() => SortByKey(source, sortByExpr, order));
        }

        /// <summary>
        /// Reads <paramref name="source"/> once and returns its elements in the order of their values. A null
        /// element comes first in ascending order and last in descending order. Descending order is the reverse of
        /// ascending order, so equal elements come out in the reverse of their order in the source.
        /// </summary>
        private List<T> SortElements<T>(IEnumerable<T> source, ListSortDirection order)
        {
            var nulls = new List<T>();
            var values = source.TryGetNonEnumeratedCount(out var count) ? new List<object>(count) : new List<object>();
            foreach (var item in source)
            {
                if (item == null)
                    nulls.Add(item);
                else
                    values.Add(item);
            }

            var ascending = values.OrderBy(value => value, DataComparer).Cast<T>();
            var sorted = new List<T>(nulls.Count + values.Count);
            if (order == ListSortDirection.Ascending)
            {
                sorted.AddRange(nulls);
                sorted.AddRange(ascending);
            }
            else
            {
                sorted.AddRange(ascending.Reverse());
                sorted.AddRange(nulls);
            }

            return sorted;
        }

        /// <summary>
        /// Reads <paramref name="source"/> once, calls <paramref name="sortByExpr"/> once per element, and returns the
        /// elements in the order of their keys. An element without a key comes first in ascending order and last in
        /// descending order. Elements with equal keys keep their order in the source.
        /// </summary>
        private List<T> SortByKey<T>(IEnumerable<T> source, Func<T, object> sortByExpr, ListSortDirection order)
        {
            var withoutKey = new List<T>();
            var withKey = source.TryGetNonEnumeratedCount(out var count)
                ? new List<(T Item, object Key)>(count)
                : new List<(T Item, object Key)>();
            foreach (var item in source)
            {
                var key = sortByExpr(item);
                if (key == null)
                    withoutKey.Add(item);
                else
                    withKey.Add((item, key));
            }

            var sorted = new List<T>(withoutKey.Count + withKey.Count);
            if (order == ListSortDirection.Ascending)
            {
                sorted.AddRange(withoutKey);
                sorted.AddRange(withKey.OrderBy(pair => pair.Key, DataComparer).Select(pair => pair.Item));
            }
            else
            {
                sorted.AddRange(withKey.OrderByDescending(pair => pair.Key, DataComparer).Select(pair => pair.Item));
                sorted.AddRange(withoutKey);
            }

            return sorted;
        }

        /// <summary>
        /// The order of two values in a sort, and for <c>Max</c> and <c>Min</c>: the comparison of the two values, and
        /// for two Dates, two DateTimes or two Times a decided order where that comparison is not. Those sort by the
        /// earliest value they can stand for, <c>LowBoundary</c> at the greatest precision of the type, and then by
        /// <c>Precision</c>, so a less precise value comes before a more precise one that starts at the same moment:
        /// <c>@2012</c>, <c>@2012-01</c>, <c>@2012-01-01</c>. A value that ends at the second comes before the equal
        /// value with milliseconds. For other types the result is <see langword="null"/> when the comparison is.
        /// </summary>
        /// <remarks>
        /// A DateTime or Time without a timezone offset is compared with one that has an offset by its components as
        /// written, as the comparison operators do. Three values of which only some have an offset can therefore
        /// each come before the next in a circle.
        /// </remarks>
        private int? SortComparison(object? x, object? y)
        {
            // A decided comparison of two values is also the comparison of their earliest values, so the boundaries
            // are only built where the values cannot be compared, and for values in different offsets that compare as
            // equal: their comparison stops at their precision, where a half-hour offset can still set them apart.
            var comparison = Comparer.Compare(x, y, null);
            if (comparison is not (null or 0))
                return comparison;

            return (x, y) switch
            {
                (CqlDate left, CqlDate right) => thenByPrecision(
                    comparison ?? Comparer.Compare(LowBoundary(left, MaxDateBoundaryPrecision), LowBoundary(right, MaxDateBoundaryPrecision), null),
                    left.Precision,
                    right.Precision),
                (CqlDateTime left, CqlDateTime right) => thenByPrecision(
                    comparison is 0 && left.Value.RationalOffset == right.Value.RationalOffset
                        ? 0
                        : Comparer.Compare(LowBoundary(left, MaxDateTimeBoundaryPrecision), LowBoundary(right, MaxDateTimeBoundaryPrecision), null),
                    left.Precision,
                    right.Precision),
                (CqlTime left, CqlTime right) => thenByPrecision(
                    comparison is 0 && left.Value.RationalOffset == right.Value.RationalOffset
                        ? 0
                        : Comparer.Compare(LowBoundary(left, MaxTimeBoundaryPrecision), LowBoundary(right, MaxTimeBoundaryPrecision), null),
                    left.Precision,
                    right.Precision),
                _ => comparison,
            };

            static int thenByPrecision(int? earliestComparison, Iso8601.DateTimePrecision left, Iso8601.DateTimePrecision right) =>
                earliestComparison is null or 0 ? left.CompareTo(right) : earliestComparison.Value;
        }

        /// <summary>
        /// The result of a sort. Nothing is read or compared until the sequence is enumerated. The first enumeration
        /// sorts, and every later enumeration returns the same list. Once sorted, the sequence holds only that list:
        /// it lets go of the source and of the sort key.
        /// </summary>
        /// <remarks>
        /// Two threads that enumerate for the first time together may each sort; the list of the first to finish is
        /// the one both get, then and later.
        /// </remarks>
        private sealed class SortedSequence<T>(Func<List<T>> sort) : IEnumerable<T>
        {
            // Holds the source and the sort key until the sort has run; null afterwards, so that they can be collected.
            private Func<List<T>>? _sort = sort;
            private List<T>? _sorted;

            public IEnumerator<T> GetEnumerator() => (Volatile.Read(ref _sorted) ?? Sort()).GetEnumerator();

            private List<T> Sort()
            {
                // _sorted is written before _sort is cleared, so a thread that finds _sort cleared finds the list.
                if (Volatile.Read(ref _sort) is not { } sort)
                    return Volatile.Read(ref _sorted)!;

                var sorted = sort();
                sorted = Interlocked.CompareExchange(ref _sorted, sorted, null) ?? sorted;
                Volatile.Write(ref _sort, null);
                return sorted;
            }

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        #endregion

    }
}
