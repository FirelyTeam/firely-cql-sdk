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

namespace CoreTests;

/// <summary>
/// Regression tests for the string operators (<c>Combine</c>, <c>ToChars</c>): the values they return per spec §9.B.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class StringOperatorTests
{
    private static ICqlOperators Operators() => FhirCqlContext.WithDataSource().Operators;

    #region Combine

    /// <summary>
    /// Spec §9.B, Combine: "If the source argument is null, or the source list is empty, the result is null." An
    /// empty source is therefore null rather than the empty string, whether or not a separator is supplied.
    /// </summary>
    [TestMethod]
    public void Combine_EmptySource_IsNull()
    {
        Assert.IsNull(Operators().Combine(Array.Empty<string>(), null));
    }

    [TestMethod]
    public void Combine_EmptySourceWithSeparator_IsNull()
    {
        Assert.IsNull(Operators().Combine(Array.Empty<string>(), ";"));
    }

    [TestMethod]
    public void Combine_NullSource_IsNull()
    {
        var operators = Operators();

        Assert.IsNull(operators.Combine(null!, null));
        Assert.IsNull(operators.Combine(null!, ";"));
    }

    /// <summary>
    /// Spec §9.B: <c>Combine({ 'A', 'B', 'C' })</c> is <c>'ABC'</c> — without a separator the elements are
    /// concatenated as they are.
    /// </summary>
    [TestMethod]
    public void Combine_WithoutSeparator_ConcatenatesTheElements()
    {
        Assert.AreEqual("abc", Operators().Combine(["a", "b", "c"], null));
    }

    /// <summary>
    /// Spec §9.B: <c>Combine({ 'A', 'B', 'C' }, ' ')</c> is <c>'A B C'</c> — the separator goes between the
    /// elements, not before the first or after the last.
    /// </summary>
    [TestMethod]
    public void Combine_WithSeparator_PutsTheSeparatorBetweenTheElements()
    {
        Assert.AreEqual("a;b;c", Operators().Combine(["a", "b", "c"], ";"));
    }

    /// <summary>
    /// Spec §9.B, Combine: "For consistency with aggregate operator behavior, null elements in the input list are
    /// ignored." A null element contributes neither its own text nor a separator, so it leaves no trace in the
    /// result.
    /// </summary>
    [TestMethod]
    public void Combine_NullElementBetweenElements_IsIgnored()
    {
        Assert.AreEqual("a,b", Operators().Combine(["a", null!, "b"], ","));
    }

    /// <summary>
    /// Spec §9.B: <c>Combine({ 'A', 'B', 'C', null })</c> is <c>'ABC'</c>.
    /// </summary>
    [TestMethod]
    public void Combine_TrailingNullElementWithoutSeparator_IsIgnored()
    {
        Assert.AreEqual("abc", Operators().Combine(["a", "b", "c", null!], null));
    }

    /// <summary>
    /// An ignored null at either end leaves no leading or trailing separator behind.
    /// </summary>
    [TestMethod]
    public void Combine_NullElementAtEitherEnd_IsIgnored()
    {
        var operators = Operators();

        Assert.AreEqual("a", operators.Combine([null!, "a"], "-"));
        Assert.AreEqual("a", operators.Combine(["a", null!], "-"));
    }

    /// <summary>
    /// With every element ignored there is nothing left to combine, which is null - the same answer the aggregate
    /// operators give for a list holding no non-null element.
    /// </summary>
    [TestMethod]
    public void Combine_AllElementsNull_IsNull()
    {
        var operators = Operators();

        Assert.IsNull(operators.Combine([null!, null!], null));
        Assert.IsNull(operators.Combine([null!], ","));
    }

    /// <summary>
    /// An empty string is an element, not a null, so it is combined like any other and keeps its separators.
    /// </summary>
    [TestMethod]
    public void Combine_EmptyStringElement_KeepsItsSeparators()
    {
        Assert.AreEqual("a,,b", Operators().Combine(["a", "", "b"], ","));
    }

    /// <summary>
    /// A single element has nothing to separate it from, so it comes back unchanged with or without a separator.
    /// </summary>
    [TestMethod]
    public void Combine_SingleElement_IsThatElement()
    {
        var operators = Operators();

        Assert.AreEqual("a", operators.Combine(["a"], null));
        Assert.AreEqual("a", operators.Combine(["a"], ";"));
    }

    #endregion

    #region ToChars

    /// <summary>
    /// Logical specification, ToChars: one string for each character, in order. A character is a Unicode code
    /// point, so a surrogate pair is one character, not two halves that are not valid strings on their own.
    /// </summary>
    [TestMethod]
    public void ToChars_KeepsASurrogatePairTogether()
    {
        CollectionAssert.AreEqual(new[] { "a", "😀", "b" }, Operators().ToChars("a😀b")!.ToArray());
    }

    [TestMethod]
    public void ToChars_EmptyString_IsAnEmptyList()
    {
        Assert.AreEqual(0, Operators().ToChars("")!.Count());
    }

    [TestMethod]
    public void ToChars_Null_IsNull()
    {
        Assert.IsNull(Operators().ToChars(null));
    }

    #endregion

    #region Matches

    /// <summary>
    /// §9.B Matches: regular expressions "use partial matching", and "the start/end of line markers ^ and $ can be
    /// used to match the entire string".
    /// </summary>
    [TestMethod]
    [DataRow("abc", "b", true, DisplayName = "a pattern matching part of the string")]
    [DataRow("abc", "^b$", false, DisplayName = "an anchored pattern matching only part of the string")]
    [DataRow("abc", "^abc$", true, DisplayName = "an anchored pattern matching the whole string")]
    [DataRow("1,2three", @"\d,\d\w+", true, DisplayName = "the Reference's MatchesTrue")]
    [DataRow("1,2three", @"^\w+$", false, DisplayName = "the Reference's MatchesFalse")]
    [DataRow("http://fhir.org/guides/cqf/common/Library/FHIR-ModelInfo|4.0.1", "Library", true, DisplayName = "the Reference's MatchesTrue2")]
    [DataRow("abc", "B", false, DisplayName = "case-sensitive")]
    public void Matches_UsesPartialMatching(string argument, string pattern, bool expected) =>
        Assert.AreEqual(expected, Operators().Matches(argument, pattern));

    [TestMethod]
    public void Matches_OfANullArgument_IsNull()
    {
        Assert.IsNull(Operators().Matches(null!, "a"));
        Assert.IsNull(Operators().Matches("a", null!));
    }

    #endregion
}
