/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using Hl7.Fhir.Model;

namespace CoreTests;

/// <summary>
/// A tuple or a list equals another one, and itself, when its elements do. An element that is not known to equal itself
/// leaves that unknown.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class SelfEqualityTests
{
    private static readonly ICqlOperators Operators = FhirCqlContext.WithDataSource().Operators;

    private static readonly CqlTupleMetadata AnyMetadata = new([typeof(object)], ["value"]);

    private static (CqlTupleMetadata, object?) TupleOf(object? value) => (AnyMetadata, value);

    private static CqlInterval<T> Interval<T>(T low, T high, bool lowClosed, bool highClosed) => new(low, high, lowClosed, highClosed);

    private static CqlDate Date(int year, int? month = 1, int? day = 1) => new(year, month, day);

    private static CqlDateTime DateTime(int year) => new(year, 1, 1, 0, 0, 0, 0, 0, 0);

    private static CqlQuantity Mg(decimal? value) => new(value, "mg");

    /// <summary>
    /// The name of a kind of element, a way to make one, the equality of two of them, and that of one with itself as the
    /// element of a tuple or a list. The last two differ for a null alone.
    /// </summary>
    private static IEnumerable<object?[]> Elements =>
    [
        Unknown("an unknown end", () => Interval<int?>(1, null, true, false)),
        Unknown("an unknown start", () => Interval<int?>(null, 5, false, true)),
        Unknown("an unknown end after an open start", () => Interval<int?>(1, null, false, false)),
        Unknown("an unknown end, of dates", () => Interval<CqlDate?>(Date(2020), null, true, false)),
        Unknown("an unknown end, of date times", () => Interval<CqlDateTime?>(DateTime(2020), null, true, false)),
        Unknown("an unknown end, of Any", () => Interval<object?>(null, null, true, false)),
        Unknown("an open start at the maximum Integer", () => Interval<int?>(int.MaxValue, null, false, true)),
        Unknown("an open end at the minimum Integer", () => Interval<int?>(null, int.MinValue, true, false)),
        Unknown("an open start at the maximum Long", () => Interval<long?>(long.MaxValue, null, false, true)),
        Unknown("an open start at the maximum Decimal", () => Interval<decimal?>(decimal.MaxValue, null, false, true)),
        Unknown("an open start at the maximum Quantity", () => Interval<CqlQuantity?>(Mg(decimal.MaxValue), null, false, true)),
        Unknown("an open start at the maximum Date", () => Interval<CqlDate?>(Date(9999, 12, 31), null, false, true)),
        Unknown("an open start at the maximum year", () => Interval<CqlDate?>(Date(9999, null, null), null, false, true)),
        Unknown("an open end at the minimum Date", () => Interval<CqlDate?>(null, Date(1), true, false)),
        Unknown("an open end at the minimum DateTime", () => Interval<CqlDateTime?>(null, DateTime(1), true, false)),
        Unknown("an open end at the minimum Time", () => Interval<CqlTime?>(null, new CqlTime(0, 0, 0, 0, null, null), true, false)),
        Unknown("a ratio without a denominator", () => new CqlRatio(Mg(1), null)),
        Unknown("a ratio without a numerator", () => new CqlRatio(null, Mg(1))),

        Unknown("a range of Integers", () => new CqlUncertain<int>(16, 44)),
        Unknown("a range of Longs", () => new CqlUncertain<long>(16, 44)),

        Known("an uncertainty of one value", () => new CqlUncertain<int>(16, 16)),
        Known("a half-open interval of Integers", () => Interval<int?>(1, 5, true, false)),
        Known("an open interval of Longs", () => Interval<long?>(1, 5, false, false)),
        Known("a half-open interval of Decimals", () => Interval<decimal?>(1, 5, true, false)),
        Known("a half-open interval of quantities", () => Interval<CqlQuantity?>(Mg(1), Mg(5), true, false)),
        Known("a half-open interval of dates", () => Interval<CqlDate?>(Date(2020), Date(2021), true, false)),
        Known("a half-open interval of date times", () => Interval<CqlDateTime?>(DateTime(2020), DateTime(2021), true, false)),
        Known("a half-open interval of times", () => Interval<CqlTime?>(new CqlTime(1, 0, 0, 0, null, null), new CqlTime(2, 0, 0, 0, null, null), true, false)),
        Known("a half-open interval of dates near the maximum", () => Interval<CqlDate?>(Date(9998), Date(9999, 12, 31), true, false)),
        Known("an open interval of years near the maximum", () => Interval<CqlDate?>(Date(9998, null, null), null, false, true)),
        Known("an unbounded interval", () => Interval<int?>(1, null, true, true)),
        Known("a closed interval", () => Interval<int?>(1, 2, true, true)),
        Known("an imprecise date", () => Date(2020, null, null)),
        Known("an imprecise date time", () => new CqlDateTime(2020, null, null, null, null, null, null, null, null)),
        Known("a ratio", () => new CqlRatio(Mg(1), Mg(2))),
        Known("a quantity", () => Mg(1)),
        Known("a quantity without a value", () => Mg(null)),
        Known("a code", () => new CqlCode("c", "s", null, null)),
        Known("a concept", () => new CqlConcept([new CqlCode("c", "s", null, null)], null)),
        Known("a concept with a null code", () => new CqlConcept([null!], null)),
        Known("a FHIR type", () => new FhirString("a")),
        Known("an Integer", () => 1),
        Known("a list with a null", () => new int?[] { null }),
        Known("a tuple with a null", () => TupleOf(null)),
        ["null", (Func<object?>)(() => null), null, true],
    ];

    private static object?[] Unknown(string element, Func<object?> create) => [element, create, null, null];

    private static object?[] Known(string element, Func<object?> create) => [element, create, true, true];

    [TestMethod]
    [DynamicData(nameof(Elements), UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]
    public void Equal_ToOneWithTheSameElement(string element, Func<object?> create, bool? equal, bool? equalAsElement)
    {
        var (x, y) = (create(), create());

        Assert.AreEqual(equal, Operators.Equal(x, y), element);
        Assert.AreEqual(equal, Operators.Equal(x, x), $"itself, {element}");

        foreach (var wrap in Wrappers)
        {
            var (wrapped, other) = (wrap(x), wrap(y));
            Assert.AreEqual(equalAsElement, Operators.Equal(wrapped, other), $"{wrapped.GetType()}, {element}");
            Assert.AreEqual(equalAsElement, Operators.Equal(wrapped, wrapped), $"the same {wrapped.GetType()}, {element}");
            Assert.AreEqual(equalAsElement, Operators.Equal(wrap(x), wrap(x)), $"{wrapped.GetType()} with the same instance, {element}");
        }
    }

    private static IEnumerable<Func<object?, object>> Wrappers =>
    [
        value => TupleOf(value),
        value => new[] { value },
        value => new List<object?> { 1, value },
        value => TupleOf(TupleOf(value)),
        value => TupleOf(new[] { value }),
        value => new[] { TupleOf(value) },
        value => new object[] { new[] { value } },
        value => (AnyMetadata, 1, "b", 3, 4, 5, 6, 7, value),
    ];

    /// <summary>An element typed as what it is, where the type of the tuple or the list tells whether it can be unknown.</summary>
    [TestMethod]
    public void Equal_WithATypedElement()
    {
        assertSelfEquality(Interval<int?>(1, null, true, false), null);
        assertSelfEquality(Interval<int?>(1, 5, true, false), true);
        assertSelfEquality(new CqlRatio(Mg(1), null), null);
        assertSelfEquality(new CqlRatio(Mg(1), Mg(1)), true);
        assertSelfEquality(new CqlUncertain<int>(16, 44), null);
        assertSelfEquality<CqlUncertain<int>?>(new CqlUncertain<int>(16, 44), null);
        assertSelfEquality<CqlUncertain<int>?>(new CqlUncertain<int>(16, 16), true);
        assertSelfEquality<CqlUncertain<int>?>(null, true);
        assertSelfEquality(1, true);
        assertSelfEquality("a", true);
        assertSelfEquality(new FhirString("a"), true);

        static void assertSelfEquality<T>(T value, bool? expected)
        {
            T[] list = [value];
            object[] values =
            [
                (AnyMetadata, value), (AnyMetadata, 1, "b", 3, 4, 5, 6, 7, value), (AnyMetadata, list), (AnyMetadata, (AnyMetadata, value)),
                list, new[] { list }, new List<T> { value }, new KeyValuePair<string, T>("k", value), new KeyValuePair<T, string>(value, "v"),
            ];
            foreach (var x in values)
                Assert.AreEqual(expected, Operators.Equal(x, x), $"{x.GetType()}");

            Assert.AreEqual(expected, Operators.Equal((AnyMetadata, (IEnumerable<T>)list), (AnyMetadata, (IEnumerable<T>)list)), $"{typeof(T)}");
        }
    }

    /// <summary>An element that is known to differ decides, also next to one that is unknown.</summary>
    [TestMethod]
    public void Equal_WithADifferentElementNextToAnUnknown_IsFalse()
    {
        var unknown = Interval<int?>(1, null, true, false);

        Assert.AreEqual(false, Operators.Equal((AnyMetadata, unknown, 1), (AnyMetadata, unknown, 2)));
        Assert.AreEqual(false, Operators.Equal((AnyMetadata, 1, unknown), (AnyMetadata, 2, unknown)));
    }

    [TestMethod]
    [DynamicData(nameof(Elements), UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]
    public void SetOperators_FollowEquality(string element, Func<object?> create, bool? equal, bool? equalAsElement)
    {
        var shared = create();
        if (shared is not null)
        {
            assertOperators(shared, create()!, equal == true);
            assertOperators(shared, shared, equal == true);
        }

        foreach (var wrap in Wrappers)
        {
            assertOperators(wrap(create()), wrap(create()), equalAsElement == true);
            var wrapped = wrap(shared);
            assertOperators(wrapped, wrapped, equalAsElement == true);
        }

        void assertOperators(object left, object right, bool same)
        {
            var message = $"{left.GetType()}, {element}, {(ReferenceEquals(left, right) ? "same" : "other")} instance";
            Assert.HasCount(same ? 1 : 2, Operators.Distinct<object>([left, right])!, $"distinct, {message}");
            Assert.HasCount(same ? 1 : 2, Operators.Union<object>([left], [right])!, $"union, {message}");
            Assert.HasCount(same ? 1 : 0, Operators.Intersect<object>([left], [right])!, $"intersect, {message}");
            Assert.HasCount(same ? 0 : 1, Operators.Except<object>([left], [right])!, $"except, {message}");
            Assert.AreEqual(same, Operators.In<object>(right, [left]), $"in, {message}");
            Assert.AreEqual(same, Operators.Contains<object>([left], right), $"contains, {message}");
            Assert.AreEqual(same, Operators.ListIncludesList<object>([left], [right]), $"includes, {message}");
            Assert.AreEqual(same ? 0 : -1, Operators.IndexOf<object>([left], right), $"IndexOf, {message}");
            // The first is the mode unless the other two are equal.
            Assert.AreEqual(same, !Equals("first", Operators.Mode<object>(["first", left, right])), $"Mode, {message}");
        }
    }

    /// <summary>Many identical elements that are not known to equal themselves, next to pairs that are equal.</summary>
    [TestMethod]
    [DataRow(false, DisplayName = "an interval with an unknown end")]
    [DataRow(true, DisplayName = "a range")]
    public void SetOperators_OverManyIdenticalElementsThatAreUnknown(bool isRange)
    {
        const int count = 200;
        object[] unknown = [.. Enumerable.Range(0, count).Select(_ => TupleOf(isRange ? new CqlUncertain<int>(16, 44) : Interval<int?>(1, null, true, false)))];
        object[] known = [.. Enumerable.Range(0, count).Select(i => TupleOf(Interval<int?>(i / 2, 1000, true, false)))];
        object[] distinctKnown = [.. known.Where((_, i) => i % 2 == 0)];
        object[] mixed = [.. unknown, .. known];

        assertSame([.. unknown, .. distinctKnown], Operators.Distinct<object>(mixed)!);
        assertSame([.. unknown, .. distinctKnown, .. unknown], Operators.Union<object>(mixed, mixed)!);
        assertSame(distinctKnown, Operators.Intersect<object>(mixed, mixed)!);
        assertSame(unknown, Operators.Except<object>(mixed, mixed)!);
        Assert.IsTrue(ReferenceEquals(known[1], Operators.Mode<object>(mixed)));
        Assert.IsTrue(ReferenceEquals(unknown[0], Operators.Mode<object>(unknown)));

        static void assertSame(object[] expected, IEnumerable<object?> actual)
        {
            var results = actual.ToArray();
            Assert.HasCount(expected.Length, results);
            for (var i = 0; i < expected.Length; i++)
                Assert.IsTrue(ReferenceEquals(expected[i], results[i]), $"element {i}");
        }
    }

    private static IEnumerable<object[]> ValuesWithoutAComparer =>
    [
        [new CqlValueSet("http://example.org/vs", "1")],
        [new CqlCodeSystem("http://example.org/cs", "1", [])],
        [new CqlInterval<int>(1, 2, true, true)],
        [AdministrativeGender.Female],
        [new byte[] { 1, 2 }],
    ];

    /// <summary>A value of a type that has no comparer equals one that .NET considers equal, inside a tuple or a list.</summary>
    [TestMethod]
    [DynamicData(nameof(ValuesWithoutAComparer), UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]
    public void Equal_WithAnElementWithoutAComparer(object value)
    {
        object[] list = [value];
        var unknown = Interval<int?>(1, null, true, false);

        Assert.AreEqual(true, Operators.Equal(TupleOf(value), TupleOf(value)));
        Assert.AreEqual(true, Operators.Equal(list, list));
        Assert.IsNull(Operators.Equal((AnyMetadata, value, unknown), (AnyMetadata, value, unknown)));
    }

    /// <summary>.NET tuples that are no CQL tuples, for lack of metadata.</summary>
    [TestMethod]
    public void Compare_TuplesWithoutMetadata()
    {
        var comparer = Operators.Comparer;

        Assert.AreEqual(0, comparer.Compare((1, "a"), (1, "a"), null));
        Assert.AreEqual(0, comparer.Compare(Tuple.Create(1, "a"), Tuple.Create(1, "a"), null));
        Assert.IsNull(comparer.Compare((1, "a"), (2, "a"), null));
        Assert.AreEqual(0, comparer.Compare(new ValueTuple(), new ValueTuple(), null));
    }

    [TestMethod]
    [DataRow(typeof(int), false)]
    [DataRow(typeof(int?), false)]
    [DataRow(typeof(string), false)]
    [DataRow(typeof(CqlDate), false)]
    [DataRow(typeof(CqlConcept), false)]
    [DataRow(typeof(Patient), false)]
    [DataRow(typeof(IEnumerable<Patient>), false)]
    [DataRow(typeof(string[]), false)]
    [DataRow(typeof((CqlTupleMetadata, int?, string)), false)]
    [DataRow(typeof(CqlInterval<int?>), true)]
    [DataRow(typeof(CqlRatio), true)]
    [DataRow(typeof(CqlUncertain<int>?), true)]
    [DataRow(typeof((CqlTupleMetadata, CqlUncertain<int>?)), true)]
    [DataRow(typeof(object), true)]
    [DataRow(typeof(List<CqlRatio>), true)]
    [DataRow(typeof(IEnumerable<CqlInterval<int?>>), true)]
    [DataRow(typeof((CqlTupleMetadata, IEnumerable<object>)), true)]
    [DataRow(typeof(KeyValuePair<string, CqlRatio>), true)]
    [DataRow(typeof(System.Collections.ArrayList), true)]
    public void CanBeUnknown_ByType(Type type, bool expected) =>
        Assert.AreEqual(expected, SelfEquality.CanBeUnknown(type));

    [TestMethod]
    public void TupleElementsToCheck_AreThoseWhoseTypeCanBeUnknown()
    {
        var interval = Interval<int?>(1, 2, true, true);

        CollectionAssert.AreEqual(new[] { 2 }, SelfEquality.TupleElementsToCheck((AnyMetadata, 1, interval, "a")));
        CollectionAssert.AreEqual(new[] { 1, 8, 9 }, SelfEquality.TupleElementsToCheck((AnyMetadata, interval, 2, 3, 4, 5, 6, 7, interval, new object())));
        CollectionAssert.AreEqual(Array.Empty<int>(), SelfEquality.TupleElementsToCheck((AnyMetadata, 1, 2, 3, 4, 5, 6, 7, "a")));
    }
}
