/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Test.ElmComparison;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// The census's known-parity gate: every statement a known-parity file lists must be compared with its reference ELM,
/// and match it.
/// </summary>
[TestClass]
public class KnownParityTest
{
    private static readonly Divergence ADivergence = new(DivergenceKind.ValueDifference, "statements[B].expression.value", "\"1\" vs \"2\"");

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Divergence>> ByStatement = new Dictionary<string, IReadOnlyList<Divergence>>
    {
        ["L-1.0.0|A"] = [],
        ["L-1.0.0|B"] = [ADivergence],
        ["L-1.0.0|C"] = [],
    };

    private static readonly IReadOnlyDictionary<string, string> NoErrors = new Dictionary<string, string>();

    [TestMethod]
    public void A_Listed_Statement_That_Matches_Passes()
    {
        TranslatorCensusTest.CheckParity(["L-1.0.0|A", "L-1.0.0|C"], ByStatement, NoErrors).Failures.Should().BeEmpty();
    }

    [TestMethod]
    public void A_Listed_Statement_That_Diverges_Fails_With_Its_First_Divergence()
    {
        TranslatorCensusTest.CheckParity(["L-1.0.0|A", "L-1.0.0|B"], ByStatement, NoErrors).Failures
            .Should().ContainSingle().Which.Should().Be($"L-1.0.0|B: {ADivergence}");
    }

    [TestMethod]
    public void A_Listed_Statement_That_Is_Not_Compared_Fails()
    {
        TranslatorCensusTest.CheckParity(["M-1.0.0|A"], ByStatement, NoErrors).Failures
            .Should().ContainSingle().Which.Should().StartWith("M-1.0.0|A: not compared");
    }

    [TestMethod]
    public void A_Listed_Statement_Of_A_Library_Whose_Comparison_Threw_Fails_With_The_Exception()
    {
        var errors = new Dictionary<string, string> { ["M-1.0.0"] = "InvalidOperationException: boom" };

        TranslatorCensusTest.CheckParity(["M-1.0.0|A"], ByStatement, errors).Failures
            .Should().ContainSingle().Which.Should().Be("M-1.0.0|A: the comparison of its library threw InvalidOperationException: boom");
    }

    [TestMethod]
    public void A_Matching_Statement_That_Is_Not_Listed_Is_Counted_As_Promoted()
    {
        TranslatorCensusTest.CheckParity(["L-1.0.0|A"], ByStatement, NoErrors).Promoted.Should().Be(1);
    }

    [TestMethod]
    public void Definitions_Outside_The_Statements_Are_Keyed_By_Their_Section()
    {
        // A parameter is gated on its own, so a divergence in the library's own attributes does not take it out.
        var byDefinition = ElmStructuralDiff.CompareByDefinition(
            ElmNormalizer.NormalizeLibraryJson("""{ "library": { "identifier": { "id": "L", "system": "" }, "parameters": { "def": [ { "name": "Measurement Period" } ] } } }"""),
            ElmNormalizer.NormalizeLibraryJson("""{ "library": { "identifier": { "id": "L" }, "parameters": { "def": [ { "name": "Measurement Period" } ] } } }"""));

        byDefinition.Keys.Should().BeEquivalentTo([ElmStructuralDiff.LibraryKey, "parameter:Measurement Period"]);
        byDefinition["parameter:Measurement Period"].Should().BeEmpty();
        byDefinition[ElmStructuralDiff.LibraryKey].Should().ContainSingle();
    }
}
