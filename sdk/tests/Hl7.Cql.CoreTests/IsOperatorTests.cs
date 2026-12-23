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
/// Tests for <see cref="ICqlOperators.Is{T}"/>, the run-time type test for list and interval types. §9.B, Is: true
/// when the run-time type of the argument is the tested type or derived from it. Developer's Guide, Types,
/// Subtyping: every type is a subtype of Any, and List and Interval are covariant in their element and point types.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class IsOperatorTests
{
    private static ICqlOperators Operators() => FhirCqlContext.WithDataSource().Operators;

    private static CqlInterval<int?> IntegerInterval => new(1, 2, true, true);

    [TestMethod]
    public void IntervalOfInteger_IsIntervalOfAny() =>
        Assert.AreEqual(true, Operators().Is<CqlInterval<object>>(IntervalOfIntegerAsObject()));

    [TestMethod]
    public void IntervalOfInteger_IsIntervalOfInteger() =>
        Assert.AreEqual(true, Operators().Is<CqlInterval<int?>>(IntervalOfIntegerAsObject()));

    [TestMethod]
    public void IntervalOfInteger_IsNotIntervalOfDecimal() =>
        Assert.AreEqual(false, Operators().Is<CqlInterval<decimal?>>(IntervalOfIntegerAsObject()));

    [TestMethod]
    public void ListOfInteger_IsListOfAny() =>
        Assert.AreEqual(true, Operators().Is<IEnumerable<object>>(new List<int?> { 1, 2 }));

    [TestMethod]
    public void ListOfInteger_IsNotListOfString() =>
        Assert.AreEqual(false, Operators().Is<IEnumerable<string>>(new List<int?> { 1, 2 }));

    [TestMethod]
    public void ListOfIntervalOfInteger_IsListOfIntervalOfAny() =>
        Assert.AreEqual(true, Operators().Is<IEnumerable<CqlInterval<object>>>(new List<CqlInterval<int?>> { IntegerInterval }));

    [TestMethod]
    public void ListOfAny_IsNotListOfInteger() =>
        Assert.AreEqual(false, Operators().Is<IEnumerable<int?>>(new List<object> { 1, "a" }));

    /// <summary>A string is a sequence of characters to .NET, but not a list to CQL.</summary>
    [TestMethod]
    public void String_IsNotListOfAny() =>
        Assert.AreEqual(false, Operators().Is<IEnumerable<object>>("abc"));

    /// <summary>A byte array is the .NET value of a FHIR base64Binary, which CQL sees as a String.</summary>
    [TestMethod]
    public void ByteArray_IsNotListOfAny() =>
        Assert.AreEqual(false, Operators().Is<IEnumerable<object>>(new byte[] { 1 }));

    [TestMethod]
    public void Dictionary_IsNotListOfAny() =>
        Assert.AreEqual(false, Operators().Is<IEnumerable<object>>(new Dictionary<string, int> { ["a"] = 1 }));

    [TestMethod]
    public void FhirPrimitive_IsNotListOfAny() =>
        Assert.AreEqual(false, Operators().Is<IEnumerable<object>>(new Hl7.Fhir.Model.FhirString("abc")));

    [TestMethod]
    public void LazilyProducedList_IsListOfAny() =>
        Assert.AreEqual(true, Operators().Is<IEnumerable<object>>(new[] { 1, 2, 3 }.Select(i => (int?)i).Where(i => i > 1)));

    [TestMethod]
    public void EmptyListOfInteger_IsListOfAny() =>
        Assert.AreEqual(true, Operators().Is<IEnumerable<object>>(new List<int?>()));

    [TestMethod]
    public void ListOfFhirElements_IsListOfAny() =>
        Assert.AreEqual(true, Operators().Is<IEnumerable<object>>(new List<Hl7.Fhir.Model.HumanName> { new() }));

    [TestMethod]
    public void Integer_IsNotIntervalOfAny() =>
        Assert.AreEqual(false, Operators().Is<CqlInterval<object>>(5));

    [TestMethod]
    public void Null_IsNotListOfAny() =>
        Assert.AreEqual(false, Operators().Is<IEnumerable<object>>(null));

    /// <summary>Contexts that share a type resolver share the subtype answers, so a later context gives the same ones.</summary>
    [TestMethod]
    public void LaterContext_GivesTheSameAnswers()
    {
        for (var context = 0; context < 3; context++)
        {
            var operators = Operators();
            Assert.AreEqual(true, operators.Is<CqlInterval<object>>(IntervalOfIntegerAsObject()));
            Assert.AreEqual(false, operators.Is<CqlInterval<decimal?>>(IntervalOfIntegerAsObject()));
            Assert.AreEqual(true, operators.Is<IEnumerable<object>>(new List<int?> { 1, 2 }));
            Assert.AreEqual(false, operators.Is<IEnumerable<object>>("abc"));
        }
    }

    [TestMethod]
    public void ContextsOnSeveralThreads_GiveTheSameAnswers() =>
        Parallel.For(0, 64, _ =>
        {
            var operators = Operators();
            Assert.AreEqual(true, operators.Is<IEnumerable<CqlInterval<object>>>(new List<CqlInterval<long?>> { new(1L, 2L, true, true) }));
            Assert.AreEqual(false, operators.Is<IEnumerable<CqlInterval<object>>>(new List<long?> { 1L }));
        });

    private static object IntervalOfIntegerAsObject() => IntegerInterval;
}
