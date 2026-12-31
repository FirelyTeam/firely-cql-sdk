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

namespace CoreTests;

/// <summary>
/// Uncertainties that reach the runtime as <see cref="object"/>, alone and as elements of a list, mixed with point
/// values.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class CqlUncertainComparerTests
{
    private static ICqlOperators Operators => FhirCqlContext.WithDataSource().Operators;

    private static object Boxed(int low, int high) => new CqlUncertain<int>(low, high);

    private static object BoxedLong(long low, long high) => new CqlUncertain<long>(low, high);

    private static object BoxedDecimal(decimal low, decimal high) => new CqlUncertain<decimal>(low, high);

    /// <summary>
    /// Two values, then the expected <c>=</c>, <c>&lt;</c>, <c>&gt;</c>, <c>&lt;=</c>, <c>&gt;=</c> and <c>~</c>.
    /// </summary>
    /// <remarks>
    /// The tests that take these rows are folded, since unfolding serializes each row and an uncertainty loses its
    /// ends in that.
    /// </remarks>
    private static IEnumerable<object?[]> Pairs =>
    [
        ["wide, the same range", Boxed(1, 10), Boxed(1, 10), null, null, null, null, null, false],
        ["wide, overlapping", Boxed(1, 10), Boxed(5, 15), null, null, null, null, null, false],
        ["wide, apart", Boxed(1, 10), Boxed(20, 30), false, true, false, true, false, false],
        ["wide and a point inside", Boxed(1, 10), 5, null, null, null, null, null, false],
        ["wide and a point above", Boxed(1, 10), 11, false, true, false, true, false, false],
        ["wide and a point below", Boxed(1, 10), 0, false, false, true, false, true, false],
        ["wide and a certain value inside", Boxed(1, 10), Boxed(5, 5), null, null, null, null, null, false],
        ["wide and a certain value above", Boxed(1, 10), Boxed(11, 11), false, true, false, true, false, false],
        ["certain, the same", Boxed(5, 5), Boxed(5, 5), true, false, false, true, true, true],
        ["certain, different", Boxed(5, 5), Boxed(6, 6), false, true, false, true, false, false],
        ["certain and the same point", Boxed(5, 5), 5, true, false, false, true, true, true],
        ["certain and another point", Boxed(5, 5), 6, false, true, false, true, false, false],
        ["Long, wide and a point inside", BoxedLong(1, 10), 5L, null, null, null, null, null, false],
        ["Long, wide and a point above", BoxedLong(1, 10), 11L, false, true, false, true, false, false],
        ["Long, certain and the same point", BoxedLong(5, 5), 5L, true, false, false, true, true, true],
        ["Decimal, wide and a point inside", BoxedDecimal(1m, 2m), 1.5m, null, null, null, null, null, false],
        ["Decimal, wide and a point above", BoxedDecimal(1m, 2m), 2.5m, false, true, false, true, false, false],
        ["Decimal, certain and the same point at another scale", BoxedDecimal(1.5m, 1.5m), 1.50m, true, false, false, true, true, true],
    ];

    [TestMethod]
    [DynamicData(nameof(Pairs), UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]
    public void Operators_InBothOrders(
        string pair, object a, object b, bool? equal, bool? less, bool? greater, bool? lessOrEqual, bool? greaterOrEqual, bool equivalent)
    {
        var operators = Operators;

        Assert.AreEqual(equal, operators.Equal(a, b), $"{pair}: a = b");
        Assert.AreEqual(equal, operators.Equal(b, a), $"{pair}: b = a");
        Assert.AreEqual(!equal, operators.NotEqual(a, b), $"{pair}: a != b");
        Assert.AreEqual(less, operators.Less(a, b), $"{pair}: a < b");
        Assert.AreEqual(less, operators.Greater(b, a), $"{pair}: b > a");
        Assert.AreEqual(greater, operators.Greater(a, b), $"{pair}: a > b");
        Assert.AreEqual(greater, operators.Less(b, a), $"{pair}: b < a");
        Assert.AreEqual(lessOrEqual, operators.LessOrEqual(a, b), $"{pair}: a <= b");
        Assert.AreEqual(lessOrEqual, operators.GreaterOrEqual(b, a), $"{pair}: b >= a");
        Assert.AreEqual(greaterOrEqual, operators.GreaterOrEqual(a, b), $"{pair}: a >= b");
        Assert.AreEqual(greaterOrEqual, operators.LessOrEqual(b, a), $"{pair}: b <= a");
        Assert.AreEqual(equivalent, operators.Equivalent(a, b), $"{pair}: a ~ b");
        Assert.AreEqual(equivalent, operators.Equivalent(b, a), $"{pair}: b ~ a");
        Assert.AreEqual(!equivalent, operators.NotEquivalent(a, b), $"{pair}: a !~ b");
    }

    [TestMethod]
    [DynamicData(nameof(Pairs), UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]
    public void Lists_InBothOrders(
        string pair, object a, object b, bool? equal, bool? less, bool? greater, bool? lessOrEqual, bool? greaterOrEqual, bool equivalent)
    {
        var operators = Operators;

        foreach (var (x, y) in new[] { (a, b), (b, a) })
        {
            var same = equal == true;

            Assert.AreEqual(equal, operators.ListEqual<object>([x], [y]), $"{pair}: {{x}} = {{y}}");
            Assert.AreEqual(equal, operators.Equal(new[] { x }, new[] { y }), $"{pair}: {{x}} = {{y}} as Any");
            Assert.AreEqual(equivalent, operators.Equivalent<object>([x], [y]), $"{pair}: {{x}} ~ {{y}}");
            Assert.AreEqual(same, operators.Contains<object>([x], y), $"{pair}: {{x}} contains y");
            Assert.AreEqual(same, operators.In<object>(y, [x]), $"{pair}: y in {{x}}");
            Assert.AreEqual(same, operators.ListIncludesList<object>([x], [y]), $"{pair}: {{x}} includes {{y}}");
            Assert.HasCount(same ? 1 : 2, operators.Distinct<object>([x, y])!, $"{pair}: distinct {{x, y}}");
            Assert.HasCount(same ? 1 : 2, operators.Union<object>([x], [y])!, $"{pair}: {{x}} union {{y}}");
            Assert.HasCount(same ? 1 : 0, operators.Intersect<object>([x], [y])!, $"{pair}: {{x}} intersect {{y}}");
            Assert.HasCount(same ? 0 : 1, operators.Except<object>([x], [y])!, $"{pair}: {{x}} except {{y}}");
        }
    }

    /// <summary>
    /// Ranges that touch at one end are known to be less than or equal, or known not to be less, which one order
    /// between two values cannot tell: the comparer gives none, and the operators still answer.
    /// </summary>
    [TestMethod]
    public void RangesThatTouch_CompareExactly()
    {
        var operators = Operators;

        Assert.IsNull(operators.Comparer.Compare(Boxed(5, 10), 10, null));

        Assert.AreEqual(true, operators.LessOrEqual(Boxed(5, 10), 10));
        Assert.AreEqual(true, operators.GreaterOrEqual(10, Boxed(5, 10)));
        Assert.IsNull(operators.Less(Boxed(5, 10), 10));
        Assert.IsNull(operators.GreaterOrEqual(Boxed(5, 10), 10));

        Assert.AreEqual(false, operators.Greater(Boxed(17, 44), 44));
        Assert.AreEqual(false, operators.Less(44, Boxed(17, 44)));

        Assert.IsNull(operators.Equal(Boxed(5, 10), 10));
        Assert.AreEqual(false, operators.Equivalent(Boxed(5, 10), 10));
    }

    /// <summary>An element of a tuple is compared as the same value outside it.</summary>
    [TestMethod]
    [DynamicData(nameof(Pairs), UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]
    public void Tuples_InBothOrders(
        string pair, object a, object b, bool? equal, bool? less, bool? greater, bool? lessOrEqual, bool? greaterOrEqual, bool equivalent)
    {
        var operators = Operators;
        var metadata = new CqlTupleMetadata([typeof(object), typeof(string)], ["value", "name"]);

        foreach (var (x, y) in new[] { (a, b), (b, a) })
        {
            // Left out: the same wide range in both tuples. The answer should be unknown, but the comparer of tuples calls
            // two tuples equal when .NET does, without a look at their elements.
            if (!x.Equals(y) || equal == true)
                Assert.AreEqual(equal, operators.Equal((metadata, x, "same"), (metadata, y, "same")), $"{pair}: (x) = (y)");
            Assert.AreEqual(equivalent, operators.Equivalent((metadata, x, "same"), (metadata, y, "same")), $"{pair}: (x) ~ (y)");
        }
    }

    [TestMethod]
    public void Sort_OrdersUncertaintiesThatDoNotOverlapWithPointValues()
    {
        var wide = Boxed(4, 6);
        var certain = Boxed(8, 8);
        object[] source = [10, certain, 1, wide];

        CollectionAssert.AreEqual(
            new[] { 1, wide, certain, 10 },
            Operators.ListSort<object>(source, ListSortDirection.Ascending)!.ToArray());
        CollectionAssert.AreEqual(
            new[] { 10, certain, wide, 1 },
            Operators.SortBy<object>(source, item => item, ListSortDirection.Descending)!.ToArray());
    }

    /// <summary>
    /// A value of another point type is of another type, as two point values of different types are.
    /// </summary>
    [TestMethod]
    [DataRow(false, DisplayName = "certain")]
    [DataRow(true, DisplayName = "wide")]
    public void OtherPointTypes_CompareAsPointValuesOfDifferentTypesDo(bool wide)
    {
        var operators = Operators;
        var high = wide ? 3 : 1;
        object[] others = [1L, 1.0m, 9L, 9.0m, BoxedLong(1, 1), BoxedLong(1, 3), BoxedDecimal(1m, 1m), "1"];

        foreach (var other in others)
            foreach (var value in new[] { 1, Boxed(1, high) })
                foreach (var (a, b) in new[] { (value, other), (other, value) })
                {
                    var pair = $"{a} ({a.GetType().Name}) and {b} ({b.GetType().Name})";

                    Assert.AreEqual(false, operators.Equal(a, b), $"{pair}: =");
                    Assert.IsNull(operators.Less(a, b), $"{pair}: <");
                    Assert.IsNull(operators.Greater(a, b), $"{pair}: >");
                    Assert.IsNull(operators.LessOrEqual(a, b), $"{pair}: <=");
                    Assert.IsNull(operators.GreaterOrEqual(a, b), $"{pair}: >=");
                    Assert.AreEqual(false, operators.Equivalent(a, b), $"{pair}: ~");
                    Assert.AreEqual(false, operators.ListEqual<object>([a], [b]), $"{pair}: list =");
                    Assert.AreEqual(false, operators.Contains<object>([a], b), $"{pair}: contains");
                    Assert.HasCount(2, operators.Distinct<object>([a, b])!, $"{pair}: distinct");
                }
    }

    /// <summary>
    /// Decimals are compared up to 8 digits after the decimal point, and are equivalent when they are the same at the
    /// precision of the least precise one. A certain value follows both rules.
    /// </summary>
    [TestMethod]
    public void CertainDecimals_CompareAsTheirPointValues()
    {
        var operators = Operators;

        foreach (var (a, b) in Mixed(1.123456781m, 1.123456789m))
        {
            Assert.AreEqual(true, operators.Equal(a, b));
            Assert.AreEqual(false, operators.Less(a, b));
            Assert.AreEqual(true, operators.LessOrEqual(a, b));
            Assert.AreEqual(false, operators.Equivalent(a, b));
            Assert.AreEqual(operators.Comparer.GetHashCode(a), operators.Comparer.GetHashCode(b));
            Assert.HasCount(1, operators.Distinct<object>([a, b])!);
        }

        foreach (var (a, b) in Mixed(1.5m, 1.52m))
        {
            Assert.AreEqual(false, operators.Equal(a, b));
            Assert.AreEqual(true, operators.Less(a, b));
            Assert.AreEqual(true, operators.Equivalent(a, b));
        }

        static IEnumerable<(object, object)> Mixed(decimal x, decimal y) =>
            [(x, y), (BoxedDecimal(x, x), y), (x, BoxedDecimal(y, y)), (BoxedDecimal(x, x), BoxedDecimal(y, y))];
    }

    [TestMethod]
    public void CertainValues_HashAsTheirPointValues()
    {
        var comparer = Operators.Comparer;

        Assert.AreEqual(comparer.GetHashCode(5), comparer.GetHashCode(Boxed(5, 5)));
        Assert.AreEqual(comparer.GetHashCode(5L), comparer.GetHashCode(BoxedLong(5, 5)));
        Assert.AreEqual(comparer.GetHashCode(1.50m), comparer.GetHashCode(BoxedDecimal(1.5m, 1.5m)));
    }

    /// <summary>
    /// The answers for ranges that touch are for wide ranges only. A comparer for Integer that gives two values no order
    /// leaves the comparison of those values unknown, also when they are certain uncertainties.
    /// </summary>
    [TestMethod]
    public void CertainValues_WithoutAnOrder_CompareAsUnknown()
    {
        var comparers = new CqlComparers();
        comparers.Register(typeof(int), new NoOrderComparer());
        var operators = CqlOperators.Create(FhirTypeResolver.Default, comparer: comparers);

        foreach (var (a, b) in new[] { (1, (object)2), (Boxed(1, 1), 2), (Boxed(1, 1), Boxed(2, 2)) })
        {
            Assert.IsNull(operators.Less(a, b));
            Assert.IsNull(operators.LessOrEqual(a, b));
            Assert.IsNull(operators.Greater(a, b));
            Assert.IsNull(operators.GreaterOrEqual(a, b));
        }
    }

    [TestMethod]
    public void CertainValues_UseTheComparerRegisteredForThePointType()
    {
        var comparers = new CqlComparers();
        comparers.Register(typeof(int), new AbsoluteValueComparer());

        Assert.AreEqual(true, comparers.Equals(Boxed(-5, -5), 5, null));
        Assert.AreEqual(true, comparers.Equivalent(Boxed(-5, -5), Boxed(5, 5), null));
        Assert.AreEqual(comparers.GetHashCode(5), comparers.GetHashCode(Boxed(-5, -5)));
    }

    /// <summary>
    /// An uncertainty and an Integer are compared without the comparer for uncertainties, which boxes the values again.
    /// </summary>
    [TestMethod]
    [DataRow(18, 18, 18, 0, DisplayName = "certain")]
    [DataRow(17, 44, 50, -1, DisplayName = "wide")]
    public void AnUncertaintyAndAnInteger_AreComparedWithoutTheComparerForUncertainties(int low, int high, int point, int expected)
    {
        var comparers = new CqlComparers();
        comparers.Register(
            typeof(CqlUncertain<>),
            (type, _) => throw new AssertFailedException($"The comparer for {type} was requested."));

        Assert.AreEqual(expected, comparers.Compare(Boxed(low, high), point, null));
        Assert.AreEqual(-expected, comparers.Compare(point, Boxed(low, high), null));
    }

    [TestMethod]
    public void Operators_AgreeWithTheType()
    {
        var operators = Operators;
        var ranges = (from low in Enumerable.Range(-2, 5) from high in Enumerable.Range(low, 3 - low) select (low, high)).ToList();

        foreach (var a in ranges)
            foreach (var b in ranges)
            {
                CqlUncertain<int> x = new(a.low, a.high), y = new(b.low, b.high);
                agree(x, y, CqlUncertain<int>.Equal(x, y), CqlUncertain<int>.Less(x, y), CqlUncertain<int>.Greater(x, y), CqlUncertain<int>.LessOrEqual(x, y), CqlUncertain<int>.GreaterOrEqual(x, y), exact: true);

                CqlUncertain<long> p = new(a.low, a.high), q = new(b.low, b.high);
                agree(p, q, CqlUncertain<long>.Equal(p, q), CqlUncertain<long>.Less(p, q), CqlUncertain<long>.Greater(p, q), CqlUncertain<long>.LessOrEqual(p, q), CqlUncertain<long>.GreaterOrEqual(p, q), exact: false);
            }

        // Only an uncertainty of Integer has the exact answer for ranges that touch. For another point type the operators
        // leave it unknown, and never contradict the type.
        void agree(object x, object y, bool? equal, bool? less, bool? greater, bool? lessOrEqual, bool? greaterOrEqual, bool exact)
        {
            Assert.AreEqual(equal, operators.Equal(x, y), $"{x} = {y}");
            Assert.AreEqual(equal == true, operators.Equivalent(x, y), $"{x} ~ {y}");
            agreeOnOrder(less, operators.Less(x, y), $"{x} < {y}");
            agreeOnOrder(greater, operators.Greater(x, y), $"{x} > {y}");
            agreeOnOrder(lessOrEqual, operators.LessOrEqual(x, y), $"{x} <= {y}");
            agreeOnOrder(greaterOrEqual, operators.GreaterOrEqual(x, y), $"{x} >= {y}");

            void agreeOnOrder(bool? expected, bool? actual, string comparison)
            {
                if (exact || actual is not null)
                    Assert.AreEqual(expected, actual, comparison);
            }
        }
    }

    private sealed class AbsoluteValueComparer() : CqlComparer<int>(
        CqlComparerEqualsImplementation.Compare,
        CqlComparerEquivalentImplementation.Compare)
    {
        protected override int? CompareValues(int x, int y, string? precision) => Math.Abs(x).CompareTo(Math.Abs(y));

        protected override int GetHashCodeValue(int value) => Math.Abs(value);
    }

    private sealed class NoOrderComparer() : CqlComparer<int>(CqlComparerEqualsImplementation.Compare)
    {
        protected override bool DefaultEqualityImpliesEquality => false;

        protected override int? CompareValues(int x, int y, string? precision) => null;
    }
}
