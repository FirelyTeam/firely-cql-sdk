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
/// The .NET equality of <see cref="CqlDate"/>, <see cref="CqlDateTime"/> and <see cref="CqlTime"/>, and the CQL
/// operators that build on it: <c>=</c>, <c>~</c>, <c>distinct</c>, <c>union</c>, <c>intersect</c> and <c>except</c>.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class CqlTemporalEqualityTests
{
    private static ICqlOperators Operators() => FhirCqlContext.WithDataSource().Operators;

    private static CqlDateTime DateTime(string text)
    {
        Assert.IsTrue(CqlDateTime.TryParse(text, out var value), text);
        Assert.IsNotNull(value);
        return value;
    }

    private static CqlDate Date(string text)
    {
        Assert.IsTrue(CqlDate.TryParse(text, out var value), text);
        Assert.IsNotNull(value);
        return value;
    }

    private static CqlTime Time(string text)
    {
        Assert.IsTrue(CqlTime.TryParse(text, out var value), text);
        Assert.IsNotNull(value);
        return value;
    }

    private static IEnumerable<object[]> SameValueWrittenTwoWays =>
    [
        [DateTime("2024-03-15T10:00:00Z"), DateTime("2024-03-15T10:00:00+00:00")],
        [DateTime("2024-03-15T10:00:00+01"), DateTime("2024-03-15T10:00:00+01:00")],
        [DateTime("2024-03-15T10:00:00.000Z"), new CqlDateTime(2024, 3, 15, 10, 0, 0, 0, 0, 0)],
        [Date("2024-03-15"), new CqlDate(2024, 3, 15)],
        [Time("T10:00:00"), Time("10:00:00")],
        [Time("T10:30:00"), new CqlTime(10, 30, 0, null, null, null)],
    ];

    private static IEnumerable<object[]> DifferentValues =>
    [
        [DateTime("2024-03-15T10:00:00Z"), DateTime("2024-03-15T10:00:01Z")],
        [DateTime("2024-03-15T10:00:00Z"), DateTime("2024-03-16T10:00:00Z")],
        [Date("2024-03-15"), Date("2024-03-16")],
        [Time("T10:00:00"), Time("T10:00:01")],
    ];

    [TestMethod]
    [DynamicData(nameof(SameValueWrittenTwoWays))]
    public void Equals_SameValueWrittenTwoWays_IsTrueWithTheSameHashCode(object left, object right)
    {
        Assert.IsTrue(left.Equals(right));
        Assert.IsTrue(right.Equals(left));
        Assert.AreEqual(left.GetHashCode(), right.GetHashCode());
    }

    [TestMethod]
    [DynamicData(nameof(DifferentValues))]
    public void Equals_DifferentValues_IsFalse(object left, object right)
    {
        Assert.IsFalse(left.Equals(right));
        Assert.IsFalse(right.Equals(left));
    }

    [TestMethod]
    public void Equals_TypedOverload_AgreesWithTheObjectOverload()
    {
        var dateTime = DateTime("2024-03-15T10:00:00Z");
        var date = Date("2024-03-15");
        var time = Time("T10:00:00");

        Assert.IsTrue(EqualityComparer<CqlDateTime>.Default.Equals(dateTime, DateTime("2024-03-15T10:00:00+00:00")));
        Assert.IsTrue(EqualityComparer<CqlDate>.Default.Equals(date, new CqlDate(2024, 3, 15)));
        Assert.IsTrue(EqualityComparer<CqlTime>.Default.Equals(time, Time("10:00:00")));
        Assert.IsFalse(dateTime.Equals((CqlDateTime?)null));
        Assert.IsFalse(date.Equals((CqlDate?)null));
        Assert.IsFalse(time.Equals((CqlTime?)null));
        Assert.IsFalse(dateTime.Equals((object?)null));
        Assert.IsFalse(date.Equals((object?)null));
        Assert.IsFalse(time.Equals((object?)null));
    }

    [TestMethod]
    public void Equals_AnotherTypeWithTheSameText_IsFalse()
    {
        var date = Date("2024-03-15");
        var dateTime = DateTime("2024-03-15");

        Assert.AreEqual(date.ToString(), dateTime.ToString());
        Assert.IsFalse(date.Equals(dateTime));
        Assert.IsFalse(dateTime.Equals(date));
        Assert.IsFalse(date.Equals(date.ToString()));
    }

    [TestMethod]
    [DynamicData(nameof(SameValueWrittenTwoWays))]
    public void CqlEqualAndEquivalent_SameValueWrittenTwoWays_AreTrue(object left, object right)
    {
        var operators = Operators();

        Assert.IsTrue(operators.Equal(left, right));
        Assert.IsTrue(operators.Equal(right, left));
        Assert.IsTrue(operators.Equivalent(left, right));
    }

    [TestMethod]
    [DynamicData(nameof(DifferentValues))]
    public void CqlEqualAndEquivalent_DifferentValues_AreFalse(object left, object right)
    {
        var operators = Operators();

        Assert.IsFalse(operators.Equal(left, right));
        Assert.IsFalse(operators.Equivalent(left, right));
    }

    [TestMethod]
    [DynamicData(nameof(SameValueWrittenTwoWays))]
    public void CqlSetOperators_SameValueWrittenTwoWays_TreatThemAsOneValue(object left, object right)
    {
        var operators = Operators();
        object[] both = [left, right];
        object[] onlyLeft = [left];
        object[] onlyRight = [right];

        Assert.HasCount(1, operators.Distinct(both)!.ToList());
        Assert.HasCount(1, operators.Union(onlyLeft, onlyRight)!.ToList());
        Assert.HasCount(1, operators.Intersect(onlyLeft, onlyRight)!.ToList());
        Assert.IsEmpty(operators.Except(onlyLeft, onlyRight)!.ToList());
    }

    [TestMethod]
    [DynamicData(nameof(DifferentValues))]
    public void CqlSetOperators_DifferentValues_KeepBoth(object left, object right)
    {
        var operators = Operators();
        object[] both = [left, right];
        object[] onlyLeft = [left];
        object[] onlyRight = [right];

        Assert.HasCount(2, operators.Distinct(both)!.ToList());
        Assert.HasCount(2, operators.Union(onlyLeft, onlyRight)!.ToList());
        Assert.IsEmpty(operators.Intersect(onlyLeft, onlyRight)!.ToList());
        Assert.HasCount(1, operators.Except(onlyLeft, onlyRight)!.ToList());
    }

    private static IEnumerable<object[]> EqualDateTimesOfSecondPrecision =>
    [
        [DateTime("2024-03-15T10:00:00Z"), DateTime("2024-03-15T10:00:00Z")],
        [DateTime("2024-03-15T10:00:00Z"), DateTime("2024-03-15T10:00:00+00:00")],
    ];

    [TestMethod]
    [DynamicData(nameof(EqualDateTimesOfSecondPrecision))]
    public void ComparisonToAPrecision_EqualValuesThatLackIt_IsNull(CqlDateTime left, CqlDateTime right)
    {
        var operators = Operators();

        Assert.IsNull(operators.SameAs(left, right, "millisecond"));
        Assert.IsNull(operators.SameOrBefore(left, right, "millisecond"));
        Assert.IsNull(operators.SameOrAfter(left, right, "millisecond"));
        Assert.IsNull(operators.Before(left, right, "millisecond"));
        Assert.IsNull(operators.After(left, right, "millisecond"));
    }

    [TestMethod]
    [DynamicData(nameof(EqualDateTimesOfSecondPrecision))]
    public void ComparisonToAPrecision_EqualValuesThatHaveIt_IsKnown(CqlDateTime left, CqlDateTime right)
    {
        var operators = Operators();

        Assert.IsTrue(operators.SameAs(left, right, "second"));
        Assert.IsTrue(operators.SameOrBefore(left, right, "second"));
        Assert.IsTrue(operators.SameOrAfter(left, right, "second"));
        Assert.IsFalse(operators.Before(left, right, "second"));
        Assert.IsFalse(operators.After(left, right, "second"));
    }

    [TestMethod]
    [DynamicData(nameof(EqualDateTimesOfSecondPrecision))]
    public void ComparisonWithoutAPrecision_EqualValues_IsKnown(CqlDateTime left, CqlDateTime right)
    {
        var operators = Operators();

        Assert.IsTrue(operators.SameAs(left, right, null));
        Assert.IsFalse(operators.Before(left, right, null));
        Assert.IsFalse(operators.After(left, right, null));
    }

    // Seconds and milliseconds are one precision in a comparison (CQL 1.5.3 Errata 2, Author's Guide, "Comparing
    // Dates and Times"): a value that ends at the second is compared as having 0 milliseconds.

    [TestMethod]
    public void DateTimeWithoutMilliseconds_ComparedWithoutAPrecision_CountsAsZeroMilliseconds()
    {
        var operators = Operators();
        var second = DateTime("2024-03-15T10:00:00Z");
        var zero = DateTime("2024-03-15T10:00:00.000Z");
        var later = DateTime("2024-03-15T10:00:00.001Z");

        Assert.AreEqual(0, second.CompareToValue(zero, null));
        Assert.AreEqual(0, zero.CompareToValue(second, null));
        Assert.AreEqual(-1, second.CompareToValue(later, null));
        Assert.AreEqual(1, later.CompareToValue(second, null));

        Assert.AreEqual(true, operators.Equal(second, zero));
        Assert.AreEqual(true, operators.Equivalent(second, zero));
        Assert.AreEqual(false, operators.Equal(second, later));
        Assert.AreEqual(true, operators.Less(second, later));
        Assert.AreEqual(false, operators.Greater(second, later));
        Assert.AreEqual(true, operators.LessOrEqual(second, zero));
        Assert.AreEqual(true, operators.GreaterOrEqual(second, zero));
        Assert.AreEqual(true, operators.SameAs(second, zero, null));
        Assert.AreEqual(true, operators.Before(second, later, null));
        Assert.AreEqual(false, operators.After(second, later, null));
    }

    [TestMethod]
    public void TimeWithoutMilliseconds_ComparedWithoutAPrecision_CountsAsZeroMilliseconds()
    {
        var operators = Operators();
        var second = Time("T12:00:00");
        var zero = Time("T12:00:00.000");
        var later = Time("T12:00:00.001");

        Assert.AreEqual(0, second.CompareToValue(zero));
        Assert.AreEqual(0, zero.CompareToValue(second));
        Assert.AreEqual(-1, second.CompareToValue(later));
        Assert.AreEqual(1, later.CompareToValue(second));

        Assert.AreEqual(true, operators.Equal(second, zero));
        Assert.AreEqual(true, operators.Equivalent(second, zero));
        Assert.AreEqual(false, operators.Equal(second, later));
        Assert.AreEqual(true, operators.Less(second, later));
        Assert.AreEqual(false, operators.Greater(second, later));
    }

    [TestMethod]
    public void ValuesWithoutMilliseconds_ComparedToMillisecondPrecision_StayUnknown()
    {
        Assert.IsNull(DateTime("2024-03-15T10:00:00Z").CompareToValue(DateTime("2024-03-15T10:00:00.000Z"), "millisecond"));
        Assert.IsNull(Time("T12:00:00").CompareToValue(Time("T12:00:00.000"), "millisecond"));
    }

    [TestMethod]
    public void ValuesWithoutSeconds_ComparedWithMilliseconds_StayUnknown()
    {
        Assert.IsNull(DateTime("2024-03-15T10:00Z").CompareToValue(DateTime("2024-03-15T10:00:00.000Z"), null));
        Assert.IsNull(Time("T12:00").CompareToValue(Time("T12:00:00.000")));
    }

    [TestMethod]
    public void TimeWithoutMilliseconds_ProperlyIncludedIn_IsDecidedAsZeroMilliseconds()
    {
        var operators = Operators();
        var interval = new CqlInterval<CqlTime>(Time("T12:00:00.001"), Time("T21:59:59.999"), true, true);
        var fromZero = new CqlInterval<CqlTime>(Time("T12:00:00.000"), Time("T21:59:59.999"), true, true);

        Assert.AreEqual(false, operators.ElementProperlyIncludedInInterval(Time("T12:00:00"), interval, null));
        Assert.AreEqual(false, operators.IntervalProperlyIncludesElement(interval, Time("T12:00:00"), null));
        Assert.AreEqual(true, operators.ElementProperlyIncludedInInterval(Time("T12:00:00"), fromZero, null));
        Assert.IsNull(operators.ElementProperlyIncludedInInterval(Time("T12:00"), fromZero, null));
    }

    [TestMethod]
    public void DateTimeWithoutMilliseconds_ProperlyIncludedIn_IsDecidedAsZeroMilliseconds()
    {
        var operators = Operators();
        var interval = new CqlInterval<CqlDateTime>(DateTime("2024-03-15T10:00:00.001Z"), DateTime("2024-03-15T11:00:00.000Z"), true, true);

        Assert.AreEqual(false, operators.ElementProperlyIncludedInInterval(DateTime("2024-03-15T10:00:00Z"), interval, null));
        Assert.AreEqual(true, operators.ElementProperlyIncludedInInterval(DateTime("2024-03-15T10:00:01Z"), interval, null));
        Assert.AreEqual(true, operators.ElementProperlyIncludedInInterval(DateTime("2024-03-15T10:30Z"), interval, null));
        Assert.IsNull(operators.ElementProperlyIncludedInInterval(DateTime("2024-03-15T10:00Z"), interval, null));
    }

    private static IEnumerable<object[]> EqualValuesWithAndWithoutMilliseconds =>
    [
        [DateTime("2017-09-01T00:00:00"), DateTime("2017-09-01T00:00:00.000")],
        [Time("T12:00:00"), Time("T12:00:00.000")],
    ];

    [TestMethod]
    [DynamicData(nameof(EqualValuesWithAndWithoutMilliseconds))]
    public void ValuesWithAndWithoutMilliseconds_ThatCompareEqual_HaveTheSameHashCode(object left, object right)
    {
        var comparers = new CqlComparers();

        Assert.AreEqual(true, comparers.Equals(left, right, null));
        Assert.AreEqual(comparers.GetHashCode(left), comparers.GetHashCode(right));
    }

    [TestMethod]
    [DynamicData(nameof(EqualValuesWithAndWithoutMilliseconds))]
    public void CqlSetOperators_ValuesWithAndWithoutMilliseconds_AreOneElement(object left, object right)
    {
        var operators = Operators();
        object[] both = [left, right];
        object[] onlyLeft = [left];
        object[] onlyRight = [right];

        Assert.HasCount(1, operators.Distinct(both)!.ToList());
        Assert.HasCount(1, operators.Union(onlyLeft, onlyRight)!.ToList());
        Assert.HasCount(1, operators.Intersect(onlyLeft, onlyRight)!.ToList());
        Assert.IsEmpty(operators.Except(onlyLeft, onlyRight)!.ToList());
    }
}
