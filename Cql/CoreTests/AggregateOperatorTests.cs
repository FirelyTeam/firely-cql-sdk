/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// Regression tests for the aggregate operators (<c>Avg</c>, <c>Median</c>, <c>GeometricMean</c>, <c>Product</c>,
/// <c>StdDev</c>, <c>Variance</c> and their population forms): the values they return per spec §9.B, null with a
/// warning where a result cannot be represented, and the fact that the first three read their source exactly once.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class AggregateOperatorTests
{
    private static ICqlOperators Operators() => FhirCqlContext.WithDataSource().Operators;

    /// <summary>
    /// Invokes an operator and returns its result together with the codes of the warnings it reported.
    /// </summary>
    private static (T Result, List<string?> Warnings) WithWarnings<T>(Func<ICqlOperators, T> invoke)
    {
        var operators = Operators();
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) =>
        {
            if (e.Severity == "Warning")
                warnings.Add(e.Code);
        };
        return (invoke(operators), warnings);
    }

    private static void AssertNullWithOneWarning<T>(Func<ICqlOperators, T> invoke, string code)
    {
        var (result, warnings) = WithWarnings(invoke);

        Assert.IsNull(result);
        CollectionAssert.AreEqual(new[] { code }, warnings);
    }

    /// <summary>The midpoint of <see cref="decimal.MaxValue"/> and 1.</summary>
    private const decimal MidpointOfMaxValueAndOne = 39614081257132168796771975168m;

    #region Median

    /// <summary>
    /// With an odd number of values the median is the middle of the <em>sorted</em> values — not whatever element
    /// happens to sit at that index of the source in its original order.
    /// </summary>
    [TestMethod]
    public void Median_Decimal_OddCount_IsTheMiddleOfTheSortedValues()
    {
        Assert.AreEqual(4m, Operators().Median(new decimal?[] { 8m, 2m, 4m }));
    }

    [TestMethod]
    public void Median_Integer_OddCount_IsTheMiddleOfTheSortedValues()
    {
        Assert.AreEqual(4, Operators().Median(new int?[] { 8, 2, 4 }));
    }

    [TestMethod]
    public void Median_Long_OddCount_IsTheMiddleOfTheSortedValues()
    {
        Assert.AreEqual(4L, Operators().Median(new long?[] { 8L, 2L, 4L }));
    }

    /// <summary>
    /// Nulls are dropped before the middle is picked, so a null sitting at the middle index of the source must not
    /// leak out as the result.
    /// </summary>
    [TestMethod]
    public void Median_Decimal_OddCountWithInterleavedNulls_IgnoresTheNulls()
    {
        Assert.AreEqual(4m, Operators().Median(new decimal?[] { null, 8m, null, 2m, 4m }));
    }

    [TestMethod]
    public void Median_Integer_OddCountWithInterleavedNulls_IgnoresTheNulls()
    {
        Assert.AreEqual(4, Operators().Median(new int?[] { null, 8, null, 2, 4 }));
    }

    [TestMethod]
    public void Median_Long_OddCountWithInterleavedNulls_IgnoresTheNulls()
    {
        Assert.AreEqual(4L, Operators().Median(new long?[] { null, 8L, null, 2L, 4L }));
    }

    /// <summary>
    /// Spec §9.B: <c>Median({ 2.0, 4.0, 8.0, 6.0 })</c> is <c>5.0</c> — the average of the two middle values.
    /// </summary>
    [TestMethod]
    public void Median_Decimal_EvenCount_AveragesTheTwoMiddleValues()
    {
        Assert.AreEqual(5m, Operators().Median(new decimal?[] { 2m, 4m, 8m, 6m }));
    }

    [TestMethod]
    public void Median_Integer_EvenCount_AveragesTheTwoMiddleValues()
    {
        Assert.AreEqual(5, Operators().Median(new int?[] { 2, 4, 8, 6 }));
    }

    [TestMethod]
    public void Median_Long_EvenCount_AveragesTheTwoMiddleValues()
    {
        Assert.AreEqual(5L, Operators().Median(new long?[] { 2L, 4L, 8L, 6L }));
    }

    /// <summary>
    /// The even-count midpoint of two values near the type's maximum must not overflow: summing the two middle
    /// values first wraps in C#'s default unchecked context, which turns the median of two maxima into a negative
    /// value.
    /// </summary>
    [TestMethod]
    public void Median_Integer_EvenCountOfLargeValues_DoesNotOverflow()
    {
        Assert.AreEqual(int.MaxValue, Operators().Median(new int?[] { int.MaxValue, int.MaxValue }));
    }

    [TestMethod]
    public void Median_Long_EvenCountOfLargeValues_DoesNotOverflow()
    {
        Assert.AreEqual(long.MaxValue, Operators().Median(new long?[] { long.MaxValue, long.MaxValue }));
    }

    /// <summary>
    /// The two most negative values have the same problem in the other direction. A pair whose midpoint is not a
    /// whole number keeps truncating towards zero, which is what dividing the sum of the two middle values does.
    /// </summary>
    [TestMethod]
    public void Median_Integer_EvenCountOfNegativeValues_DoesNotOverflowAndTruncatesTowardsZero()
    {
        var operators = Operators();

        Assert.AreEqual(int.MinValue, operators.Median(new int?[] { int.MinValue, int.MinValue }));
        Assert.AreEqual(-2, operators.Median(new int?[] { -3, -2 }));
    }

    [TestMethod]
    public void Median_Long_EvenCountOfNegativeValues_DoesNotOverflowAndTruncatesTowardsZero()
    {
        var operators = Operators();

        Assert.AreEqual(long.MinValue, operators.Median(new long?[] { long.MinValue, long.MinValue }));
        Assert.AreEqual(-2L, operators.Median(new long?[] { -3L, -2L }));
    }

    /// <summary>
    /// The sum of the two middle values leaves the Decimal range, but their midpoint lies between them and is returned.
    /// </summary>
    [TestMethod]
    public void Median_Decimal_EvenCountOfLargeValues_IsTheirMidpoint()
    {
        Assert.AreEqual(decimal.MaxValue, Operators().Median(new decimal?[] { decimal.MaxValue, decimal.MaxValue }));
        Assert.AreEqual(MidpointOfMaxValueAndOne, Operators().Median(new decimal?[] { decimal.MaxValue, 1m }));
        Assert.AreEqual(-MidpointOfMaxValueAndOne, Operators().Median(new decimal?[] { decimal.MinValue, -1m }));
    }

    [TestMethod]
    public void Median_EmptySource_IsNull()
    {
        var operators = Operators();

        Assert.IsNull(operators.Median(Array.Empty<decimal?>()));
        Assert.IsNull(operators.Median(Array.Empty<int?>()));
        Assert.IsNull(operators.Median(Array.Empty<long?>()));
    }

    /// <summary>
    /// The sort behind Median must be stable: <c>4.0m</c> and <c>4.00m</c> are equal to the comparer but differ in
    /// scale, so which representation the median reports depends on the sort preserving input order of equal values.
    /// The expectation is computed with the documented-stable <c>OrderBy</c>; an unstable in-place sort reorders the
    /// equal middle run of this input and reports a different scale.
    /// </summary>
    [TestMethod]
    public void Median_Decimal_EqualValuesWithDifferentScales_KeepsInputOrder()
    {
        var rng = new Random(0);
        var values = new List<decimal?>();
        for (var i = 0; i < 101; i++)
        {
            var value = rng.Next(1, 6);
            var scale = rng.Next(0, 20);
            var text = scale == 0 ? value.ToString() : value + "." + new string('0', scale);
            values.Add(decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture));
        }

        var stableReference = values.Where(v => v.HasValue).Select(v => v!.Value).OrderBy(v => v).ToList();
        var expected = stableReference[stableReference.Count >> 1];

        var median = Operators().Median(values);

        Assert.AreEqual(
            expected.ToString(System.Globalization.CultureInfo.InvariantCulture),
            median!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void Median_AllNulls_IsNull()
    {
        var operators = Operators();

        Assert.IsNull(operators.Median(new decimal?[] { null, null }));
        Assert.IsNull(operators.Median(new int?[] { null, null }));
        Assert.IsNull(operators.Median(new long?[] { null, null }));
    }

    [TestMethod]
    public void Median_NullSource_IsNull()
    {
        var operators = Operators();

        Assert.IsNull(operators.Median((IEnumerable<decimal?>)null!));
        Assert.IsNull(operators.Median((IEnumerable<int?>)null!));
        Assert.IsNull(operators.Median((IEnumerable<long?>)null!));
    }

    /// <summary>
    /// The Quantity median is the median of the values in their shared unit (§9.B Median:
    /// <c>Median({ 1.0 'mg', 2.0 'mg', 3.0 'mg' })</c> is <c>2.0 'mg'</c>), with null elements and quantities without a
    /// value ignored.
    /// </summary>
    [TestMethod]
    public void Median_Quantity_IsTheMedianInTheSharedUnit()
    {
        var odd = Operators().Median([new CqlQuantity(3.0m, "mg"), null, new CqlQuantity(1.0m, "mg"), new CqlQuantity(2.0m, "mg")]);
        Assert.AreEqual(2.0m, odd?.value);
        Assert.AreEqual("mg", odd?.unit);

        var even = Operators().Median([new CqlQuantity(4m, "mg"), new CqlQuantity(1m, "mg"), new CqlQuantity(null, "mg"), new CqlQuantity(2m, "mg"), new CqlQuantity(3m, "mg")]);
        Assert.AreEqual(2.5m, even?.value);
        Assert.AreEqual("mg", even?.unit);
    }

    /// <summary>
    /// §9.B Median: a source with no non-null elements, such as <c>{ null as Quantity, null as Quantity }</c>, or a null
    /// source, gives null.
    /// </summary>
    [TestMethod]
    public void Median_Quantity_NoValuesOrNullSource_IsNull()
    {
        var operators = Operators();

        Assert.IsNull(operators.Median(new CqlQuantity?[] { null, null }));
        Assert.IsNull(operators.Median(new CqlQuantity?[] { }));
        Assert.IsNull(operators.Median((IEnumerable<CqlQuantity?>?)null));
    }

    /// <summary>Quantities of different dimensions have no common unit, so their median is null.</summary>
    [TestMethod]
    public void Median_Quantity_DifferentDimensions_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(
            o => o.Median([new CqlQuantity(1m, "mg"), new CqlQuantity(2m, "cm")]),
            "CqlOperators.AggregateFunctions.Median");
    }

    #endregion

    #region GeometricMean

    [TestMethod]
    public void GeometricMean_IsTheRootOfTheProduct()
    {
        Assert.AreEqual(4m, Operators().GeometricMean(new decimal?[] { 2.0m, 8.0m }));
    }

    /// <summary>
    /// Spec §9.B defines <c>GeometricMean(X) = Power(Product(X), 1 / Count(X))</c> over the non-null elements, so
    /// the nulls the product skipped must not dilute the root either: <c>16^(1/2)</c>, not <c>16^(1/4)</c>.
    /// </summary>
    [TestMethod]
    public void GeometricMean_WithInterleavedNulls_RootsByTheNonNullCount()
    {
        Assert.AreEqual(4m, Operators().GeometricMean(new decimal?[] { 2.0m, null, 8.0m, null }));
    }

    /// <summary>
    /// A genuine zero element makes the product — and so the geometric mean — zero. The product loop used to treat
    /// a zero product as "not yet initialized" and dropped the element while still counting it.
    /// </summary>
    [TestMethod]
    public void GeometricMean_WithZero_IsZero()
    {
        Assert.AreEqual(0m, Operators().GeometricMean(new decimal?[] { 0m, 4m, 9m }));
    }

    [TestMethod]
    public void GeometricMean_EmptySource_IsNull()
    {
        Assert.IsNull(Operators().GeometricMean(Array.Empty<decimal?>()));
    }

    [TestMethod]
    public void GeometricMean_AllNulls_IsNull()
    {
        Assert.IsNull(Operators().GeometricMean(new decimal?[] { null, null }));
    }

    [TestMethod]
    public void GeometricMean_NullSource_IsNull()
    {
        Assert.IsNull(Operators().GeometricMean(null!));
    }

    /// <summary>
    /// A negative product with a fractional root has no real value, and the spec's <c>Power</c> rule (§9.B) says a
    /// result that cannot be represented is null — not an <c>OverflowException</c> from casting <c>NaN</c>.
    /// </summary>
    [TestMethod]
    public void GeometricMean_NegativeProductWithFractionalRoot_IsNull()
    {
        Assert.IsNull(Operators().GeometricMean(new decimal?[] { -2.0m, 8.0m }));
    }

    /// <summary>
    /// A product that overflows <c>Decimal</c> cannot be represented either, so the result is null rather than an
    /// <c>OverflowException</c> escaping the operator.
    /// </summary>
    [TestMethod]
    public void GeometricMean_ProductOverflow_IsNull()
    {
        Assert.IsNull(Operators().GeometricMean(new decimal?[] { decimal.MaxValue, 2.0m }));
    }

    /// <summary>
    /// A single non-null negative value is its own geometric mean: the exponent is <c>1.0</c>, so nothing fractional
    /// is asked of a negative base and the value is representable.
    /// </summary>
    [TestMethod]
    public void GeometricMean_SingleNegativeValue_IsTheValue()
    {
        Assert.AreEqual(-16.0m, Operators().GeometricMean(new decimal?[] { -16.0m, null }));
    }

    #endregion

    #region Avg

    [TestMethod]
    public void Avg_IgnoresNulls()
    {
        Assert.AreEqual(4m, Operators().Avg(new decimal?[] { 2m, null, 6m }));
    }

    [TestMethod]
    public void Avg_EmptySource_IsNull()
    {
        Assert.IsNull(Operators().Avg(Array.Empty<decimal?>()));
    }

    [TestMethod]
    public void Avg_AllNulls_IsNull()
    {
        Assert.IsNull(Operators().Avg(new decimal?[] { null, null }));
    }

    [TestMethod]
    public void Avg_NullSource_IsNull()
    {
        Assert.IsNull(Operators().Avg((IEnumerable<decimal?>?)null));
    }

    [TestMethod]
    public void Avg_TotalOutsideDecimalRange_IsNullWithOneWarning()
    {
        var (result, warnings) = WithWarnings(o => o.Avg(new decimal?[] { decimal.MaxValue, null, decimal.MaxValue }));

        Assert.IsNull(result);
        CollectionAssert.AreEqual(new[] { "CqlOperators.AggregateFunctions.Avg" }, warnings);
    }

    [TestMethod]
    public void Avg_WithinRange_IsTheMeanOfTheValues()
    {
        var (result, warnings) = WithWarnings(o => o.Avg(new decimal?[] { 1m, 2m }));

        Assert.AreEqual(1.5m, result);
        Assert.AreEqual(0, warnings.Count);
    }

    /// <summary>
    /// The mean of zeroes is a genuine zero, not a result too small to represent.
    /// </summary>
    [TestMethod]
    public void Avg_OfZeroes_IsZeroWithoutWarning()
    {
        var (result, warnings) = WithWarnings(o => o.Avg(new decimal?[] { 0m, 0m }));

        Assert.AreEqual(0m, result);
        Assert.AreEqual(0, warnings.Count);
    }

    /// <summary>
    /// A nonzero mean too small in magnitude to represent is null, as for <c>/</c>, rather than rounded to zero.
    /// </summary>
    [TestMethod]
    public void Avg_NonzeroMeanTooSmallToRepresent_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(o => o.Avg(new decimal?[] { 1e-28m, 0m }), "CqlOperators.AggregateFunctions.Avg");
        AssertNullWithOneWarning(o => o.Avg(new decimal?[] { -1e-28m, null, 0m }), "CqlOperators.AggregateFunctions.Avg");
    }

    /// <summary>
    /// The Quantity average is the average of the values in their shared unit (§9.B Avg:
    /// <c>Avg({ 5.5 'cm', 4.7 'cm', 4.8 'cm' })</c> is <c>5.0 'cm'</c>), with null elements and quantities without a
    /// value ignored.
    /// </summary>
    [TestMethod]
    public void Avg_Quantity_IsTheAverageInTheSharedUnit()
    {
        var average = Operators().Avg([new CqlQuantity(5.5m, "cm"), null, new CqlQuantity(4.7m, "cm"), new CqlQuantity(null, "cm"), new CqlQuantity(4.8m, "cm")]);

        Assert.AreEqual(5.0m, average?.value);
        Assert.AreEqual("cm", average?.unit);
    }

    /// <summary>§9.B Avg: a source with no non-null elements, or a null source, gives null.</summary>
    [TestMethod]
    public void Avg_Quantity_NoValuesOrNullSource_IsNull()
    {
        var operators = Operators();

        Assert.IsNull(operators.Avg(new CqlQuantity?[] { null, null }));
        Assert.IsNull(operators.Avg(new CqlQuantity?[] { }));
        Assert.IsNull(operators.Avg((IEnumerable<CqlQuantity?>?)null));
    }

    /// <summary>
    /// Quantities of different dimensions have no common unit, and a total outside the Decimal range cannot be
    /// represented; either way the average is null, with a warning.
    /// </summary>
    [TestMethod]
    public void Avg_Quantity_DifferentDimensionsOrTotalOutsideDecimalRange_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(
            o => o.Avg([new CqlQuantity(1m, "cm"), new CqlQuantity(1m, "mg")]),
            "CqlOperators.AggregateFunctions.Avg");
        AssertNullWithOneWarning(
            o => o.Avg([new CqlQuantity(decimal.MaxValue, "cm"), new CqlQuantity(decimal.MaxValue, "cm")]),
            "CqlOperators.AggregateFunctions.Avg");
    }

    #endregion

    #region Product

    [TestMethod]
    public void Product_WithinRange_IsTheProductOfTheValuesThatAreNotNull()
    {
        Assert.AreEqual(6, Operators().Product(new int?[] { 2, null, 3 }));
        Assert.AreEqual(6L, Operators().Product(new long?[] { 2L, null, 3L }));
        Assert.AreEqual(7.5m, Operators().Product(new decimal?[] { 2.5m, null, 3m }));
        var quantity = Operators().Product([new CqlQuantity(2.5m, "mg"), null, new CqlQuantity(3m, "mg")]);
        Assert.AreEqual(7.5m, quantity?.value);
        Assert.AreEqual("mg", quantity?.unit);
    }

    /// <summary>
    /// An Integer or Long product outside the type's range is null, not the value it wraps around to.
    /// </summary>
    [TestMethod]
    public void Product_OutsideRange_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(o => o.Product(new int?[] { int.MaxValue, 2 }), "CqlOperators.AggregateFunctions.Product");
        AssertNullWithOneWarning(o => o.Product(new long?[] { long.MaxValue, 2L }), "CqlOperators.AggregateFunctions.Product");
        AssertNullWithOneWarning(o => o.Product(new decimal?[] { decimal.MaxValue, 2m }), "CqlOperators.AggregateFunctions.Product");
        AssertNullWithOneWarning(
            o => o.Product([new CqlQuantity(decimal.MaxValue, "mg"), new CqlQuantity(2m, "mg")]),
            "CqlOperators.AggregateFunctions.Product");
    }

    /// <summary>
    /// A Decimal product of nonzero values too small in magnitude to represent is null, as for <c>*</c>.
    /// </summary>
    [TestMethod]
    public void Product_DecimalTooSmallToRepresent_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(o => o.Product(new decimal?[] { 1e-20m, 1e-20m }), "CqlOperators.AggregateFunctions.Product");
    }

    [TestMethod]
    public void Product_QuantitiesOfDifferentUnits_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(
            o => o.Product([new CqlQuantity(2m, "mg"), new CqlQuantity(3m, "g")]),
            "CqlOperators.AggregateFunctions.Product");
    }

    #endregion

    #region Count

    /// <summary>
    /// "If the list is null, the result is 0" (§9.B Count): unlike the numeric aggregates, Count of a null source is
    /// 0, not null.
    /// </summary>
    [TestMethod]
    public void Count_NullSource_IsZero() =>
        Assert.AreEqual(0, Operators().Count<int?>(null));

    /// <summary>"If the list contains no non-null elements, the result is 0" (§9.B Count).</summary>
    [TestMethod]
    public void Count_AllNull_IsZero() =>
        Assert.AreEqual(0, Operators().Count<int?>([null, null, null]));

    [TestMethod]
    public void Count_SourceWithNullElements_CountsOnlyTheNonNullElements() =>
        Assert.AreEqual(2, Operators().Count<int?>([1, null, 3]));

    #endregion

    #region StdDev, Variance, PopulationStdDev, PopulationVariance

    /// <summary>
    /// The sample standard deviation and variance divide by one less than the number of values, which is zero for a
    /// single value; division by zero results in null.
    /// </summary>
    [TestMethod]
    public void StdDevAndVariance_SingleValue_AreNull()
    {
        Assert.IsNull(Operators().StdDev(new decimal?[] { 1m, null }));
        Assert.IsNull(Operators().Variance(new decimal?[] { 1m, null }));
        Assert.IsNull(Operators().StdDev([new CqlQuantity(1m, "mg")]));
        Assert.IsNull(Operators().Variance([new CqlQuantity(1m, "mg")]));
    }

    [TestMethod]
    public void StdDev_OutsideDecimalRange_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(o => o.StdDev(new decimal?[] { decimal.MaxValue, decimal.MinValue }), "CqlOperators.AggregateFunctions.StdDev");
        AssertNullWithOneWarning(
            o => o.StdDev([new CqlQuantity(decimal.MaxValue, "mg"), new CqlQuantity(decimal.MinValue, "mg")]),
            "CqlOperators.AggregateFunctions.StdDev");
    }

    /// <summary>
    /// The standard deviation of these values is representable, its square is not.
    /// </summary>
    [TestMethod]
    public void Variance_OutsideDecimalRange_IsNullWithOneWarning()
    {
        AssertNullWithOneWarning(o => o.Variance(new decimal?[] { 1e15m, -1e15m }), "CqlOperators.AggregateFunctions.Variance");
        AssertNullWithOneWarning(
            o => o.Variance([new CqlQuantity(1e15m, "mg"), new CqlQuantity(-1e15m, "mg")]),
            "CqlOperators.AggregateFunctions.Variance");
    }

    /// <summary>
    /// The standard deviation of these values, computed in <see cref="double"/>, is nonzero and too small in magnitude
    /// to represent as a Decimal, and so is the variance.
    /// </summary>
    [TestMethod]
    public void StdDevAndVariance_NonzeroStdDevTooSmallToRepresent_AreNullWithOneWarning()
    {
        decimal?[] values = [0m, 0m, 0m, 0m, 1e-28m];
        var quantities = values.Select(v => (CqlQuantity?)new CqlQuantity(v, "mg")).ToArray();

        AssertNullWithOneWarning(o => o.StdDev(values), "CqlOperators.AggregateFunctions.StdDev");
        AssertNullWithOneWarning(o => o.StdDev(quantities), "CqlOperators.AggregateFunctions.StdDev");
        AssertNullWithOneWarning(o => o.Variance(values), "CqlOperators.AggregateFunctions.Variance");
        AssertNullWithOneWarning(o => o.Variance(quantities), "CqlOperators.AggregateFunctions.Variance");
    }

    /// <summary>
    /// The standard deviation of these values is representable, its square is nonzero and too small in magnitude to
    /// represent.
    /// </summary>
    [TestMethod]
    public void Variance_NonzeroVarianceTooSmallToRepresent_IsNullWithOneWarning()
    {
        var (stdDev, stdDevWarnings) = WithWarnings(o => o.StdDev(new decimal?[] { 0m, 1e-15m }));
        Assert.IsTrue(stdDev > 0m);
        Assert.AreEqual(0, stdDevWarnings.Count);

        AssertNullWithOneWarning(o => o.Variance(new decimal?[] { 0m, 1e-15m }), "CqlOperators.AggregateFunctions.Variance");
        AssertNullWithOneWarning(
            o => o.Variance([new CqlQuantity(0m, "mg"), new CqlQuantity(1e-15m, "mg")]),
            "CqlOperators.AggregateFunctions.Variance");
    }

    /// <summary>
    /// Equal values have a standard deviation and variance of exactly zero, which is no underflow.
    /// </summary>
    [TestMethod]
    public void StdDevAndVariance_EqualValues_AreZeroWithoutWarning()
    {
        var (stdDev, stdDevWarnings) = WithWarnings(o => o.StdDev(new decimal?[] { 1e-28m, 1e-28m }));
        var (variance, varianceWarnings) = WithWarnings(o => o.Variance(new decimal?[] { 1e-28m, 1e-28m }));

        Assert.AreEqual(0m, stdDev);
        Assert.AreEqual(0m, variance);
        Assert.AreEqual(0, stdDevWarnings.Count + varianceWarnings.Count);
    }

    [TestMethod]
    public void StdDevAndVariance_QuantitiesOfDifferentDimensions_AreNullWithOneWarning()
    {
        CqlQuantity?[] quantities = [new CqlQuantity(1m, "mg"), new CqlQuantity(2m, "cm")];

        AssertNullWithOneWarning(o => o.StdDev(quantities), "CqlOperators.AggregateFunctions.StdDev");
        AssertNullWithOneWarning(o => o.Variance(quantities), "CqlOperators.AggregateFunctions.Variance");
    }

    /// <summary>
    /// A squared deviation too small to represent adds nothing to the sum of squares, so the variance of nearly equal
    /// values is zero rather than null.
    /// </summary>
    [TestMethod]
    public void PopulationVariance_SquaredDeviationTooSmallToRepresent_CountsAsZero()
    {
        var (result, warnings) = WithWarnings(o => o.PopulationVariance(new decimal?[] { 0.3333333333333333333333333333m, 0.3333333333333333333333333334m }));

        Assert.AreEqual(0m, result);
        Assert.AreEqual(0, warnings.Count);
    }

    /// <summary>
    /// The squared deviations of these values are representable, but their mean, the population variance, is nonzero
    /// and too small in magnitude to represent.
    /// </summary>
    [TestMethod]
    public void PopulationStdDevAndVariance_NonzeroVarianceTooSmallToRepresent_AreNullWithOneWarning()
    {
        decimal?[] values = [1e-14m, -1e-14m, 0m, 0m, 0m];
        var quantities = values.Select(v => (CqlQuantity?)new CqlQuantity(v, "mg")).ToArray();

        AssertNullWithOneWarning(o => o.PopulationVariance(values), "CqlOperators.AggregateFunctions.PopulationVariance");
        AssertNullWithOneWarning(o => o.PopulationVariance(quantities), "CqlOperators.AggregateFunctions.PopulationVariance");
        AssertNullWithOneWarning(o => o.PopulationStdDev(values), "CqlOperators.AggregateFunctions.PopulationStdDev");
        AssertNullWithOneWarning(o => o.PopulationStdDev(quantities), "CqlOperators.AggregateFunctions.PopulationStdDev");
    }

    /// <summary>
    /// The mean of these values is too small to represent and rounds to zero, which moves each deviation by less than
    /// the smallest Decimal step; the variance itself is close to one and is representable.
    /// </summary>
    [TestMethod]
    public void PopulationVariance_MeanTooSmallToRepresent_IsTheVarianceAroundZero()
    {
        var (result, warnings) = WithWarnings(o => o.PopulationVariance(new decimal?[] { 1m, -0.9999999999999999999999999999m }));

        Assert.IsNotNull(result);
        Assert.AreEqual(1m, result.Value, 1e-27m);
        Assert.AreEqual(0, warnings.Count);
    }

    /// <summary>
    /// The total of the values, a deviation from their mean or its square leaves the Decimal range.
    /// </summary>
    [TestMethod]
    public void PopulationStdDevAndVariance_OutsideDecimalRange_AreNullWithOneWarning()
    {
        foreach (var values in new[] { new decimal?[] { decimal.MaxValue, decimal.MaxValue }, [decimal.MaxValue, decimal.MinValue], [1e15m, -1e15m] })
        {
            AssertNullWithOneWarning(o => o.PopulationVariance(values), "CqlOperators.AggregateFunctions.PopulationVariance");
            AssertNullWithOneWarning(
                o => o.PopulationVariance(values.Select(v => (CqlQuantity?)new CqlQuantity(v, "mg"))),
                "CqlOperators.AggregateFunctions.PopulationVariance");
        }

        AssertNullWithOneWarning(o => o.PopulationStdDev(new decimal?[] { decimal.MaxValue, decimal.MinValue }), "CqlOperators.AggregateFunctions.PopulationStdDev");
        AssertNullWithOneWarning(
            o => o.PopulationStdDev([new CqlQuantity(decimal.MaxValue, "mg"), new CqlQuantity(decimal.MinValue, "mg")]),
            "CqlOperators.AggregateFunctions.PopulationStdDev");
    }

    #endregion

    #region Single enumeration of the source

    /// <summary>
    /// For a lazily produced source every extra walk re-runs the query behind it, so an aggregate has to take
    /// everything it needs — emptiness, total, count, the values themselves — out of one pass.
    /// </summary>
    [TestMethod]
    public void Avg_EnumeratesItsSourceOnce()
    {
        var source = new CountingSequence<decimal?>([2m, null, 6m]);

        Assert.AreEqual(4m, Operators().Avg(source));
        Assert.AreEqual(1, source.EnumerationCount);
    }

    [TestMethod]
    public void Median_EnumeratesItsSourceOnce()
    {
        var source = new CountingSequence<decimal?>([8m, null, 2m, 4m, null]);

        Assert.AreEqual(4m, Operators().Median(source));
        Assert.AreEqual(1, source.EnumerationCount);
    }

    [TestMethod]
    public void GeometricMean_EnumeratesItsSourceOnce()
    {
        var source = new CountingSequence<decimal?>([2.0m, null, 8.0m]);

        Assert.AreEqual(4m, Operators().GeometricMean(source));
        Assert.AreEqual(1, source.EnumerationCount);
    }

    #region Quantities in convertible units

    private static void AssertQuantity(decimal value, string unit, CqlQuantity? actual)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual(value, actual.value);
        Assert.AreEqual(unit, actual.unit);
    }

    /// <summary>
    /// "A CQL implementation must respect units and return null if it is not capable of normalizing the quantities
    /// involved in a given expression to a common unit" (CQL 1.5.3 Errata 2, Chapter 2 - Author's Guide, section
    /// "Quantity Operators"). Units of one dimension can be normalized, so the aggregates give a value, in the most
    /// granular unit among the elements, as Add does (Appendix B, Add: "The unit of the result will be the most
    /// granular unit of either input").
    /// </summary>
    [TestMethod]
    public void QuantityAggregates_ConvertibleUnits_AggregateInTheMostGranularUnit()
    {
        var operators = Operators();

        AssertQuantity(101m, "cm", operators.Sum([new CqlQuantity(1m, "cm"), new CqlQuantity(1m, "m")]));
        AssertQuantity(50.5m, "cm", operators.Avg([new CqlQuantity(1m, "cm"), null, new CqlQuantity(1m, "m")]));
        AssertQuantity(3m, "mg", operators.Median([new CqlQuantity(1m, "mg"), new CqlQuantity(2m, "g"), new CqlQuantity(3m, "mg")]));
        AssertQuantity(150m, "min", operators.Sum([new CqlQuantity(2m, "h"), new CqlQuantity(30m, "min")]));
        AssertQuantity(75m, "min", operators.Avg([new CqlQuantity(2m, "h"), new CqlQuantity(30m, "min")]));
        AssertQuantity(75m, "min", operators.Median([new CqlQuantity(2m, "h"), new CqlQuantity(30m, "min")]));

        CqlQuantity?[] spread = [new CqlQuantity(1m, "m"), new CqlQuantity(300m, "cm")];
        AssertQuantity(100m, "cm", operators.PopulationStdDev(spread));
        AssertQuantity(10000m, "cm", operators.PopulationVariance(spread));
        Assert.AreEqual("cm", operators.Variance(spread)?.unit);
        Assert.AreEqual(20000m, Math.Round(operators.Variance(spread)!.value!.Value, 6));
        Assert.AreEqual("cm", operators.StdDev(spread)?.unit);
        Assert.AreEqual(141.42135624m, Math.Round(operators.StdDev(spread)!.value!.Value, 8));
    }

    /// <summary>The result does not depend on the order of the elements.</summary>
    [TestMethod]
    public void QuantityAggregates_ConvertibleUnits_GiveTheSameResultInEveryOrder()
    {
        var operators = Operators();
        CqlQuantity?[] forward = [new CqlQuantity(2m, "h"), new CqlQuantity(30m, "min"), new CqlQuantity(90m, "s")];
        var backward = forward.Reverse().ToArray();

        AssertQuantity(9090m, "s", operators.Sum(forward));
        AssertQuantity(9090m, "s", operators.Sum(backward));
        AssertQuantity(3030m, "s", operators.Avg(forward));
        AssertQuantity(3030m, "s", operators.Avg(backward));
        AssertQuantity(1800m, "s", operators.Median(forward));
        AssertQuantity(1800m, "s", operators.Median(backward));
    }

    /// <summary>Null elements, and elements without a value, are skipped before the units are converted.</summary>
    [TestMethod]
    public void QuantityAggregates_ConvertibleUnits_SkipNullElements()
    {
        var operators = Operators();
        CqlQuantity?[] quantities = [new CqlQuantity(1m, "g"), null, new CqlQuantity(null, "kg"), new CqlQuantity(500m, "mg")];

        AssertQuantity(1500m, "mg", operators.Sum(quantities));
        AssertQuantity(750m, "mg", operators.Avg(quantities));
        AssertQuantity(750m, "mg", operators.Median(quantities));
        AssertQuantity(62500m, "mg", operators.PopulationVariance(quantities));
    }

    /// <summary>
    /// Each distinct unit is converted once, by the converter behind ConvertQuantity, so a conversion that is a
    /// whole number leaves no rounding noise in the result.
    /// </summary>
    [TestMethod]
    public void QuantityAggregates_ConvertibleUnits_ConvertExactly()
    {
        var operators = Operators();
        CqlQuantity?[] yearAndMonths = [new CqlQuantity(1m, "a"), new CqlQuantity(12m, "mo")];

        AssertQuantity(24m, "mo", operators.Sum(yearAndMonths));
        AssertQuantity(12m, "mo", operators.Avg(yearAndMonths));
        AssertQuantity(12m, "mo", operators.Median(yearAndMonths));
        AssertQuantity(0m, "mo", operators.Variance(yearAndMonths));
        AssertQuantity(0m, "mo", operators.PopulationVariance(yearAndMonths));
        AssertQuantity(396.6875m, "d", operators.Sum([new CqlQuantity(1m, "month"), new CqlQuantity(1m, "a"), new CqlQuantity(1m, "d")]));
    }

    /// <summary>
    /// A CQL calendar duration keyword counts as its UCUM unit, as it does when quantities are compared; of two
    /// units of the same size the result takes the first.
    /// </summary>
    [TestMethod]
    public void QuantityAggregates_CalendarKeywordAndUcumUnit_AreBroughtToOneUnit()
    {
        var operators = Operators();

        AssertQuantity(3m, "year", operators.Sum([new CqlQuantity(1m, "year"), new CqlQuantity(2m, "a")]));
        AssertQuantity(3m, "a", operators.Sum([new CqlQuantity(2m, "a"), new CqlQuantity(1m, "years")]));
        AssertQuantity(3m, "day", operators.Sum([new CqlQuantity(1m, "day"), new CqlQuantity(2m, "days")]));
        AssertQuantity(150m, "min", operators.Sum([new CqlQuantity(2m, "hours"), new CqlQuantity(30m, "min")]));
        AssertQuantity(150m, "minutes", operators.Sum([new CqlQuantity(2m, "h"), new CqlQuantity(30m, "minutes")]));
    }

    /// <summary>
    /// The aggregates accept the units that ConvertQuantity converts and the comparer compares: dimensionless
    /// units written differently have a common unit, an arbitrary unit and the default unit have none.
    /// </summary>
    [TestMethod]
    public void QuantityAggregates_DimensionlessUnits_AreBroughtToOneUnit()
    {
        var operators = Operators();

        AssertQuantity(150m, "%", operators.Sum([new CqlQuantity(1m, "1"), new CqlQuantity(50m, "%")]));
        AssertQuantity(150m, "%", operators.Sum([new CqlQuantity(50m, "%"), new CqlQuantity(1m, null)]));
        AssertQuantity(2m, "mol/mol", operators.Sum([new CqlQuantity(1m, "mol/mol"), new CqlQuantity(1m, "1")]));
        AssertQuantity(2m, "1", operators.Sum([new CqlQuantity(1m, "1"), new CqlQuantity(1m, "mol/mol")]));

        AssertNullWithOneWarning(
            o => o.Sum([new CqlQuantity(1m, "[IU]"), new CqlQuantity(1m, "1")]),
            "CqlOperators.AggregateFunctions.Sum");
        AssertNullWithOneWarning(
            o => o.Sum([new CqlQuantity(1m, "g"), new CqlQuantity(1m, "m")]),
            "CqlOperators.AggregateFunctions.Sum");
    }

    /// <summary>
    /// A quantity without a unit has the unit '1', which is not a mass; a text that is no UCUM unit cannot be
    /// converted or added, also when every element has it.
    /// </summary>
    [TestMethod]
    public void QuantityAggregates_UnitsThatCannotBeConverted_AreNullWithOneWarning()
    {
        CqlQuantity?[] missingUnit = [new CqlQuantity(1m, null), new CqlQuantity(2m, "mg")];
        CqlQuantity?[] noUcumUnit = [new CqlQuantity(1m, "mg"), new CqlQuantity(2m, "tablets")];
        foreach (var quantities in new[] { missingUnit, noUcumUnit })
        {
            AssertNullWithOneWarning(o => o.Sum(quantities), "CqlOperators.AggregateFunctions.Sum");
            AssertNullWithOneWarning(o => o.Avg(quantities), "CqlOperators.AggregateFunctions.Avg");
            AssertNullWithOneWarning(o => o.Median(quantities), "CqlOperators.AggregateFunctions.Median");
            AssertNullWithOneWarning(o => o.StdDev(quantities), "CqlOperators.AggregateFunctions.StdDev");
            AssertNullWithOneWarning(o => o.Variance(quantities), "CqlOperators.AggregateFunctions.Variance");
            AssertNullWithOneWarning(o => o.PopulationStdDev(quantities), "CqlOperators.AggregateFunctions.PopulationStdDev");
            AssertNullWithOneWarning(o => o.PopulationVariance(quantities), "CqlOperators.AggregateFunctions.PopulationVariance");
        }

        AssertQuantity(3m, "1", Operators().Sum([new CqlQuantity(1m, null), new CqlQuantity(2m, "1")]));
        AssertNullWithOneWarning(
            o => o.Sum([new CqlQuantity(1m, "tablets"), new CqlQuantity(2m, "tablets")]),
            "CqlOperators.AggregateFunctions.Sum");
    }

    /// <summary>A value that leaves the Decimal range when it is converted cannot be aggregated.</summary>
    [TestMethod]
    public void QuantityAggregates_ConvertedValueOutsideDecimalRange_IsNullWithOneWarning()
    {
        var operators = Operators();
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) => warnings.Add(e.Message);

        Assert.IsNull(operators.Sum([new CqlQuantity(decimal.MaxValue, "km"), new CqlQuantity(1m, "nm")]));
        Assert.AreEqual(1, warnings.Count);
        StringAssert.Contains(warnings[0], "overflow", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Max and Min compare quantities across units through the quantity comparer and return the element as it was
    /// written. They do not use the conversion of the other aggregates; this guards that they stay that way.
    /// </summary>
    [TestMethod]
    public void MaxAndMin_ConvertibleUnits_ReturnTheElementInItsOwnUnit_Guard()
    {
        CqlQuantity?[] quantities = [new CqlQuantity(2m, "h"), new CqlQuantity(30m, "min")];

        AssertQuantity(2m, "h", Operators().Max(quantities));
        AssertQuantity(30m, "min", Operators().Min(quantities));
    }

    #endregion

    /// <summary>
    /// A sequence that counts how often it is walked and refuses a second walk, standing in for a source that is
    /// expensive rather than impossible to produce twice.
    /// </summary>
    private sealed class CountingSequence<T>(T[] items) : IEnumerable<T>
    {
        public int EnumerationCount { get; private set; }

        public IEnumerator<T> GetEnumerator()
        {
            EnumerationCount++;
            if (EnumerationCount > 1)
                throw new InvalidOperationException("The source was enumerated more than once.");

            return ((IEnumerable<T>)items).GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    #endregion

    /// <summary>
    /// CQL 1.5.3, Appendix B, Max and Min: "Comparison semantics are defined by the Comparison Operators for the
    /// type of value being aggregated." Two quantities of different dimensions have no order, so a list that
    /// holds both has no maximum and no minimum, whatever the order of its elements.
    /// </summary>
    [TestMethod]
    [DataRow("mm[Hg]", "g")]
    [DataRow("cm", "s")]
    public void MaxAndMin_QuantitiesOfDifferentDimensions_AreNullInEveryOrder(string firstUnit, string secondUnit)
    {
        var operators = Operators();
        var first = new CqlQuantity(128m, firstUnit);
        var second = new CqlQuantity(150m, secondUnit);
        var third = new CqlQuantity(200m, firstUnit);

        foreach (var list in Permutations([first, second, third]))
        {
            Assert.IsNull(operators.Max<CqlQuantity?>(list));
            Assert.IsNull(operators.Min<CqlQuantity?>(list));
        }
    }

    /// <summary>
    /// Quantities of one dimension have an order across units, and null elements are left out.
    /// </summary>
    [TestMethod]
    public void MaxAndMin_QuantitiesOfOneDimension_AreFoundInEveryOrder()
    {
        var operators = Operators();
        var centimetres = new CqlQuantity(150m, "cm");
        var metres = new CqlQuantity(2m, "m");
        var millimetres = new CqlQuantity(900m, "mm");

        foreach (var list in Permutations([centimetres, metres, millimetres, null]))
        {
            Assert.AreSame(metres, operators.Max<CqlQuantity?>(list));
            Assert.AreSame(millimetres, operators.Min<CqlQuantity?>(list));
        }
    }

    /// <summary>
    /// Dates, DateTimes and Times take the order they have in a sort: by the earliest value they can stand for,
    /// then by precision. The minimum is the first and the maximum the last element of the ascending sort, whatever
    /// the order of the list.
    /// </summary>
    [TestMethod]
    public void MaxAndMin_DatesOfDifferentPrecision_AreTheEndsOfTheSortedList()
    {
        var operators = Operators();
        var year = new CqlDate(2012, null, null);
        var month = new CqlDate(2012, 1, null);
        var later = new CqlDate(2013, 5, 1);

        foreach (var list in Permutations([year, month, null]))
        {
            Assert.AreSame(month, operators.Max<CqlDate?>(list));
            Assert.AreSame(year, operators.Min<CqlDate?>(list));
        }

        foreach (var list in Permutations([year, month, later]))
        {
            Assert.AreSame(later, operators.Max<CqlDate?>(list));
            Assert.AreSame(year, operators.Min<CqlDate?>(list));
        }
    }

    /// <summary>
    /// The maximum goes by the earliest value, not the latest: the year 2012 could be later than 15 June 2012 and
    /// still sorts before it.
    /// </summary>
    [TestMethod]
    public void MaxAndMin_DateTimesOfDifferentPrecision_AreTheEndsOfTheSortedList()
    {
        var operators = Operators();
        var year = new CqlDateTime(2012, null, null, null, null, null, null, null, null);
        var month = new CqlDateTime(2012, 1, null, null, null, null, null, null, null);
        var day = new CqlDateTime(2012, 1, 1, null, null, null, null, null, null);
        var midnight = new CqlDateTime(2012, 1, 1, 0, null, null, null, 0, 0);
        var noon = new CqlDateTime(2012, 1, 1, 12, null, null, null, 0, 0);
        var june = new CqlDateTime(2012, 6, 15, null, null, null, null, null, null);

        foreach (var list in Permutations([day, noon]))
        {
            Assert.AreSame(noon, operators.Max<CqlDateTime?>(list));
            Assert.AreSame(day, operators.Min<CqlDateTime?>(list));
        }

        foreach (var list in Permutations([year, month, day, midnight, june]))
        {
            Assert.AreSame(june, operators.Max<CqlDateTime?>(list));
            Assert.AreSame(year, operators.Min<CqlDateTime?>(list));
        }
    }

    /// <summary>
    /// A value that ends at the second equals the same value with 0 milliseconds and sorts before it.
    /// </summary>
    [TestMethod]
    public void MaxAndMin_TimesOfDifferentPrecision_AreTheEndsOfTheSortedList()
    {
        var operators = Operators();
        var hour = new CqlTime(10, null, null, null, null, null);
        var minute = new CqlTime(10, 0, null, null, null, null);
        var second = new CqlTime(10, 0, 0, null, null, null);
        var millisecond = new CqlTime(10, 0, 0, 0, null, null);

        foreach (var list in Permutations([hour, minute, second, millisecond]))
        {
            Assert.AreSame(millisecond, operators.Max<CqlTime?>(list));
            Assert.AreSame(hour, operators.Min<CqlTime?>(list));
        }
    }

    [TestMethod]
    public void MaxAndMin_EqualAndSingleElements_ReturnAnElement()
    {
        var operators = Operators();

        Assert.AreEqual(3, operators.Max<int?>([3, 1, 3, null]));
        Assert.AreEqual(1, operators.Min<int?>([3, 1, 1, null]));
        var single = new CqlQuantity(5m, "mg");
        Assert.AreSame(single, operators.Max<CqlQuantity?>([single]));
        Assert.AreSame(single, operators.Min<CqlQuantity?>([single]));
        Assert.IsNull(operators.Max<CqlQuantity?>([null]));
        Assert.IsNull(operators.Min<CqlQuantity?>(null));
    }

    [TestMethod]
    public void MaxAndMin_SameInstantInTwoOffsetsBesideADayWithoutOffset_AreFoundInEveryOrder()
    {
        // "early" and "sameInstant" are the same instant in different offsets. The day-precision value has no
        // offset, so it is compared with each of them as written: "early" is before it, and "sameInstant", whose
        // comparison with it is unknown, sorts after it because the day starts at midnight.
        var operators = Operators();
        var early = DateTimeOf("2012-01-01T23:00:00.000-02:00");
        var sameInstant = DateTimeOf("2012-01-02T01:00:00.000Z");
        var day = DateTimeOf("2012-01-02");
        Assert.AreEqual(0, early.CompareToValue(sameInstant, null));
        Assert.AreEqual(-1, early.CompareToValue(day, null));
        Assert.IsNull(sameInstant.CompareToValue(day, null));

        foreach (var list in Permutations([early, sameInstant, day]))
        {
            Assert.AreSame(early, operators.Min<CqlDateTime?>(list));
            Assert.AreSame(sameInstant, operators.Max<CqlDateTime?>(list));
        }
    }

    [TestMethod]
    public void MaxAndMin_DateTimesOfDifferentPrecision_AreDecidedInEveryOrder()
    {
        var operators = Operators();
        var seconds = DateTimeOf("2012-01-01T00:00:00Z");
        var laterMilliseconds = DateTimeOf("2012-01-01T00:00:01.500Z");
        var minutes = DateTimeOf("2012-01-01T00:00Z");

        foreach (var list in Permutations([seconds, laterMilliseconds]))
        {
            Assert.AreSame(laterMilliseconds, operators.Max<CqlDateTime?>(list));
            Assert.AreSame(seconds, operators.Min<CqlDateTime?>(list));
        }

        // A missing millisecond compares as 0, so these two are equal; the one that ends at the second sorts first.
        var sameWithMilliseconds = DateTimeOf("2012-01-01T00:00:00.000Z");
        foreach (var list in Permutations([seconds, sameWithMilliseconds]))
        {
            Assert.AreSame(sameWithMilliseconds, operators.Max<CqlDateTime?>(list));
            Assert.AreSame(seconds, operators.Min<CqlDateTime?>(list));
        }

        // The minute starts at the same moment as its first second and is less precise, so it sorts first.
        foreach (var list in Permutations([minutes, seconds]))
        {
            Assert.AreSame(seconds, operators.Max<CqlDateTime?>(list));
            Assert.AreSame(minutes, operators.Min<CqlDateTime?>(list));
        }
    }

    private static CqlDateTime DateTimeOf(string text)
    {
        Assert.IsTrue(CqlDateTime.TryParse(text, out var value));
        return value!;
    }

    private static IEnumerable<T[]> Permutations<T>(T[] items)
    {
        if (items.Length <= 1)
        {
            yield return items;
            yield break;
        }

        for (var i = 0; i < items.Length; i++)
        {
            T[] rest = [.. items[..i], .. items[(i + 1)..]];
            foreach (var tail in Permutations(rest))
                yield return [items[i], .. tail];
        }
    }
}
