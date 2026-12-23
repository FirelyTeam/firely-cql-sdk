/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;
using Hl7.Cql.Fhir;
using Hl7.Cql.Fhir.Extensions;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// <see cref="CqlComparers"/> compares two values of exactly <see cref="int"/>, <see cref="string"/>,
/// <see cref="CqlDate"/>, <see cref="CqlDateTime"/> or <see cref="CqlCode"/> by a direct call to the
/// comparer registered for that type, while that comparer is one of the SDK's own. These tests hold the
/// results of those calls against the results of the search for a comparer by type.
/// </summary>
/// <remarks>
/// The reference comparers of these tests have a derived comparer registered for each of the five types.
/// A derived comparer behaves as its base class, and it is found by the search by type only.
/// </remarks>
[TestClass]
public class CqlComparersDirectComparersTests
{
    private sealed class SearchedIntComparer : DefaultCqlComparer<int>;
    private sealed class SearchedStringComparer() : StringCqlComparer(StringComparer.Ordinal);
    private sealed class SearchedDateComparer : CqlComparers.InterfaceCqlComparer<CqlDate>;
    private sealed class SearchedDateTimeComparer : CqlComparers.InterfaceCqlComparer<CqlDateTime>;
    private sealed class SearchedCodeEqualComparer() : CqlCodeCqlComparer(StringComparer.OrdinalIgnoreCase);
    private sealed class SearchedCodeEquivalentComparer() : CqlCodeCqlEquivalentComparer(StringComparer.OrdinalIgnoreCase);

    private sealed class DerivedDate(int year, int? month, int? day) : CqlDate(year, month, day);
    private sealed class DerivedDateTime(int year, int? month, int? day) : CqlDateTime(year, month, day, null, null, null, null, null, null);
    private sealed record DerivedCode(string? code, string? system) : CqlCode(code, system);

    /// <summary>
    /// A comparer whose results the SDK's own comparers never give for the values of these tests.
    /// </summary>
    private sealed class MarkerComparer<T> : ICqlComparer<T>
    {
        public const int Order = 42;

        public bool? Equals(T? x, T? y, string? precision) => null;
        public int? Compare(T? x, T? y, string? precision) => Order;
        public bool Equivalent(T? x, T? y, string? precision) => true;
        public int GetHashCode(T? value) => 0;
    }

    private static readonly Type[] DirectlyComparedTypes = [typeof(int), typeof(string), typeof(CqlDate), typeof(CqlDateTime), typeof(CqlCode)];

    private static readonly string?[] Precisions = [null, "year", "month", "day", "hour", "minute", "second", "millisecond"];

    private static readonly int?[] Integers = [null, int.MinValue, -1, 0, 1, 2, int.MaxValue];

    private static readonly string?[] Strings =
    [
        null, "", " ", "a", "A", "b", "a b", "a  b", "a\tb", "a\nb", "a\rb", " a", "a ", "\u00E9", "e\u0301", "\u00C9", "abc", "ABC",
        "http://hl7.org/fhir/sid/us-npi", "Patient/1", "patient/1",
    ];

    private static readonly CqlDate?[] Dates =
    [
        null, new CqlDate(2026, null, null), new CqlDate(2026, 1, null), new CqlDate(2026, 1, 1), new CqlDate(2026, 1, 1),
        new CqlDate(2026, 1, 2), new CqlDate(2026, 2, null), new CqlDate(2025, 12, 31), new CqlDate(2027, null, null),
        CqlDate.MinValue, CqlDate.MaxValue,
    ];

    private static readonly CqlDateTime?[] DateTimes =
    [
        null,
        new CqlDateTime(2026, null, null, null, null, null, null, null, null),
        new CqlDateTime(2026, 1, null, null, null, null, null, null, null),
        new CqlDateTime(2026, 1, 1, null, null, null, null, null, null),
        new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, null, null),
        new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, 0, 0),
        new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, 0, 0),
        new CqlDateTime(2026, 1, 1, 1, 0, 0, 0, 1, 0),
        new CqlDateTime(2025, 12, 31, 23, 0, 0, 0, -1, 0),
        new CqlDateTime(2026, 1, 1, 12, 30, null, null, null, null),
        new CqlDateTime(2026, 1, 1, 12, 30, 15, 500, -5, 0),
        new CqlDateTime(2026, 1, 1, 12, 30, 15, 500, 5, 30),
        new CqlDateTime(2025, 12, 31, 23, 59, 59, 999, 0, 0),
        CqlDateTime.MinValue, CqlDateTime.MaxValue,
    ];

    private static readonly CqlCode?[] Codes =
    [
        null, new CqlCode(), new CqlCode("a", null), new CqlCode("A", null), new CqlCode("a", "s"), new CqlCode("a", "s"),
        new CqlCode("a", "S"), new CqlCode("a", "t"), new CqlCode("b", "s"), new CqlCode(null, "s"), new CqlCode("a", "s", "1", null),
        new CqlCode("a", "s", "2", "display"), new CqlCode("a", "s", null, "display"), new CqlCode("a", "s", null, "DISPLAY"),
    ];

    /// <summary>
    /// Values of types derived from the directly compared types, and values of other types.
    /// </summary>
    private static readonly object?[] OtherValues =
    [
        new DerivedDate(2026, 1, 1), new DerivedDate(2026, 1, null), new DerivedDateTime(2026, 1, 1), new DerivedCode("a", "s"),
        new DerivedCode("b", null), 1L, 1m, true, new CqlTime(12, 30, null, null, null, null),
    ];

    /// <summary>
    /// Creates operators with the comparers that <see cref="FhirCqlContext"/> registers.
    /// </summary>
    /// <param name="codeEquivalence">
    /// Whether the comparer of <see cref="CqlCode"/> is the one of
    /// <see cref="FhirCqlContextOptions.CodeInOperatorSemantics.Equivalent"/>.
    /// </param>
    /// <param name="searched">
    /// Whether a derived comparer is registered for each directly compared type.
    /// </param>
    private static CqlOperators CreateOperators(bool codeEquivalence, bool searched)
    {
        var comparers = new CqlComparers();
        var operators = CqlOperators.Create(FhirTypeResolver.Default, FhirTypeConverter.Default, comparer: comparers);
        comparers.AddIntervalComparisons(operators).AddFhirComparers();
        if (codeEquivalence)
            comparers.Register(typeof(CqlCode), new CqlCodeCqlEquivalentComparer(StringComparer.OrdinalIgnoreCase));

        if (searched)
        {
            comparers.Register(typeof(int), new SearchedIntComparer());
            comparers.Register(typeof(string), new SearchedStringComparer());
            comparers.Register(typeof(CqlDate), new SearchedDateComparer());
            comparers.Register(typeof(CqlDateTime), new SearchedDateTimeComparer());
            if (codeEquivalence)
                comparers.Register(typeof(CqlCode), new SearchedCodeEquivalentComparer());
            else
                comparers.Register(typeof(CqlCode), new SearchedCodeEqualComparer());
        }

        return operators;
    }

    private static CqlComparers ComparersOf(CqlOperators operators) => (CqlComparers)operators.Comparer;

    private static IEnumerable<object[]> CodeSemantics => [[false], [true]];

    private static IEnumerable<object[]> DirectlyComparedTypeRows => DirectlyComparedTypes.Select(type => new object[] { type });

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void ComparesDirectly_ComparersOfTheSdk_IsTrueForEachDirectlyComparedType(bool codeEquivalence)
    {
        var comparers = ComparersOf(CreateOperators(codeEquivalence, searched: false));

        foreach (var type in DirectlyComparedTypes)
            Assert.IsTrue(comparers.ComparesDirectly(type), type.Name);
    }

    [TestMethod]
    public void ComparesDirectly_OtherTypes_IsFalse()
    {
        var comparers = ComparersOf(CreateOperators(codeEquivalence: false, searched: false));

        foreach (var type in new[] { typeof(int?), typeof(long), typeof(decimal), typeof(object), typeof(CqlTime), typeof(DerivedDate), typeof(DerivedCode) })
            Assert.IsFalse(comparers.ComparesDirectly(type), type.Name);
    }

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void ComparesDirectly_DerivedComparerRegistered_IsFalseForEachDirectlyComparedType(bool codeEquivalence)
    {
        var comparers = ComparersOf(CreateOperators(codeEquivalence, searched: true));

        foreach (var type in DirectlyComparedTypes)
            Assert.IsFalse(comparers.ComparesDirectly(type), type.Name);
    }

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void CompareEqualsEquivalent_Integers_GiveTheResultOfTheSearchByType(bool codeEquivalence) =>
        AssertComparersAgree(codeEquivalence, Integers.Cast<object?>().ToArray());

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void CompareEqualsEquivalent_Strings_GiveTheResultOfTheSearchByType(bool codeEquivalence) =>
        AssertComparersAgree(codeEquivalence, Strings);

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void CompareEqualsEquivalent_Dates_GiveTheResultOfTheSearchByType(bool codeEquivalence) =>
        AssertComparersAgree(codeEquivalence, Dates);

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void CompareEqualsEquivalent_DateTimes_GiveTheResultOfTheSearchByType(bool codeEquivalence) =>
        AssertComparersAgree(codeEquivalence, DateTimes);

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void CompareEqualsEquivalent_Codes_GiveTheResultOfTheSearchByType(bool codeEquivalence) =>
        AssertComparersAgree(codeEquivalence, Codes);

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void CompareEqualsEquivalent_ValuesOfDifferentAndDerivedTypes_GiveTheResultOfTheSearchByType(bool codeEquivalence) =>
        AssertComparersAgree(codeEquivalence, [.. Integers.Cast<object?>(), .. Strings, .. Dates, .. DateTimes, .. Codes, .. OtherValues], [null, "day"]);

    [TestMethod]
    [DynamicData(nameof(CodeSemantics))]
    public void ComparisonOperators_ValuesOfDifferentAndDerivedTypes_GiveTheResultOfTheSearchByType(bool codeEquivalence)
    {
        var direct = CreateOperators(codeEquivalence, searched: false);
        var searched = CreateOperators(codeEquivalence, searched: true);
        object?[] values = [.. Integers.Cast<object?>(), .. Strings, .. Dates, .. DateTimes, .. Codes, .. OtherValues];

        foreach (var left in values)
            foreach (var right in values)
            {
                CollectionAssert.AreEqual(evaluate(searched), evaluate(direct), Describe(left, right, null));

                object?[] evaluate(CqlOperators operators) =>
                [
                    Try(() => operators.Equal(left, right)),
                    Try(() => operators.Equivalent(left, right)),
                    Try(() => operators.Greater(left, right)),
                    Try(() => operators.GreaterOrEqual(left, right)),
                    Try(() => operators.Less(left, right)),
                    Try(() => operators.LessOrEqual(left, right)),
                ];
            }
    }

    [TestMethod]
    public void IntervalOperators_DatesWithPrecision_GiveTheResultOfTheSearchByType()
    {
        var direct = CreateOperators(codeEquivalence: false, searched: false);
        var searched = CreateOperators(codeEquivalence: false, searched: true);

        foreach (var precision in new[] { null, "year", "month", "day" })
            foreach (var low in Dates)
                foreach (var high in Dates)
                {
                    var interval = new CqlInterval<CqlDate>(low, high, true, false);
                    foreach (var point in Dates)
                    {
                        Assert.AreEqual(
                            Try(() => searched.In(point, interval, precision)),
                            Try(() => direct.In(point, interval, precision)),
                            $"{point} in [{low}, {high}) at {precision}");
                        Assert.AreEqual(
                            Try(() => searched.SameOrBefore(point, low, precision)),
                            Try(() => direct.SameOrBefore(point, low, precision)),
                            $"{point} same or before {low} at {precision}");
                    }
                }
    }

    [TestMethod]
    [DynamicData(nameof(DirectlyComparedTypeRows))]
    public void Register_ComparerOfTheCaller_IsUsedForValuesOfItsType(Type type)
    {
        var comparers = ComparersOf(CreateOperators(codeEquivalence: false, searched: false));
        var (smaller, greater) = ValuesOf(type);
        Assert.IsTrue(comparers.Compare(smaller, greater, null) < 0);
        Assert.IsFalse(comparers.Equivalent(smaller, greater, null));

        RegisterMarkerComparer(comparers, type);

        Assert.IsFalse(comparers.ComparesDirectly(type));
        Assert.AreEqual(MarkerComparer<object>.Order, comparers.Compare(smaller, greater, null));
        Assert.AreEqual(false, comparers.Equals(smaller, greater, null));
        Assert.IsTrue(comparers.Equivalent(smaller, greater, null));
        foreach (var other in DirectlyComparedTypes.Where(other => other != type))
            Assert.IsTrue(comparers.ComparesDirectly(other), other.Name);
    }

    [TestMethod]
    [DynamicData(nameof(DirectlyComparedTypeRows))]
    public void Register_ComparerOfTheSdkAfterComparerOfTheCaller_IsUsedForValuesOfItsType(Type type)
    {
        var comparers = ComparersOf(CreateOperators(codeEquivalence: false, searched: false));
        var (smaller, greater) = ValuesOf(type);
        RegisterMarkerComparer(comparers, type);

        RegisterSdkComparer(comparers, type);

        Assert.IsTrue(comparers.ComparesDirectly(type));
        Assert.IsTrue(comparers.Compare(smaller, greater, null) < 0);
        Assert.AreEqual(false, comparers.Equals(smaller, greater, null));
        Assert.IsFalse(comparers.Equivalent(smaller, greater, null));
    }

    [TestMethod]
    public void Register_ComparerForNullableInt_LeavesTheComparerOfIntInUse()
    {
        var comparers = ComparersOf(CreateOperators(codeEquivalence: false, searched: false));

        comparers.Register(typeof(int?), new MarkerComparer<int?>());

        // A boxed int? is a boxed int, so the comparer registered for int compares it.
        int? smaller = 1;
        int? greater = 2;
        Assert.IsTrue(comparers.ComparesDirectly(typeof(int)));
        Assert.AreEqual(-1, comparers.Compare(smaller, greater, null));
        Assert.IsFalse(comparers.Equivalent(smaller, greater, null));
    }

    [TestMethod]
    public void Register_FromSeveralThreadsWhileComparing_LeavesTheComparerRegisteredLastInUse()
    {
        const int rounds = 200;
        const int writers = 4;
        var comparers = ComparersOf(CreateOperators(codeEquivalence: false, searched: false));
        object smaller = 1;
        object greater = 2;

        for (var round = 0; round < rounds; round++)
        {
            using var barrier = new Barrier(writers + 1);
            var tasks = Enumerable.Range(0, writers)
                .Select(writer => Task.Run(() =>
                {
                    barrier.SignalAndWait();
                    if (writer % 2 == 0)
                        comparers.Register(typeof(int), new MarkerComparer<int>());
                    else
                        comparers.Register(typeof(int), new DefaultCqlComparer<int>());
                }))
                .Append(Task.Run(() =>
                {
                    barrier.SignalAndWait();
                    for (var i = 0; i < 100; i++)
                        Assert.IsTrue(comparers.Compare(smaller, greater, null) is -1 or MarkerComparer<int>.Order);
                }))
                .ToArray();
            Task.WaitAll(tasks);

            // Either comparer may have been registered last. The comparison has to come from that one.
            var expected = comparers.ComparesDirectly(typeof(int)) ? -1 : MarkerComparer<int>.Order;
            Assert.AreEqual(expected, comparers.Compare(smaller, greater, null), $"round {round}");
        }
    }

    private static (object Smaller, object Greater) ValuesOf(Type type) =>
        type == typeof(int) ? (1, 2)
        : type == typeof(string) ? ("a", "b")
        : type == typeof(CqlDate) ? (new CqlDate(2026, 1, 1), new CqlDate(2026, 1, 2))
        : type == typeof(CqlDateTime) ? (new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, 0, 0), new CqlDateTime(2026, 1, 2, 0, 0, 0, 0, 0, 0))
        : type == typeof(CqlCode) ? (new CqlCode("a", "s"), new CqlCode("b", "s"))
        : throw new ArgumentOutOfRangeException(nameof(type), type, null);

    private static void RegisterMarkerComparer(CqlComparers comparers, Type type)
    {
        if (type == typeof(int))
            comparers.Register(type, new MarkerComparer<int>());
        else if (type == typeof(string))
            comparers.Register(type, new MarkerComparer<string>());
        else if (type == typeof(CqlDate))
            comparers.Register(type, new MarkerComparer<CqlDate>());
        else if (type == typeof(CqlDateTime))
            comparers.Register(type, new MarkerComparer<CqlDateTime>());
        else if (type == typeof(CqlCode))
            comparers.Register(type, new MarkerComparer<CqlCode>());
        else
            throw new ArgumentOutOfRangeException(nameof(type), type, null);
    }

    private static void RegisterSdkComparer(CqlComparers comparers, Type type)
    {
        if (type == typeof(int))
            comparers.Register(type, new DefaultCqlComparer<int>());
        else if (type == typeof(string))
            comparers.Register(type, new StringCqlComparer(StringComparer.Ordinal));
        else if (type == typeof(CqlDate))
            comparers.Register(type, new CqlComparers.InterfaceCqlComparer<CqlDate>());
        else if (type == typeof(CqlDateTime))
            comparers.Register(type, new CqlComparers.InterfaceCqlComparer<CqlDateTime>());
        else if (type == typeof(CqlCode))
            comparers.Register(type, CqlCodeCqlComparer.OrdinalIgnoreCase);
        else
            throw new ArgumentOutOfRangeException(nameof(type), type, null);
    }

    private static void AssertComparersAgree(bool codeEquivalence, object?[] values, string?[]? precisions = null)
    {
        var direct = ComparersOf(CreateOperators(codeEquivalence, searched: false));
        var searched = ComparersOf(CreateOperators(codeEquivalence, searched: true));

        foreach (var precision in precisions ?? Precisions)
            foreach (var left in values)
                foreach (var right in values)
                {
                    var description = Describe(left, right, precision);
                    Assert.AreEqual(
                        Try(() => searched.Compare(left, right, precision)),
                        Try(() => direct.Compare(left, right, precision)),
                        $"Compare, {description}");
                    Assert.AreEqual(
                        Try(() => searched.Equals(left, right, precision)),
                        Try(() => direct.Equals(left, right, precision)),
                        $"Equals, {description}");
                    Assert.AreEqual(
                        Try(() => searched.Equivalent(left, right, precision)),
                        Try(() => direct.Equivalent(left, right, precision)),
                        $"Equivalent, {description}");
                }
    }

    private static string Describe(object? left, object? right, string? precision) =>
        $"left: {DescribeValue(left)}, right: {DescribeValue(right)}, precision: {precision ?? "null"}";

    private static string DescribeValue(object? value) =>
        value is null ? "null" : $"{value.GetType().Name} '{value}'";

    // An exception counts as a result: both comparers have to fail for the same pairs.
    private static object? Try<TResult>(Func<TResult> evaluate)
    {
        try
        {
            return evaluate();
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }
}
