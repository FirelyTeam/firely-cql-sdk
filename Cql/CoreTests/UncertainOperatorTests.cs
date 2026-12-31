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
/// The operators over uncertainties. The rows named after the specification are the examples of CQL 1.5.3 Errata 2,
/// Language Semantics, "Uncertainty".
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class UncertainOperatorTests
{
    private static ICqlOperators Operators => FhirCqlContext.WithDataSource().Operators;

    private static CqlUncertain<int>? Range(int low, int high) => new CqlUncertain<int>(low, high);

    /// <summary>Every range from -3 up to 3.</summary>
    private static readonly CqlUncertain<int>[] SmallRanges =
        (from low in Enumerable.Range(-3, 7) from high in Enumerable.Range(low, 4 - low) select new CqlUncertain<int>(low, high)).ToArray();

    private static IEnumerable<int> Values(CqlUncertain<int> range) => Enumerable.Range(range.Low, range.High - range.Low + 1);

    #region Comparison

    [TestMethod]
    [DataRow(1, 10, 1, 10, null, null, null, DisplayName = "specification: uncertainty[1, 10] = uncertainty[1, 10]")]
    [DataRow(1, 10, 21, 30, false, true, true, DisplayName = "specification: uncertainty[1, 10] = uncertainty[21, 30]")]
    [DataRow(2, 2, 2, 2, true, false, true, DisplayName = "specification: uncertainty[2, 2] = uncertainty[2, 2]")]
    [DataRow(30, 40, 50, 60, false, true, true, DisplayName = "specification: uncertainty[30, 40] < uncertainty[50, 60]")]
    [DataRow(30, 40, 35, 45, null, null, null, DisplayName = "specification: uncertainty[30, 40] < uncertainty[35, 45]")]
    [DataRow(30, 40, 20, 30, null, false, null, DisplayName = "specification: uncertainty[30, 40] < uncertainty[20, 30]")]
    [DataRow(30, 40, 40, 50, null, null, true, DisplayName = "specification: uncertainty[30, 40] <= uncertainty[40, 50]")]
    [DataRow(17, 44, 2, 2, false, false, false, DisplayName = "specification: uncertainty[17, 44] > 2")]
    public void Comparisons(int lowA, int highA, int lowB, int highB, bool? equal, bool? less, bool? lessOrEqual)
    {
        var operators = Operators;
        var (a, b) = (Range(lowA, highA), Range(lowB, highB));

        Assert.AreEqual(equal, operators.Equal(a, b));
        Assert.AreEqual(equal == true, operators.Equivalent(a, b));
        Assert.AreEqual(less, operators.Less(a, b));
        Assert.AreEqual(less, operators.Greater(b, a));
        Assert.AreEqual(lessOrEqual, operators.LessOrEqual(a, b));
        Assert.AreEqual(lessOrEqual, operators.GreaterOrEqual(b, a));
    }

    [TestMethod]
    public void Comparisons_AgreeWithEveryPairOfValues()
    {
        var operators = Operators;

        foreach (var a in SmallRanges)
            foreach (var b in SmallRanges)
            {
                Assert.AreEqual(decided((x, y) => x == y), operators.Equal(a, b), $"{a} = {b}");
                Assert.AreEqual(decided((x, y) => x == y) == true, operators.Equivalent(a, b), $"{a} ~ {b}");
                Assert.AreEqual(decided((x, y) => x < y), operators.Less(a, b), $"{a} < {b}");
                Assert.AreEqual(decided((x, y) => x <= y), operators.LessOrEqual(a, b), $"{a} <= {b}");
                Assert.AreEqual(decided((x, y) => x > y), operators.Greater(a, b), $"{a} > {b}");
                Assert.AreEqual(decided((x, y) => x >= y), operators.GreaterOrEqual(a, b), $"{a} >= {b}");

                bool? decided(Func<int, int, bool> holds) => Unanimous(from x in Values(a) from y in Values(b) select (bool?)holds(x, y));
            }
    }

    [TestMethod]
    public void Comparisons_WithANullOperand()
    {
        var operators = Operators;

        foreach (var (a, b) in new[] { (Range(1, 2), (CqlUncertain<int>?)null), (null, Range(1, 1)), (null, null) })
        {
            Assert.IsNull(operators.Equal(a, b));
            Assert.IsNull(operators.Less(a, b));
            Assert.IsNull(operators.LessOrEqual(a, b));
            Assert.IsNull(operators.Greater(a, b));
            Assert.IsNull(operators.GreaterOrEqual(a, b));
            Assert.AreEqual(a is null && b is null, operators.Equivalent(a, b));
        }
    }

    #endregion

    #region In

    [TestMethod]
    public void In_AgreesWithEveryValue()
    {
        var operators = Operators;
        var ends = Enumerable.Range(-2, 5).Select(i => (int?)i).Append(null).ToArray();
        var intervals =
            from low in ends
            from high in ends
            from lowClosed in new[] { true, false }
            from highClosed in new[] { true, false }
            where low is null || high is null || low + (lowClosed ? 0 : 1) <= high - (highClosed ? 0 : 1)
            select new CqlInterval<int?>(low, high, lowClosed, highClosed);
        var decided = 0;

        foreach (var interval in intervals)
            foreach (var range in SmallRanges)
            {
                var expected = Unanimous(Values(range).Select(value => operators.In<int?>(value, interval, null)));

                Assert.AreEqual(expected, operators.In(range, interval, null), $"{range} in {interval}");
                decided += expected is null ? 0 : 1;
            }

        Assert.IsTrue(decided > 0);
    }

    [TestMethod]
    public void In_WithANullOperand_IsAsForAPointValue()
    {
        var operators = Operators;
        var interval = new CqlInterval<int?>(1, 10, true, true);

        Assert.IsNull(operators.In((CqlUncertain<int>?)null, interval, null));
        Assert.AreEqual(operators.In<int?>(5, null, null), operators.In(Range(5, 5), (CqlInterval<int?>?)null, null));
        Assert.AreEqual(operators.In<int?>(5, null, null), operators.In(Range(5, 6), (CqlInterval<int?>?)null, null));
    }

    #endregion

    #region Arithmetic

    [TestMethod]
    public void Arithmetic_ExamplesOfTheSpecification()
    {
        Assert.AreEqual(Range(22, 54), Operators.Add(Range(17, 44), Range(5, 10)));
        Assert.AreEqual(Range(34, 176), Operators.Multiply(Range(17, 44), Range(2, 4)));
    }

    /// <summary>
    /// The ends of a result are the least and the greatest value that two values of the operands give, so every result
    /// is in the range and the range is no wider than it has to be.
    /// </summary>
    [TestMethod]
    public void Arithmetic_EndsAreTheLeastAndTheGreatestResult()
    {
        var operators = Operators;

        foreach (var a in SmallRanges)
        {
            Assert.AreEqual(ends(Values(a).Select(x => -x)), operators.Negate(a), $"-{a}");
            Assert.AreEqual(ends(Values(a).Select(Math.Abs)), operators.Abs(a), $"Abs({a})");

            foreach (var b in SmallRanges)
            {
                var pairs = (from x in Values(a) from y in Values(b) select (x, y)).ToArray();

                Assert.AreEqual(ends(pairs.Select(p => p.x + p.y)), operators.Add(a, b), $"{a} + {b}");
                Assert.AreEqual(ends(pairs.Select(p => p.x - p.y)), operators.Subtract(a, b), $"{a} - {b}");
                Assert.AreEqual(ends(pairs.Select(p => p.x * p.y)), operators.Multiply(a, b), $"{a} * {b}");

                Assert.AreEqual(
                    pairs.Any(p => p.y == 0) ? null : ends(pairs.Select(p => p.x / p.y)),
                    operators.TruncatedDivide(a, b),
                    $"{a} div {b}");
            }
        }

        static CqlUncertain<int>? ends(IEnumerable<int> results) => new CqlUncertain<int>(results.Min(), results.Max());
    }

    [TestMethod]
    public void Arithmetic_WithANullOperand_IsNull()
    {
        var operators = Operators;

        foreach (var (a, b) in new[] { (Range(1, 2), (CqlUncertain<int>?)null), (null, Range(1, 2)), (null, null) })
        {
            Assert.IsNull(operators.Add(a, b));
            Assert.IsNull(operators.Subtract(a, b));
            Assert.IsNull(operators.Multiply(a, b));
            Assert.IsNull(operators.TruncatedDivide(a, b));
            Assert.IsNull(operators.Modulo(a, b));
        }

        Assert.IsNull(operators.Negate((CqlUncertain<int>?)null));
        Assert.IsNull(operators.Abs((CqlUncertain<int>?)null));
    }

    [TestMethod]
    public void Arithmetic_OutsideTheRangeOfThePointType_IsNull()
    {
        var operators = Operators;

        Assert.IsNull(operators.Add(Range(1, int.MaxValue), 1));
        Assert.IsNull(operators.Subtract(Range(int.MinValue, 0), 1));
        Assert.IsNull(operators.Multiply(Range(1, int.MaxValue), 2));
        Assert.IsNull(operators.Negate(Range(int.MinValue, 0)));
        Assert.IsNull(operators.Abs(Range(int.MinValue, 5)));
        Assert.IsNull(operators.TruncatedDivide(Range(int.MinValue, 0), Range(-2, -1)));
        Assert.IsNull(operators.Sum(new[] { Range(1, int.MaxValue), 1 }));
    }

    /// <summary>
    /// The corners decide a quotient as long as the divisor is of one sign, also for ranges wider than the small ones and
    /// next to the ends of Integer.
    /// </summary>
    [TestMethod]
    [DataRow(16, 44, 4, 16, 1, 11)]
    [DataRow(-44, 16, 4, 16, -11, 4)]
    [DataRow(16, 44, -16, -4, -11, -1)]
    [DataRow(-44, -16, -16, -4, 1, 11)]
    [DataRow(1, 3, 4, 9, 0, 0)]
    [DataRow(int.MinValue, int.MaxValue, 1, int.MaxValue, int.MinValue, int.MaxValue)]
    [DataRow(-int.MaxValue, int.MaxValue, int.MinValue, -1, -int.MaxValue, int.MaxValue)]
    public void TruncatedDivide_OfRanges(int lowA, int highA, int lowB, int highB, int low, int high) =>
        Assert.AreEqual(Range(low, high), Operators.TruncatedDivide(Range(lowA, highA), Range(lowB, highB)));

    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(-1, 0)]
    [DataRow(-1, 1)]
    [DataRow(0, 0)]
    public void TruncatedDivide_ByARangeWithZero_IsNull(int low, int high) =>
        Assert.IsNull(Operators.TruncatedDivide(Range(16, 44), Range(low, high)));

    [TestMethod]
    public void Abs_OfARangeAcrossZero_StartsAtZero()
    {
        Assert.AreEqual(Range(0, 18), Operators.Abs(Range(-18, 9)));
        Assert.AreEqual(Range(0, 18), Operators.Abs(Range(-9, 18)));
        Assert.AreEqual(Range(9, 18), Operators.Abs(Range(-18, -9)));
    }

    [TestMethod]
    [DataRow(7, 2)]
    [DataRow(-7, 2)]
    [DataRow(7, 0)]
    [DataRow(int.MinValue, -1)]
    public void CertainOperands_GiveWhatTheirPointValuesGive(int left, int right)
    {
        var operators = Operators;
        var (a, b) = (Range(left, left), Range(right, right));

        Assert.AreEqual(certain(operators.Add(left, right)), operators.Add(a, b));
        Assert.AreEqual(certain(operators.Subtract(left, right)), operators.Subtract(a, b));
        Assert.AreEqual(certain(operators.Multiply(left, right)), operators.Multiply(a, b));
        Assert.AreEqual(certain(operators.TruncatedDivide(left, right)), operators.TruncatedDivide(a, b));
        Assert.AreEqual(operators.Modulo(left, right), operators.Modulo(a, b));
        Assert.AreEqual(certain(operators.Negate(left)), operators.Negate(a));
        Assert.AreEqual(certain(operators.Abs(left)), operators.Abs(a));

        static CqlUncertain<int>? certain(int? value) => value is { } point ? Range(point, point) : null;
    }

    [TestMethod]
    [DataRow(1, 10, 3, 3, DisplayName = "the left operand")]
    [DataRow(10, 10, 1, 3, DisplayName = "the right operand")]
    [DataRow(1, 10, 1, 3, DisplayName = "both operands")]
    [DataRow(1, 10, 0, 0, DisplayName = "a range by zero")]
    [DataRow(4, 5, 1, 1, DisplayName = "a range by one")]
    public void Modulo_OfAnOperandThatIsNotCertain_IsNull(int lowA, int highA, int lowB, int highB) =>
        Assert.IsNull(Operators.Modulo(Range(lowA, highA), Range(lowB, highB)));

    #endregion

    #region Certain value and aggregates

    [TestMethod]
    public void CertainValue_IsNullForAWiderRange()
    {
        var operators = Operators;

        Assert.AreEqual(5, operators.CertainValue(Range(5, 5)));
        Assert.IsNull(operators.CertainValue(Range(5, 6)));
        Assert.IsNull(operators.CertainValue((CqlUncertain<int>?)null));
    }

    [TestMethod]
    public void CertainValues_AreNullWhenOneElementIsWide()
    {
        var operators = Operators;

        CollectionAssert.AreEqual(new int?[] { 5, null, 3 }, operators.CertainValues([Range(5, 5), null, 3])!.ToArray());
        Assert.AreEqual(0, operators.CertainValues([])!.Count());
        Assert.IsNull(operators.CertainValues([Range(5, 5), Range(1, 2)]));
        Assert.IsNull(operators.CertainValues(null));
    }

    /// <summary>
    /// An aggregate that needs the value of every element is null when one element has none, and not the aggregate of the
    /// others.
    /// </summary>
    [TestMethod]
    public void AggregatesOfCertainValues_AreNullWhenOneElementIsWide()
    {
        var operators = Operators;
        CqlUncertain<int>?[] certain = [2, 4, null, 4];
        CqlUncertain<int>?[] wide = [2, 4, null, 4, Range(1, 3)];

        (string Name, Func<IEnumerable<int?>?, object?> Of, object Expected)[] aggregates =
        [
            ("Mode", values => operators.Mode(values), 4),
            ("Product", values => operators.Product(values), 32),
            ("Median", values => operators.Median(decimals(values)!), 4m),
            ("Avg", values => operators.Avg(decimals(values)), operators.Avg(new decimal?[] { 2, 4, 4 })!),
            ("GeometricMean", values => operators.GeometricMean(decimals(values)!), operators.GeometricMean(new decimal?[] { 2, 4, 4 })!),
            ("Variance", values => operators.Variance(decimals(values)), operators.Variance(new decimal?[] { 2, 4, 4 })!),
            ("StdDev", values => operators.StdDev(decimals(values)), operators.StdDev(new decimal?[] { 2, 4, 4 })!),
            ("PopulationVariance", values => operators.PopulationVariance(decimals(values)), operators.PopulationVariance(new decimal?[] { 2, 4, 4 })!),
            ("PopulationStdDev", values => operators.PopulationStdDev(decimals(values)), operators.PopulationStdDev(new decimal?[] { 2, 4, 4 })!),
        ];

        foreach (var (name, of, expected) in aggregates)
        {
            Assert.AreEqual(expected, of(operators.CertainValues(certain)), name);
            Assert.IsNull(of(operators.CertainValues(wide)), name);
        }

        Assert.AreEqual(3, operators.Count(certain));
        Assert.AreEqual(4, operators.Count(wide));

        // The conversion that a list of Integers gets for an aggregate over Decimals.
        IEnumerable<decimal?>? decimals(IEnumerable<int?>? values) => operators.Select(values, operators.ConvertIntegerToDecimal);
    }

    [TestMethod]
    public void UncertainToAny_GivesTheIntegerWhenCertain()
    {
        var operators = Operators;

        Assert.IsInstanceOfType<int>(operators.UncertainToAny(Range(5, 5)));
        Assert.AreEqual(5, operators.UncertainToAny(Range(5, 5)));
        Assert.IsInstanceOfType<CqlUncertain<int>>(operators.UncertainToAny(Range(5, 6)));
        Assert.AreEqual(Range(5, 6), operators.UncertainToAny(Range(5, 6)));
        Assert.IsNull(operators.UncertainToAny(null));
    }

    [TestMethod]
    public void AnyToUncertain_ReadsAnIntegerAndAnUncertaintyOnly()
    {
        var operators = Operators;

        foreach (var value in new CqlUncertain<int>?[] { null, 5, Range(5, 6) })
            Assert.AreEqual(value, operators.AnyToUncertain(operators.UncertainToAny(value)));

        foreach (var other in new object[] { 5L, 5m, "5", new CqlQuantity(5m, "1"), new CqlInterval<int?>(5, 6, true, true), new CqlUncertain<long>(5, 6) })
            Assert.IsNull(operators.AnyToUncertain(other), other.ToString());
    }

    [TestMethod]
    public void Sum_AddsTheRangesAndSkipsNulls()
    {
        var operators = Operators;

        Assert.AreEqual(Range(8, 19), operators.Sum(new[] { Range(1, 10), null, 5, Range(2, 4) }));
        Assert.IsNull(operators.Sum(new CqlUncertain<int>?[] { null, null }));
        Assert.IsNull(operators.Sum(Array.Empty<CqlUncertain<int>?>()));
        Assert.IsNull(operators.Sum((IEnumerable<CqlUncertain<int>?>?)null));
    }

    /// <summary>
    /// The maximum is the element that every other one is known to be less than or equal to, in every order of the list,
    /// and null when the ranges overlap so that there is none. The minimum is its mirror image.
    /// </summary>
    [TestMethod]
    public void MinAndMax_AreNullOnlyWhenOverlapLeavesThemUnknown()
    {
        var operators = Operators;
        var (found, unknown) = (0, 0);

        foreach (var a in SmallRanges)
            foreach (var b in SmallRanges)
                foreach (var c in SmallRanges)
                {
                    CqlUncertain<int>[] items = [a, b, c];
                    var list = new CqlUncertain<int>?[] { null, a, b, c };
                    var greatest = extreme(items, (other, item) => other.High <= item.Low);
                    var least = extreme(items, (other, item) => other.Low >= item.High);

                    Assert.AreEqual(greatest, operators.Max(list), $"Max({a}, {b}, {c})");
                    Assert.AreEqual(least, operators.Min(list), $"Min({a}, {b}, {c})");
                    _ = greatest is null ? unknown++ : found++;
                }

        Assert.IsTrue(found > 0 && unknown > 0);

        static CqlUncertain<int>? extreme(CqlUncertain<int>[] items, Func<CqlUncertain<int>, CqlUncertain<int>, bool> isNotBeyond)
        {
            for (var i = 0; i < items.Length; i++)
                if (items.Where((_, other) => other != i).All(other => isNotBeyond(other, items[i])))
                    return items[i];
            return null;
        }
    }

    [TestMethod]
    public void MinAndMax_OfAListThatMixesPointValuesAndRanges()
    {
        var operators = Operators;
        object wide = new CqlUncertain<int>(1, 5);

        Assert.AreEqual(5, operators.Max<object>([wide, 5]));
        Assert.IsNull(operators.Max<object>([wide, 4]));
        Assert.AreEqual(wide, operators.Max<object>([wide, 1, 0]));
        Assert.AreEqual(1, operators.Min<object>([wide, 1]));
        Assert.IsNull(operators.Min<object>([wide, 2]));
    }

    #endregion

    #region Types

    [TestMethod]
    [DataRow(5, 5, DisplayName = "certain")]
    [DataRow(5, 9, DisplayName = "wide")]
    public void Is_AnIntegerAndNotAnInterval(int low, int high)
    {
        var operators = Operators;
        var value = Range(low, high);
        var list = new List<CqlUncertain<int>?> { value };

        Assert.AreEqual(true, operators.Is<int?>(value));
        Assert.AreEqual(true, operators.Is<object>(value));
        Assert.AreEqual(true, operators.Is<IEnumerable<int?>>(list));
        Assert.AreEqual(false, operators.Is<CqlInterval<int?>>(value));
        Assert.AreEqual(false, operators.Is<CqlInterval<object>>(value));
        Assert.AreEqual(false, operators.Is<long?>(value));
        Assert.AreEqual(false, operators.Is<decimal?>(value));
        Assert.AreEqual(false, operators.IsNull(value));
        Assert.AreEqual(false, operators.Is<int?>((CqlUncertain<int>?)null));
    }

    #endregion

    /// <summary>The answer that all values give, or null when they differ.</summary>
    private static bool? Unanimous(IEnumerable<bool?> answers)
    {
        var distinct = answers.Distinct().ToList();
        return distinct.Count == 1 ? distinct[0] : null;
    }
}
