/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// The sort operators give a deferred sequence: <see cref="ICqlOperators.SortBy{T}"/> and
/// <see cref="ICqlOperators.ListSort{T}"/> read and sort their source when the result is first enumerated, once.
/// <see cref="ICqlOperators.Collapse(IEnumerable{CqlInterval{int?}}, string)"/> enumerates its input once.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class SortOperatorTests
{
    private static ICqlOperators Sut() => FhirCqlContext.WithDataSource().Operators;

    /// <summary>A sequence that counts how often it is enumerated.</summary>
    private sealed class CountingSequence<T>(IReadOnlyList<T> items) : IEnumerable<T>
    {
        public int Enumerations { get; private set; }

        public IEnumerator<T> GetEnumerator()
        {
            Enumerations++;
            return items.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>A type the runtime has no comparer for.</summary>
    private sealed class Incomparable;

    /// <summary>
    /// Sorts a list that nothing else refers to, enumerates the result once, and returns the result with a weak
    /// reference to the list. Not inlined, so that no local of the caller keeps the list alive.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (IEnumerable<int?> Sorted, WeakReference<List<int?>> Source) SortedOnceWithItsSource(
        Func<IEnumerable<int?>, IEnumerable<int?>> sort)
    {
        var source = new List<int?> { 3, 1, 2 };
        var sorted = sort(source);
        _ = sorted.ToList();
        return (sorted, new WeakReference<List<int?>>(source));
    }

    [TestMethod]
    public void SortBy_ResultNotEnumerated_ReadsNoElementAndCallsNoKeySelector()
    {
        var source = new CountingSequence<int?>([3, 1, 2]);
        var keySelectorCalls = 0;

        var sorted = Sut().SortBy(source, item => { keySelectorCalls++; return item!; }, ListSortDirection.Ascending);

        Assert.IsNotNull(sorted);
        Assert.AreEqual(0, source.Enumerations);
        Assert.AreEqual(0, keySelectorCalls);
    }

    [TestMethod]
    public void SortBy_ResultEnumeratedTwice_ReadsTheSourceOnceAndCallsTheKeySelectorOncePerElement()
    {
        var source = new CountingSequence<int?>([3, 1, 2]);
        var keySelectorCalls = 0;
        var sorted = Sut().SortBy(source, item => { keySelectorCalls++; return item!; }, ListSortDirection.Ascending)!;

        var first = sorted.ToList();
        var second = sorted.ToList();

        CollectionAssert.AreEqual(new int?[] { 1, 2, 3 }, first);
        CollectionAssert.AreEqual(first, second);
        Assert.AreEqual(1, source.Enumerations);
        Assert.AreEqual(3, keySelectorCalls);
    }

    [TestMethod]
    public void SortBy_Ascending_PutsElementsWithoutKeyFirstAndKeepsTheOrderOfEqualKeys()
    {
        (string Name, int? Key)[] source = [("c", 2), ("x", null), ("a", 1), ("b", 1), ("y", null)];

        var sorted = Sut().SortBy(source, item => item.Key!, ListSortDirection.Ascending)!;

        CollectionAssert.AreEqual(new[] { "x", "y", "a", "b", "c" }, sorted.Select(item => item.Name).ToList());
    }

    [TestMethod]
    public void SortBy_Descending_PutsElementsWithoutKeyLastAndKeepsTheOrderOfEqualKeys()
    {
        (string Name, int? Key)[] source = [("a", 1), ("x", null), ("c", 2), ("b", 1), ("y", null)];

        var sorted = Sut().SortBy(source, item => item.Key!, ListSortDirection.Descending)!;

        CollectionAssert.AreEqual(new[] { "c", "a", "b", "x", "y" }, sorted.Select(item => item.Name).ToList());
    }

    [TestMethod]
    public void SortBy_KeySelectorThrows_ThrowsWhenEnumeratedAndNotWhenCalled()
    {
        int?[] source = [3, 1, 2];

        var sorted = Sut().SortBy<int?>(source, _ => throw new InvalidOperationException("key"), ListSortDirection.Ascending)!;

        Assert.ThrowsExactly<InvalidOperationException>(() => sorted.ToList());
        Assert.ThrowsExactly<InvalidOperationException>(() => sorted.ToList());
    }

    [TestMethod]
    public void SortBy_SourceChangedAfterTheFirstEnumeration_LaterEnumerationsGiveTheFirstResult()
    {
        var source = new List<int?> { 3, 1, 2 };
        var sorted = Sut().SortBy(source, item => item!, ListSortDirection.Ascending)!;

        var first = sorted.ToList();
        source.Add(0);
        source[0] = 9;
        var second = sorted.ToList();

        CollectionAssert.AreEqual(new int?[] { 1, 2, 3 }, first);
        CollectionAssert.AreEqual(first, second);
    }

    [TestMethod]
    public void SortBy_SourceChangedBeforeTheFirstEnumeration_ShowsInTheResult()
    {
        var source = new List<int?> { 3, 1, 2 };
        var sorted = Sut().SortBy(source, item => item!, ListSortDirection.Ascending)!;

        source.Add(0);

        CollectionAssert.AreEqual(new int?[] { 0, 1, 2, 3 }, sorted.ToList());
    }

    [TestMethod]
    public void SortBy_AfterTheFirstEnumeration_NoLongerHoldsItsSource()
    {
        var (sorted, source) = SortedOnceWithItsSource(
            items => Sut().SortBy(items, item => item!, ListSortDirection.Ascending)!);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(source.TryGetTarget(out _));
        CollectionAssert.AreEqual(new int?[] { 1, 2, 3 }, sorted.ToList());
    }

    [TestMethod]
    public void SortBy_NullSource_GivesNull() =>
        Assert.IsNull(Sut().SortBy<int?>(null, item => item!, ListSortDirection.Ascending));

    [TestMethod]
    public void SortBy_UnknownOrder_ThrowsWhenCalled() =>
        Assert.ThrowsExactly<NotSupportedException>(() => Sut().SortBy<int?>([1], item => item!, (ListSortDirection)42));

    [TestMethod]
    public void ListSort_ResultNotEnumerated_ReadsNoElement()
    {
        var source = new CountingSequence<int?>([3, 1, 2]);

        var sorted = Sut().ListSort(source, ListSortDirection.Ascending);

        Assert.IsNotNull(sorted);
        Assert.AreEqual(0, source.Enumerations);
    }

    [TestMethod]
    public void ListSort_ResultEnumeratedTwice_ReadsTheSourceOnce()
    {
        var source = new CountingSequence<int?>([3, null, 1, 2]);
        var sorted = Sut().ListSort(source, ListSortDirection.Ascending)!;

        var first = sorted.ToList();
        var second = sorted.ToList();

        CollectionAssert.AreEqual(new int?[] { null, 1, 2, 3 }, first);
        CollectionAssert.AreEqual(first, second);
        Assert.AreEqual(1, source.Enumerations);
    }

    [TestMethod]
    public void ListSort_Ascending_PutsNullsFirstAndKeepsTheOrderOfEqualElements()
    {
        // One gram and a thousand milligrams compare as equal and are two values.
        var gram = new CqlQuantity(1m, "g");
        var milligrams = new CqlQuantity(1000m, "mg");
        CqlQuantity?[] source = [new CqlQuantity(2m, "g"), gram, null, milligrams];

        var sorted = Sut().ListSort(source, ListSortDirection.Ascending)!.ToList();

        Assert.AreEqual(4, sorted.Count);
        Assert.IsNull(sorted[0]);
        Assert.AreSame(gram, sorted[1]);
        Assert.AreSame(milligrams, sorted[2]);
        Assert.AreSame(source[0], sorted[3]);
    }

    [TestMethod]
    public void ListSort_Descending_PutsNullsLastAndReversesTheOrderOfEqualElements()
    {
        var gram = new CqlQuantity(1m, "g");
        var milligrams = new CqlQuantity(1000m, "mg");
        CqlQuantity?[] source = [gram, null, new CqlQuantity(2m, "g"), milligrams];

        var sorted = Sut().ListSort(source, ListSortDirection.Descending)!.ToList();

        Assert.AreEqual(4, sorted.Count);
        Assert.AreSame(source[2], sorted[0]);
        Assert.AreSame(milligrams, sorted[1]);
        Assert.AreSame(gram, sorted[2]);
        Assert.IsNull(sorted[3]);
    }

    /// <summary>
    /// Dates, DateTimes and Times sort by the earliest value they can stand for and then by precision, so the result
    /// does not depend on the order of the source, and descending is the reverse of ascending.
    /// </summary>
    [TestMethod]
    public void ListSort_DateTimesOfDifferentPrecision_SortByEarliestValueThenByPrecision()
    {
        CqlDateTime?[] ascending =
        [
            null,
            new CqlDateTime(2012, null, null, null, null, null, null, null, null),
            new CqlDateTime(2012, 1, null, null, null, null, null, null, null),
            new CqlDateTime(2012, 1, 1, null, null, null, null, null, null),
            new CqlDateTime(2012, 1, 1, 0, null, null, null, 0, 0),
            new CqlDateTime(2012, 1, 1, 0, 0, null, null, 0, 0),
            new CqlDateTime(2012, 1, 1, 0, 0, 0, null, 0, 0),
            new CqlDateTime(2012, 1, 1, 0, 0, 0, 0, 0, 0),
            new CqlDateTime(2012, 1, 1, 12, null, null, null, 0, 0),
            new CqlDateTime(2012, 6, 15, null, null, null, null, null, null),
        ];

        AssertSortsTo(ascending);
    }

    [TestMethod]
    public void ListSort_DatesOfDifferentPrecision_SortByEarliestValueThenByPrecision() =>
        AssertSortsTo<CqlDate?>(
        [
            null,
            new CqlDate(2012, null, null),
            new CqlDate(2012, 1, null),
            new CqlDate(2012, 1, 1),
            new CqlDate(2012, 1, 2),
            new CqlDate(2012, 2, null),
        ]);

    [TestMethod]
    public void ListSort_TimesOfDifferentPrecision_SortByEarliestValueThenByPrecision() =>
        AssertSortsTo<CqlTime?>(
        [
            null,
            new CqlTime(10, null, null, null, null, null),
            new CqlTime(10, 0, null, null, null, null),
            new CqlTime(10, 0, 0, null, null, null),
            new CqlTime(10, 0, 0, 0, null, null),
            new CqlTime(10, 15, null, null, null, null),
            new CqlTime(11, null, null, null, null, null),
        ]);

    /// <summary>
    /// 06:00 at +05:30 is 00:30 UTC. At hour precision it equals midnight UTC; its earliest value lies between
    /// 00:15 UTC and 01:00 UTC.
    /// </summary>
    [TestMethod]
    public void ListSort_DateTimesInDifferentOffsets_SortByEarliestValueAsInstants() =>
        AssertSortsTo<CqlDateTime?>(
        [
            new CqlDateTime(2012, 1, 1, 0, null, null, null, 0, 0),
            new CqlDateTime(2012, 1, 1, 0, 15, null, null, 0, 0),
            new CqlDateTime(2012, 1, 1, 6, null, null, null, 5, 30),
            new CqlDateTime(2012, 1, 1, 3, null, null, null, 2, 0),
            new CqlDateTime(2012, 1, 1, 1, 0, 0, 0, 0, 0),
        ]);

    /// <summary>
    /// Two Times in different offsets that compare as equal at hour precision sort by their earliest values, as
    /// DateTimes do. The comparison of Times reads 06:00 at +05:30 as 11:30 and 10:00 at +02:00 as 12:00; the sort
    /// follows the comparison, and this test is about the order among values that compare as equal, not about that
    /// reading. See https://github.com/FirelyTeam/firely-cql-sdk/issues/2404.
    /// </summary>
    [TestMethod]
    public void ListSort_TimesInDifferentOffsets_SortByEarliestValueWhereTheyCompareAsEqual() =>
        AssertSortsTo<CqlTime?>(
        [
            new CqlTime(11, null, null, null, 0, 0),
            new CqlTime(11, 15, null, null, 0, 0),
            new CqlTime(6, null, null, null, 5, 30),
            new CqlTime(10, null, null, null, 2, 0),
            new CqlTime(12, 0, 0, 0, 0, 0),
        ]);

    [TestMethod]
    public void SortBy_DateTimeAndTimeKeysOfDifferentPrecision_SortByEarliestValueThenByPrecision()
    {
        CqlDateTime[] dateTimes =
        [
            new(2012, null, null, null, null, null, null, null, null),
            new(2012, 1, 1, null, null, null, null, null, null),
            new(2012, 3, null, null, null, null, null, null, null),
        ];
        CqlTime[] times = [new(10, null, null, null, null, null), new(10, 0, null, null, null, null), new(10, 0, 0, 1, null, null)];

        AssertSameElements(dateTimes, Sut().SortBy(Enumerable.Reverse(dateTimes), item => item, ListSortDirection.Ascending)!.ToList());
        AssertSameElements(times, Sut().SortBy(Enumerable.Reverse(times), item => item, ListSortDirection.Ascending)!.ToList());
        AssertSameElements(Enumerable.Reverse(times).ToList(), Sut().SortBy(times, item => item, ListSortDirection.Descending)!.ToList());
    }

    [TestMethod]
    public void SortBy_DateKeysOfDifferentPrecision_SortByEarliestValueThenByPrecision()
    {
        CqlDate[] ascending = [new(2012, null, null), new(2012, 1, null), new(2012, 1, 1), new(2012, 6, null)];
        var source = new[] { ascending[2], ascending[3], ascending[0], ascending[1] }
            .Select(date => (Key: date, Name: date.ToString()))
            .ToList();

        var sortedAscending = Sut().SortBy(source, item => item.Key, ListSortDirection.Ascending)!.Select(item => item.Key).ToList();
        var sortedDescending = Sut().SortBy(source, item => item.Key, ListSortDirection.Descending)!.Select(item => item.Key).ToList();

        AssertSameElements(ascending, sortedAscending);
        AssertSameElements(Enumerable.Reverse(ascending).ToList(), sortedDescending);
    }

    /// <summary>
    /// Sorts rotations and the reverse of <paramref name="ascending"/> and expects that order, and its reverse for a
    /// descending sort.
    /// </summary>
    private static void AssertSortsTo<T>(IReadOnlyList<T> ascending)
    {
        var descending = Enumerable.Reverse(ascending).ToList();
        var sources = Enumerable.Range(0, ascending.Count)
            .Select(shift => ascending.Skip(shift).Concat(ascending.Take(shift)).ToList())
            .Append(descending);
        foreach (var source in sources)
        {
            AssertSameElements(ascending, Sut().ListSort(source, ListSortDirection.Ascending)!.ToList());
            AssertSameElements(descending, Sut().ListSort(source, ListSortDirection.Descending)!.ToList());
        }
    }

    private static void AssertSameElements<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual)
    {
        Assert.AreEqual(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
            Assert.AreSame(expected[i], actual[i], $"Element {i}: expected {expected[i]}, found {actual[i]}.");
    }

    [TestMethod]
    public void ListSort_SourceChangedAfterTheFirstEnumeration_LaterEnumerationsGiveTheFirstResult()
    {
        var source = new List<int?> { 3, null, 1, 2 };
        var sorted = Sut().ListSort(source, ListSortDirection.Ascending)!;

        var first = sorted.ToList();
        source.Add(0);
        source[0] = 9;
        var second = sorted.ToList();

        CollectionAssert.AreEqual(new int?[] { null, 1, 2, 3 }, first);
        CollectionAssert.AreEqual(first, second);
    }

    [TestMethod]
    public void ListSort_AfterTheFirstEnumeration_NoLongerHoldsItsSource()
    {
        var (sorted, source) = SortedOnceWithItsSource(items => Sut().ListSort(items, ListSortDirection.Ascending)!);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(source.TryGetTarget(out _));
        CollectionAssert.AreEqual(new int?[] { 1, 2, 3 }, sorted.ToList());
    }

    [TestMethod]
    public void ListSort_ElementsCannotBeCompared_ThrowsWhenEnumeratedAndNotWhenCalled()
    {
        Incomparable[] source = [new(), new()];

        var sorted = Sut().ListSort(source, ListSortDirection.Ascending)!;

        // The sort wraps what the comparer throws.
        var onFirstRead = Assert.ThrowsExactly<InvalidOperationException>(() => sorted.ToList());
        Assert.IsInstanceOfType<ArgumentException>(onFirstRead.InnerException);
        Assert.ThrowsExactly<InvalidOperationException>(() => sorted.ToList());
    }

    [TestMethod]
    public void ListSort_NullSource_GivesNull() =>
        Assert.IsNull(Sut().ListSort<int?>(null, ListSortDirection.Ascending));

    [TestMethod]
    public void ListSort_UnknownOrder_ThrowsWhenCalled() =>
        Assert.ThrowsExactly<NotSupportedException>(() => Sut().ListSort<int?>([1], (ListSortDirection)42));

    [TestMethod]
    public void Collapse_InputIsADeferredSequence_EnumeratesItOnce()
    {
        var source = new CountingSequence<CqlInterval<int?>?>(
        [
            new CqlInterval<int?>(5, 9, true, true),
            new CqlInterval<int?>(1, 3, true, true),
            new CqlInterval<int?>(2, 6, true, true),
        ]);

        var collapsed = Sut().Collapse(source, null)!.ToList();

        Assert.AreEqual(1, collapsed.Count);
        Assert.AreEqual(1, collapsed[0]!.low);
        Assert.AreEqual(9, collapsed[0]!.high);
        Assert.AreEqual(1, source.Enumerations);
    }

    [TestMethod]
    public void Collapse_InputIsTheResultOfSortBy_ReadsTheUnsortedSourceOnce()
    {
        var source = new CountingSequence<CqlInterval<int?>?>(
        [
            new CqlInterval<int?>(5, 9, true, true),
            new CqlInterval<int?>(1, 3, true, true),
        ]);
        var keySelectorCalls = 0;
        var sut = Sut();
        var sorted = sut.SortBy(source, interval => { keySelectorCalls++; return interval!.low!; }, ListSortDirection.Ascending);

        var collapsed = sut.Collapse(sorted, null)!.ToList();

        Assert.AreEqual(2, collapsed.Count);
        Assert.AreEqual(1, source.Enumerations);
        Assert.AreEqual(2, keySelectorCalls);
    }
}
