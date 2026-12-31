/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.Json.Nodes;
using Hl7.Cql.CqlToElm.Test.ElmComparison;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// Each known difference between this translator's ELM and the reference ELM, shown in both shapes, as listed in
/// <c>ElmComparison/README.md</c>. A known difference is rewritten on both sides before they are compared.
/// </summary>
[TestClass]
public class KnownDifferencesTest
{
    private static JsonObject Library(string statementExpression) => ElmNormalizer.NormalizeLibrary(JsonNode.Parse($$"""
        {
          "identifier": { "id": "L", "version": "1.0.0" },
          "statements": { "def": [ { "name": "X", "expression": {{statementExpression}} } ] }
        }
        """)!.AsObject());

    private static string Named(string name) => $$"""{ "type": "NamedTypeSpecifier", "name": "{http://hl7.org/fhir}{{name}}" }""";

    private static string Choice(params string[] names) => $$"""{ "type": "ChoiceTypeSpecifier", "choice": [ {{string.Join(", ", names.Select(Named))}} ] }""";

    private static string Effective(string type) =>
        $$"""{ "type": "Property", "path": "effective", "source": { "type": "AliasRef", "name": "O" }, "resultTypeSpecifier": {{type}} }""";

    private static string Call(string argument) =>
        $$"""{ "type": "FunctionRef", "name": "Normalize Interval", "libraryName": "Global", "operand": [ {{argument}} ] }""";

    private static IReadOnlyList<Divergence> Compare(string actual, string reference) =>
        ElmStructuralDiff.Compare(KnownDifferences.Apply(Library(actual)), KnownDifferences.Apply(Library(reference)));

    [TestMethod]
    public void A_Cast_To_A_Wider_Choice_Is_The_Same_As_No_Cast()
    {
        // This translator casts Observation.effective to the wider choice type of the function's operand; the reference
        // passes it as it is. The cast always succeeds and leaves the value as it is.
        var effective = Effective(Choice("dateTime", "Period", "Timing", "instant"));
        var cast = $$"""{ "type": "As", "operand": {{effective}}, "asTypeSpecifier": {{Choice("dateTime", "Period", "Timing", "instant", "string", "Age", "Range")}} }""";

        ElmStructuralDiff.Compare(Library(Call(cast)), Library(Call(effective))).Should().NotBeEmpty();
        Compare(Call(cast), Call(effective)).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Cast_To_The_Same_Type_Is_The_Same_As_No_Cast()
    {
        var effective = Effective(Named("Period"));
        var cast = $$"""{ "type": "As", "operand": {{effective}}, "asTypeSpecifier": {{Named("Period")}} }""";

        Compare(Call(cast), Call(effective)).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Cast_To_Any_Is_The_Same_As_No_Cast()
    {
        // Every type is a subtype of System.Any.
        var effective = Effective(Named("Period"));
        var cast = $$"""{ "type": "As", "operand": {{effective}}, "asTypeSpecifier": { "type": "NamedTypeSpecifier", "name": "{urn:hl7-org:elm-types:r1}Any" } }""";

        Compare(Call(cast), Call(effective)).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Cast_That_Widens_Another_Cast_Without_A_Result_Type_Is_The_Same_As_That_Cast()
    {
        // The reference translator writes no result type on a cast it inserts itself; the inner cast's type is the
        // type it casts to, which the outer cast only widens.
        var inner = $$"""{ "type": "As", "operand": {{Effective(Choice("dateTime", "Period"))}}, "asTypeSpecifier": {{Named("Period")}} }""";
        var outer = $$"""{ "type": "As", "operand": {{inner}}, "asTypeSpecifier": {{Choice("Period", "Range")}} }""";

        ElmStructuralDiff.Compare(Library(Call(outer)), Library(Call(inner))).Should().NotBeEmpty();
        Compare(Call(outer), Call(inner)).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Cast_That_Narrows_Another_Cast_Without_A_Result_Type_Is_Kept()
    {
        // The inner cast's type is the choice it casts to; a cast to one of its alternatives can fail.
        var inner = $$"""{ "type": "As", "operand": {{Effective(Choice("dateTime", "Period", "Range"))}}, "asTypeSpecifier": {{Choice("Period", "Range")}} }""";
        var outer = $$"""{ "type": "As", "operand": {{inner}}, "asTypeSpecifier": {{Named("Period")}} }""";

        Compare(Call(outer), Call(inner)).Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ConversionPlacement);
    }

    [TestMethod]
    public void A_Cast_Is_Applied_To_The_Reference_Side_Too()
    {
        // Either translator writes the widening cast in some places and not in others.
        var effective = Effective(Named("Period"));
        var cast = $$"""{ "type": "As", "operand": {{effective}}, "asTypeSpecifier": {{Choice("Period", "Range")}} }""";

        ElmStructuralDiff.Compare(Library(Call(effective)), Library(Call(cast))).Should().NotBeEmpty();
        Compare(Call(effective), Call(cast)).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Cast_To_A_Narrower_Type_Is_Kept()
    {
        // A cast to one alternative of a choice can fail, so it means something.
        var effective = Effective(Choice("dateTime", "Period"));
        var cast = $$"""{ "type": "As", "operand": {{effective}}, "asTypeSpecifier": {{Named("Period")}} }""";

        Compare(Call(cast), Call(effective)).Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ConversionPlacement);
    }

    [TestMethod]
    public void A_Strict_Cast_Is_Kept()
    {
        var effective = Effective(Named("Period"));
        var cast = $$"""{ "type": "As", "strict": true, "operand": {{effective}}, "asTypeSpecifier": {{Named("Period")}} }""";

        Compare(Call(cast), Call(effective)).Should().ContainSingle();
    }
}
