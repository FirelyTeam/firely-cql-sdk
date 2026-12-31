/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// The sort operators over values whose CQL comparison can be unknown: dates and times of different precision, and
/// uncertainties whose ranges overlap. A sort orders every pair of them, the same way in both directions, so it gives
/// a result for a list of any length.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class SortUnknownOrderTests
{
    private static readonly ICqlOperators Operators = FhirCqlContext.WithDataSource().Operators;

    /// <summary>An element with the key it is sorted by, so that two elements with equal keys can be told apart.</summary>
    private sealed record Item(object Key);

    private static object Range(int low, int high) => new CqlUncertain<int>(low, high);

    private static List<object> SortKeys(IEnumerable<object> keys, ListSortDirection direction) =>
        Operators.SortBy(keys.Select(key => new Item(key)), item => item.Key, direction)!.Select(item => item.Key).ToList();

    /// <summary>
    /// How the ascending sort orders two keys: whichever comes first for both orders of the source, or 0 when each
    /// source keeps its own order.
    /// </summary>
    private static int Order(object x, object y)
    {
        var (first, second) = (new Item(x), new Item(y));
        var forwards = ReferenceEquals(sortedFirst(first, second), first);
        var backwards = ReferenceEquals(sortedFirst(second, first), first);
        return (forwards, backwards) switch
        {
            (true, true)   => -1,
            (false, false) => 1,
            (true, false)  => 0,
            _              => throw new AssertFailedException($"The order of {x} and {y} depends on which comes first, and is the reverse of it."),
        };

        static Item sortedFirst(Item a, Item b) =>
            Operators.SortBy<Item>([a, b], item => item.Key, ListSortDirection.Ascending)!.First();
    }

    private static void AssertConsistentOrder(IReadOnlyList<object> values, bool transitive = true)
    {
        var order = new int[values.Count, values.Count];
        for (var i = 0; i < values.Count; i++)
            for (var j = 0; j < values.Count; j++)
                order[i, j] = i == j ? 0 : Order(values[i], values[j]);

        for (var i = 0; i < values.Count; i++)
            for (var j = 0; j < values.Count; j++)
            {
                Assert.AreEqual(-order[j, i], order[i, j], $"{values[i]} and {values[j]}");
                if (!transitive || order[i, j] > 0)
                    continue;

                for (var k = 0; k < values.Count; k++)
                    if (order[j, k] <= 0)
                        Assert.AreEqual(
                            Math.Min(order[i, j], order[j, k]),
                            order[i, k],
                            $"{values[i]}, {values[j]} and {values[k]}");
            }
    }

    private static List<object> RandomValues(int count, Func<Random, object> create)
    {
        var random = new Random(132);
        return Enumerable.Range(0, count).Select(_ => create(random)).ToList();
    }

    private static object RandomDate(Random random)
    {
        var precision = random.Next(3);
        return Operators.Date(2012 + random.Next(2), precision > 0 ? 1 + random.Next(2) : null, precision > 1 ? 1 + random.Next(2) : null)!;
    }

    private static CqlDateTime RandomDateTime(Random random, decimal? offset)
    {
        var precision = random.Next(7);
        return Operators.DateTime(
            2012,
            component(1, 1),
            component(2, 1),
            component(3, 0),
            component(4, 0),
            component(5, 0),
            component(6, 0),
            precision >= 3 ? offset : null)!;

        int? component(int finest, int lowest) => precision >= finest ? lowest + random.Next(2) : null;
    }

    private static object RandomTime(Random random)
    {
        var precision = random.Next(4);
        return Operators.Time(random.Next(2), component(1), component(2), component(3))!;

        int? component(int finest) => precision >= finest ? random.Next(2) : null;
    }

    private static object RandomInteger(Random random)
    {
        var low = random.Next(6);
        return random.Next(3) == 0 ? low : Range(low, low + random.Next(4));
    }

    [TestMethod]
    [DataRow(ListSortDirection.Ascending)]
    [DataRow(ListSortDirection.Descending)]
    public void OverlappingUncertainties_SortByLowEndAndThenByHighEnd(ListSortDirection direction)
    {
        // Every range overlaps every other one. Every seventh position, modulo a count that 7 does not divide.
        var ascending = Enumerable.Range(0, 200).Select(i => Range(i / 2, 1000 + i % 2)).ToList();
        var source = Enumerable.Range(0, 200).Select(i => ascending[i * 7 % 200]).ToList();
        var expected = direction == ListSortDirection.Ascending ? ascending : Enumerable.Reverse(ascending).ToList();

        CollectionAssert.AreEqual(expected, SortKeys(source, direction));
        CollectionAssert.AreEqual(expected, Operators.ListSort(source, direction)!.ToList());
    }

    [TestMethod]
    [DataRow(17)]
    [DataRow(18)]
    [DataRow(40)]
    [DataRow(1000)]
    public void OverlappingUncertainties_SortAtAnyLength(int count)
    {
        var source = Enumerable.Range(0, count).Select(i => (CqlUncertain<int>?)new CqlUncertain<int>(i, i + 1000)).ToList();

        CollectionAssert.AreEqual(source, Operators.ListSort(source, ListSortDirection.Ascending)!.ToList());
        CollectionAssert.AreEqual(Enumerable.Reverse(source).ToList(), Operators.ListSort(source, ListSortDirection.Descending)!.ToList());
    }

    [TestMethod]
    [DataRow(ListSortDirection.Ascending)]
    [DataRow(ListSortDirection.Descending)]
    public void DatesOfDifferentPrecision_SortTheCoarserDateFirst(ListSortDirection direction)
    {
        // 2012, then 2012-01 before the days of January 2012, and so on.
        var ascending = new List<object> { new CqlDate(2012, null, null) };
        for (var month = 1; month <= 12; month++)
        {
            ascending.Add(new CqlDate(2012, month, null));
            for (var day = 1; day <= 16; day++)
                ascending.Add(new CqlDate(2012, month, day));
        }

        var source = Enumerable.Range(0, ascending.Count).Select(i => ascending[i * 7 % ascending.Count]).ToList();
        var expected = direction == ListSortDirection.Ascending ? ascending : Enumerable.Reverse(ascending).ToList();

        Assert.AreEqual(205, source.Count);
        CollectionAssert.AreEqual(expected, SortKeys(source, direction));
        CollectionAssert.AreEqual(expected, Operators.ListSort(source, direction)!.ToList());
    }

    [TestMethod]
    public void DateTimesAndTimesOfDifferentPrecision_SortTheCoarserValueFirst()
    {
        object[] dateTimes =
        [
            Operators.DateTime(2012, 1, 1, null, null, null, null, null)!,
            Operators.DateTime(2012, 1, 1, 12, null, null, null, null)!,
            Operators.DateTime(2012, 1, 1, 12, 0, null, null, null)!,
            Operators.DateTime(2012, 1, 1, 12, 0, 0, null, null)!,
        ];
        object[] times = [Operators.Time(12, null, null, null)!, Operators.Time(12, 0, null, null)!, Operators.Time(12, 0, 0, null)!];

        CollectionAssert.AreEqual(dateTimes, SortKeys(dateTimes.Reverse(), ListSortDirection.Ascending));
        CollectionAssert.AreEqual(times, SortKeys(times.Reverse(), ListSortDirection.Ascending));
    }

    [TestMethod]
    public void ValuesThatHaveNoOrder_KeepTheOrderOfTheSource()
    {
        // A length and a mass, in either order.
        object[] source = [new CqlQuantity(3m, "cm"), new CqlQuantity(1m, "g")];

        CollectionAssert.AreEqual(source, SortKeys(source, ListSortDirection.Ascending));
        CollectionAssert.AreEqual(source.Reverse().ToArray(), SortKeys(source.Reverse(), ListSortDirection.Ascending));
    }

    [TestMethod]
    public void RandomIntegersAndUncertainties_HaveOneOrder() => AssertConsistentOrder(RandomValues(60, RandomInteger));

    [TestMethod]
    public void RandomDates_HaveOneOrder() => AssertConsistentOrder(RandomValues(60, RandomDate));

    [TestMethod]
    public void RandomDateTimesOfOneOffset_HaveOneOrder() =>
        AssertConsistentOrder(RandomValues(80, random => RandomDateTime(random, 0m)));

    [TestMethod]
    public void RandomTimes_HaveOneOrder() => AssertConsistentOrder(RandomValues(60, RandomTime));

    /// <summary>
    /// The CQL comparison itself gives no single order of these. Hours are compared at one offset and days as they are
    /// written, so of two moments either side of midnight at different offsets, the earlier one can be on the later
    /// day, with a value that names only a day between them. Values of different types have no order at all. The sort
    /// answers each pair the same way in both directions, which is what it needs to give a result.
    /// </summary>
    [TestMethod]
    public void RandomValuesWithoutASingleOrder_AreStillOrderedPairByPair()
    {
        var values = RandomValues(60, random => RandomDateTime(random, random.Next(-12, 15)))
            .Concat(RandomValues(10, RandomDate))
            .Concat(RandomValues(10, RandomInteger))
            .Append(new CqlQuantity(3m, "cm"))
            .Append(new CqlQuantity(1m, "g"))
            .Append("text")
            .ToList();

        AssertConsistentOrder(values, transitive: false);
        foreach (var direction in new[] { ListSortDirection.Ascending, ListSortDirection.Descending })
            Assert.AreEqual(values.Count * 10, SortKeys(Enumerable.Repeat(values, 10).SelectMany(repeated => repeated), direction).Count);
    }
}
