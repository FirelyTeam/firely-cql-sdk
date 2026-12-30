/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Comparers;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

[TestClass]
public class CqlComparersTests
{
    private class BaseThing
    {
        public int Value;
    }

    private sealed class DerivedThing : BaseThing;

    private sealed class BaseThingComparer : CqlComparer<BaseThing>
    {
        // CqlComparers (the top-level dispatcher under test) decides equality from Compare on the
        // resolved comparer, never its EqualsValues -- override CompareValues here to match.
        protected override int? CompareValues(BaseThing x, BaseThing y, string? precision) =>
            x.Value.CompareTo(y.Value);

        protected override int GetHashCodeValue(BaseThing value) =>
            value.Value;
    }

    /// <summary>
    /// Only <see cref="BaseThing"/> is registered; <see cref="DerivedThing"/> must be resolved by
    /// walking up the type hierarchy. Regression test for the fix that made
    /// <c>CqlComparers.GetHashCodeValue</c> use the same BaseType-walk resolution as
    /// Compare/Equals/Equivalent -- previously it only did a direct dictionary lookup and threw
    /// for any type only reachable via an ancestor registration, even though Equals/Compare
    /// already succeeded for that same type via the walk.
    /// </summary>
    [TestMethod]
    public void UnregisteredDerivedType_ResolvesViaBaseTypeWalk_ForBothEqualsAndGetHashCode()
    {
        var comparers = new CqlComparers();
        comparers.Register(typeof(BaseThing), new BaseThingComparer());

        var a = new DerivedThing { Value = 42 };
        var b = new DerivedThing { Value = 42 };
        var c = new DerivedThing { Value = 7 };

        Assert.AreEqual(true, comparers.Equals(a, b, null));
        Assert.AreEqual(false, comparers.Equals(a, c, null));

        // Before the fix, this line threw ArgumentException ("Cannot generate a hash code for
        // DerivedThing") even though the Equals calls above succeeded for the identical type.
        Assert.AreEqual(comparers.GetHashCode(a), comparers.GetHashCode(b));
        Assert.AreNotEqual(comparers.GetHashCode(a), comparers.GetHashCode(c));
    }

    /// <summary>
    /// Regression test for a distinct failure mode from the BaseType-walk one above: a type
    /// resolved via <c>ComparerFactories</c> (e.g. the built-in <c>KeyValuePair&lt;,&gt;</c>
    /// registration), not via a directly-registered type or an ancestor. Before the fix, the
    /// fallback only ever tried <c>xType.BaseType</c>, which for a struct like KeyValuePair walks
    /// to <c>ValueType</c>/<c>object</c> and never retries the generic-factory branch that
    /// Compare/Equals already use via SelectComparer -- so this threw on the very first call.
    /// </summary>
    [TestMethod]
    public void KeyValuePair_GetHashCode_ResolvesViaGenericFactory_NotJustBaseTypeWalk()
    {
        var comparers = new CqlComparers(); // KeyValuePair<,> factory and int/string comparers are registered by the constructor

        var a = new KeyValuePair<int, string>(1, "a");
        var b = new KeyValuePair<int, string>(1, "a");
        var c = new KeyValuePair<int, string>(2, "a");

        Assert.AreEqual(comparers.GetHashCode(a), comparers.GetHashCode(b));
        Assert.AreNotEqual(comparers.GetHashCode(a), comparers.GetHashCode(c));
    }

    /// <summary>
    /// Regression test for a PR review finding: a value-type-element sequence like
    /// <c>List&lt;int&gt;</c> doesn't satisfy <c>IEnumerable&lt;object&gt;</c> (no reference-type
    /// covariance for <c>int</c>), so the <c>GetHashCodeValue</c> fallback's IEnumerable fast path
    /// (originally checking <c>IEnumerable&lt;object&gt;</c>) would miss it, falling through to
    /// <c>SelectComparer</c>, which resolves it to <c>ListEqualComparer</c> (registered for plain
    /// <c>IEnumerable</c>) -- a comparer with structural Compare/Equals but no
    /// <c>GetHashCodeValue</c> override, silently inheriting the reference-identity hash. Two
    /// distinct-but-structurally-equal lists would then compare equal but hash differently.
    /// </summary>
    [TestMethod]
    public void ValueTypeElementList_GetHashCode_IsStructurallyConsistentWithEquals()
    {
        var comparers = new CqlComparers();

        var a = new List<int> { 1, 2, 3 };
        var b = new List<int> { 1, 2, 3 };
        var c = new List<int> { 1, 2, 4 };

        Assert.AreNotSame(a, b);
        Assert.AreEqual(true, comparers.Equals(a, b, null));
        Assert.AreEqual(false, comparers.Equals(a, c, null));

        Assert.AreEqual(comparers.GetHashCode(a), comparers.GetHashCode(b));
        Assert.AreNotEqual(comparers.GetHashCode(a), comparers.GetHashCode(c));
    }

    /// <summary>
    /// A HashSet using CqlComparers as its comparer is exactly how CqlOperators.Distinct/Union/
    /// Except behave -- this proves an unregistered-but-inheriting type can be deduplicated via
    /// hashing end-to-end, not just via the two APIs in isolation.
    /// </summary>
    [TestMethod]
    public void UnregisteredDerivedType_CanBeDeduplicated_ViaHashSetUsingCqlComparers()
    {
        var comparers = new CqlComparers();
        comparers.Register(typeof(BaseThing), new BaseThingComparer());

        var items = new object[]
        {
            new DerivedThing { Value = 1 },
            new DerivedThing { Value = 2 },
            new DerivedThing { Value = 1 },
        };

        var distinct = new HashSet<object>(items, new EqualityComparerAdapter(comparers));

        Assert.AreEqual(2, distinct.Count);
    }

    private sealed class EqualityComparerAdapter(CqlComparers comparers) : IEqualityComparer<object>
    {
        public new bool Equals(object? x, object? y) =>
            comparers.Equals(x, y, null) ?? false;

        public int GetHashCode(object obj) =>
            comparers.GetHashCode(obj);
    }

    // The codes of a Concept are a list, so concept equality compares them as `=` compares lists
    // (spec §9.B, List Operators, Equal): "the same elements by value, in the same order".
    // ConceptEqualityTests covers the display and the components each concept specifies.

    private static CqlConcept Concept(params string[] codes) =>
        new(codes.Select(c => new CqlCode(c, "sys")).ToArray(), display: null);

    /// <summary>
    /// Same codes in a different order: the lists of codes differ, so the concepts are not equal,
    /// while they are equivalent, since they share a code.
    /// </summary>
    [TestMethod]
    public void CqlConcept_SameCodesDifferentOrder_IsNotEqualButEquivalent()
    {
        var comparers = new CqlComparers();

        var x = Concept("b", "a", "c");
        var y = Concept("c", "b", "a");

        Assert.AreNotEqual(0, comparers.Compare(x, y, null));
        Assert.AreEqual(false, comparers.Equals(x, y, null));
        Assert.AreEqual(false, comparers.Equals(y, x, null));
        Assert.IsTrue(comparers.Equivalent(x, y, null));
        Assert.IsTrue(comparers.Equivalent(y, x, null));
    }

    /// <summary>
    /// Two distinct CqlConcept instances with the same codes in the same order compare equal and
    /// hash alike, so a hash-based Distinct/Union/Except treats them as one.
    /// </summary>
    [TestMethod]
    public void CqlConcept_StructurallyEqualDistinctInstances_CompareAndHashConsistently()
    {
        var comparers = new CqlComparers();

        var x = Concept("a", "b");
        var y = Concept("a", "b");

        Assert.AreNotSame(x, y);
        Assert.AreEqual(0, comparers.Compare(x, y, null));
        Assert.AreEqual(true, comparers.Equals(x, y, null));
        Assert.AreEqual(comparers.GetHashCode(x), comparers.GetHashCode(y));
    }

    /// <summary>
    /// Concepts with different numbers of codes report a non-zero, sign-correct comparison: the
    /// difference in the number of codes.
    /// </summary>
    [TestMethod]
    public void CqlConcept_DifferentLengths_ComparesByLengthDifference()
    {
        var comparers = new CqlComparers();

        var shorter = Concept("a");
        var longer = Concept("a", "b", "c");

        Assert.AreEqual(-2, comparers.Compare(shorter, longer, null));
        Assert.AreEqual(2, comparers.Compare(longer, shorter, null));
        Assert.AreEqual(false, comparers.Equals(shorter, longer, null));
    }

    /// <summary>
    /// Same length, but no codes in common: the codes are compared pair by pair, in order (not by
    /// equivalence or overlap), and the first non-zero code comparison makes them unequal.
    /// </summary>
    [TestMethod]
    public void CqlConcept_SameLengthNoMatchingCodes_ComparesUnequal()
    {
        var comparers = new CqlComparers();

        var x = Concept("a", "b");
        var y = Concept("x", "y");

        Assert.AreNotEqual(0, comparers.Compare(x, y, null));
        Assert.AreEqual(false, comparers.Equals(x, y, null));
    }

    // Regression tests for #1415: CqlQuantityCqlComparer.EquivalentValues used to return false as
    // soon as the two units weren't textually equivalent, even though CompareValues (and therefore
    // = and the comparison operators) already canonicalized via UCUM. Spec §9.B requires quantity
    // equivalence to consider unit conversion. The matching hash code fix is #1418, tested below.

    /// <summary>
    /// Different but convertible units with the same magnitude are equivalent -- the spec's own
    /// example (`100 'cm' ~ 1 'm'`), here in the form the XmlTest suite exercises it.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_ConvertibleUnitsSameMagnitude_IsEquivalent()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(1m, "cm");
        var y = new CqlQuantity(0.01m, "m");

        Assert.IsTrue(comparers.Equivalent(x, y, null));

        // The Compare-based paths already handled this; assert they still agree.
        Assert.AreEqual(true, comparers.Equals(x, y, null));
        Assert.AreEqual(0, comparers.Compare(x, y, null));
    }

    /// <summary>
    /// Convertible units, but the magnitudes differ once canonicalized -- the fallback must compare
    /// the canonicalized values, not just report equivalence because the units are commensurable.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_ConvertibleUnitsDifferentMagnitude_IsNotEquivalent()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(2m, "cm");
        var y = new CqlQuantity(0.01m, "m");

        Assert.IsFalse(comparers.Equivalent(x, y, null));
    }

    /// <summary>
    /// Incommensurable units canonicalize to different base metrics. Equivalence must report false
    /// (contrast <c>CompareValues</c>, which answers null for the same operands -- see the #1417
    /// tests at the bottom of this file).
    /// </summary>
    [TestMethod]
    public void CqlQuantity_IncommensurableUnits_IsNotEquivalent_AndDoesNotThrow()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(1m, "cm");
        var y = new CqlQuantity(1m, "g");

        Assert.IsFalse(comparers.Equivalent(x, y, null));

        // Numerically equal canonicalized values across different base metrics must not be
        // mistaken for equivalence: 1 'cm' canonicalizes to 0.01 'm', 0.01 'g' to 0.01 'g'.
        Assert.IsFalse(comparers.Equivalent(x, new CqlQuantity(0.01m, "g"), null));
    }

    /// <summary>
    /// A unit that isn't valid UCUM at all cannot be canonicalized; equivalence must still report
    /// false.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_UncanonicalizableUnit_IsNotEquivalent_AndDoesNotThrow()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(1m, "widgets");
        var y = new CqlQuantity(1m, "m");

        Assert.IsFalse(comparers.Equivalent(x, y, null));
    }

    /// <summary>
    /// Spec §9.B lists UCUM definite-time durations as equivalent to their calendar-duration
    /// counterparts (`1 year ~ 1 'a'`). Before the #1415 fix these returned false -- the unit
    /// comparer treats 'year'/'a' as plain strings -- so it is the canonicalizing fallback (via
    /// Ucum.CalendarDurationMapping) that makes them equivalent.
    /// </summary>
    [DataTestMethod]
    [DataRow("year", "a")]
    [DataRow("month", "mo")]
    [DataRow("week", "wk")]
    [DataRow("day", "d")]
    [DataRow("hour", "h")]
    [DataRow("minute", "min")]
    [DataRow("second", "s")]
    [DataRow("millisecond", "ms")]
    public void CqlQuantity_CalendarDurationAndUcumCounterpart_IsEquivalent(string calendarUnit, string ucumUnit)
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(1m, calendarUnit);
        var y = new CqlQuantity(1m, ucumUnit);

        Assert.IsTrue(comparers.Equivalent(x, y, null));
    }

    /// <summary>
    /// Spec §9.B, Equal: "UCUM definite-time duration quantities above days (and weeks) are not
    /// comparable to calendar duration quantities above days (and weeks)", and conversion between
    /// years or months and "definite-time durations (i.e. days or below) results in null". The
    /// same paragraph stands under Less, Greater, LessOrEqual and GreaterOrEqual.
    /// </summary>
    [DataTestMethod]
    [DataRow("year", "a")]
    [DataRow("years", "a")]
    [DataRow("month", "mo")]
    [DataRow("months", "mo")]
    [DataRow("year", "d")]
    [DataRow("month", "wk")]
    [DataRow("year", "a_j")]
    public void CqlQuantity_CalendarYearOrMonthAgainstUcumDuration_IsNotComparable(string calendarUnit, string ucumUnit)
    {
        var comparers = new CqlComparers();

        var calendar = new CqlQuantity(1m, calendarUnit);
        var ucum = new CqlQuantity(1m, ucumUnit);
        var largerUcum = new CqlQuantity(1000m, ucumUnit);

        Assert.IsNull(comparers.Equals(calendar, ucum, null));
        Assert.IsNull(comparers.Equals(ucum, calendar, null));
        Assert.IsNull(comparers.Compare(calendar, largerUcum, null));
        Assert.IsNull(comparers.Compare(largerUcum, calendar, null));
    }

    /// <summary>
    /// Spec §9.B, Equivalent: "1 year ~ 12 months", "1 year ~ 365 days", "1 month ~ 30 days". A
    /// UCUM unit of weeks or below is its calendar counterpart ("1 day = 1 'd'"), so the same
    /// numbers of days hold against it.
    /// </summary>
    [DataTestMethod]
    [DataRow(1, "year", 12, "months")]
    [DataRow(1, "year", 365, "days")]
    [DataRow(1, "month", 30, "days")]
    [DataRow(2, "years", 730, "day")]
    [DataRow(7, "months", 30, "weeks")]
    [DataRow(1, "year", 8760, "hours")]
    [DataRow(1, "year", 365, "d")]
    [DataRow(1, "month", 30, "d")]
    [DataRow(1, "month", 720, "h")]
    public void CqlQuantity_CalendarYearOrMonth_IsEquivalentByCalendarDurations(int value, string unit, int otherValue, string otherUnit)
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(value, unit);
        var y = new CqlQuantity(otherValue, otherUnit);

        Assert.IsTrue(comparers.Equivalent(x, y, null));
        Assert.IsTrue(comparers.Equivalent(y, x, null));
    }

    /// <summary>
    /// The UCUM year is 365.25 days and the UCUM month 30.4375 days; a calendar year or month is
    /// not, and it is not equivalent to a quantity of another dimension either.
    /// </summary>
    [DataTestMethod]
    [DataRow("1", "year", "365.25", "days")]
    [DataRow("1", "month", "30.4375", "days")]
    [DataRow("1", "year", "365.25", "d")]
    [DataRow("1", "year", "360", "days")]
    [DataRow("1", "year", "365", "cm")]
    public void CqlQuantity_CalendarYearOrMonth_IsNotEquivalentByUcumDurations(string value, string unit, string otherValue, string otherUnit)
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), unit);
        var y = new CqlQuantity(decimal.Parse(otherValue, System.Globalization.CultureInfo.InvariantCulture), otherUnit);

        Assert.IsFalse(comparers.Equivalent(x, y, null));
        Assert.IsFalse(comparers.Equivalent(y, x, null));
    }

    /// <summary>
    /// Spec §9.B, Equal: "unit conversion between variable length calendar durations (i.e. years and
    /// months) and definite-time durations (i.e. days or below) results in null". A calendar
    /// duration of weeks or below is definite ("1 day = 1 'd'"), so equality and ordering against
    /// it have no answer; the 365 and 30 days stand under Equivalent only.
    /// </summary>
    [DataTestMethod]
    [DataRow(1, "year", 365, "days")]
    [DataRow(1, "month", 30, "days")]
    [DataRow(1, "year", 366, "day")]
    [DataRow(1, "month", 4, "weeks")]
    [DataRow(2, "years", 1, "hour")]
    public void CqlQuantity_CalendarYearOrMonthAgainstCalendarDaysOrBelow_IsNotComparable(int value, string unit, int otherValue, string otherUnit)
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(value, unit);
        var y = new CqlQuantity(otherValue, otherUnit);

        Assert.IsNull(comparers.Compare(x, y, null));
        Assert.IsNull(comparers.Compare(y, x, null));
        Assert.IsNull(comparers.Equals(x, y, null));
        Assert.IsNull(comparers.Equals(y, x, null));
    }

    /// <summary>
    /// Spec §9.B, Equal: "1 year = 12 months". Years and months compare with each other.
    /// </summary>
    [DataTestMethod]
    [DataRow(1, "year", 12, "months", 0)]
    [DataRow(3, "years", 36, "month", 0)]
    [DataRow(13, "months", 1, "year", 1)]
    [DataRow(1, "year", 2, "years", -1)]
    public void CqlQuantity_CalendarYearsAndMonths_CompareWithTwelveMonthsToTheYear(int value, string unit, int otherValue, string otherUnit, int expected)
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(value, unit);
        var y = new CqlQuantity(otherValue, otherUnit);

        Assert.AreEqual(expected, comparers.Compare(x, y, null));
        Assert.AreEqual(-expected, comparers.Compare(y, x, null));
    }

    /// <summary>
    /// Years and the months they equal hash alike, so the set operators see them as one value.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_CalendarYearAndItsTwelveMonths_AreOneElementOfASet()
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var year = new CqlQuantity(1m, "year");
        var months = new CqlQuantity(12m, "months");

        Assert.AreEqual(comparers.GetHashCode(year), comparers.GetHashCode(months));
        Assert.AreEqual(comparers.GetHashCode(new CqlQuantity(2.5m, "years")), comparers.GetHashCode(new CqlQuantity(30.0m, "month")));
        Assert.AreEqual(1, operators.Distinct<CqlQuantity>([year, months])!.Count());
        Assert.AreEqual(1, operators.Union<CqlQuantity>([year], [months])!.Count());
        Assert.AreEqual(2, operators.Distinct<CqlQuantity>([year, new CqlQuantity(1m, "a")])!.Count());
    }

    /// <summary>
    /// Calendar durations in weeks or below are definite, so they stay equal to their UCUM
    /// counterparts ("1 week = 1 'wk'", "1 day = 1 'd'").
    /// </summary>
    [DataTestMethod]
    [DataRow(1, "week", 1, "wk")]
    [DataRow(1, "week", 7, "d")]
    [DataRow(1, "day", 24, "h")]
    public void CqlQuantity_DefiniteDurations_StayEqual(int value, string unit, int otherValue, string otherUnit)
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(value, unit);
        var y = new CqlQuantity(otherValue, otherUnit);

        Assert.AreEqual(true, comparers.Equals(x, y, null));
        Assert.AreEqual(true, comparers.Equals(y, x, null));
    }

    /// <summary>
    /// A number of years whose days leave the range of Decimal cannot be compared with days.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_CalendarYearsBeyondDecimalRangeInDays_DoesNotThrow()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(decimal.MaxValue, "years");
        var y = new CqlQuantity(1m, "days");

        Assert.IsNull(comparers.Compare(x, y, null));
        Assert.IsFalse(comparers.Equivalent(x, y, null));
    }

    /// <summary>
    /// CQL 1.5.3, Logical Specification, Equal (and the same text for Less, Greater, LessOrEqual and
    /// GreaterOrEqual): "For quantities, this means that the dimensions of each quantity must be the
    /// same, but not necessarily the unit. [...] Attempting to operate on quantities with invalid
    /// units will result in null. When a quantity has no units specified, it is treated as a quantity
    /// with the default unit ('1')." The default unit is dimensionless, so it has no shared dimension
    /// with a length or a pressure.
    /// </summary>
    [DataTestMethod]
    [DataRow("1", "cm")]
    [DataRow("1", "mm[Hg]")]
    [DataRow("mm[Hg]", "1")]
    [DataRow(null, "mm[Hg]")]
    [DataRow("1", "not a unit")]
    public void CqlQuantity_DefaultUnitAndAnotherDimension_AreNotComparable(string? leftUnit, string? rightUnit)
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var same = new CqlQuantity(1m, leftUnit);
        var other = new CqlQuantity(1m, rightUnit);
        var smaller = new CqlQuantity(128m, leftUnit);
        var larger = new CqlQuantity(140m, rightUnit);

        Assert.IsNull(comparers.Compare(same, other, null));
        Assert.IsNull(comparers.Equals(same, other, null));
        Assert.IsFalse(comparers.Equivalent(same, other, null));

        Assert.IsNull(operators.Equal(same, other));
        Assert.IsNull(operators.Less(smaller, larger));
        Assert.IsNull(operators.LessOrEqual(smaller, larger));
        Assert.IsNull(operators.Greater(smaller, larger));
        Assert.IsNull(operators.GreaterOrEqual(smaller, larger));
        Assert.AreEqual(false, operators.Equivalent(same, other));
    }

    /// <summary>
    /// Dimensionless quantities stay comparable with each other, whichever way their unit is
    /// written: the default unit, no unit at all, a percentage or an annotation.
    /// </summary>
    [DataTestMethod]
    [DataRow("1", "1", "1", "1")]
    [DataRow("0.5", "1", "50", "%")]
    [DataRow("50", "%", "0.5", "1")]
    [DataRow("0.5", null, "50", "%")]
    [DataRow("1", null, "1", "1")]
    [DataRow("1", null, "1", null)]
    [DataRow("3", "1", "3", "{score}")]
    [DataRow("3", "1", "3", "/{hpf}")]
    [DataRow("0.000003", "1", "3", "[ppm]")]
    [DataRow("1", "1", "1", "mol/mol")]
    [DataRow("1", "mmol/mmol", "100", "%")]
    [DataRow("1", "mmol/mmol", "1", "1")]
    [DataRow("1", "umol/mol", "1", "[ppm]")]
    [DataRow("60", "/min", "1", "Hz")]
    public void CqlQuantity_DefaultUnitAndDimensionlessUnit_AreCompared(string leftValue, string? leftUnit, string rightValue, string? rightUnit)
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var left = new CqlQuantity(decimal.Parse(leftValue, CultureInfo.InvariantCulture), leftUnit);
        var right = new CqlQuantity(decimal.Parse(rightValue, CultureInfo.InvariantCulture), rightUnit);
        var more = new CqlQuantity(left.value * 4, leftUnit);

        Assert.AreEqual(0, comparers.Compare(left, right, null));
        Assert.AreEqual(true, comparers.Equals(left, right, null));
        Assert.IsTrue(comparers.Equivalent(left, right, null));
        Assert.AreEqual(comparers.GetHashCode(left), comparers.GetHashCode(right));

        Assert.AreEqual(true, operators.Equal(left, right));
        Assert.AreEqual(true, operators.Greater(more, right));
        Assert.AreEqual(false, operators.Less(more, right));
        Assert.AreEqual(false, operators.Equal(more, right));
        Assert.AreEqual(false, operators.Equivalent(more, right));
        Assert.AreEqual(1, operators.Distinct<CqlQuantity>([left, right])!.Count());
    }

    /// <summary>
    /// Quantities in different units are compared by the metric service, so two values that are far
    /// below 0.00000001 in base units are still told apart: 0.25 'mg/d' is 0.0000000029 'g.s-1'.
    /// </summary>
    [DataTestMethod]
    [DataRow("0.25", "mg/d", "125", "ug/d")]
    [DataRow("0.25", "mg/d", "0.125", "mg.d-1")]
    [DataRow("0.0000000028935185185185185185", "g.s-1", "0.125", "mg/d")]
    [DataRow("5", "uL", "0.002", "mL")]
    [DataRow("5", "ng", "0.002", "ug")]
    [DataRow("2000", "pg", "1", "ng")]
    [DataRow("2", "mL/h", "40", "mL/d")]
    [DataRow("90", "mg/kg/d", "2", "mg/kg/h")]
    [DataRow("1001", "g", "1", "kg")]
    [DataRow("-5", "ng", "-1", "ug")]
    public void CqlQuantity_DifferentUnits_AreToldApartBelowTheScaleOfADecimal(string greaterValue, string greaterUnit, string lessValue, string lessUnit)
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var greater = new CqlQuantity(decimal.Parse(greaterValue, CultureInfo.InvariantCulture), greaterUnit);
        var less = new CqlQuantity(decimal.Parse(lessValue, CultureInfo.InvariantCulture), lessUnit);

        Assert.AreEqual(1, comparers.Compare(greater, less, null));
        Assert.AreEqual(-1, comparers.Compare(less, greater, null));
        Assert.AreEqual(false, comparers.Equals(greater, less, null));

        Assert.AreEqual(true, operators.Greater(greater, less));
        Assert.AreEqual(true, operators.GreaterOrEqual(greater, less));
        Assert.AreEqual(false, operators.Less(greater, less));
        Assert.AreEqual(false, operators.LessOrEqual(greater, less));
        Assert.AreEqual(false, operators.Equal(greater, less));
        Assert.AreEqual(true, operators.Less(less, greater));
        Assert.AreEqual(2, operators.Distinct<CqlQuantity>([greater, less])!.Count());
    }

    /// <summary>
    /// Quantities that are the same amount in different units stay equal where the conversion between
    /// the units has a factor without a finite decimal form, such as the 86400 seconds of a day.
    /// </summary>
    [DataTestMethod]
    [DataRow("0.25", "mg/d", "250", "ug/d")]
    [DataRow("24", "ug/h", "0.576", "mg/d")]
    [DataRow("90", "mg/kg/d", "3.75", "mg/kg/h")]
    [DataRow("1", "L/min", "60", "L/h")]
    [DataRow("0.000005", "L", "5", "uL")]
    public void CqlQuantity_DifferentUnitsWithTheSameAmount_AreEqual(string leftValue, string leftUnit, string rightValue, string rightUnit)
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var left = new CqlQuantity(decimal.Parse(leftValue, CultureInfo.InvariantCulture), leftUnit);
        var right = new CqlQuantity(decimal.Parse(rightValue, CultureInfo.InvariantCulture), rightUnit);

        Assert.AreEqual(0, comparers.Compare(left, right, null));
        Assert.AreEqual(0, comparers.Compare(right, left, null));
        Assert.AreEqual(comparers.GetHashCode(left), comparers.GetHashCode(right));

        Assert.AreEqual(true, operators.Equal(left, right));
        Assert.AreEqual(false, operators.Greater(left, right));
        Assert.AreEqual(false, operators.Less(left, right));
        Assert.AreEqual(1, operators.Distinct<CqlQuantity>([left, right])!.Count());
    }

    /// <summary>
    /// A quotient of two quantities is in base units. It is compared with a quantity in clinical units.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_QuotientInBaseUnits_IsComparedWithClinicalUnit()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var dailyDose = operators.Divide(new CqlQuantity(1.25m, "mg"), new CqlQuantity(5m, "d"));

        Assert.AreEqual(true, operators.Greater(dailyDose, new CqlQuantity(0.125m, "mg/d")));
        Assert.AreEqual(false, operators.Equal(dailyDose, new CqlQuantity(0.125m, "mg/d")));
        Assert.AreEqual(false, operators.Greater(dailyDose, new CqlQuantity(6m, "mg/d")));
        Assert.AreEqual(true, operators.Less(dailyDose, new CqlQuantity(6m, "mg/d")));
        Assert.AreEqual(true, operators.Equal(dailyDose, new CqlQuantity(0.25m, "mg/d")));
    }

    /// <summary>
    /// An annotation adds no dimension to a unit, so a unit with one is compared with the unit without it.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_UnitWithAnnotation_IsComparedWithTheUnitWithoutIt()
    {
        var comparers = new CqlComparers();
        var annotated = new CqlQuantity(3m, "{cells}/uL");
        var plain = new CqlQuantity(3m, "/uL");

        Assert.AreEqual(0, comparers.Compare(annotated, plain, null));
        Assert.IsTrue(comparers.Equivalent(annotated, plain, null));
        Assert.AreEqual(comparers.GetHashCode(annotated), comparers.GetHashCode(plain));
        Assert.IsNull(comparers.Compare(annotated, new CqlQuantity(3m, "1"), null));
        // An exponent that starts with the digit 1 is part of its unit: a pressure stays a pressure.
        Assert.AreEqual(0, comparers.Compare(new CqlQuantity(1m, "kPa"), new CqlQuantity(1000m, "Pa"), null));
        Assert.IsNull(comparers.Compare(new CqlQuantity(1m, "Pa"), new CqlQuantity(1m, "g"), null));
    }

    /// <summary>
    /// A value without a unit is not a wildcard: it equals neither of two quantities of other
    /// dimensions, so the list operators do not find it among them and keep all three apart.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_DefaultUnit_IsDistinctFromOtherDimensions()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        CqlQuantity[] lengthAndMass = [new(1m, "cm"), new(1m, "g")];
        var unitless = new CqlQuantity(1m, "1");

        Assert.AreEqual(-1, operators.IndexOf(lengthAndMass, unitless));
        Assert.AreEqual(0, operators.Intersect<CqlQuantity>(lengthAndMass, [unitless])!.Count());
        Assert.AreEqual(3, operators.Distinct<CqlQuantity>([unitless, .. lengthAndMass])!.Count());
    }

    /// <summary>
    /// CQL 1.5.3, Appendix B, maximum and minimum: the maximum and the minimum Quantity have the
    /// default unit. They stand for the null boundaries of an interval of quantities of any unit, so
    /// they are compared by value with every quantity.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_MaximumAndMinimum_CompareWithEveryUnit()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var milligrams = new CqlQuantity(5m, "mg");

        Assert.AreEqual(true, operators.Greater(operators.MaxValue<CqlQuantity>(), milligrams));
        Assert.AreEqual(true, operators.Less(operators.MinValue<CqlQuantity>(), milligrams));
        Assert.AreEqual(true, operators.In<CqlQuantity?>(milligrams, new CqlInterval<CqlQuantity?>(null, new CqlQuantity(1m, "g"), true, true), null));
        Assert.AreEqual(true, operators.In<CqlQuantity?>(milligrams, new CqlInterval<CqlQuantity?>(new CqlQuantity(1m, "ug"), null, true, true), null));

        // The maximum equals its own value in any unit, while those two are not comparable with each other.
        var maximumInMilligrams = new CqlQuantity(decimal.MaxValue, "mg");
        var maximumInCentimeters = new CqlQuantity(decimal.MaxValue, "cm");
        Assert.AreEqual(true, operators.Equal(operators.MaxValue<CqlQuantity>(), maximumInMilligrams));
        Assert.AreEqual(true, operators.Equal(operators.MaxValue<CqlQuantity>(), maximumInCentimeters));
        Assert.IsNull(operators.Equal(maximumInCentimeters, maximumInMilligrams));

        var minimumInMilligrams = new CqlQuantity(decimal.MinValue, "mg");
        var minimumInCentimeters = new CqlQuantity(decimal.MinValue, "cm");
        Assert.AreEqual(true, operators.Equal(operators.MinValue<CqlQuantity>(), minimumInMilligrams));
        Assert.AreEqual(true, operators.Equal(operators.MinValue<CqlQuantity>(), minimumInCentimeters));
        Assert.IsNull(operators.Equal(minimumInCentimeters, minimumInMilligrams));
    }

    /// <summary>
    /// UCUM, section 4.5: an arbitrary unit is commensurable with no other unit. A quantity in one is
    /// compared only with a quantity whose unit has the same arbitrary unit in it.
    /// </summary>
    [DataTestMethod]
    [DataRow("[IU]", "1")]
    [DataRow("[IU]", null)]
    [DataRow("[IU]", "{score}")]
    [DataRow("[IU]", "%")]
    [DataRow("[arb'U]", "1")]
    [DataRow("[IU]", "[arb'U]")]
    [DataRow("[CFU]", "[PFU]")]
    [DataRow("[IU]/L", "/L")]
    [DataRow("m[IU]", "1")]
    [DataRow("[IU]/kg", "/kg")]
    [DataRow("[IU]2", "[IU]")]
    [DataRow("/[IU]", "[IU]")]
    [DataRow("[arb'U]{[IU]}", "[IU]")]
    [DataRow("[IU]/[IU][", "1")]
    [DataRow("{[IU]}/L", "[IU]/L")]
    public void CqlQuantity_ArbitraryUnit_IsNotComparableWithAnotherUnit(string leftUnit, string? rightUnit)
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var left = new CqlQuantity(1m, leftUnit);
        var right = new CqlQuantity(1m, rightUnit);

        Assert.IsNull(comparers.Compare(left, right, null));
        Assert.IsNull(comparers.Compare(right, left, null));
        Assert.IsNull(operators.Equal(left, right));
        Assert.IsNull(operators.Greater(left, right));
        Assert.AreEqual(false, operators.Equivalent(left, right));
        Assert.AreEqual(false, operators.Equivalent(right, left));
        Assert.AreEqual(2, operators.Distinct<CqlQuantity>([left, right])!.Count());
    }

    /// <summary>
    /// The same arbitrary unit is compared with itself, also through a prefix or another denominator.
    /// </summary>
    [DataTestMethod]
    [DataRow("5", "[IU]", "5", "[IU]")]
    [DataRow("1", "[IU]/mL", "1000", "[IU]/L")]
    [DataRow("1", "[IU]", "1000", "m[IU]")]
    [DataRow("2", "[IU]", "2", "[iU]")]
    [DataRow("1", "[IU]/[IU]", "1", "1")]
    [DataRow("1", "[IU]/[IU]", "100", "%")]
    [DataRow("1", "[IU].mg/[IU]", "1", "mg")]
    [DataRow("1", "[IU]/mL/[IU]", "1", "/mL")]
    [DataRow("1", "[IU]-1", "1", "/[IU]")]
    [DataRow("1", "[arb'U]{[IU]}", "1", "[arb'U]")]
    public void CqlQuantity_SameArbitraryUnit_IsCompared(string leftValue, string leftUnit, string rightValue, string rightUnit)
    {
        var comparers = new CqlComparers();
        var left = new CqlQuantity(decimal.Parse(leftValue, CultureInfo.InvariantCulture), leftUnit);
        var right = new CqlQuantity(decimal.Parse(rightValue, CultureInfo.InvariantCulture), rightUnit);

        Assert.AreEqual(0, comparers.Compare(left, right, null));
        Assert.IsTrue(comparers.Equivalent(left, right, null));
        Assert.AreEqual(comparers.GetHashCode(left), comparers.GetHashCode(right));
        Assert.AreEqual(1, comparers.Compare(new CqlQuantity(left.value * 4, leftUnit), right, null));
        Assert.AreEqual(1, FhirCqlContext.WithDataSource().Operators.Distinct<CqlQuantity>([left, right])!.Count());
    }

    /// <summary>
    /// The list of arbitrary units is the one of the UCUM essence file that the metric service reads.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_ArbitraryUnits_AreThoseOfTheMetricService()
    {
        using var essence = typeof(global::Fhir.Metrics.IMetricService).Assembly.GetManifestResourceStream("Fhir.Metrics.Data.ucum-essence.xml");
        Assert.IsNotNull(essence, "The metric service no longer has the resource Fhir.Metrics.Data.ucum-essence.xml.");
        var marked = System.Xml.Linq.XDocument.Load(essence).Descendants()
            .Where(unit => unit.Name.LocalName == "unit" && (string?)unit.Attribute("isArbitrary") == "yes")
            .Select(unit => (string)unit.Attribute("Code")!)
            .Order(StringComparer.Ordinal)
            .ToArray();

        CollectionAssert.AreEqual(marked, CqlComparers.ArbitraryUnits.Order(StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// The canonical unit of the metric service, with the terms of the unity left out. An exponent or a
    /// later character that is the digit 1 stays part of its term.
    /// </summary>
    [DataTestMethod]
    [DataRow("10*3/uL", "m-3")]
    [DataRow("mm[Hg]", "g.m-1.s-2")]
    [DataRow("kPa", "g.m-1.s-2")]
    [DataRow("mol/L", "m-3")]
    [DataRow("{cells}/uL", "m-3")]
    [DataRow("/{hpf}", "1")]
    [DataRow("{score}", "1")]
    [DataRow("%", "1")]
    [DataRow("m", "m")]
    public void CqlQuantity_CanonicalUnit_LosesOnlyTheUnity(string unit, string expected)
    {
        Assert.IsTrue(Hl7.Cql.Conversion.UcumConversionExtensions.TryCanonicalize(new CqlQuantity(1m, unit), Hl7.Cql.Conversion.UcumConversionExtensions.Default, out var canonical));
        Assert.AreEqual(expected, CqlComparers.CanonicalUnitWithoutUnity(canonical!.unit!), canonical.unit);
    }

    // Regression tests for #1418: GetHashCodeValue used to hash CqlQuantity.ToString(), which
    // disagrees with both Equals and Equivalent. Quantities that differ only by unit conversion
    // (1 'cm' / 0.01 'm') or by decimal scale (1.0 'cm' / 1.00 'cm') compare equal yet hashed into
    // different buckets, so the HashSet-backed operators (Distinct, Union, Except) failed to
    // deduplicate them. Unit conversion and scale are the whole of what a hash can cover here:
    // equivalence rounds both operands to the least precise of the two, which is non-transitive
    // (0.15 ~ 0.2 and 0.2 ~ 0.24, but 0.15 !~ 0.24) and so has no consistent hash, and the '1' unit
    // compares equal against every other unit.

    /// <summary>
    /// The case from the issue: convertible units, equal per both <c>=</c> and <c>~</c>, so the
    /// hash codes must agree too.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_ConvertibleUnitsSameMagnitude_HashCodesAgree()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(1m, "cm");
        var y = new CqlQuantity(0.01m, "m");

        Assert.AreEqual(true, comparers.Equals(x, y, null));
        Assert.AreEqual(comparers.GetHashCode(x), comparers.GetHashCode(y));
    }

    /// <summary>
    /// Trailing zeros are not part of a decimal's value, and CQL comparison ignores them, so
    /// same-unit quantities differing only in scale must hash alike -- <c>decimal.ToString()</c>
    /// preserves the scale, which is how the old <c>ToString()</c>-based hash broke this.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_SameUnitDifferentDecimalScale_HashCodesAgree()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(1.0m, "cm");
        var y = new CqlQuantity(1.00m, "cm");

        Assert.AreEqual(true, comparers.Equals(x, y, null));
        Assert.AreEqual(comparers.GetHashCode(x), comparers.GetHashCode(y));
    }

    /// <summary>
    /// A unit UCUM cannot canonicalize takes the fallback path, which must still scale-normalize
    /// the value and must not throw. Quantities with a null value or unit reach
    /// <c>GetHashCodeValue</c> too -- the comparer's <c>IsNull</c> only rejects a null
    /// <see cref="CqlQuantity"/> reference, not a null <c>value</c>/<c>unit</c>.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_UncanonicalizableOrPartlyNull_HashesWithoutThrowing()
    {
        var comparers = new CqlComparers();

        Assert.AreEqual(
            comparers.GetHashCode(new CqlQuantity(1.0m, "widgets")),
            comparers.GetHashCode(new CqlQuantity(1.00m, "widgets")));

        Assert.AreEqual(
            comparers.GetHashCode(new CqlQuantity(null, "widgets")),
            comparers.GetHashCode(new CqlQuantity(null, "widgets")));

        Assert.AreEqual(
            comparers.GetHashCode(new CqlQuantity(1.0m, null)),
            comparers.GetHashCode(new CqlQuantity(1.00m, null)));

        Assert.AreEqual(
            comparers.GetHashCode(new CqlQuantity(null, null)),
            comparers.GetHashCode(new CqlQuantity(null, null)));
    }

    /// <summary>
    /// Quantities that are not equal should be kept as separate elements by <c>Distinct</c>.
    /// Verifies semantic behavior (via <c>Distinct</c>) rather than asserting hash inequality —
    /// hash functions are permitted to collide, and asserting inequality would over-specify
    /// and risk flakiness.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_UnequalQuantities_AreNotDeduplicated()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        // Different magnitude in the same unit must not be collapsed.
        var differentMagnitude = operators.Distinct<CqlQuantity>(
        [
            new CqlQuantity(1.0m, "cm"),
            new CqlQuantity(1.01m, "cm"),
        ])!.ToList();
        Assert.AreEqual(2, differentMagnitude.Count);

        // Incommensurable units (cm vs g) must not be collapsed.
        var incommensurable = operators.Distinct<CqlQuantity>(
        [
            new CqlQuantity(1m, "cm"),
            new CqlQuantity(1m, "g"),
        ])!.ToList();
        Assert.AreEqual(2, incommensurable.Count);
    }

    /// <summary>
    /// End-to-end: <c>Distinct</c> puts every element through a <see cref="HashSet{T}"/> keyed on
    /// the runtime comparer, so it only collapses unit-converted duplicates once the hash agrees
    /// with equality.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_Distinct_DeduplicatesAcrossUnitConversionAndScale()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        var deduplicated = operators.Distinct<CqlQuantity>(
        [
            new CqlQuantity(1m, "cm"),
            new CqlQuantity(0.01m, "m"),
        ])!.ToList();

        Assert.AreEqual(1, deduplicated.Count);

        var scaleDeduplicated = operators.Distinct<CqlQuantity>(
        [
            new CqlQuantity(1.0m, "cm"),
            new CqlQuantity(1.00m, "cm"),
        ])!.ToList();

        Assert.AreEqual(1, scaleDeduplicated.Count);
    }

    [TestMethod]
    public void String_NormallyEquivalentUnicode_HashCodesAgree_AndDistinctDeduplicates()
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var precomposed = "caf\u00E9";
        var decomposed = "cafe\u0301";

        Assert.AreEqual(0, comparers.Compare(precomposed, decomposed, null));
        Assert.IsTrue(comparers.Equals(precomposed, decomposed, null) is true);
        Assert.AreEqual(comparers.GetHashCode(precomposed), comparers.GetHashCode(decomposed));

        var deduplicated = operators.Distinct<string>(
        [
            precomposed,
            decomposed,
        ])!.ToList();

        Assert.AreEqual(1, deduplicated.Count);
    }

    [TestMethod]
    public void String_OrdinalIgnoreCaseComparer_HashCodesAgreeWhenEqual()
    {
        var comparer = new StringCqlComparer(StringComparer.OrdinalIgnoreCase);
        var lower = "abc";
        var upper = "ABC";

        Assert.AreEqual(0, comparer.Compare(lower, upper, null));
        Assert.IsTrue(comparer.Equals(lower, upper, null) is true);
        Assert.AreEqual(comparer.GetHashCode(lower), comparer.GetHashCode(upper));
    }

    [TestMethod]
    public void String_Comparer_UsesConfiguredEqualityAndCqlEquivalence()
    {
        var comparer = new StringCqlComparer(StringComparer.OrdinalIgnoreCase);

        Assert.AreEqual(false, comparer.Equals("a\tb", "a b", null));
        Assert.AreEqual(true, comparer.Equivalent("a\tb", "a b", null));
    }

    [TestMethod]
    public void String_InvalidUnicode_HashesWithoutThrowing()
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var invalid = "\uD800";

        var hash = comparers.GetHashCode(invalid);
        Assert.AreEqual(hash, comparers.GetHashCode(invalid));

        var deduplicated = operators.Distinct<string>(
        [
            invalid,
            invalid,
        ])!.ToList();

        Assert.AreEqual(1, deduplicated.Count);
    }

    [TestMethod]
    public void Decimal_EqualAfterCqlTruncation_HashCodesAgree_AndDistinctDeduplicates()
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        const decimal a = 0.123456789m;
        const decimal b = 0.123456781m;

        Assert.AreEqual(0, comparers.Compare(a, b, null));
        Assert.IsTrue(comparers.Equals(a, b, null) is true);
        Assert.AreEqual(comparers.GetHashCode(a), comparers.GetHashCode(b));

        var deduplicated = operators.Distinct<decimal>(
        [
            a,
            b,
        ])!.ToList();

        Assert.AreEqual(1, deduplicated.Count);
    }

    [TestMethod]
    public void Interval_BoundaryNormalizedEquality_HashCodesAgree_AndDistinctDeduplicates()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var comparers = new CqlComparers().AddIntervalComparisons(operators);
        var openHigh = new CqlInterval<int?>(1, 5, true, false);
        var closedHigh = new CqlInterval<int?>(1, 4, true, true);

        Assert.AreEqual(0, comparers.Compare(openHigh, closedHigh, null));
        Assert.IsTrue(comparers.Equals(openHigh, closedHigh, null) is true);
        Assert.AreEqual(comparers.GetHashCode(openHigh), comparers.GetHashCode(closedHigh));

        var deduplicated = operators.Distinct<CqlInterval<int?>>(
        [
            openHigh,
            closedHigh,
        ])!.ToList();

        Assert.AreEqual(1, deduplicated.Count);
    }

    [TestMethod]
    public void Interval_OpenNullLowBoundary_HashesWithoutThrowing_AndIsEquivalentButNotKnownEqual()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var comparers = new CqlComparers().AddIntervalComparisons(operators);
        var left = new CqlInterval<int?>(null, 5, false, true);
        var right = new CqlInterval<int?>(null, 5, false, true);

        // The starts are unknown, so the intervals are not known to be equal, but they are equivalent.
        Assert.IsNull(comparers.Compare(left, right, null));
        Assert.IsNull(comparers.Equals(left, right, null));
        Assert.IsTrue(comparers.Equivalent(left, right, null));
        Assert.AreEqual(comparers.GetHashCode(left), comparers.GetHashCode(right));
    }

    [TestMethod]
    public void Tuple_DecimalMembersEqualByCql_HashCodesAgree_AndDistinctDeduplicates()
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var metadata = new CqlTupleMetadata([typeof(decimal?)], ["x"]);
        (CqlTupleMetadata, decimal? x) left = (metadata, 0.123456789m);
        (CqlTupleMetadata, decimal? x) right = (metadata, 0.123456781m);

        Assert.AreEqual(0, comparers.Compare(left, right, null));
        Assert.IsTrue(comparers.Equals(left, right, null) is true);
        Assert.AreEqual(comparers.GetHashCode(left), comparers.GetHashCode(right));

        var deduplicated = operators.Distinct<(CqlTupleMetadata, decimal? x)>(
        [
            left,
            right,
        ])!.ToList();

        Assert.AreEqual(1, deduplicated.Count);
    }

    [TestMethod]
    public void Tuple_EmptyTuple_HashesWithoutThrowing()
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var empty = new ValueTuple();

        // Must not throw; the base Compare short-circuits via EqualityComparer<T>.Default.Equals
        // before calling CompareValues, so two empty ValueTuples compare as equal (0), not null.
        _ = comparers.GetHashCode(empty);
        Assert.AreEqual(0, comparers.Compare(empty, empty, null));

        // Equal → deduplicated to 1.
        var deduplicated = operators.Distinct<ValueTuple>([empty, empty])!.ToList();
        Assert.AreEqual(1, deduplicated.Count);
    }

    // Regression tests for #1417: CqlQuantityCqlComparer.CompareValues canonicalized each quantity
    // independently and then compared only the canonicalized values. TryCanonicalize succeeds for
    // any valid UCUM unit, so quantities measuring different base quantities were compared as if
    // both were dimensionless: 1 'cm' = 0.01 'g' returned true, and ordering across dimensions
    // returned a numeric answer. CompareValues now requires the canonical units to agree -- the
    // same guard EquivalentValues got in #1415 -- and answers null when they do not, per §9.B:
    // "Attempting to operate on quantities with invalid units will result in a null."

    /// <summary>
    /// The case from the issue. Both units canonicalize, but to different base metrics, so there is
    /// no dimension in which to compare them and the comparison is unknown. Real measure logic hits
    /// this on dirty clinical data (CMS144 compares a <c>'%'</c> against a <c>'/min'</c>), so it
    /// must degrade to null rather than abort the evaluation.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_IncommensurableUnits_ComparisonIsNull()
    {
        var comparers = new CqlComparers();

        var x = new CqlQuantity(1m, "cm");
        var y = new CqlQuantity(0.01m, "g");

        Assert.IsNull(comparers.Equals(x, y, null));
        Assert.IsNull(comparers.Compare(x, y, null));

        // Ordering across dimensions, which used to answer 0/-1/1 off the canonicalized values.
        Assert.IsNull(comparers.Compare(new CqlQuantity(1m, "cm"), new CqlQuantity(1m, "g"), null));

        // The CMS shapes that regressed when this path threw instead of answering null.
        Assert.IsNull(comparers.Compare(new CqlQuantity(1m, "%"), new CqlQuantity(50m, "/min"), null));
        Assert.IsNull(comparers.Compare(new CqlQuantity(40m, "cm"), new CqlQuantity(37m, "weeks"), null));

        // A unit that is not valid UCUM at all cannot be canonicalized either, and §9.B's "invalid
        // units" sentence covers it: also null, where this used to throw NotSupportedException.
        Assert.IsNull(comparers.Compare(new CqlQuantity(1m, "cm"), new CqlQuantity(1m, "widgets"), null));
    }

    /// <summary>
    /// Equivalence is never null ("this operator will always return true or false"), so the same
    /// incommensurable operands that make a comparison null make equivalence false -- the spec's
    /// own example is <c>3.5 'cm2' ~ 3.5 'cm'</c>.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_IncommensurableUnits_IsNotEquivalent()
    {
        var comparers = new CqlComparers();

        Assert.IsFalse(comparers.Equivalent(new CqlQuantity(3.5m, "cm2"), new CqlQuantity(3.5m, "cm"), null));
        Assert.IsFalse(comparers.Equivalent(new CqlQuantity(1m, "%"), new CqlQuantity(50m, "/min"), null));
        Assert.IsFalse(comparers.Equivalent(new CqlQuantity(40m, "cm"), new CqlQuantity(37m, "weeks"), null));
    }

    /// <summary>
    /// Convertible units are unaffected: equality and ordering both still canonicalize and compare.
    /// </summary>
    [TestMethod]
    public void CqlQuantity_ConvertibleUnits_ComparisonUnchanged()
    {
        var comparers = new CqlComparers();

        Assert.AreEqual(true, comparers.Equals(new CqlQuantity(1m, "cm"), new CqlQuantity(0.01m, "m"), null));
        Assert.AreEqual(0, comparers.Compare(new CqlQuantity(1m, "cm"), new CqlQuantity(0.01m, "m"), null));

        Assert.AreEqual(-1, comparers.Compare(new CqlQuantity(1m, "cm"), new CqlQuantity(1m, "m"), null));
        Assert.AreEqual(1, comparers.Compare(new CqlQuantity(1m, "m"), new CqlQuantity(1m, "cm"), null));
    }

    /// <summary>
    /// An interval's comparer answers equivalence by borrowing its own comparison implementation
    /// (<c>CqlComparerEquivalentImplementation.Compare</c>), so an interval over incommensurable
    /// quantities reaches <c>CqlQuantityCqlComparer.CompareValues</c> along an equivalence path and
    /// gets the null back. Equivalence cannot be null, and a null comparison between two operands
    /// already known non-null means incomparable, so it maps to false -- before this fix these
    /// intervals were equivalent, comparing 0.01 'm' against 0.01 'g' as bare numbers. Interval
    /// equality propagates the null, like the scalar case.
    /// </summary>
    [TestMethod]
    public void CqlIntervalOfQuantity_IncommensurableBounds_IsNotEquivalent_AndComparesNull()
    {
        // Interval comparers are registered by the operators, not by the bare CqlComparers ctor.
        var operators = FhirCqlContext.WithDataSource().Operators;

        var centimeters = new CqlInterval<CqlQuantity>(new CqlQuantity(1m, "cm"), new CqlQuantity(2m, "cm"), true, true);
        var grams = new CqlInterval<CqlQuantity>(new CqlQuantity(0.01m, "g"), new CqlQuantity(0.02m, "g"), true, true);
        var meters = new CqlInterval<CqlQuantity>(new CqlQuantity(0.01m, "m"), new CqlQuantity(0.02m, "m"), true, true);

        Assert.AreEqual(false, operators.Equivalent(centimeters, grams));
        Assert.IsNull(operators.Equal(centimeters, grams));

        // Convertible bounds unchanged.
        Assert.AreEqual(true, operators.Equivalent(centimeters, meters));
        Assert.AreEqual(true, operators.Equal(centimeters, meters));
    }

    /// <summary>
    /// A list of quantities: equivalence propagates the element-level false, and <c>ListEqual</c>
    /// propagates a null element comparison as null -- the lists are neither equal nor known
    /// unequal, matching the scalar and interval cases above. A known-unequal element still wins
    /// over an unknown one: false short-circuits the three-valued conjunction.
    /// </summary>
    [TestMethod]
    public void CqlListOfQuantity_IncommensurableElements_EquivalenceIsFalse_AndEqualityIsNull()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        CqlQuantity[] centimeters = [new CqlQuantity(1m, "cm")];
        CqlQuantity[] grams = [new CqlQuantity(0.01m, "g")];

        Assert.AreEqual(false, operators.Equivalent(centimeters, grams));
        Assert.IsNull(operators.ListEqual(centimeters, grams));
        Assert.IsNull(operators.ListNotEqual(centimeters, grams));

        // False beats null in the conjunction: a known-unequal element makes the lists unequal
        // even when another element comparison is unknown.
        CqlQuantity[] mixedLeft = [new CqlQuantity(1m, "cm"), new CqlQuantity(1m, "cm")];
        CqlQuantity[] mixedRight = [new CqlQuantity(0.01m, "g"), new CqlQuantity(2m, "cm")];
        Assert.AreEqual(false, operators.ListEqual(mixedLeft, mixedRight));
    }

    /// <summary>
    /// Collateral to the above: <c>CqlComparisonToEquivalence</c> is shared with
    /// <see cref="CqlDate"/>/<see cref="CqlTime"/>/<see cref="CqlDateTime"/>, which reach it with a
    /// null when the operands are specified to different precisions. It used to map null to true,
    /// so those were equivalent; §9.B says the opposite -- "if one input has a value for a given
    /// precision and the other does not, the comparison stops and the result is false, rather than
    /// null" -- and gives <c>@2012-01-01 ~ @2012-01-01T12</c> as a false example.
    /// </summary>
    [TestMethod]
    public void CqlDateTime_DifferingPrecision_IsNotEquivalent()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        var dateOnly = new CqlDateTime(2012, 1, 1, null, null, null, null, null, null);
        var withHour = new CqlDateTime(2012, 1, 1, 12, null, null, null, null, null);

        Assert.AreEqual(false, operators.Equivalent(dateOnly, withHour));
        Assert.AreEqual(true, operators.Equivalent(dateOnly, new CqlDateTime(2012, 1, 1, null, null, null, null, null, null)));

        Assert.AreEqual(false, operators.Equivalent(new CqlDate(2012, 1, null), new CqlDate(2012, 1, 1)));
        Assert.AreEqual(true, operators.Equivalent(new CqlDate(2012, 1, 1), new CqlDate(2012, 1, 1)));
    }

    /// <summary>
    /// CQL 1.5.3 &#167;9.B (Equivalent): "For decimals, equivalent means the values are the same with
    /// the comparison done on values rounded to the precision of the least precise operand;
    /// trailing zeroes after the decimal are ignored in determining precision for equivalent
    /// comparison." Trailing zeroes therefore do not raise an operand's precision, so 1.000 is as
    /// precise as 1 and both operands are rounded to whole numbers before 1.001 is compared to it.
    /// </summary>
    [DataTestMethod]
    // Trailing zeroes are ignored: 1.000 has precision 0, so both sides round to 1.
    [DataRow("1.001", "1.000", true)]
    [DataRow("1.0", "1.0", true)]
    [DataRow("1.0", "1", true)]
    // Rounding is away from zero, so 1.55 becomes 1.6 at precision 1, not 1.5.
    [DataRow("1.5", "1.55", false)]
    [DataRow("1.55", "1.5", false)]
    [DataRow("1.50", "1.55", false)]
    [DataRow("1.05", "1.1", true)]
    [DataRow("-1.55", "-1.5", false)]
    [DataRow("-1.5", "-1.55", false)]
    [DataRow("0.1", "0.15", false)]
    [DataRow("2", "2.4", true)]
    [DataRow("2", "2.5", false)]
    // Zero carries no precision however it is written.
    [DataRow("0", "0.00", true)]
    [DataRow("0.000", "0.4", true)]
    [DataRow("0.000", "0.5", false)]
    public void Decimal_Equivalent_RoundsToLeastPreciseOperandIgnoringTrailingZeroes(string leftText, string rightText, bool expected)
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;
        var left = decimal.Parse(leftText, CultureInfo.InvariantCulture);
        var right = decimal.Parse(rightText, CultureInfo.InvariantCulture);

        Assert.AreEqual(expected, comparers.Equivalent(left, right, null));
        Assert.AreEqual(expected, operators.Equivalent(left, right));
    }

    /// <summary>
    /// Equivalence rounds to the least precise operand; equality does not. Trailing zeroes are not
    /// part of a decimal's value, so 1.5 equals 1.50, while 1.5 and 1.55 are different values.
    /// </summary>
    [TestMethod]
    public void Decimal_Equality_IsUnaffectedByEquivalenceRounding()
    {
        var comparers = new CqlComparers();
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.IsTrue(comparers.Equals(1.5m, 1.50m, null) is true);
        Assert.AreEqual(true, operators.Equal(1.5m, 1.50m));
        Assert.AreEqual(0, comparers.Compare(1.5m, 1.50m, null));

        Assert.IsTrue(comparers.Equals(1.5m, 1.55m, null) is false);
        Assert.AreEqual(false, operators.Equal(1.5m, 1.55m));
        Assert.AreNotEqual(0, comparers.Compare(1.5m, 1.55m, null));
    }

    /// <summary>
    /// §9.B Equivalent: "For string values, equivalence returns true if the strings are the same value
    /// while ignoring case and locale, and normalizing whitespace."
    /// </summary>
    [DataTestMethod]
    [DataRow("Abel", "abel")]
    [DataRow("ABEL", "abel")]
    [DataRow("abel", "abel")]
    [DataRow("", "")]
    public void String_Equivalent_IgnoresCase(string left, string right)
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        // Strings are scalars to the compiler, which binds them to the object overload of Equivalent;
        // the casts take that same path rather than the IEnumerable<T> overload C# would pick here.
        Assert.AreEqual(true, operators.Equivalent((object?)left, (object?)right));
    }

    /// <summary>
    /// §9.B Equivalent: "Normalizing whitespace means that all whitespace characters are treated as
    /// equivalent, with whitespace characters as defined in the whitespace lexical category" -- which
    /// Appendix A, Lexer Rules, defines as <c>WS : [ \r\n\t]+</c>. Whitespace characters are equivalent
    /// one for one; a run of them is not collapsed into one.
    /// </summary>
    [DataTestMethod]
    [DataRow("a\tb", "a b", true)]
    [DataRow("a\r\nb", "a  b", true)]
    [DataRow("a\nb", "a\tb", true)]
    [DataRow("a  b", "a b", false)]
    [DataRow("a\r\nb", "a b", false)]
    public void String_Equivalent_TreatsWhitespaceCharactersAsEquivalentWithoutCollapsingRuns(string left, string right, bool expected)
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(expected, operators.Equivalent((object?)left, (object?)right));
    }

    /// <summary>
    /// Ignoring case and whitespace does not make unrelated strings equivalent.
    /// </summary>
    [TestMethod]
    public void String_Equivalent_DifferingCharacters_IsFalse()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(false, operators.Equivalent((object?)"abc", (object?)"abd"));
        Assert.AreEqual(false, operators.Equivalent((object?)"abc", (object?)"ab"));
    }

    /// <summary>
    /// §9.B Equivalent: "Note that null is not equivalent to the empty string ('')."
    /// </summary>
    [TestMethod]
    public void String_Equivalent_NullAndEmptyString_IsNotEquivalent()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(false, operators.Equivalent((object?)"", (object?)null));
        Assert.AreEqual(false, operators.Equivalent((object?)null, (object?)""));
        Assert.AreEqual(true, operators.Equivalent((object?)null, (object?)null));
    }

    /// <summary>
    /// Equality (<c>=</c>) is unaffected by the equivalence semantics: it stays case-sensitive and
    /// treats each whitespace character as the distinct character it is.
    /// </summary>
    [TestMethod]
    public void String_Equal_StaysOrdinal()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(false, operators.Equal("Abel", "abel"));
        Assert.AreEqual(false, operators.Equal("a\tb", "a b"));
        Assert.AreEqual(true, operators.Equal("abel", "abel"));
        Assert.AreEqual(true, operators.Equal("a b", "a b"));
    }

    /// <summary>
    /// Ordering and the hash-based set operators are driven by <c>CompareValues</c>/<c>GetHashCodeValue</c>,
    /// which stay ordinal, so strings differing only in case or in which whitespace character they use are
    /// kept apart by <c>Distinct</c> and sort case-sensitively.
    /// </summary>
    [TestMethod]
    public void String_DistinctAndSort_StayOrdinal()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        var deduplicated = operators.Distinct<string>(["Abel", "abel", "a\tb", "a b"])!.ToList();
        Assert.AreEqual(4, deduplicated.Count);

        var comparers = new CqlComparers();
        Assert.AreNotEqual(0, comparers.Compare("Abel", "abel", null));
        Assert.AreEqual(0, comparers.Compare("abel", "abel", null));
    }

    /// <summary>
    /// <c>Compare</c> gives null a total ordering -- null sorts above any value, and two nulls are
    /// equal -- so that <c>Sort</c>/<c>OrderBy</c> over a list containing nulls is deterministic.
    /// This is deliberately different from the CQL operators (<c>after</c>, <c>before</c>,
    /// <c>Greater</c>, <c>Less</c>), which return null for a null operand and guard for that
    /// themselves rather than relying on the comparer.
    /// </summary>
    [TestMethod]
    public void Compare_NullOperand_HasTotalOrdering()
    {
        var comparers = new CqlComparers();

        var value = new CqlDateTime(2024, 1, 1, null, null, null, null, null, null);
        Assert.AreEqual(1, comparers.Compare(null, value, null));
        Assert.AreEqual(-1, comparers.Compare(value, null, null));
        Assert.AreEqual(0, comparers.Compare(null, null, null));
        Assert.AreEqual(0, comparers.Compare(null, null, null));
    }

    private static CqlRatio Ratio(decimal? numerator, string numeratorUnit, decimal? denominator, string denominatorUnit) =>
        new(new CqlQuantity(numerator, numeratorUnit), new CqlQuantity(denominator, denominatorUnit));

    /// <summary>
    /// Ratio equality compares numerator with numerator and denominator with denominator using
    /// quantity equality semantics (CQL 1.5.3, Appendix B, Comparison Operators, "Equal": "For ratios,
    /// this means that the numerator and denominator must be the same, using quantity equality
    /// semantics."), including the specification's examples <c>1:8 = 1:8</c> and <c>1:8 = 2:16</c>.
    /// </summary>
    [TestMethod]
    public void CqlRatio_Equal_ComparesNumeratorsAndDenominators()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(true, operators.Equal(Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "cm", 2m, "cm")));
        Assert.AreEqual(false, operators.Equal(Ratio(1m, "cm", 2m, "cm"), Ratio(1.1m, "cm", 2m, "cm")));
        Assert.AreEqual(false, operators.Equal(Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "cm", 2.1m, "cm")));
        Assert.AreEqual(true, operators.Equal(Ratio(1m, "1", 8m, "1"), Ratio(1m, "1", 8m, "1")));
        Assert.AreEqual(false, operators.Equal(Ratio(1m, "1", 8m, "1"), Ratio(2m, "1", 16m, "1")));
        Assert.AreEqual(true, operators.NotEqual(Ratio(1m, "1", 8m, "1"), Ratio(2m, "1", 16m, "1")));

        // Quantity equality converts units, so the parts may be written in different units.
        Assert.AreEqual(true, operators.Equal(Ratio(1m, "cm", 2m, "cm"), Ratio(10m, "mm", 0.02m, "m")));
    }

    /// <summary>
    /// A part whose quantity comparison is unknown makes the ratio comparison unknown, unless the
    /// other part is known to differ. A null ratio operand gives null.
    /// </summary>
    [TestMethod]
    public void CqlRatio_Equal_IsNullWhenAPartIsUnknownAndNoPartDiffers()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        // Incommensurable denominators: quantity equality is null.
        Assert.IsNull(operators.Equal(Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "cm", 2m, "g")));
        Assert.AreEqual(false, operators.Equal(Ratio(1m, "cm", 2m, "cm"), Ratio(3m, "cm", 2m, "g")));

        var nullNumerator = new CqlRatio(null, new CqlQuantity(2m, "cm"));
        Assert.IsNull(operators.Equal(nullNumerator, new CqlRatio(null, new CqlQuantity(2m, "cm"))));
        Assert.IsNull(operators.Equal(nullNumerator, nullNumerator));
        Assert.AreEqual(false, operators.Equal(nullNumerator, Ratio(1m, "cm", 3m, "cm")));

        Assert.IsNull(operators.Equal(null, Ratio(1m, "cm", 2m, "cm")));
        Assert.IsNull(operators.Equal(Ratio(1m, "cm", 2m, "cm"), null));
    }

    /// <summary>
    /// Ratios are equivalent when they represent the same ratio (CQL 1.5.3, Appendix B, Comparison
    /// Operators, "Equivalent": "For ratios, equivalent means that the numerator and denominator
    /// represent the same ratio (e.g. 1:100 ~ 10:1000)."), that is, when numerator divided by
    /// denominator is an equivalent quantity on both sides.
    /// </summary>
    [TestMethod]
    public void CqlRatio_Equivalent_ComparesTheRepresentedRatio()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(true, operators.Equivalent(Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "cm", 2m, "cm")));
        Assert.AreEqual(true, operators.Equivalent(Ratio(1m, "1", 100m, "1"), Ratio(10m, "1", 1000m, "1")));
        Assert.AreEqual(true, operators.Equivalent(Ratio(1m, "1", 8m, "1"), Ratio(2m, "1", 16m, "1")));
        Assert.AreEqual(true, operators.Equivalent(Ratio(1m, "mg", 2m, "mL"), Ratio(2m, "mg", 4m, "mL")));
        Assert.AreEqual(true, operators.Equivalent(Ratio(1m, "g", 1m, "L"), Ratio(1m, "mg", 1m, "mL")));
        Assert.AreEqual(true, operators.Equivalent(Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "m", 2m, "m")));

        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "cm", 2m, "cm"), Ratio(3m, "cm", 2m, "cm")));
        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "cm", 3m, "cm")));
        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "mg", 2m, "mL"), Ratio(2m, "mg", 3m, "mL")));
    }

    /// <summary>
    /// Quotients of different dimensions are not equivalent: <c>mg/mL</c> is a concentration and
    /// <c>cm/cm</c> is dimensionless, even where the numbers agree.
    /// </summary>
    [TestMethod]
    public void CqlRatio_Equivalent_IncommensurableQuotients_AreNotEquivalent()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "mg", 2m, "mL"), Ratio(1m, "cm", 2m, "cm")));
        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "cm", 2m, "g"), Ratio(1m, "cm", 2m, "cm")));
    }

    /// <summary>
    /// A ratio that cannot be divided represents no ratio, so it is equivalent to no ratio: a zero
    /// denominator, a null part, or units the metric service cannot divide. Equivalence still returns
    /// true or false, never null.
    /// </summary>
    [TestMethod]
    public void CqlRatio_Equivalent_IsFalseWhenARatioCannotBeDivided()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "1", 0m, "1"), Ratio(2m, "1", 0m, "1")));
        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "1", 0m, "1"), Ratio(1m, "1", 0m, "1")));
        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "1", 0m, "1"), Ratio(1m, "1", 2m, "1")));

        Assert.AreEqual(false, operators.Equivalent(
            new CqlRatio(null, new CqlQuantity(2m, "cm")),
            new CqlRatio(null, new CqlQuantity(2m, "cm"))));
        Assert.AreEqual(false, operators.Equivalent(
            new CqlRatio(new CqlQuantity(null, "cm"), new CqlQuantity(2m, "cm")),
            Ratio(1m, "cm", 2m, "cm")));

        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "widgets", 2m, "m"), Ratio(1m, "widgets", 2m, "m")));

        // A zero denominator does not stop equality, which compares the parts.
        Assert.AreEqual(true, operators.Equal(Ratio(1m, "1", 0m, "1"), Ratio(1m, "1", 0m, "1")));
    }

    /// <summary>
    /// Null ratios follow the null rules of the Equivalent operator: null ~ null is true, and null ~ a
    /// ratio is false.
    /// </summary>
    [TestMethod]
    public void CqlRatio_Equivalent_NullOperands()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(true, operators.Equivalent((CqlRatio?)null, (CqlRatio?)null));
        Assert.AreEqual(false, operators.Equivalent(null, Ratio(1m, "cm", 2m, "cm")));
        Assert.AreEqual(false, operators.Equivalent(Ratio(1m, "cm", 2m, "cm"), null));
    }

    /// <summary>
    /// The hash-based list operators deduplicate ratios by equality: equal ratios collapse, including
    /// ratios whose parts are written in different units, while ratios that are only equivalent stay
    /// apart.
    /// </summary>
    [TestMethod]
    public void CqlRatio_DistinctUnionExcept_DeduplicateByEquality()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        var distinct = operators.Distinct<CqlRatio>(
        [
            Ratio(1m, "cm", 2m, "cm"),
            Ratio(1m, "cm", 2m, "cm"),
            Ratio(10m, "mm", 0.02m, "m"),
            Ratio(2m, "cm", 4m, "cm"),
        ])!.ToList();
        Assert.AreEqual(2, distinct.Count);

        // The default unit '1' is dimensionless and a length is not, so these ratios are not
        // comparable and stay apart.
        var defaultUnit = operators.Distinct<CqlRatio>([Ratio(1m, "1", 2m, "1"), Ratio(1m, "cm", 2m, "cm")])!.ToList();
        Assert.IsNull(operators.Equal(Ratio(1m, "1", 2m, "1"), Ratio(1m, "cm", 2m, "cm")));
        Assert.AreEqual(2, defaultUnit.Count);

        var union = operators.Union<CqlRatio>([Ratio(1m, "cm", 2m, "cm")], [Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "cm", 3m, "cm")])!.ToList();
        Assert.AreEqual(2, union.Count);

        var except = operators.Except<CqlRatio>([Ratio(1m, "cm", 2m, "cm"), Ratio(1m, "cm", 3m, "cm")], [Ratio(10m, "mm", 2m, "cm")])!.ToList();
        Assert.AreEqual(1, except.Count);
        Assert.AreEqual(3m, except[0].denominator!.value);
    }

    /// <summary>
    /// A ratio that represents no ratio is not equivalent even to the same instance: the equivalence of
    /// two references to one value is decided by the ratio comparer, not by reference equality.
    /// </summary>
    [TestMethod]
    public void CqlRatio_Equivalent_SameInstance_IsDecidedByTheRatioComparer()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        var zeroDenominator = Ratio(1m, "1", 0m, "1");
        Assert.AreEqual(false, operators.Equivalent(zeroDenominator, zeroDenominator));

        var zeroDenominatorWithUnit = Ratio(2m, "1", 0m, "mL");
        Assert.AreEqual(false, operators.Equivalent(zeroDenominatorWithUnit, zeroDenominatorWithUnit));

        var nullPart = new CqlRatio(null, new CqlQuantity(2m, "cm"));
        Assert.AreEqual(false, operators.Equivalent(nullPart, nullPart));

        var valid = Ratio(1m, "mg", 2m, "mL");
        Assert.AreEqual(true, operators.Equivalent(valid, valid));
    }

    /// <summary>
    /// Values of other types stay equivalent to the same instance once the dispatcher hands
    /// same-instance equivalence to the registered comparer.
    /// </summary>
    [TestMethod]
    public void Equivalent_SameInstance_OfOtherTypes_IsTrue()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        var quantity = new CqlQuantity(1m, "cm");
        Assert.AreEqual(true, operators.Equivalent(quantity, quantity));

        var date = new CqlDate(2024, 1, 1);
        Assert.AreEqual(true, operators.Equivalent(date, date));

        var metadata = new CqlTupleMetadata([typeof(decimal?)], ["x"]);
        object tuple = (metadata, (decimal?)1.5m);
        Assert.AreEqual(true, operators.Equivalent(tuple, tuple));

        var interval = new CqlInterval<int?>(1, 3, true, true);
        Assert.AreEqual(true, operators.Equivalent(interval, interval));

        object keyValuePair = new KeyValuePair<int, string>(1, "a");
        Assert.AreEqual(true, operators.Equivalent(keyValuePair, keyValuePair));
    }

    [TestMethod]
    public void CloseRegistration_ThenRegister_Throws()
    {
        var comparers = new CqlComparers().CloseRegistration();

        Assert.ThrowsExactly<InvalidOperationException>(() => comparers.Register(typeof(BaseThing), new BaseThingComparer()));
        Assert.ThrowsExactly<InvalidOperationException>(() => comparers.Register(typeof(List<>), (_, _) => new BaseThingComparer()));
        Assert.ThrowsExactly<InvalidOperationException>(() => comparers.ConfigureTypeSwapPredicates(predicates => predicates.Clear()));
    }

    [TestMethod]
    public void CloseRegistration_ThenCompare_ResolvesComparersAsBefore()
    {
        var comparers = new CqlComparers();
        comparers.Register(typeof(BaseThing), new BaseThingComparer());
        comparers.CloseRegistration();

        // A registered type, a type resolved through its base type, a list and a type built by a factory.
        Assert.AreEqual(true, comparers.Equals(new BaseThing { Value = 1 }, new BaseThing { Value = 1 }, null));
        Assert.AreEqual(false, comparers.Equals(new DerivedThing { Value = 1 }, new DerivedThing { Value = 2 }, null));
        Assert.AreEqual(true, comparers.Equals(new List<BaseThing> { new DerivedThing { Value = 1 } }, new List<BaseThing> { new BaseThing { Value = 1 } }, null));
        Assert.AreEqual(true, comparers.Equals(new KeyValuePair<string, int?>("k", 1), new KeyValuePair<string, int?>("k", 1), null));
        Assert.AreEqual(comparers.GetHashCode(new DerivedThing { Value = 1 }), comparers.GetHashCode(new BaseThing { Value = 1 }));
    }

    public class PublicThing
    {
        public int Value;
    }

    private sealed class PublicThingComparer : CqlComparer<PublicThing>
    {
        protected override int? CompareValues(PublicThing x, PublicThing y, string? precision) =>
            x.Value.CompareTo(y.Value);

        protected override int GetHashCodeValue(PublicThing value) =>
            value.Value;
    }

    /// <summary>
    /// Comparers can live longer than a collectible <see cref="System.Runtime.Loader.AssemblyLoadContext"/>.
    /// They compare the values of a type from such a context, and keep no reference to the type.
    /// </summary>
    [TestMethod]
    public void CollectibleType_IsCompared_AndCanStillBeUnloaded()
    {
        var comparers = new CqlComparers();
        comparers.Register(typeof(PublicThing), new PublicThingComparer());

        var weakType = CompareValuesOfACollectibleType(comparers);

        var collected = false;
        for (var round = 0; round < 20 && !collected; round++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            collected = !weakType.IsAlive;
        }

        Assert.IsTrue(collected, "the comparers must keep no reference to a collectible type");
        GC.KeepAlive(comparers);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CompareValuesOfACollectibleType(CqlComparers comparers)
    {
        var assembly = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("CollectibleThings"), System.Reflection.Emit.AssemblyBuilderAccess.RunAndCollect);
        var type = assembly.DefineDynamicModule("CollectibleThings")
            .DefineType("CollectibleThing", TypeAttributes.Public | TypeAttributes.Class, typeof(PublicThing))
            .CreateType();
        Assert.IsTrue(type.IsCollectible);

        var one = (PublicThing)Activator.CreateInstance(type)!;
        var same = (PublicThing)Activator.CreateInstance(type)!;
        var other = (PublicThing)Activator.CreateInstance(type)!;
        other.Value = 7;

        // Resolved through the base type.
        Assert.AreEqual(true, comparers.Equals(one, same, null));
        Assert.AreEqual(false, comparers.Equals(one, other, null));
        Assert.AreEqual(comparers.GetHashCode(one), comparers.GetHashCode(same));

        // A list of the type, and a type that a factory builds a comparer for.
        var listType = typeof(List<>).MakeGenericType(type);
        Assert.AreEqual(true, comparers.Equals(newList(one), newList(same), null));
        Assert.AreEqual(false, comparers.Equals(newList(one), newList(other), null));

        var pairType = typeof(KeyValuePair<,>).MakeGenericType(typeof(string), type);
        Assert.AreEqual(true, comparers.Equals(newPair(one), newPair(same), null));
        Assert.AreEqual(false, comparers.Equals(newPair(one), newPair(other), null));

        return new WeakReference(type);

        object newList(PublicThing thing)
        {
            var list = (System.Collections.IList)Activator.CreateInstance(listType)!;
            list.Add(thing);
            return list;
        }

        object newPair(PublicThing thing) => Activator.CreateInstance(pairType, "k", thing)!;
    }
}
