#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Iso8601;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Operators
{
    internal partial class CqlOperators
    {
        #region Interval

        public CqlInterval<int?>? Interval(int? low, int? high, bool? lowClosed, bool? highClosed) =>
            ValidClosed(new CqlInterval<int?>(low, high, lowClosed, highClosed));
        public CqlInterval<decimal?>? Interval(decimal? low, decimal? high, bool? lowClosed, bool? highClosed) =>
            ValidClosed(new CqlInterval<decimal?>(low, high, lowClosed, highClosed));
        public CqlInterval<long?>? Interval(long? low, long? high, bool? lowClosed, bool? highClosed) =>
            ValidClosed(new CqlInterval<long?>(low, high, lowClosed, highClosed));
        public CqlInterval<CqlQuantity?>? Interval(CqlQuantity? low, CqlQuantity? high, bool? lowClosed, bool? highClosed) =>
            ValidClosed(new CqlInterval<CqlQuantity?>(low, high, lowClosed, highClosed));

        // Boundary exclusivity is preserved, not normalized with ToClosed() - see the CqlDateTime
        // overload for why.
        public CqlInterval<CqlDate?>? Interval(CqlDate? low, CqlDate? high, bool? lowClosed, bool? highClosed) =>
            Valid(new CqlInterval<CqlDate?>(low, high, lowClosed, highClosed));

        // Boundary exclusivity is deliberately preserved rather than normalized away with
        // ToClosed(): closing an exclusive date/time boundary shifts it by one unit of the
        // boundary value's own precision, which is lossy for any operator that compares at a
        // coarser precision. In: "For open interval boundaries, exclusive comparison operators
        // are used. [...] If precision is specified and the point type is a date/time type,
        // comparisons used in the operation are performed at the specified precision."
        // (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, 5.3 in). Pre-closing an exclusive
        // high of @2026-06-30T08:00 to @2026-06-30T07:59:59.999 turns 'in ... day' from an
        // exclusive same-day comparison into an inclusive one.
        public CqlInterval<CqlDateTime?>? Interval(CqlDateTime? low, CqlDateTime? high, bool? lowClosed, bool? highClosed) =>
            Valid(new CqlInterval<CqlDateTime?>(low, high, lowClosed, highClosed));

        // Boundary exclusivity is preserved, not normalized with ToClosed() - see the CqlDateTime
        // overload above for why.
        public CqlInterval<CqlTime?>? Interval(CqlTime? low, CqlTime? high, bool? lowClosed, bool? highClosed) =>
            Valid(new CqlInterval<CqlTime?>(low, high, lowClosed, highClosed));

        // "Note that the ending boundary must be greater than or equal to the starting boundary to
        // construct a valid interval. Attempting to specify an invalid Interval will result in a
        // run-time error." with the examples "Interval[1, -1] // Invalid interval" and
        // "Interval[1, 1) // Invalid interval, conflicting to say it both includes and excludes 1"
        // (CQL 1.5.3 Errata 2, Author's Guide, Interval Values). Such an interval has no point in it, and
        // neither has one that starts after the maximum value of its point type or ends before the minimum
        // value, whatever its other boundary is. An interval is invalid only when that is known: a null
        // boundary, or two boundaries that cannot be compared (differing precisions, units of different
        // dimensions), leave it as written.
        private CqlInterval<T> Valid<T>(CqlInterval<T> interval)
        {
            var lowClosed = interval.lowClosed ?? false;
            var highClosed = interval.highClosed ?? false;
            if ((!lowClosed && IsMaximum(interval.low)) || (!highClosed && IsMinimum(interval.high)))
                throw new CqlInvalidIntervalError(interval.low, interval.high, lowClosed, highClosed).ToException();

            if (interval is { low: { } low, high: { } high })
            {
                var order = Comparer.Compare(low, high, null);
                if (order > 0 || (order == 0 && !(lowClosed && highClosed)))
                    throw new CqlInvalidIntervalError(low, high, lowClosed, highClosed).ToException();
            }

            return interval;
        }

        // Whether no value of the point type lies above the point. A date or time value of a coarser precision
        // than its type allows, such as @9999, is not known to be the maximum.
        private bool IsMaximum<T>(T point) => point switch
        {
            int i                                                      => i == int.MaxValue,
            long l                                                     => l == long.MaxValue,
            decimal d                                                  => d >= MaxDecimalValue,
            CqlQuantity q                                              => q.value >= MaxDecimalValue,
            CqlDate { Precision: DateTimePrecision.Day } d             => Successor(d) is null,
            CqlDateTime { Precision: DateTimePrecision.Millisecond } d => Successor(d) is null,
            CqlTime { Precision: DateTimePrecision.Millisecond } t     => Successor(t) is null,
            _                                                          => false,
        };

        // Whether no value of the point type lies below the point; see IsMaximum for date and time values.
        private bool IsMinimum<T>(T point) => point switch
        {
            int i                                                      => i == int.MinValue,
            long l                                                     => l == long.MinValue,
            decimal d                                                  => d <= MinDecimalValue,
            CqlQuantity q                                              => q.value <= MinDecimalValue,
            CqlDate { Precision: DateTimePrecision.Day } d             => Predecessor(d) is null,
            CqlDateTime { Precision: DateTimePrecision.Millisecond } d => Predecessor(d) is null,
            CqlTime { Precision: DateTimePrecision.Millisecond } t     => Predecessor(t) is null,
            _                                                          => false,
        };

        // The closed form of a valid selector can still be without a point, as Interval(5, 6) of Integer is: its
        // starting boundary 6 lies beyond its ending boundary 5.
        private CqlInterval<T> ValidClosed<T>(CqlInterval<T> interval)
        {
            Valid(interval);
            if ((interval.lowClosed ?? false) && (interval.highClosed ?? false))
                return interval;

            var closed = ToClosedForPointType(interval)!;
            if (interval is { low: { } low, high: { } high }
                && closed is { low: { } start, high: { } end }
                && Comparer.Compare(start, end, null) > 0)
                throw new CqlInvalidIntervalError(low, high, interval.lowClosed ?? false, interval.highClosed ?? false).ToException();

            return closed;
        }
        #endregion

        #region After

        public bool? After(CqlInterval<int?>? left, CqlInterval<int?>? right, string? precision) =>
            IntervalAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<long?>? left, CqlInterval<long?>? right, string? precision) =>
            IntervalAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<decimal?>? left, CqlInterval<decimal?>? right, string? precision) =>
            IntervalAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<CqlQuantity?>? left, CqlInterval<CqlQuantity?>? right, string? precision) =>
            IntervalAfterIntervalHelper(left, right, precision, ToClosed);

        public bool? After(CqlInterval<CqlDate?>? left, CqlInterval<CqlDate?>? right, string? precision) =>
            IntervalAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<CqlDateTime?>? left, CqlInterval<CqlDateTime?>? right, string? precision) =>
            IntervalAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<CqlTime?>? left, CqlInterval<CqlTime?>? right, string? precision) =>
            IntervalAfterIntervalHelper(left, right, precision, ToClosed);

        private bool? IntervalAfterIntervalHelper<T>(CqlInterval<T?>? left, CqlInterval<T?>? right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;

            var leftClosed = toClosed(left)!;
            var rightClosed = toClosed(right)!;

            // The first interval starts after the second one ends, under Start/End semantics.
            return IsAfter(Boundary<T?>.LowOf(leftClosed), Boundary<T?>.HighOf(rightClosed), precision);
        }

        public bool? After(CqlInterval<int?>? left, int? right, string? precision) =>
            IntervalAfterElementHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<long?>? left, long? right, string? precision) =>
            IntervalAfterElementHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<decimal?>? left, decimal? right, string? precision) =>
            IntervalAfterElementHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<CqlQuantity?>? left, CqlQuantity? right, string? precision) =>
            IntervalAfterElementHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<CqlDate?>? left, CqlDate? right, string? precision) =>
            IntervalAfterElementHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<CqlDateTime?>? left, CqlDateTime? right, string? precision) =>
            IntervalAfterElementHelper(left, right, precision, ToClosed);
        public bool? After(CqlInterval<CqlTime?>? left, CqlTime? right, string? precision) =>
            IntervalAfterElementHelper(left, right, precision, ToClosed);
        public bool? IntervalAfterElementHelper<T>(CqlInterval<T>? left, T right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;

            // The interval starts after the point, under Start/End semantics.
            var closed = toClosed(left!)!;
            return IsAfter(Boundary<T?>.LowOf(closed), Boundary<T?>.Of(right), precision);
        }

        public bool? After(int? left, CqlInterval<int?>? right, string? precision) =>
            ElementAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(long? left, CqlInterval<long?>? right, string? precision) =>
            ElementAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(decimal? left, CqlInterval<decimal?>? right, string? precision) =>
            ElementAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlQuantity? left, CqlInterval<CqlQuantity?>? right, string? precision) =>
            ElementAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlDate? left, CqlInterval<CqlDate?>? right, string? precision) =>
            ElementAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlDateTime? left, CqlInterval<CqlDateTime?>? right, string? precision) =>
            ElementAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? After(CqlTime? left, CqlInterval<CqlTime?>? right, string? precision) =>
            ElementAfterIntervalHelper(left, right, precision, ToClosed);
        public bool? ElementAfterIntervalHelper<T>(T left, CqlInterval<T>? right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;

            // The point is after the interval's end, under Start/End semantics.
            var closed = toClosed(right!)!;
            return IsAfter(Boundary<T?>.Of(left), Boundary<T?>.HighOf(closed), precision);
        }

        #endregion

        #region Before

        public bool? Before(CqlInterval<int?>? left, CqlInterval<int?>? right, string? precision) =>
            IntervalBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<long?>? left, CqlInterval<long?>? right, string? precision) =>
            IntervalBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<decimal?>? left, CqlInterval<decimal?>? right, string? precision) =>
            IntervalBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlQuantity?>? left, CqlInterval<CqlQuantity?>? right, string? precision) =>
            IntervalBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlDate?>? left, CqlInterval<CqlDate?>? right, string? precision) =>
            IntervalBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlDateTime?>? left, CqlInterval<CqlDateTime?>? right, string? precision) =>
            IntervalBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlTime?>? left, CqlInterval<CqlTime?>? right, string? precision) =>
            IntervalBeforeIntervalHelper(left, right, precision, ToClosed);

        private bool? IntervalBeforeIntervalHelper<T>(CqlInterval<T?>? left, CqlInterval<T?>? right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;

            var leftClosed = toClosed(left)!;
            var rightClosed = toClosed(right)!;

            // The first interval ends before the second one starts, under Start/End semantics.
            return IsBefore(Boundary<T?>.HighOf(leftClosed), Boundary<T?>.LowOf(rightClosed), precision);
        }

        public bool? Before(CqlInterval<int?>? left, int? right, string? precision) =>
            IntervalBeforeElementHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<long?>? left, long? right, string? precision) =>
            IntervalBeforeElementHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<decimal?>? left, decimal? right, string? precision) =>
            IntervalBeforeElementHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlQuantity?>? left, CqlQuantity? right, string? precision) =>
            IntervalBeforeElementHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlDate?>? left, CqlDate? right, string? precision) =>
            IntervalBeforeElementHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlDateTime?>? left, CqlDateTime? right, string? precision) =>
            IntervalBeforeElementHelper(left, right, precision, ToClosed);
        public bool? Before(CqlInterval<CqlTime?>? left, CqlTime? right, string? precision) =>
            IntervalBeforeElementHelper(left, right, precision, ToClosed);

        public bool? IntervalBeforeElementHelper<T>(CqlInterval<T>? left, T right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;

            // The interval ends before the point, under Start/End semantics.
            var closed = toClosed(left!)!;
            return IsBefore(Boundary<T?>.HighOf(closed), Boundary<T?>.Of(right), precision);
        }

        public bool? Before(int? left, CqlInterval<int?>? right, string? precision) =>
            ElementBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(long? left, CqlInterval<long?>? right, string? precision) =>
            ElementBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(decimal? left, CqlInterval<decimal?>? right, string? precision) =>
            ElementBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlQuantity? left, CqlInterval<CqlQuantity?>? right, string? precision) =>
            ElementBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlDate? left, CqlInterval<CqlDate?>? right, string? precision) =>
            ElementBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlDateTime? left, CqlInterval<CqlDateTime?>? right, string? precision) =>
            ElementBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? Before(CqlTime? left, CqlInterval<CqlTime?>? right, string? precision) =>
            ElementBeforeIntervalHelper(left, right, precision, ToClosed);
        public bool? ElementBeforeIntervalHelper<T>(T left, CqlInterval<T>? right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;

            // The point is before the interval's start, under Start/End semantics.
            var closed = toClosed(right!)!;
            return IsBefore(Boundary<T?>.Of(left), Boundary<T?>.LowOf(closed), precision);
        }

        #endregion

        #region Collapse

        public IEnumerable<CqlInterval<int?>?>? Collapse(IEnumerable<CqlInterval<int?>?>? intervals, string? precision) =>
            CollapseHelper(intervals, precision, Meets, ToClosed);

        public IEnumerable<CqlInterval<long?>?>? Collapse(IEnumerable<CqlInterval<long?>?>? intervals, string? precision) =>
            CollapseHelper(intervals, precision, Meets, ToClosed);
        public IEnumerable<CqlInterval<decimal?>?>? Collapse(IEnumerable<CqlInterval<decimal?>?>? intervals, string? precision) =>
            CollapseHelper(intervals, precision, Meets, ToClosed);

        public IEnumerable<CqlInterval<CqlQuantity?>?>? Collapse(IEnumerable<CqlInterval<CqlQuantity?>?>? intervals, string? precision) =>
            CollapseHelper(intervals, precision, Meets, ToClosed);

        public IEnumerable<CqlInterval<CqlDate?>?>? Collapse(IEnumerable<CqlInterval<CqlDate?>?>? intervals, string? precision) =>
            CollapseHelper(intervals, precision, Meets, ToClosed);
        public IEnumerable<CqlInterval<CqlDateTime?>?>? Collapse(IEnumerable<CqlInterval<CqlDateTime?>?>? intervals, string? precision) =>
            CollapseHelper(intervals, precision, Meets, ToClosed);
        public IEnumerable<CqlInterval<CqlTime?>?>? Collapse(IEnumerable<CqlInterval<CqlTime?>?>? intervals, string? precision) =>
            CollapseHelper(intervals, precision, Meets, ToClosed);

        // Intervals of Any: the point type is not known, so a boundary cannot be stepped, compared or put in
        // order, and per has nothing to apply to. What is known comes from the boundaries that are null. A
        // closed null boundary is the start or the end of the whole domain, an open one is unknown. Two
        // intervals are merged only where it is certain that they overlap:
        // - an interval with both boundaries null and closed covers every other interval, so it is the result;
        // - intervals that start at the start of the domain and have an unknown end overlap each other, and so
        //   do intervals that end at the end of the domain and have an unknown start;
        // - every other interval is kept as it is, because whether it overlaps another is unknown.
        // Null elements are excluded.
        public IEnumerable<CqlInterval<object?>?>? Collapse(IEnumerable<CqlInterval<object?>?>? intervals, string? precision)
        {
            if (intervals == null) return null;

            var result = new List<CqlInterval<object?>?>();
            var hasFromStart = false;
            var hasToEnd = false;
            foreach (var interval in intervals)
            {
                switch (interval)
                {
                    case null:
                        break;
                    case { low: null, high: null, lowClosed: true, highClosed: true }:
                        return new[] { interval };
                    case { low: null, high: null, lowClosed: true }:
                        if (!hasFromStart)
                            result.Add(interval);
                        hasFromStart = true;
                        break;
                    case { low: null, high: null, highClosed: true }:
                        if (!hasToEnd)
                            result.Add(interval);
                        hasToEnd = true;
                        break;
                    default:
                        result.Add(interval);
                        break;
                }
            }
            return result;
        }

        private IEnumerable<CqlInterval<T?>?>? CollapseHelper<T>(IEnumerable<CqlInterval<T?>?>? intervals, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?, string?, bool?> meets, Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (intervals == null) return null;
            // The input is enumerated once, also when it is a deferred sequence such as the result of a sort.
            var items = intervals as IReadOnlyCollection<CqlInterval<T?>?> ?? intervals.ToList();
            if (items.Count == 0)
                return new CqlInterval<T?>[0];

            // Sorted on the effective low boundary, because TryCombine below assumes the interval it merges
            // into starts no later than the one it merges in. An exclusive low is effectively one unit of
            // its own precision later than the raw value, so two raw lows can tie - or compare equal - where
            // the effective ones do not, which would otherwise hand TryCombine its operands the wrong way
            // round and drop the earlier part of the range.
            // "If the list of intervals contains nulls, they will be excluded from the resulting list."
            // (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section "Collapse")
            var sorted = SortBy(items.Where(i => i is not null), i => toClosed(i)!.low!, ListSortDirection.Ascending)?.ToList();
            if (sorted is null || sorted.Count == 0)
                return new CqlInterval<T?>[0];

            CqlInterval<T?>? TryCombine(CqlInterval<T?>? x, CqlInterval<T?>? y)
            {
                if (x == null || y == null) return null;

                // From spec language:
                // In other words, adjacent intervals within a sorted list are merged if they either overlap or meet.
                if ((meets(x, y, precision) ?? false) || (OverlapsHelper(x, y, precision, toClosed) ?? false))
                {
                    // The sort puts x no later than y, so the merged interval starts where x starts, and it
                    // ends where x ends when x includes y and where y ends otherwise.
                    var highFromX = IntervalIncludesInterval(x, y, precision!) ?? false;
                    var (low, lowClosed) = (x.low, x.lowClosed);
                    var (high, highClosed) = highFromX ? (x.high, x.highClosed) : (y.high, y.highClosed);

                    // Two intervals can have a boundary at the same point, one written open and one closed,
                    // as Interval(1, 7] and Interval[2, 7] do for the Integer 2. The specification does not
                    // say which form the result has. It takes the closed one, so that which of the two
                    // intervals comes first in the list does not decide it. Two boundaries are the same
                    // point here when their values compare as equal at their full precision; two values of
                    // different precision do not.
                    // The step of a Quantity is in the unit of the boundary, so the same point written in
                    // another unit can meet other intervals; a boundary is only replaced by one in its own unit.
                    // The effective boundaries are only needed, and only computed, when one of the two
                    // intervals has the boundary open and the other has it closed.
                    var (otherHigh, otherHighClosed) = highFromX ? (y.high, y.highClosed) : (x.high, x.highClosed);
                    var lowMayTie = lowClosed != true && y.lowClosed == true && haveTheSameUnit(low, y.low);
                    var highMayTie = highClosed != true && otherHighClosed == true && haveTheSameUnit(high, otherHigh);
                    var lowFromX = true;
                    if (lowMayTie || highMayTie)
                    {
                        var closedX = toClosed(x)!;
                        var closedY = toClosed(y)!;
                        if (lowMayTie && IsSame(Boundary<T?>.LowOf(closedX), Boundary<T?>.LowOf(closedY), null) == true)
                        {
                            (low, lowClosed) = (y.low, y.lowClosed);
                            lowFromX = false;
                        }

                        if (highMayTie && IsSame(Boundary<T?>.HighOf(closedX), Boundary<T?>.HighOf(closedY), null) == true)
                        {
                            (high, highClosed) = (otherHigh, otherHighClosed);
                            highFromX = !highFromX;
                        }
                    }

                    return lowFromX && highFromX ? x : new CqlInterval<T?>(low, high, lowClosed, highClosed);
                }
                else return null;
            };

            static bool haveTheSameUnit(T? left, T? right) =>
                left is not CqlQuantity leftQuantity || right is not CqlQuantity rightQuantity || leftQuantity.unit == rightQuantity.unit;

            // Walk the sorted intervals front to back, merging into the interval most recently added to the
            // result. Taking them off the front of the list instead shifts every remaining element down one slot
            // per interval, which costs a quadratic amount of copying for no gain - the visit order is the same.
            var result = new List<CqlInterval<T?>?>(sorted.Count);
            foreach (var next in sorted)
            {
                if (result.Count == 0)
                {
                    result.Add(next);
                    continue;
                }

                var combined = TryCombine(result[^1], next);
                if (combined == null)
                    result.Add(next);
                else
                    result[^1] = combined;
            }
            return result;

        }

        #endregion

        #region Contains

        // Contains is In with its operands the other way round, and the specification states both in the
        // same words: "returns true if the given point is equal to the starting or ending point of the
        // interval, or greater than the starting point and less than the ending point. For open interval
        // boundaries, exclusive comparison operators are used." (CQL 1.5.3 Errata 2, Appendix B - CQL
        // Reference, sections "Contains" and "In"). The two therefore share one implementation, which also
        // keeps contains in step with includes - "For the point-interval overload, this operator is a
        // synonym for the contains operator" (same appendix, section "Includes"). Normalizing the interval
        // to closed boundaries first would not do: that steps an exclusive boundary by one unit of the
        // boundary's own precision, which turns the exclusive comparison into an inclusive one whenever
        // the comparison itself runs at a coarser precision.
        public bool? Contains(CqlInterval<int?>? left, int? right, string? precision) =>
            In(right, left, precision);
        public bool? Contains(CqlInterval<long?>? left, long? right, string? precision) =>
            In(right, left, precision);
        public bool? Contains(CqlInterval<decimal?>? left, decimal? right, string? precision) =>
            In(right, left, precision);
        public bool? Contains(CqlInterval<CqlQuantity?>? left, CqlQuantity? right, string? precision) =>
            In(right, left, precision);

        public bool? Contains(CqlInterval<CqlDate?>? left, CqlDate? right, string? precision) =>
            In(right, left, precision);
        public bool? Contains(CqlInterval<CqlDateTime?>? left, CqlDateTime? right, string? precision) =>
            In(right, left, precision);
        public bool? Contains(CqlInterval<CqlTime?>? left, CqlTime? right, string? precision) =>
            In(right, left, precision);

        #endregion

        #region End

        // End is implemented in terms of the predecessor operator, and therefore is only defined for interval types
        // that implement the predecessor operator.

        public int? End(CqlInterval<int?>? argument)
        {
            if (argument == null)
                return null!;

            var highClosed = argument.highClosed ?? false;
            if (argument.high == null && !highClosed)
                return null;

            if (highClosed)
                return argument.high ?? MaxValue<int?>();
            else return Predecessor(argument.high);
        }

        public long? End(CqlInterval<long?>? argument)
        {
            if (argument == null)
                return null!;

            var highClosed = argument.highClosed ?? false;
            if (argument.high == null && !highClosed)
                return null;

            if (highClosed)
                return argument.high ?? MaxValue<long?>();
            else return Predecessor(argument.high);
        }
        public decimal? End(CqlInterval<decimal?>? argument)
        {
            if (argument == null)
                return null!;

            var highClosed = argument.highClosed ?? false;
            if (argument.high == null && !highClosed)
                return null;

            if (highClosed)
                return argument.high ?? MaxValue<decimal?>();
            else return Predecessor(argument.high);
        }
        public CqlQuantity? End(CqlInterval<CqlQuantity?>? argument)
        {
            if (argument == null)
                return null!;

            var highClosed = argument.highClosed ?? false;
            if (argument.high == null && !highClosed)
                return null;

            if (highClosed)
                return argument.high ?? MaxValue<CqlQuantity?>();
            else return Predecessor(argument.high);
        }

        public CqlDate? End(CqlInterval<CqlDate?>? argument)
        {
            if (argument == null)
                return null!;

            var highClosed = argument.highClosed ?? false;
            if (argument.high == null && !highClosed)
                return null;

            if (highClosed)
                return argument.high ?? MaxValue<CqlDate?>();
            else return Predecessor(argument.high);
        }
        public CqlDateTime? End(CqlInterval<CqlDateTime?>? argument)
        {
            if (argument == null)
                return null!;

            var highClosed = argument.highClosed ?? false;
            if (argument.high == null && !highClosed)
                return null;

            if (highClosed)
                return argument.high ?? MaxValue<CqlDateTime?>();
            else return Predecessor(argument.high);
        }
        public CqlTime? End(CqlInterval<CqlTime?>? argument)
        {
            if (argument == null)
                return null!;

            var highClosed = argument.highClosed ?? false;
            if (argument.high == null && !highClosed)
                return null;

            if (highClosed)
                return argument.high ?? MaxValue<CqlTime?>();
            else return Predecessor(argument.high);
        }

        #endregion

        #region Ends

        public bool? Ends<T>(CqlInterval<T> left, CqlInterval<T> right, string? precision)
        {
            if (left == null) return null;
            else if (right == null) return null;

            // "This operator uses the semantics described in the start and end operators to determine
            // interval boundaries." (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section "Ends"), so
            // an exclusive boundary is compared as the effective one - a step inward at the boundary's own
            // precision - not as the raw endpoint. Interval[@2026-01-01, @2026-01-03) ends
            // Interval[@2026-01-01, @2026-01-03] would otherwise be true on the equal raw high boundaries,
            // even though the first interval effectively ends a day earlier, on @2026-01-02.
            switch (left, right)
            {
                // Only the nullable point forms can be normalised and carry an unknown boundary, so a non-nullable
                // numeric interval is evaluated in its nullable form.
                case (CqlInterval<int> l, CqlInterval<int> r):
                    return Ends(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<long> l, CqlInterval<long> r):
                    return Ends(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<decimal> l, CqlInterval<decimal> r):
                    return Ends(ToNullablePoints(l), ToNullablePoints(r), precision);
            }

            left = ToClosedBoundaries(left)!;
            right = ToClosedBoundaries(right)!;

            var startsNoEarlier = IsAtOrAfter(Boundary<T>.LowOf(left), Boundary<T>.LowOf(right), precision);
            var sameEnd = IsSame(Boundary<T>.HighOf(left), Boundary<T>.HighOf(right), precision);

            return AndAllowingUnknown(startsNoEarlier, sameEnd);
        }
        #endregion

        #region Except
        public CqlInterval<int?>? Except(CqlInterval<int?>? left, CqlInterval<int?>? right) =>
            IntervalExceptHelper(left, right, ToClosed);
        public CqlInterval<long?>? Except(CqlInterval<long?>? left, CqlInterval<long?>? right) =>
            IntervalExceptHelper(left, right, ToClosed);
        public CqlInterval<decimal?>? Except(CqlInterval<decimal?>? left, CqlInterval<decimal?>? right) =>
            IntervalExceptHelper(left, right, ToClosed);
        public CqlInterval<CqlQuantity?>? Except(CqlInterval<CqlQuantity?>? left, CqlInterval<CqlQuantity?>? right) =>
            IntervalExceptHelper(left, right, ToClosed);
        public CqlInterval<CqlDate?>? Except(CqlInterval<CqlDate?>? left, CqlInterval<CqlDate?>? right) =>
            IntervalExceptHelper(left, right, ToClosed);
        public CqlInterval<CqlDateTime?>? Except(CqlInterval<CqlDateTime?>? left, CqlInterval<CqlDateTime?>? right) =>
            IntervalExceptHelper(left, right, ToClosed);
        public CqlInterval<CqlTime?>? Except(CqlInterval<CqlTime?>? left, CqlInterval<CqlTime?>? right) =>
            IntervalExceptHelper(left, right, ToClosed);
        public CqlInterval<T?>? IntervalExceptHelper<T>(CqlInterval<T?>? left, CqlInterval<T?>? right,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;
            var overlaps = OverlapsHelper(left, right, null, toClosed);

            if (overlaps == true)
            {
                var overlapsBefore = OverlapsBeforeHelper(left, right, null, toClosed);
                var overlapsAfter = OverlapsAfterHelper(left, right, null, toClosed);
                if (overlapsBefore == true && overlapsAfter == false)
                {
                    return toClosed(new CqlInterval<T?>(left.low, right.low, left.lowClosed, !right.lowClosed));
                }
                if (overlapsAfter == true && overlapsBefore == false)
                {
                    return toClosed(new CqlInterval<T?>(right.high, left.high, !right.highClosed, left.highClosed));
                }
                return null;
            }
            else if (overlaps == false)
            {
                return left;
            }
            return null;
        }

        #endregion

        #region Expand

        public IEnumerable<CqlDate>? Expand(CqlInterval<CqlDate>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // low is null and not closed or high is null and not closed
            // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
            // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
            // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
            // expensive to compute, and implementations are allowed to not return results for such an interval.
            if ((argument.low == null && !(argument.lowClosed ?? false)) || (argument.high == null && !(argument.highClosed ?? false)))
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            var interval = ToClosed(argument!)!;

            // A boundary whose closed equivalent cannot be represented is unknown, so the interval contributes nothing.
            if (interval.low == null || interval.high == null)
                return null;
            var expanded = new List<CqlDate>();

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
                    return expanded;

                // Adding a per finer than the lower boundary's precision is null, so the interval contributes nothing.
                if (interval.low!.Precision < precision)
                    return expanded;

                listItem = TruncateToPrecision(interval.low!, precision);
                highInterval = TruncateToPrecision(interval.high!, precision);
            }

            while (true)
            {
                Units.DatePrecisionToCqlUnits.TryGetValue(listItem!.Precision.ToString(), out var cqlunits);

                // The starting point is only returned for intervals of size per that end on or before the upper boundary.
                var onePrior = new CqlQuantity(1, cqlunits);
                var next = listItem.Add(per);

                // Adding a per drops its decimal portion, so a per below one unit of its precision adds nothing: the
                // partitions never advance and, as for a per of zero, no expansion can be computed.
                if (next is not null && Comparer.Compare(next, listItem, null) <= 0)
                    return null;

                // The partition ends one step before the next start. When that start cannot be represented, the end is
                // reached directly as start + (per - one step), so a partition ending at the type's maximum is still found.
                var high = next is not null ? next.Subtract(onePrior) : listItem.Add(PerLessOneStep(per, cqlunits));
                var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highInterval!, null) <= 0;
                if (!endsOnOrBeforeHigh)
                    break;

                expanded.Add(listItem);
                if (next is null)
                    break;
                listItem = next;
            }

            return expanded;
        }
        public IEnumerable<CqlDateTime>? Expand(CqlInterval<CqlDateTime>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // low is null and not closed or high is null and not closed
            // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
            // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
            // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
            // expensive to compute, and implementations are allowed to not return results for such an interval.
            if ((argument.low == null && !(argument.lowClosed ?? false)) || (argument.high == null && !(argument.highClosed ?? false)))
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            var interval = ToClosed(argument!)!;

            // A boundary whose closed equivalent cannot be represented is unknown, so the interval contributes nothing.
            if (interval.low == null || interval.high == null)
                return null;
            var expanded = new List<CqlDateTime>();

            // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
            if (per?.unit == null)
                per = CoarsestPer(interval.low!.Precision, interval.high!.Precision);

            var listItem = interval.low;
            var highInterval = interval.high;
            var perPrecision = PerUnitPrecision(per.unit);

            if (perPrecision is { } precision)
            {
                // Adding a per finer than the lower boundary's precision is null, so the interval contributes nothing.
                if (interval.low!.Precision < precision)
                    return expanded;

                listItem = TruncateToPrecision(interval.low!, precision);
                highInterval = TruncateToPrecision(interval.high!, precision);
            }

            while (true)
            {
                Units.DatePrecisionToCqlUnits.TryGetValue(listItem!.Precision.ToString(), out var cqlunits);

                // The starting point is only returned for intervals of size per that end on or before the upper boundary.
                var onePrior = new CqlQuantity(1, cqlunits);
                var next = listItem.Add(per);

                // Adding a per drops its decimal portion, so a per below one unit of its precision adds nothing: the
                // partitions never advance and, as for a per of zero, no expansion can be computed.
                if (next is not null && Comparer.Compare(next, listItem, null) <= 0)
                    return null;

                // The partition ends one step before the next start. When that start cannot be represented, the end is
                // reached directly as start + (per - one step), so a partition ending at the type's maximum is still found.
                var high = next is not null ? next.Subtract(onePrior) : listItem.Add(PerLessOneStep(per, cqlunits));
                var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highInterval!, null) <= 0;
                if (!endsOnOrBeforeHigh)
                    break;

                expanded.Add(listItem);
                if (next is null)
                    break;
                listItem = next;
            }

            return expanded;
        }
        public IEnumerable<CqlTime>? Expand(CqlInterval<CqlTime>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // low is null and not closed or high is null and not closed
            // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
            // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
            // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
            // expensive to compute, and implementations are allowed to not return results for such an interval.
            if ((argument.low == null && !(argument.lowClosed ?? false)) || (argument.high == null && !(argument.highClosed ?? false)))
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            var interval = ToClosed(argument!)!;

            // A boundary whose closed equivalent cannot be represented is unknown, so the interval contributes nothing.
            if (interval.low == null || interval.high == null)
                return null;
            var expanded = new List<CqlTime>();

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
                    return expanded;

                // Adding a per finer than the lower boundary's precision is null, so the interval contributes nothing.
                if (interval.low!.Precision < precision)
                    return expanded;

                listItem = TruncateToPrecision(interval.low!, precision);
                highInterval = TruncateToPrecision(interval.high!, precision);
            }

            while (true)
            {
                Units.DatePrecisionToCqlUnits.TryGetValue(listItem!.Precision.ToString(), out var cqlunits);

                // The starting point is only returned for intervals of size per that end on or before the upper boundary.
                var onePrior = new CqlQuantity(1, cqlunits);
                var next = listItem.Add(per);

                // Adding a per drops its decimal portion, so a per below one unit of its precision adds nothing: the
                // partitions never advance and, as for a per of zero, no expansion can be computed.
                if (next is not null && Comparer.Compare(next, listItem, null) <= 0)
                    return null;

                // The partition ends one step before the next start. When that start cannot be represented, the end is
                // reached directly as start + (per - one step), so a partition ending at the type's maximum is still found.
                var high = next is not null ? next.Subtract(onePrior) : listItem.Add(PerLessOneStep(per, cqlunits));
                var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highInterval!, null) <= 0;
                if (!endsOnOrBeforeHigh)
                    break;

                expanded.Add(listItem);
                if (next is null)
                    break;
                listItem = next;
            }

            return expanded;
        }
        public IEnumerable<decimal?>? Expand(CqlInterval<decimal?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // low is null and not closed or high is null and not closed
            // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
            // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
            // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
            // expensive to compute, and implementations are allowed to not return results for such an interval.
            if ((argument.low == null && !(argument.lowClosed ?? false)) || (argument.high == null && !(argument.highClosed ?? false)))
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            var interval = ToClosed(argument!)!;

            // A boundary whose closed equivalent cannot be represented is unknown, so the interval contributes nothing.
            if (interval.low == null || interval.high == null)
                return null;
            var expanded = new List<decimal?>();

            // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
            if (per == null)
                per = new CqlQuantity(1, "1");
            else
            {
                // If the per quantity is a datetime, bypass the expansion of input interval of type decimal
                if (per.unit is not null && Units.DatePrecisionToCqlUnits.Values.Contains(per.unit))
                    return expanded;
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
                        expanded.Add(listItem);
                    break;
                }

                // Adding a per too small for the magnitude of the start rounds it away, so the partitions never advance
                // and, as for a per of zero, no expansion can be computed.
                if (next <= listItem)
                    return null;

                // The starting point is only returned for intervals of size per that end on or before the upper boundary.
                // The boundaries of the result have the precision of per, so the interval ends one unit of per's scale
                // below the next start.
                var high = usesDefaultDecimalUnit ? decimal.Subtract(next, UnitAtScale(perScale)) : Predecessor(next);
                var endsOnOrBeforeHigh = high is not null && Comparer.Compare(high, highBoundary, null) <= 0;
                if (!endsOnOrBeforeHigh)
                    break;

                expanded.Add(listItem);
                listItem = next;
            }

            return expanded;
        }
        public IEnumerable<int?>? Expand(CqlInterval<int?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // low is null and not closed or high is null and not closed
            // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
            // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
            // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
            // expensive to compute, and implementations are allowed to not return results for such an interval.
            if ((argument.low == null && !(argument.lowClosed ?? false)) || (argument.high == null && !(argument.highClosed ?? false)))
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            var interval = ToClosed(argument!)!;

            // A boundary whose closed equivalent cannot be represented is unknown, so the interval contributes nothing.
            if (interval.low == null || interval.high == null)
                return null;
            var expanded = new List<int?>();

            // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
            if (per == null)
                per = new CqlQuantity(1, "1");
            else
            {
                // If the per quantity is a datetime, bypass the expansion of input interval of type integer
                if (per.unit is not null && Units.DatePrecisionToCqlUnits.Values.Contains(per.unit))
                    return expanded;
            }

            var perValue = per.value ?? 1;

            // A fractional per makes the spec produce Decimal points, which this Integer overload cannot represent.
            if (decimal.Truncate(perValue) != perValue)
                throw new CqlExpandFractionalPerError(perValue, per.unit, "Integer").ToException();

            var listItem = interval.low!.Value;
            while (true)
            {
                // The starting point is only returned for a partition of size per that ends on or before the
                // upper boundary. The end is computed in a wider type so a partition reaching the type's
                // maximum is still emitted, after which there is no next start; an end beyond even that type
                // lies beyond the upper boundary.
                if (OverflowGuard.Add((decimal)listItem, perValue - 1) is not { } end || end > interval.high!.Value)
                    break;

                expanded.Add(listItem);
                if (end == int.MaxValue)
                    break;
                listItem = (int)(end + 1);
            }

            return expanded;
        }
        public IEnumerable<long?>? Expand(CqlInterval<long?>? argument, CqlQuantity? per)
        {
            if (argument == null)
                return null;

            // low is null and not closed or high is null and not closed
            // For intervals with null boundaries (intervals with an undefined start or end date), if the boundary is open (e.g., Interval[0, null)),
            // the interval will not contribute any results to the output. If the boundary is closed (e.g., Interval[0, null]), in theory the interval
            // would contribute all intervals to the beginning or ending of the domain. In practice, because such an expansion is potentially too
            // expensive to compute, and implementations are allowed to not return results for such an interval.
            if ((argument.low == null && !(argument.lowClosed ?? false)) || (argument.high == null && !(argument.highClosed ?? false)))
                return null;

            // A per of zero or less never advances towards the high boundary, so no expansion can be computed.
            if (per?.value is <= 0)
                return null;

            var interval = ToClosed(argument!)!;

            // A boundary whose closed equivalent cannot be represented is unknown, so the interval contributes nothing.
            if (interval.low == null || interval.high == null)
                return null;
            var expanded = new List<long?>();

            // If the per argument is null, a per value will be constructed based on the coarsest precision of the boundaries of the intervals in the input set.
            if (per == null)
                per = new CqlQuantity(1, "1");
            else
            {
                // If the per quantity is a datetime, bypass the expansion of input interval of type long
                if (per.unit is not null && Units.DatePrecisionToCqlUnits.Values.Contains(per.unit))
                    return expanded;
            }

            var perValue = per.value ?? 1;

            // A fractional per makes the spec produce Decimal points, which this Long overload cannot represent.
            if (decimal.Truncate(perValue) != perValue)
                throw new CqlExpandFractionalPerError(perValue, per.unit, "Long").ToException();

            var listItem = interval.low!.Value;
            while (true)
            {
                // The starting point is only returned for a partition of size per that ends on or before the
                // upper boundary. The end is computed in a wider type so a partition reaching the type's
                // maximum is still emitted, after which there is no next start; an end beyond even that type
                // lies beyond the upper boundary.
                if (OverflowGuard.Add((decimal)listItem, perValue - 1) is not { } end || end > interval.high!.Value)
                    break;

                expanded.Add(listItem);
                if (end == long.MaxValue)
                    break;
                listItem = (long)(end + 1);
            }

            return expanded;
        }

        #endregion

        #region In
        public bool? In<T>(T? t, CqlInterval<T>? interval, string? precision)
        {
            if (t == null) return null;
            if (interval == null) return false;

            return IsIn(Boundary<T>.Of(t), interval, precision);
        }

        /// <summary>
        /// Whether the value that <paramref name="point"/> stands for is in <paramref name="interval"/>: true when every
        /// value from the low to the high end is, false when none is, otherwise unknown.
        /// </summary>
        public bool? In(CqlUncertain<int>? point, CqlInterval<int?>? interval, string? precision)
        {
            if (point is not { } value) return null;
            if (interval == null) return false;

            // Most intervals of Integer have a value at both ends. Those are compared as IsIn compares them, without
            // boxing the values.
            if (interval is { low: { } low, high: { } high })
                return AndAllowingUnknown(
                    interval.lowClosed ?? false ? CqlUncertain<int>.LessOrEqual(low, value) : CqlUncertain<int>.Less(low, value),
                    interval.highClosed ?? false ? CqlUncertain<int>.LessOrEqual(value, high) : CqlUncertain<int>.Less(value, high));

            return IsIn(
                value.IsCertain ? Boundary<int?>.Of(value.Low) : Boundary<int?>.UnknownBetween(value.Low, value.High),
                interval,
                precision);
        }

        private bool? IsIn<T>(Boundary<T> point, CqlInterval<T> interval, string? precision)
        {
            // "For open interval boundaries, exclusive comparison operators are used. For closed interval boundaries,
            // if the interval boundary is null, the result of the boundary comparison is considered true." (CQL 1.5.3
            // Errata 2, Appendix B - CQL Reference, section "In"). A boundary with a value is compared as given, not
            // as the effective one: stepping an open boundary inward by one unit of its own precision would turn the
            // exclusive comparison into an inclusive one whenever the comparison runs at a coarser precision. An open
            // boundary without a value is unknown but ranges over the values its interval permits, up to the effective
            // other boundary (see <see cref="Boundary{T}"/>), so a point at that boundary is in the interval whatever
            // the unknown one turns out to be, and a point beyond it is not. A point that compares as unknown against
            // a boundary (such as one less precise than the boundary that matches it at the point's precision, or
            // quantities with incommensurable units) leaves that boundary's predicate unknown as well.
            var effective = ToClosedForPointType(interval)!;
            var low = interval.low is { } lowValue
                ? interval.lowClosed ?? false
                    ? IsAtOrBefore(Boundary<T>.Of(lowValue), point, precision)
                    : IsBefore(Boundary<T>.Of(lowValue), point, precision)
                : interval.lowClosed ?? false
                    ? true
                    : IsAtOrBefore(Boundary<T>.UnknownBetween(default, effective.high), point, precision);
            if (low == false)
                return false;

            var high = interval.high is { } highValue
                ? interval.highClosed ?? false
                    ? IsAtOrAfter(Boundary<T>.Of(highValue), point, precision)
                    : IsAfter(Boundary<T>.Of(highValue), point, precision)
                : interval.highClosed ?? false
                    ? true
                    : IsAtOrAfter(Boundary<T>.UnknownBetween(effective.low, default), point, precision);

            return AndAllowingUnknown(low, high);
        }
        #endregion

        #region Includes
        public bool? IntervalIncludesElement<T>(CqlInterval<T>? interval, T t, string? precision) =>
            In(t, interval, precision);

        public bool? IntervalIncludesInterval<T>(CqlInterval<T>? larger, CqlInterval<T>? smaller, string? precision)
        {
            if (larger == null || smaller == null)
                return null;

            // Only the nullable point forms can be normalised and carry an unknown boundary, so a non-nullable
            // numeric interval is evaluated in its nullable form.
            switch (larger, smaller)
            {
                case (CqlInterval<int> l, CqlInterval<int> s):
                    return IntervalIncludesInterval(ToNullablePoints(l), ToNullablePoints(s), precision);
                case (CqlInterval<long> l, CqlInterval<long> s):
                    return IntervalIncludesInterval(ToNullablePoints(l), ToNullablePoints(s), precision);
                case (CqlInterval<decimal> l, CqlInterval<decimal> s):
                    return IntervalIncludesInterval(ToNullablePoints(l), ToNullablePoints(s), precision);
            }

            // "This operator uses the semantics described in the Start and End operators to determine
            // interval boundaries." (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section "Includes"),
            // so an exclusive boundary is compared as the effective one - a step inward at the boundary's
            // own precision. Without that, Interval[@2026-01-01, @2026-01-03] includes
            // Interval(@2026-01-01, @2026-01-03] would compare the equal raw low boundaries and never see
            // that the smaller interval starts a day later.
            larger = ToClosedForPointType(larger)!;
            smaller = ToClosedForPointType(smaller)!;

            var lowIncluded = IsAtOrBefore(Boundary<T>.LowOf(larger), Boundary<T>.LowOf(smaller), precision);
            if (lowIncluded == false)
                return false;

            var highIncluded = IsAtOrAfter(Boundary<T>.HighOf(larger), Boundary<T>.HighOf(smaller), precision);
            return AndAllowingUnknown(lowIncluded, highIncluded);
        }

        #endregion

        #region Included In

        public bool? IntervalIncludedIn<T>(CqlInterval<T>? smaller, CqlInterval<T>? larger, string? precision) =>
            IntervalIncludesInterval(larger, smaller, precision);

        #endregion

        #region Intersect

        public CqlInterval<T>? Intersect<T>(CqlInterval<T>? left, CqlInterval<T>? right)
        {
            if (left == null || right == null)
                return null;

            // The overlapping portion is determined from the effective boundaries. Read raw,
            // Interval[@2026-01-01, @2026-01-05) intersect Interval[@2026-01-05, @2026-01-08] yields the
            // empty Interval[@2026-01-05, @2026-01-05), where the two intervals in fact do not overlap at
            // all - "If the arguments do not overlap, this operator returns null." (CQL 1.5.3 Errata 2,
            // Appendix B - CQL Reference, section "Intersect").
            left = ToClosedForPointType(left)!;
            right = ToClosedForPointType(right)!;

            // "Note that open null boundaries of intervals are treaterd [sic] as uncertainties for the purposes
            // of interval computation." For Interval[1, 10] intersect Interval[5, null): "This results in an
            // interval that begins at 5, and ends at some value between 5 and 10." (CQL 1.5.3 Errata 2,
            // Language Semantics, section "Interval Operators"). A null closed boundary is the minimum or
            // maximum value of the point type; a null open boundary is unknown and ranges over the values its
            // own interval permits. Whether the intervals overlap, and which argument supplies each boundary
            // of the result, are decided over those ranges. When the overlap cannot be decided the result is
            // null; when the boundary cannot be decided it is emitted as a null open (unknown) boundary.
            var startsBeforeEnd = IsUnknownBoundary(right.low, right.lowClosed) || IsUnknownBoundary(left.high, left.highClosed)
                ? RangeGreaterOrEqual(HighBoundaryRange(left), LowBoundaryRange(right), null)
                : IsAtOrBeforeValue(right.low ?? MinValue<T>()!, left.high ?? MaxValue<T>()!);
            var endsAfterStart = IsUnknownBoundary(left.low, left.lowClosed) || IsUnknownBoundary(right.high, right.highClosed)
                ? RangeLessOrEqual(LowBoundaryRange(left), HighBoundaryRange(right), null)
                : IsAtOrBeforeValue(left.low ?? MinValue<T>()!, right.high ?? MaxValue<T>()!);
            if (AndAllowingUnknown(startsBeforeEnd, endsAfterStart) != true)
                return null;

            var (lowValue, lowClosed) = IsUnknownBoundary(left.low, left.lowClosed) || IsUnknownBoundary(right.low, right.lowClosed)
                ? LaterUncertainLowBoundary(left, right)
                : LaterLowBoundary(left, right);
            var (highValue, highClosed) = IsUnknownBoundary(left.high, left.highClosed) || IsUnknownBoundary(right.high, right.highClosed)
                ? EarlierUncertainHighBoundary(left, right)
                : EarlierHighBoundary(left, right);

            return new CqlInterval<T>(lowValue, highValue, lowClosed, highClosed);
        }

        // Whether a known boundary value is at or before another; null when the two cannot be compared, as two
        // quantities of different dimensions or two dates of different precision that agree as far as both go.
        private bool? IsAtOrBeforeValue<T>(T left, T right) =>
            Comparer.Compare(left!, right!, null) is { } comparison ? comparison <= 0 : null;

        // The later of two known low boundaries; a null (closed) low boundary is the minimum value. When the two
        // cannot be compared, the boundary is unknown (null open).
        private (T? value, bool closed) LaterLowBoundary<T>(CqlInterval<T> left, CqlInterval<T> right) =>
            Comparer.Compare(left.low ?? MinValue<T>()!, right.low ?? MinValue<T>()!, null) switch
            {
                > 0  => (left.low, left.lowClosed ?? false),
                0    => (left.low, (left.lowClosed ?? false) && (right.lowClosed ?? false)),
                < 0  => (right.low, right.lowClosed ?? false),
                null => (default, false),
            };

        // The earlier of two known high boundaries; a null (closed) high boundary is the maximum value. When the two
        // cannot be compared, the boundary is unknown (null open).
        private (T? value, bool closed) EarlierHighBoundary<T>(CqlInterval<T> left, CqlInterval<T> right) =>
            Comparer.Compare(left.high ?? MaxValue<T>()!, right.high ?? MaxValue<T>()!, null) switch
            {
                < 0  => (left.high, left.highClosed ?? false),
                0    => (left.high, (left.highClosed ?? false) && (right.highClosed ?? false)),
                > 0  => (right.high, right.highClosed ?? false),
                null => (default, false),
            };

        // The later of two low boundaries at least one of which is unknown: the boundary that is not earlier
        // than any value the other can take, or an unknown (null open) boundary when that depends on the
        // unknown value. When neither can be earlier than the other (the unknown boundary's range collapses
        // to the known boundary's value) the known boundary is taken, so the result does not depend on the
        // order of the arguments.
        private (T? value, bool closed) LaterUncertainLowBoundary<T>(CqlInterval<T> left, CqlInterval<T> right)
        {
            var leftRange = LowBoundaryRange(left);
            var rightRange = LowBoundaryRange(right);
            var leftIsLater = RangeGreaterOrEqual(leftRange, rightRange, null) == true;
            var rightIsLater = RangeLessOrEqual(leftRange, rightRange, null) == true;
            if (leftIsLater && rightIsLater)
                return !IsUnknownBoundary(left.low, left.lowClosed) ? (left.low, left.lowClosed ?? false) : (right.low, right.lowClosed ?? false);
            if (leftIsLater)
                return (left.low, left.lowClosed ?? false);
            if (rightIsLater)
                return (right.low, right.lowClosed ?? false);
            return (default, false);
        }

        // The earlier of two high boundaries at least one of which is unknown: the boundary that is not later
        // than any value the other can take, or an unknown (null open) boundary when that depends on the
        // unknown value. When neither can be later than the other (the unknown boundary's range collapses
        // to the known boundary's value) the known boundary is taken, so the result does not depend on the
        // order of the arguments.
        private (T? value, bool closed) EarlierUncertainHighBoundary<T>(CqlInterval<T> left, CqlInterval<T> right)
        {
            var leftRange = HighBoundaryRange(left);
            var rightRange = HighBoundaryRange(right);
            var leftIsEarlier = RangeLessOrEqual(leftRange, rightRange, null) == true;
            var rightIsEarlier = RangeGreaterOrEqual(leftRange, rightRange, null) == true;
            if (leftIsEarlier && rightIsEarlier)
                return !IsUnknownBoundary(left.high, left.highClosed) ? (left.high, left.highClosed ?? false) : (right.high, right.highClosed ?? false);
            if (leftIsEarlier)
                return (left.high, left.highClosed ?? false);
            if (rightIsEarlier)
                return (right.high, right.highClosed ?? false);
            return (default, false);
        }

        #endregion

        #region Meets

        public bool? Meets(CqlInterval<int?>? left, CqlInterval<int?>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? Meets(CqlInterval<long?>? left, CqlInterval<long?>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? Meets(CqlInterval<decimal?>? left, CqlInterval<decimal?>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }

        public bool? Meets(CqlInterval<CqlQuantity?>? left, CqlInterval<CqlQuantity?>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }

        public bool? Meets(CqlInterval<CqlDate?>? left, CqlInterval<CqlDate?>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? Meets(CqlInterval<CqlDateTime?>? left, CqlInterval<CqlDateTime?>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? Meets(CqlInterval<CqlTime?>? left, CqlInterval<CqlTime?>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        private bool? MeetsHelper<T>(CqlInterval<T> left, CqlInterval<T> right, string? precision, Func<T, T> successor, Func<T, T> predecessor)
        {
            if (left == null || right == null)
                return null;

            // A definite adjacency on either side decides true; otherwise an uncertain candidate leaves the
            // result unknown.
            var meetsBefore = MeetsAt(Boundary<T>.HighOf(left), Boundary<T>.LowOf(right), precision, successor, predecessor);
            if (meetsBefore == true)
                return true;

            return OrAllowingUnknown(meetsBefore, MeetsAt(Boundary<T>.HighOf(right), Boundary<T>.LowOf(left), precision, successor, predecessor));
        }

        #endregion

        #region Meets after

        public bool? MeetsAfter(CqlInterval<int?>? left, CqlInterval<int?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsAfterHelper(ToClosed(left), ToClosed(right), precision, Successor, Predecessor);
        }

        public bool? MeetsAfter(CqlInterval<long?>? left, CqlInterval<long?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsAfterHelper(ToClosed(left), ToClosed(right), precision, Successor, Predecessor);
        }

        public bool? MeetsAfter(CqlInterval<decimal?>? left, CqlInterval<decimal?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsAfterHelper(ToClosed(left), ToClosed(right), precision, Successor, Predecessor);
        }


        public bool? MeetsAfter(CqlInterval<CqlQuantity?>? left, CqlInterval<CqlQuantity?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsAfterHelper(ToClosed(left), ToClosed(right), precision, Successor, Predecessor);
        }

        public bool? MeetsAfter(CqlInterval<CqlDate?>? left, CqlInterval<CqlDate?> right, string? precision)
        {
            if (left == null || right == null) return null;

            return MeetsAfterHelper(ToClosed(left), ToClosed(right), precision, Successor, Predecessor);
        }

        public bool? MeetsAfter(CqlInterval<CqlDateTime?>? left, CqlInterval<CqlDateTime?> right, string? precision)
        {
            if (left == null || right == null) return null;

            return MeetsAfterHelper(ToClosed(left), ToClosed(right), precision, Successor, Predecessor);
        }
        public bool? MeetsAfter(CqlInterval<CqlTime?>? left, CqlInterval<CqlTime?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsAfterHelper(ToClosed(left), ToClosed(right), precision, Successor, Predecessor);
        }

        private bool? MeetsAfterHelper<T>(CqlInterval<T>? left, CqlInterval<T>? right, string? precision, Func<T, T> successor, Func<T, T> predecessor)
        {
            if (left == null || right == null)
                return null;

            // The first interval starts where the second one ends.
            return MeetsAt(Boundary<T>.HighOf(right), Boundary<T>.LowOf(left), precision, successor, predecessor);
        }

        #endregion

        #region Meets before

        public bool? MeetsBefore(CqlInterval<int?> left, CqlInterval<int?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsBeforeHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? MeetsBefore(CqlInterval<long?> left, CqlInterval<long?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsBeforeHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? MeetsBefore(CqlInterval<decimal?> left, CqlInterval<decimal?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsBeforeHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? MeetsBefore(CqlInterval<CqlQuantity?> left, CqlInterval<CqlQuantity?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsBeforeHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? MeetsBefore(CqlInterval<CqlDate?> left, CqlInterval<CqlDate?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsBeforeHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? MeetsBefore(CqlInterval<CqlDateTime?> left, CqlInterval<CqlDateTime?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsBeforeHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }
        public bool? MeetsBefore(CqlInterval<CqlTime?> left, CqlInterval<CqlTime?> right, string? precision)
        {
            if (left == null || right == null)
                return null;

            return MeetsBeforeHelper(ToClosed(left)!, ToClosed(right)!, precision, Successor, Predecessor);
        }

        private bool? MeetsBeforeHelper<T>(CqlInterval<T> left, CqlInterval<T> right, string? precision, Func<T, T> successor, Func<T, T> predecessor)
        {
            if (left == null || right == null)
                return null;

            // The first interval ends where the second one starts.
            return MeetsAt(Boundary<T>.HighOf(left), Boundary<T>.LowOf(right), precision, successor, predecessor);
        }

        /// <summary>
        /// Whether an interval ending at <paramref name="end"/> meets one starting at <paramref name="start"/>. "The
        /// meets operator returns true if the first interval ends immediately before the second interval starts, or if
        /// the first interval starts immediately after the second interval ends. In other words, if the ending point
        /// of the first interval is equal to the predecessor of the starting point of the second, or if the starting
        /// point of the first interval is equal to the successor of the ending point of the second." (CQL 1.5.3
        /// Errata 2, Appendix B - CQL Reference, section "Meets"). For values of one precision the two forms agree.
        /// The successor or predecessor of a Date, DateTime or Time is taken at the value's own precision and compared
        /// at the requested precision, where the forms can differ: an interval ending on @2023-06-01 meets, at month
        /// precision, one starting on @2023-07-01 because the day before that start is in June, and one ending on
        /// @2023-03-01 meets one starting on @2023-03-01 because the day after that end is in March. The intervals
        /// meet when either form holds. An end equal to the start is a shared point, so the intervals overlap rather
        /// than meet. Over the values an unknown boundary can take, a form holds for all of them, fails for all of
        /// them, or is unknown; the maximum of the point type has no successor and the minimum no predecessor, so a
        /// form fails for those values.
        /// </summary>
        private bool? MeetsAt<T>(Boundary<T> end, Boundary<T> start, string? precision, Func<T, T> successor, Func<T, T> predecessor) =>
            OrAllowingUnknown(
                StartIsSuccessorOfEnd(end, start, precision, successor),
                EndIsPredecessorOfStart(end, start, precision, predecessor));

        private bool? StartIsSuccessorOfEnd<T>(Boundary<T> end, Boundary<T> start, string? precision, Func<T, T> successor)
        {
            var (next, someHaveNoSuccessor) = SuccessorOf(end, successor);
            if (next is not { } following)
                return false;

            var same = IsSame(following, start, precision);
            return someHaveNoSuccessor ? (same == false ? false : null) : same;
        }

        private bool? EndIsPredecessorOfStart<T>(Boundary<T> end, Boundary<T> start, string? precision, Func<T, T> predecessor)
        {
            var (previous, someHaveNoPredecessor) = PredecessorOf(start, predecessor);
            if (previous is not { } preceding)
                return false;

            var same = IsSame(end, preceding, precision);
            return someHaveNoPredecessor ? (same == false ? false : null) : same;
        }

        /// <summary>
        /// The boundary one step after <paramref name="end"/>, for every value an unknown end can take, and whether
        /// some of those values have no successor (they are the maximum of the point type). The boundary is
        /// <c>null</c> when none of them has one.
        /// </summary>
        private (Boundary<T>? Next, bool SomeHaveNoSuccessor) SuccessorOf<T>(Boundary<T> end, Func<T, T> successor) =>
            end.Kind switch
            {
                BoundaryKind.Value   => successor(end.Value!) is { } value ? (Boundary<T>.Of(value), false) : (null, true),
                BoundaryKind.Unknown => successor(end.RangeLow ?? MinValue<T>()!) is { } least
                    ? (Boundary<T>.UnknownBetween(least, end.RangeHigh is { } high ? successor(high) : default),
                       end.RangeHigh is not { } greatest || successor(greatest) is null)
                    : (null, true),
                BoundaryKind.Minimum => successor(MinValue<T>()!) is { } value ? (Boundary<T>.Of(value), false) : (null, true),
                _                    => (null, true),
            };

        /// <summary>
        /// The boundary one step before <paramref name="start"/>, for every value an unknown start can take, and
        /// whether some of those values have no predecessor (they are the minimum of the point type). The boundary is
        /// <c>null</c> when none of them has one.
        /// </summary>
        private (Boundary<T>? Previous, bool SomeHaveNoPredecessor) PredecessorOf<T>(Boundary<T> start, Func<T, T> predecessor) =>
            start.Kind switch
            {
                BoundaryKind.Value   => predecessor(start.Value!) is { } value ? (Boundary<T>.Of(value), false) : (null, true),
                BoundaryKind.Unknown => predecessor(start.RangeHigh ?? MaxValue<T>()!) is { } greatest
                    ? (Boundary<T>.UnknownBetween(start.RangeLow is { } low ? predecessor(low) : default, greatest),
                       start.RangeLow is not { } least || predecessor(least) is null)
                    : (null, true),
                BoundaryKind.Maximum => predecessor(MaxValue<T>()!) is { } value ? (Boundary<T>.Of(value), false) : (null, true),
                _                    => (null, true),
            };

        #endregion

        #region Same As

        public bool? SameAs<T>(CqlInterval<T> @this, CqlInterval<T> other, string? precision)
        {
            if (@this == null || other == null)
                return null;

            // Only the nullable point forms can be normalised and carry an unknown boundary, so a non-nullable
            // numeric interval is evaluated in its nullable form.
            switch (@this, other)
            {
                case (CqlInterval<int> l, CqlInterval<int> r):
                    return SameAs(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<long> l, CqlInterval<long> r):
                    return SameAs(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<decimal> l, CqlInterval<decimal> r):
                    return SameAs(ToNullablePoints(l), ToNullablePoints(r), precision);
            }

            // "This operator uses the semantics described in the Start and End operators to determine interval
            // boundaries." (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section "Same As").
            return SameInterval(ToClosedForPointType(@this)!, ToClosedForPointType(other)!, precision);
        }

        #endregion

        #region On/Same Or After

        public bool? SameOrAfter(CqlInterval<int?> @this, CqlInterval<int?> other)
            => IntervalSameOrAfterHelper(@this, other, null, ToClosed);
        public bool? SameOrAfter(CqlInterval<long?> @this, CqlInterval<long?> other)
            => IntervalSameOrAfterHelper(@this, other, null, ToClosed);
        public bool? SameOrAfter(CqlInterval<decimal?> @this, CqlInterval<decimal?> other)
            => IntervalSameOrAfterHelper(@this, other, null, ToClosed);
        public bool? SameOrAfter(CqlInterval<CqlQuantity?> @this, CqlInterval<CqlQuantity?> other)
            => IntervalSameOrAfterHelper(@this, other, null, ToClosed);

        public bool? SameOrAfter(CqlInterval<CqlDate?>? @this, CqlInterval<CqlDate?>? other, string? precision)
        {
            if (@this == null || other == null)
                return null;

            return IntervalSameOrAfterHelper(@this, other, precision, ToClosed);
        }

        public bool? SameOrAfter(CqlInterval<CqlDateTime?>? @this, CqlInterval<CqlDateTime?>? other, string? precision)
        {
            if (@this == null || other == null)
                return null;

            return IntervalSameOrAfterHelper(@this, other, precision, ToClosed);
        }

        public bool? SameOrAfter(CqlInterval<CqlTime?>? @this, CqlInterval<CqlTime?>? other, string? precision)
        {
            if (@this == null || other == null)
                return null;

            return IntervalSameOrAfterHelper(@this, other, precision, ToClosed);
        }

        private bool? IntervalSameOrAfterHelper<T>(CqlInterval<T?>? @this,
            CqlInterval<T?>? other,
            string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (@this == null || other == null)
                return null;

            var thisClosed = toClosed(@this)!;
            var otherClosed = toClosed(other)!;

            // The first interval starts on or after the second one ends, under Start/End semantics.
            return IsAtOrAfter(Boundary<T?>.LowOf(thisClosed), Boundary<T?>.HighOf(otherClosed), precision);
        }

        #endregion

        #region On/Same Or Before

        public bool? SameOrBefore(CqlInterval<int?> @this, CqlInterval<int?> other)
            => IntervalSameOrBeforeHelper(@this, other, null, ToClosed);
        public bool? SameOrBefore(CqlInterval<long?> @this, CqlInterval<long?> other)
            => IntervalSameOrBeforeHelper(@this, other, null, ToClosed);
        public bool? SameOrBefore(CqlInterval<decimal?> @this, CqlInterval<decimal?> other)
            => IntervalSameOrBeforeHelper(@this, other, null, ToClosed);
        public bool? SameOrBefore(CqlInterval<CqlQuantity?> @this, CqlInterval<CqlQuantity?> other)
            => IntervalSameOrBeforeHelper(@this, other, null, ToClosed);
        public bool? SameOrBefore(CqlInterval<CqlDate?>? @this, CqlInterval<CqlDate?>? other, string? precision)
        {
            if (@this is null || other is null)
                return null;

            return IntervalSameOrBeforeHelper(@this, other, precision, ToClosed);
        }

        public bool? SameOrBefore(CqlInterval<CqlDateTime?>? @this, CqlInterval<CqlDateTime?>? other, string? precision)
        {
            if (@this == null || other == null)
                return null;

            return IntervalSameOrBeforeHelper(@this, other, precision, ToClosed);
        }

        public bool? SameOrBefore(CqlInterval<CqlTime?>? @this, CqlInterval<CqlTime?>? other, string? precision)
        {
            if (@this == null || other == null)
                return null;

            return IntervalSameOrBeforeHelper(@this, other, precision, ToClosed);
        }


        private bool? IntervalSameOrBeforeHelper<T>(CqlInterval<T?>? @this,
            CqlInterval<T?>? other,
            string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (@this == null || other == null)
                return null;

            var thisClosed = toClosed(@this)!;
            var otherClosed = toClosed(other)!;

            // The first interval ends on or before the second one starts, under Start/End semantics.
            return IsAtOrBefore(Boundary<T?>.HighOf(thisClosed), Boundary<T?>.LowOf(otherClosed), precision);
        }

        #endregion

        #region Overlaps

        public bool? Overlaps(CqlInterval<int?> left, CqlInterval<int?> right) =>
            OverlapsHelper(left, right, null, ToClosed);
        public bool? Overlaps(CqlInterval<long?> left, CqlInterval<long?> right) =>
            OverlapsHelper(left, right, null, ToClosed);
        public bool? Overlaps(CqlInterval<decimal?> left, CqlInterval<decimal?> right) =>
            OverlapsHelper(left, right, null, ToClosed);
        public bool? Overlaps(CqlInterval<CqlQuantity?> left, CqlInterval<CqlQuantity?> right) =>
            OverlapsHelper(left, right, null, ToClosed);
        public bool? Overlaps(CqlInterval<CqlDate?> left, CqlInterval<CqlDate?> right, string? precision) =>
            OverlapsHelper(left, right, precision, ToClosed);
        public bool? Overlaps(CqlInterval<CqlDateTime?> left, CqlInterval<CqlDateTime?> right, string? precision) =>
            OverlapsHelper(left, right, precision, ToClosed);
        public bool? Overlaps(CqlInterval<CqlTime?> left, CqlInterval<CqlTime?> right, string? precision) =>
            OverlapsHelper(left, right, precision, ToClosed);

        private bool? OverlapsHelper<T>(CqlInterval<T?>? left, CqlInterval<T?>? right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?>? toClosed)
        {
            if (left == null || right == null)
                return null;
            left = toClosed!(left!)!;
            right = toClosed!(right!)!;

            // "if the ending point of the first interval is greater than or equal to the starting point of the
            // second interval, and the starting point of the first interval is less than or equal to the ending
            // point of the second interval" (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section "Overlaps").
            var startsBeforeEnd = IsAtOrAfter(Boundary<T?>.HighOf(left), Boundary<T?>.LowOf(right), precision);
            var endsAfterStart = IsAtOrBefore(Boundary<T?>.LowOf(left), Boundary<T?>.HighOf(right), precision);

            return AndAllowingUnknown(startsBeforeEnd, endsAfterStart);
        }

        /// <summary>
        /// Returns whether the interval boundary is unknown: a null boundary that is not
        /// closed cannot be interpreted as the minimum or maximum value of the type.
        /// </summary>
        private static bool IsUnknownBoundary<T>(T? value, bool? closed) =>
            value is null && !(closed ?? false);

        /// <summary>
        /// The possible values of an interval's low boundary: a single value when known
        /// (a null closed boundary being the minimum), or - when unknown - anything from
        /// the minimum up to the interval's high boundary.
        /// </summary>
        private (T min, T max) LowBoundaryRange<T>(CqlInterval<T> interval)
        {
            if (IsUnknownBoundary(interval.low, interval.lowClosed))
                return (MinValue<T>(), interval.high is { } high ? high : MaxValue<T>());

            var low = interval.low is { } value ? value : MinValue<T>();
            return (low, low);
        }

        /// <summary>
        /// The possible values of an interval's high boundary: a single value when known
        /// (a null closed boundary being the maximum), or - when unknown - anything from
        /// the interval's low boundary up to the maximum.
        /// </summary>
        private (T min, T max) HighBoundaryRange<T>(CqlInterval<T> interval)
        {
            if (IsUnknownBoundary(interval.high, interval.highClosed))
                return (interval.low is { } low ? low : MinValue<T>(), MaxValue<T>());

            var high = interval.high is { } value ? value : MaxValue<T>();
            return (high, high);
        }

        // Three-valued comparisons over boundary ranges: true when every possible value
        // satisfies the comparison, false when none does, null otherwise.
        private bool? RangeGreaterOrEqual<T>((T min, T max) x, (T min, T max) y, string? precision)
        {
            if (Comparer.Compare(x.min!, y.max!, precision) >= 0) return true;
            if (Comparer.Compare(x.max!, y.min!, precision) < 0) return false;
            return null;
        }

        private bool? RangeLessOrEqual<T>((T min, T max) x, (T min, T max) y, string? precision)
        {
            if (Comparer.Compare(x.max!, y.min!, precision) <= 0) return true;
            if (Comparer.Compare(x.min!, y.max!, precision) > 0) return false;
            return null;
        }

        #endregion

        #region Overlaps After

        public bool? OverlapsAfter(CqlInterval<int?>? left, CqlInterval<int?>? right) =>
            OverlapsAfterHelper(left, right, null, ToClosed);
        public bool? OverlapsAfter(CqlInterval<long?>? left, CqlInterval<long?>? right) =>
            OverlapsAfterHelper(left, right, null, ToClosed);
        public bool? OverlapsAfter(CqlInterval<decimal?>? left, CqlInterval<decimal?>? right) =>
            OverlapsAfterHelper(left, right, null, ToClosed);
        public bool? OverlapsAfter(CqlInterval<CqlQuantity?> left, CqlInterval<CqlQuantity?> right) =>
            OverlapsAfterHelper(left, right, null, ToClosed);

        public bool? OverlapsAfter(CqlInterval<CqlDate?>? left, CqlInterval<CqlDate?>? right, string? precision) =>
            OverlapsAfterHelper(left, right, precision, ToClosed);
        public bool? OverlapsAfter(CqlInterval<CqlDateTime?>? left, CqlInterval<CqlDateTime?>? right, string? precision) =>
            OverlapsAfterHelper(left, right, precision, ToClosed);
        public bool? OverlapsAfter(CqlInterval<CqlTime?>? left, CqlInterval<CqlTime?>? right, string? precision) =>
            OverlapsAfterHelper(left, right, precision, ToClosed);

        private bool? OverlapsAfterHelper<T>(CqlInterval<T?>? left, CqlInterval<T?>? right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;
            left = toClosed(left!)!;
            right = toClosed(right!)!;

            // "the first interval overlaps the second and ends after it" (CQL 1.5.3 Errata 2, Appendix B - CQL
            // Reference, section "Overlaps"): the first starts at or before the second's end and ends after it. Both
            // comparisons involve the second interval's end, so an unknown end is decided over the values it can take.
            return OverCompletions(left, right, precision, (lowLeft, highLeft, _, highRight, p) =>
                AndAllowingUnknown(IsAtOrBefore(lowLeft, highRight, p), IsAfter(highLeft, highRight, p)));
        }

        #endregion

        #region Overlaps before
        public bool? OverlapsBefore(CqlInterval<int?>? left, CqlInterval<int?>? right) =>
            OverlapsBeforeHelper(left, right, null, ToClosed);
        public bool? OverlapsBefore(CqlInterval<long?>? left, CqlInterval<long?>? right) =>
            OverlapsBeforeHelper(left, right, null, ToClosed);
        public bool? OverlapsBefore(CqlInterval<decimal?>? left, CqlInterval<decimal?>? right) =>
            OverlapsBeforeHelper(left, right, null, ToClosed);
        public bool? OverlapsBefore(CqlInterval<CqlQuantity?>? left, CqlInterval<CqlQuantity?>? right) =>
            OverlapsBeforeHelper(left, right, null, ToClosed);
        public bool? OverlapsBefore(CqlInterval<CqlDate?>? left, CqlInterval<CqlDate?>? right, string? precision) =>
            OverlapsBeforeHelper(left, right, precision, ToClosed);
        public bool? OverlapsBefore(CqlInterval<CqlTime?>? left, CqlInterval<CqlTime?>? right, string? precision) =>
            OverlapsBeforeHelper(left, right, precision, ToClosed);
        public bool? OverlapsBefore(CqlInterval<CqlDateTime?>? left, CqlInterval<CqlDateTime?>? right, string? precision) =>
            OverlapsBeforeHelper(left, right, precision, ToClosed);

        public bool? OverlapsBeforeHelper<T>(CqlInterval<T?>? left, CqlInterval<T?>? right, string? precision,
            Func<CqlInterval<T?>?, CqlInterval<T?>?> toClosed)
        {
            if (left == null || right == null)
                return null;
            left = toClosed(left);
            right = toClosed(right);

            // "the first interval overlaps the second and starts before it" (CQL 1.5.3 Errata 2, Appendix B - CQL
            // Reference, section "Overlaps"): the first ends at or after the second's start and starts before it. Both
            // comparisons involve the second interval's start, so an unknown start is decided over the values it can take.
            return OverCompletions(left!, right!, precision, (lowLeft, highLeft, lowRight, _, p) =>
                AndAllowingUnknown(IsAtOrAfter(highLeft, lowRight, p), IsBefore(lowLeft, lowRight, p)));
        }

        #endregion

        #region Point from

        // A unit interval is one whose effective start and end are the same point, so both the unit test
        // and the extracted point use the effective boundaries: "define \"PointFromExclusive\":
        // point from Interval[4, 5) // 4" (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section
        // "Point From").
        public T? PointFrom<T>(CqlInterval<T?>? argument)
        {
            if (argument == null)
                return default;

            var closed = ToClosedBoundaries(argument)!;

            // A null open boundary is unknown, so the interval has no known point.
            if (IsUnknownBoundary(closed.low, closed.lowClosed) || IsUnknownBoundary(closed.high, closed.highClosed))
                return default;

            // A null closed boundary is the minimum or maximum value of the point type, so an
            // interval with two of them spans the whole domain and is never a unit interval.
            if (closed.low is not null || closed.high is not null)
            {
                var start = closed.low ?? MinValue<T?>();
                var end = closed.high ?? MaxValue<T?>();
                if (Comparer.Compare(start!, end!, null) == 0)
                    return start;
            }

            throw new CqlException<CqlPointFromNonUnitIntervalError>(
                new(argument.low, argument.high, argument.lowClosed ?? false, argument.highClosed ?? false));
        }

        #endregion

        #region Properly Includes/Included In

        public bool? IntervalProperlyIncludedInInterval<T>(CqlInterval<T>? left, CqlInterval<T>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            // Only the nullable point forms can carry an unknown boundary, which the normalisation
            // below may produce, so a non-nullable numeric interval is evaluated in its nullable form.
            switch (left, right)
            {
                case (CqlInterval<int> l, CqlInterval<int> r):
                    return IntervalProperlyIncludedInInterval(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<long> l, CqlInterval<long> r):
                    return IntervalProperlyIncludedInInterval(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<decimal> l, CqlInterval<decimal> r):
                    return IntervalProperlyIncludedInInterval(ToNullablePoints(l), ToNullablePoints(r), precision);
            }

            // An open boundary with a value is the successor or predecessor of that value under
            // Start/End semantics, so both operands are normalised to closed boundaries first;
            // [1, 10] and (0, 11) then compare as the same interval.
            left = ToClosedBoundaries(left)!;
            right = ToClosedBoundaries(right)!;

            // Complete inclusion is only proper inclusion when the two are not the same interval. Inclusion and
            // sameness compare the same boundaries, so an unknown boundary is decided over the values it can take:
            // Interval[0, 0] includes Interval(null, null) only when the latter is Interval[0, 0] itself.
            return OverCompletions(left, right, precision, (lowLeft, highLeft, lowRight, highRight, p) =>
                AndAllowingUnknown(IsAtOrBefore(lowRight, lowLeft, p), IsAtOrAfter(highRight, highLeft, p)) switch
                {
                    true          => !AndAllowingUnknown(IsSame(lowLeft, lowRight, p), IsSame(highLeft, highRight, p)),
                    var included  => included,
                });
        }

        public bool? IntervalProperlyIncludesInterval<T>(CqlInterval<T>? left, CqlInterval<T>? right, string? precision) =>
            IntervalProperlyIncludedInInterval(right, left, precision);

        /// <summary>
        /// Whether both intervals cover the same range under Start/End semantics: equal boundary
        /// values - a null closed boundary being the minimum or maximum value of the point type -
        /// and equal closedness on both ends. An unknown boundary leaves the answer indeterminate.
        /// </summary>
        private bool? SameInterval<T>(CqlInterval<T> left, CqlInterval<T> right, string? precision)
        {
            // Each end is compared on its own, so a definite difference on one end decides the answer
            // even when the other end is unknown.
            var sameLow = IsSame(Boundary<T>.LowOf(left), Boundary<T>.LowOf(right), precision);
            var sameHigh = IsSame(Boundary<T>.HighOf(left), Boundary<T>.HighOf(right), precision);
            return AndAllowingUnknown(sameLow, sameHigh);
        }

        /// <summary>
        /// Whether both boundaries of the interval are known once it is normalised to closed
        /// boundaries, so that it covers a representable range rather than an unknown or
        /// unbounded one.
        /// </summary>
        private bool HasKnownBoundaries<T>(CqlInterval<T>? interval) =>
            ToClosedBoundaries(interval) is { low: not null, high: not null };

        /// <summary>
        /// Normalises an interval's open boundaries with a value to their closed equivalent
        /// (successor for the low boundary, predecessor for the high boundary) for every point
        /// type that has a successor and predecessor. A null open boundary stays open, since it is
        /// unknown; an interval over any other point type is returned as is.
        /// </summary>
        private CqlInterval<T>? ToClosedBoundaries<T>(CqlInterval<T>? interval) =>
            interval switch
            {
                null                          => null,
                CqlInterval<int?> i           => (CqlInterval<T>?)(object?)ToClosed(i),
                CqlInterval<long?> i          => (CqlInterval<T>?)(object?)ToClosed(i),
                CqlInterval<decimal?> i       => (CqlInterval<T>?)(object?)ToClosed(i),
                CqlInterval<CqlQuantity?> i   => (CqlInterval<T>?)(object?)ToClosed(i),
                CqlInterval<CqlDate?> i       => (CqlInterval<T>?)(object?)ToClosed(i),
                CqlInterval<CqlDateTime?> i   => (CqlInterval<T>?)(object?)ToClosed(i),
                CqlInterval<CqlTime?> i       => (CqlInterval<T>?)(object?)ToClosed(i),
                _                             => interval,
            };

        private static CqlInterval<T?> ToNullablePoints<T>(CqlInterval<T> interval) where T : struct =>
            new(interval.low, interval.high, interval.lowClosed, interval.highClosed);

        public bool? ElementProperlyIncludedInInterval<T>(T left, CqlInterval<T>? right)
        {
            if (left == null || right == null)
                return null;

            // Only the nullable point forms can be normalised and carry an unknown boundary, so a non-nullable
            // numeric interval is evaluated in its nullable form.
            switch (right)
            {
                case CqlInterval<int> r:
                    return ElementProperlyIncludedInInterval((int?)(object)left, ToNullablePoints(r));
                case CqlInterval<long> r:
                    return ElementProperlyIncludedInInterval((long?)(object)left, ToNullablePoints(r));
                case CqlInterval<decimal> r:
                    return ElementProperlyIncludedInInterval((decimal?)(object)left, ToNullablePoints(r));
            }

            // The interval's boundaries are its effective ones - see the interval-interval overload above.
            return InsideAndNotTheOnlyPoint(left, ToClosedForPointType(right)!, null);
        }

        public bool? ElementProperlyIncludedInInterval(CqlDate left, CqlInterval<CqlDate>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            // The interval's boundaries are its effective ones - see the interval-interval overload above.
            // Each comparison stops at the first precision that only one of its values has, so a point that
            // differs from a boundary at a precision both have is decided however precise each of them is.
            return InsideAndNotTheOnlyPoint(left, ToClosedForPointType(right)!, precision);
        }

        public bool? ElementProperlyIncludedInInterval(CqlDateTime left, CqlInterval<CqlDateTime>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            // The interval's boundaries are its effective ones - see the interval-interval overload above.
            // Each comparison stops at the first precision that only one of its values has, so a point that
            // differs from a boundary at a precision both have is decided however precise each of them is.
            return InsideAndNotTheOnlyPoint(left, ToClosedForPointType(right)!, precision);
        }

        public bool? ElementProperlyIncludedInInterval(CqlTime left, CqlInterval<CqlTime>? right, string? precision)
        {
            if (left == null || right == null)
                return null;

            // The interval's boundaries are its effective ones - see the interval-interval overload above.
            // Each comparison stops at the first precision that only one of its values has, so a point that
            // differs from a boundary at a precision both have is decided however precise each of them is.
            return InsideAndNotTheOnlyPoint(left, ToClosedForPointType(right)!, precision);
        }

        /// <summary>
        /// Whether <paramref name="point"/> is in <paramref name="closed"/> and the interval is not a unit interval
        /// containing only that point. "For the point-interval overload, this operator returns true if the point is in
        /// (i.e. included in) the interval, and the interval is not a unit interval containing only the point."
        /// (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section "Properly Included In"). A point at a boundary of
        /// a wider interval is therefore properly included. A boundary without a value is decided by what it stands
        /// for (see <see cref="Boundary{T}"/>), so either boundary can settle the result on its own; an unknown
        /// boundary that may coincide with the point leaves it unknown.
        /// </summary>
        private bool? InsideAndNotTheOnlyPoint<T>(T point, CqlInterval<T> closed, string? precision)
        {
            var boundary = Boundary<T>.Of(point);
            var low = Boundary<T>.LowOf(closed);
            var high = Boundary<T>.HighOf(closed);

            var inside = AndAllowingUnknown(IsAtOrAfter(boundary, low, precision), IsAtOrBefore(boundary, high, precision));
            if (inside != true)
                return inside;

            return !AndAllowingUnknown(IsSame(boundary, low, precision), IsSame(boundary, high, precision));
        }

        public bool? IntervalProperlyIncludesElement<T>(CqlInterval<T>? left, T right) =>
            ElementProperlyIncludedInInterval(right, left);

        public bool? IntervalProperlyIncludesElement(CqlInterval<CqlDate>? left, CqlDate right, string? precision) =>
            ElementProperlyIncludedInInterval(right, left, precision);

        public bool? IntervalProperlyIncludesElement(CqlInterval<CqlDateTime>? left, CqlDateTime right, string? precision) =>
            ElementProperlyIncludedInInterval(right, left, precision);

        public bool? IntervalProperlyIncludesElement(CqlInterval<CqlTime>? left, CqlTime right, string? precision) =>
            ElementProperlyIncludedInInterval(right, left, precision);


        #endregion

        #region Size

        public int? IntervalSize(CqlInterval<int?>? argument)
        {
            var minimum = MinValue<int>();
            var pointSize = Subtract(Successor(minimum), minimum);
            var closed = ToClosed(argument);
            if (closed == null) return default(int);
            return Add(Subtract(closed.high ?? MaxValue<int>(), closed.low ?? MinValue<int>()), pointSize);
        }

        public decimal? IntervalSize(CqlInterval<decimal?>? argument)
        {
            var minimum = MinValue<decimal>();
            var pointSize = Subtract(Successor(minimum), minimum);
            var closed = ToClosed(argument);
            if (closed == null)
                return default(decimal);
            return Add(Subtract(closed.high ?? MaxValue<decimal>(), closed.low ?? MinValue<decimal>()), pointSize);
        }
        public long? IntervalSize(CqlInterval<long?>? argument)
        {
            var minimum = MinValue<long>();
            var pointSize = Subtract(Successor(minimum), minimum);
            var closed = ToClosed(argument);
            if (closed == null)
                return default(long);
            return Add(Subtract(closed.high ?? MaxValue<long>(), closed.low ?? MinValue<long>()), pointSize);
        }

        #endregion

        #region Start

        public int? Start(CqlInterval<int?>? argument)
        {
            if (argument == null)
                return null;

            var isLowClosed = argument.lowClosed ?? false;
            if (argument.low == null && !isLowClosed)
                return null;

            if (isLowClosed)
                return argument.low ?? MinValue<int?>();
            else return Successor(argument.low);
        }
        public long? Start(CqlInterval<long?>? argument)
        {
            if (argument == null)
                return null;

            var isLowClosed = argument.lowClosed ?? false;
            if (argument.low == null && !isLowClosed)
                return null;

            if (isLowClosed)
                return argument.low ?? MinValue<long?>();
            else return Successor(argument.low);
        }
        public decimal? Start(CqlInterval<decimal?>? argument)
        {
            if (argument == null)
                return null;

            var isLowClosed = argument.lowClosed ?? false;
            if (argument.low == null && !isLowClosed)
                return null;

            if (isLowClosed)
                return argument.low ?? MinValue<decimal?>();
            else return Successor(argument.low);
        }
        public CqlQuantity? Start(CqlInterval<CqlQuantity?>? argument)
        {
            if (argument == null)
                return null;

            var isLowClosed = argument.lowClosed ?? false;
            if (argument.low == null && !isLowClosed)
                return null;

            if (isLowClosed)
                return argument.low ?? MinValue<CqlQuantity?>();
            else return Successor(argument.low);
        }

        public CqlDate? Start(CqlInterval<CqlDate?>? argument)
        {
            if (argument == null)
                return null;

            var isLowClosed = argument.lowClosed ?? false;
            if (argument.low == null && !isLowClosed)
                return null;

            if (isLowClosed)
                return argument.low ?? MinValue<CqlDate?>();
            else return Successor(argument.low);
        }
        public CqlDateTime? Start(CqlInterval<CqlDateTime?>? argument)
        {
            if (argument == null)
                return null;

            var isLowClosed = argument.lowClosed ?? false;
            if (argument.low == null && !isLowClosed)
                return null;

            if (isLowClosed)
                return argument.low ?? MinValue<CqlDateTime?>();
            else return Successor(argument.low);
        }
        public CqlTime? Start(CqlInterval<CqlTime?>? argument)
        {
            if (argument == null)
                return null;

            var isLowClosed = argument.lowClosed ?? false;
            if (argument.low == null && !isLowClosed)
                return null;

            if (isLowClosed)
                return argument.low ?? MinValue<CqlTime?>();
            else return Successor(argument.low);
        }

        #endregion

        #region Starts

        public bool? Starts<T>(CqlInterval<T>? starts, CqlInterval<T>? other, string? precision)
        {
            if (starts == null || other == null)
                return null;

            // "This operator uses the semantics described in the start and end operators to determine
            // interval boundaries." (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section "Starts"), so
            // an exclusive boundary is compared as the effective one - a step inward at the boundary's own
            // precision - not as the raw endpoint. Interval(@2026-01-01, @2026-01-02] starts
            // Interval[@2026-01-01, @2026-01-03] would otherwise be true on its raw low boundary, even
            // though its effective start is @2026-01-02.
            switch (starts, other)
            {
                // Only the nullable point forms can be normalised and carry an unknown boundary, so a non-nullable
                // numeric interval is evaluated in its nullable form.
                case (CqlInterval<int> l, CqlInterval<int> r):
                    return Starts(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<long> l, CqlInterval<long> r):
                    return Starts(ToNullablePoints(l), ToNullablePoints(r), precision);
                case (CqlInterval<decimal> l, CqlInterval<decimal> r):
                    return Starts(ToNullablePoints(l), ToNullablePoints(r), precision);
            }

            starts = ToClosedBoundaries(starts)!;
            other = ToClosedBoundaries(other)!;

            var sameStart = IsSame(Boundary<T>.LowOf(starts), Boundary<T>.LowOf(other), precision);
            var endsNoLater = IsAtOrBefore(Boundary<T>.HighOf(starts), Boundary<T>.HighOf(other), precision);

            return AndAllowingUnknown(sameStart, endsNoLater);
        }

        #endregion

        #region Union

        public CqlInterval<T>? Union<T>(CqlInterval<T>? left, CqlInterval<T>? right)
        {
            if (left == null || right == null) return null;

            // Detecting intervals that meet (see #1359) requires the point-type specific
            // ToClosed and Successor overloads; dispatch on the runtime point type.
            object? unioned = (left, right) switch
            {
                (CqlInterval<int?> l, CqlInterval<int?> r) => (object?)IntervalUnionHelper(l, r, ToClosed, Successor),
                (CqlInterval<long?> l, CqlInterval<long?> r) => IntervalUnionHelper(l, r, ToClosed, Successor),
                (CqlInterval<decimal?> l, CqlInterval<decimal?> r) => IntervalUnionHelper(l, r, ToClosed, Successor),
                (CqlInterval<CqlQuantity?> l, CqlInterval<CqlQuantity?> r) => IntervalUnionHelper(l, r, ToClosed, Successor),
                (CqlInterval<CqlDate?> l, CqlInterval<CqlDate?> r) => IntervalUnionHelper(l, r, ToClosed, Successor),
                (CqlInterval<CqlDateTime?> l, CqlInterval<CqlDateTime?> r) => IntervalUnionHelper(l, r, ToClosed, Successor),
                (CqlInterval<CqlTime?> l, CqlInterval<CqlTime?> r) => IntervalUnionHelper(l, r, ToClosed, Successor),
                _ => IntervalUnionHelper(left, right, static interval => interval, successor: null),
            };
            return (CqlInterval<T>?)unioned;
        }

        private CqlInterval<T>? IntervalUnionHelper<T>(
            CqlInterval<T>? left,
            CqlInterval<T>? right,
            Func<CqlInterval<T>?, CqlInterval<T>?> toClosed,
            Func<T, T>? successor)
        {
            if (left == null || right == null) return null;
            left = toClosed(left)!;
            right = toClosed(right)!;

            // A null open boundary is unknown, so where the union starts or ends has no answer.
            if (IsUnknownBoundary(left.low, left.lowClosed) || IsUnknownBoundary(left.high, left.highClosed)
                || IsUnknownBoundary(right.low, right.lowClosed) || IsUnknownBoundary(right.high, right.highClosed))
                return null;

            // Order the intervals so that 'first' starts on or before 'second';
            // a null low boundary is the minimum value.
            var (first, second) =
                Comparer.Compare(left.low ?? MinValue<T>()!, right.low ?? MinValue<T>()!, null) <= 0
                    ? (left, right)
                    : (right, left);

            // The union exists when the intervals overlap or meet. A null high boundary is
            // the maximum value, which trivially overlaps; otherwise the intervals meet when
            // the successor of the first interval's high boundary reaches the second
            // interval's low boundary. The successor is only computed when the overlap check
            // fails, so it can never be asked for the successor of the maximum value.
            var secondLow = second.low ?? MinValue<T>()!;
            bool overlapsOrMeets =
                first.high is not { } firstHigh
                || Comparer.Compare(firstHigh, secondLow, null) >= 0
                || (successor is not null && Comparer.Compare(successor(firstHigh)!, secondLow, null) == 0);

            if (!overlapsOrMeets)
                return null;

            // The result runs from the first interval's low boundary to the later of the
            // two high boundaries; a null high boundary is the maximum value.
            var highSide = first.high is { } high
                ? second.high is { } otherHigh && Comparer.Compare(high, otherHigh, null) >= 0 ? first : second
                : first;

            return new CqlInterval<T>(first.low, highSide.high, first.lowClosed, highSide.highClosed);
        }

        #endregion

        #region Size

        // Size is (end of argument - start of argument) + point-size (§9.B Size), the point-size being the step from a
        // value to its successor: 1 for Integer and Long, and the Decimal minimum precision for Decimal and Quantity.
        // Start and End give a closed null boundary the type's minimum or maximum and an open null boundary null, so
        // the size is null for a null interval, an open null boundary, or a result the type cannot represent.

        public int? Size(CqlInterval<int?>? argument) => Add(Subtract(End(argument), Start(argument)), 1);

        public long? Size(CqlInterval<long?>? argument) => Add(Subtract(End(argument), Start(argument)), 1L);

        public decimal? Size(CqlInterval<decimal?>? argument) =>
            Add(Subtract(End(argument), Start(argument)), MinDecimalPrecisionValue);

        public CqlQuantity? Size(CqlInterval<CqlQuantity?>? argument)
        {
            if (Start(argument) is not { } start || End(argument) is not { } end)
                return null;

            // The minimum and maximum Quantity have unit '1'; a closed null boundary takes the other boundary's unit.
            var unit = argument!.low?.unit ?? argument.high?.unit;
            if (argument.low is null) start = new CqlQuantity(start.value, unit);
            if (argument.high is null) end = new CqlQuantity(end.value, unit);

            return Subtract(end, start) is { } width ? Add(width, new CqlQuantity(MinDecimalPrecisionValue, width.unit)) : null;
        }

        #endregion

        #region Width

        public int? Width(CqlInterval<int?>? @this)
        {
            var closedInterval = ToClosed(@this);
            return closedInterval == null || closedInterval.low == null || closedInterval.high == null
                 ? null
                 : Subtract(End(closedInterval), Start(closedInterval));
        }

        public long? Width(CqlInterval<long?>? @this)
        {
            var closedInterval = ToClosed(@this);

            return closedInterval == null || closedInterval.low == null || closedInterval.high == null
                ? null
                 : Subtract(End(closedInterval), Start(closedInterval));
        }
        public decimal? Width(CqlInterval<decimal?>? @this)
        {
            var closedInterval = ToClosed(@this);
            return closedInterval == null || closedInterval.low == null || closedInterval.high == null
                ? null
                 : Subtract(End(closedInterval), Start(closedInterval));
        }

        public CqlQuantity? Width(CqlInterval<CqlQuantity?>? @this)
        {
            var closedInterval = ToClosed(@this!)!;
            return closedInterval == null || closedInterval.low == null || closedInterval.high == null
                ? null
                : Subtract(End(closedInterval), Start(closedInterval));
        }

        #endregion

        /// <summary>
        /// Normalizes an interval to its effective boundaries - the ones the Start and End operators
        /// return - by dispatching to the <see cref="ToClosed(CqlInterval{int?}?)"/> overload for the
        /// runtime point type. An operator over an unconstrained point type cannot call ToClosed
        /// directly, because closing a boundary needs that point type's predecessor and successor.
        /// An interval over a point type that has neither - for which Start and End are not defined
        /// either - is returned unchanged.
        /// </summary>
        private CqlInterval<T>? ToClosedForPointType<T>(CqlInterval<T>? interval)
        {
            object? closed = interval switch
            {
                null                        => null,
                CqlInterval<int?> i         => (object?)ToClosed(i),
                CqlInterval<long?> i        => ToClosed(i),
                CqlInterval<decimal?> i     => ToClosed(i),
                CqlInterval<CqlQuantity?> i => ToClosed(i),
                CqlInterval<CqlDate?> i     => ToClosed(i),
                CqlInterval<CqlDateTime?> i => ToClosed(i),
                CqlInterval<CqlTime?> i     => ToClosed(i),
                _                           => interval,
            };
            return (CqlInterval<T>?)closed;
        }

        public CqlInterval<int?>? ToClosed(CqlInterval<int?>? interval) => ToClosedHelper(interval, Predecessor, Successor);
        public CqlInterval<long?>? ToClosed(CqlInterval<long?>? interval) => ToClosedHelper(interval, Predecessor, Successor);
        public CqlInterval<decimal?>? ToClosed(CqlInterval<decimal?>? interval) => ToClosedHelper(interval, Predecessor, Successor);
        public CqlInterval<CqlQuantity?>? ToClosed(CqlInterval<CqlQuantity?>? interval) => ToClosedHelper(interval, Predecessor, Successor);
        public CqlInterval<CqlDate?>? ToClosed(CqlInterval<CqlDate?>? interval) => ToClosedHelper(interval, Predecessor, Successor);
        public CqlInterval<CqlDateTime?>? ToClosed(CqlInterval<CqlDateTime?>? interval) => ToClosedHelper(interval, Predecessor, Successor);
        public CqlInterval<CqlTime?>? ToClosed(CqlInterval<CqlTime?>? interval) => ToClosedHelper(interval, Predecessor, Successor);

        protected CqlInterval<T>? ToClosedHelper<T>(CqlInterval<T>? interval, Func<T, T> predecessor, Func<T, T> successor)
        {
            if (interval == null) return null;
            var lowClosed = true;
            var highClosed = true;

            if ((interval!.lowClosed ?? false) && (interval.highClosed ?? false)) return interval;

            // An open boundary whose successor or predecessor cannot be represented (the value is
            // already the maximum or minimum of the type) has no known closed equivalent and stays
            // open and null, so it is treated as unknown rather than as the opposite extreme.
            T newLow, newHigh;
            if (!(interval.lowClosed ?? false))
            {
                if (interval.low != null)
                {
                    newLow = successor(interval.low);
                    if (newLow is null)
                        lowClosed = false;
                }
                else
                {
                    lowClosed = false;
                    newLow = interval.low;
                }
            }
            else
            {
                newLow = interval.low;
            }

            if (!(interval.highClosed ?? false))

            {
                if (interval.high != null)
                {
                    newHigh = predecessor(interval.high);
                    if (newHigh is null)
                        highClosed = false;
                }
                else
                {
                    highClosed = false;
                    newHigh = interval.high;
                }
            }
            else
            {
                newHigh = interval.high;
            }
            return new CqlInterval<T>(newLow, newHigh, lowClosed, highClosed);
        }
    }
}
