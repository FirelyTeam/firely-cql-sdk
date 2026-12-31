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
/// The signature of a function call must name exactly one definition of the function it calls, since the ELM-to-C#
/// compiler binds the call to the overload its signature names.
/// </summary>
[TestClass]
public class ElmSignatureCheckTest
{
    private const string Integer = "{urn:hl7-org:elm-types:r1}Integer";
    private const string Decimal = "{urn:hl7-org:elm-types:r1}Decimal";
    private const string String = "{urn:hl7-org:elm-types:r1}String";

    private static string Named(string name) => $$"""{ "type": "NamedTypeSpecifier", "name": "{{name}}" }""";

    private static string Function(string name, string operandType) =>
        $$"""{ "type": "FunctionDef", "name": "{{name}}", "operand": [ { "name": "x", "operandTypeSpecifier": {{Named(operandType)}} } ], "expression": { "type": "Null" } }""";

    private static string Call(string name, string signatureType, string? libraryName = null) =>
        $$"""{ "type": "FunctionRef", "name": "{{name}}", {{(libraryName is null ? "" : $"\"libraryName\": \"{libraryName}\", ")}}"signature": [ {{Named(signatureType)}} ], "operand": [ { "type": "Null" } ] }""";

    private static JsonObject Library(string id, string statements, string includes = "") =>
        ElmNormalizer.NormalizeLibraryJson($$"""
            { "library": { "identifier": { "id": "{{id}}", "version": "1.0.0" }, {{includes}} "statements": { "def": [ {{statements}} ] } } }
            """);

    private static IReadOnlyList<string> Problems(JsonObject library, params JsonObject[] others)
    {
        var byId = new[] { library }.Concat(others).ToDictionary(l => $"{(string)l["identifier"]!["id"]!}-1.0.0", l => l);
        return ElmSignatureCheck.Problems(library, $"{(string)library["identifier"]!["id"]!}-1.0.0", byId);
    }

    [TestMethod]
    public void A_Signature_That_Names_One_Overload_Is_Fine()
    {
        var library = Library("L", $$"""{{Function("F", Integer)}}, {{Function("F", String)}}, { "name": "X", "expression": {{Call("F", Integer)}} }""");

        Problems(library).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Signature_That_Names_No_Overload_Is_A_Problem()
    {
        var library = Library("L", $$"""{{Function("F", Integer)}}, { "name": "X", "expression": {{Call("F", Decimal)}} }""");

        Problems(library).Should().ContainSingle().Which.Should().Be("statements[X].expression: the call to F(Decimal) matches 0 definitions of F in L-1.0.0");
    }

    [TestMethod]
    public void A_Signature_That_Names_Two_Overloads_Is_A_Problem()
    {
        var library = Library("L", $$"""{{Function("F", Integer)}}, {{Function("F", Integer)}}, { "name": "X", "expression": {{Call("F", Integer)}} }""");

        Problems(library).Should().ContainSingle().Which.Should().EndWith("matches 2 definitions of F in L-1.0.0");
    }

    [TestMethod]
    public void A_Call_Into_An_Included_Library_Is_Checked_There()
    {
        var included = Library("Inc", Function("G", Integer));
        var includes = """ "includes": { "def": [ { "localIdentifier": "I", "path": "Inc", "version": "1.0.0" } ] }, """;

        Problems(Library("L", $$"""{ "name": "X", "expression": {{Call("G", Integer, "I")}} }""", includes), included).Should().BeEmpty();
        Problems(Library("L", $$"""{ "name": "X", "expression": {{Call("G", String, "I")}} }""", includes), included)
            .Should().ContainSingle().Which.Should().EndWith("matches 0 definitions of G in Inc-1.0.0");
    }

    [TestMethod]
    public void A_Call_Through_An_Include_Without_A_Version_Is_Checked_In_The_One_Library_Of_That_Name()
    {
        var included = Library("Inc", Function("G", Integer));
        var includes = """ "includes": { "def": [ { "localIdentifier": "I", "path": "Inc" } ] }, """;

        Problems(Library("L", $$"""{ "name": "X", "expression": {{Call("G", String, "I")}} }""", includes), included)
            .Should().ContainSingle().Which.Should().EndWith("matches 0 definitions of G in Inc-1.0.0");
    }

    [TestMethod]
    public void A_Call_In_A_Parameter_Default_Is_Checked()
    {
        var library = ElmNormalizer.NormalizeLibraryJson($$"""
            { "library": { "identifier": { "id": "L", "version": "1.0.0" },
              "parameters": { "def": [ { "name": "P", "default": {{Call("F", Decimal)}} } ] },
              "statements": { "def": [ {{Function("F", Integer)}} ] } } }
            """);

        Problems(library).Should().ContainSingle().Which.Should().StartWith("parameters[P].default: the call to F(Decimal)");
    }

    [TestMethod]
    public void The_Census_Reports_A_Wrong_Signature_Under_Its_Library()
    {
        var good = $$"""{ "library": { "identifier": { "id": "A", "version": "1.0.0" }, "statements": { "def": [ {{Function("F", Integer)}}, { "name": "X", "expression": {{Call("F", Integer)}} } ] } } }""";
        var bad = $$"""{ "library": { "identifier": { "id": "B", "version": "1.0.0" }, "statements": { "def": [ {{Function("F", Integer)}}, { "name": "X", "expression": {{Call("F", String)}} } ] } } }""";

        var checks = TranslatorCensusTest.CheckLibraries(
            [CensusGateTest.Clean("A-1.0.0", good), CensusGateTest.Clean("B-1.0.0", bad)], _ => []);

        checks.Failures.Should().ContainSingle().Which.Id.Should().Be("B-1.0.0");
        checks.Failures[0].Problems.Should().ContainSingle().Which.Should().StartWith("signature: statements[X].expression: the call to F(String)");
    }

    [TestMethod]
    public void An_Include_Without_A_Version_Does_Not_Match_A_Library_Whose_Name_Continues_With_A_Dash()
    {
        var included = Library("Common", Function("G", Integer));
        var other = ElmNormalizer.NormalizeLibraryJson($$"""
            { "library": { "identifier": { "id": "Common-Extras", "version": "1.0.0" }, "statements": { "def": [ {{Function("G", Integer)}} ] } } }
            """);
        var library = Library("L", $$"""{ "name": "X", "expression": {{Call("G", String, "I")}} }""",
            """ "includes": { "def": [ { "localIdentifier": "I", "path": "Common" } ] }, """);
        var byId = new Dictionary<string, JsonObject> { ["L-1.0.0"] = library, ["Common-1.0.0"] = included, ["Common-Extras-1.0.0"] = other };

        ElmSignatureCheck.Problems(library, "L-1.0.0", byId)
            .Should().ContainSingle().Which.Should().EndWith("matches 0 definitions of G in Common-1.0.0");
    }

    [TestMethod]
    public void The_Calls_Checked_And_Skipped_Are_Counted()
    {
        var includes = """ "includes": { "def": [ { "localIdentifier": "I", "path": "Elsewhere", "version": "1.0.0" } ] }, """;
        var noSignature = """{ "type": "FunctionRef", "name": "F", "operand": [ { "type": "Null" } ] }""";
        var library = Library("L", $$"""
            {{Function("F", Integer)}},
            { "name": "X", "expression": {{Call("F", Integer)}} },
            { "name": "Y", "expression": {{noSignature}} },
            { "name": "Z", "expression": {{Call("G", Integer, "I")}} }
            """, includes);

        var result = ElmSignatureCheck.Check(library, "L-1.0.0", new Dictionary<string, JsonObject> { ["L-1.0.0"] = library });

        result.Should().BeEquivalentTo(new { Problems = Array.Empty<string>(), Checked = 1, SkippedWithoutSignature = 1, SkippedOutsideCorpus = 1 });
    }

    [TestMethod]
    public void A_Call_Into_A_Library_Outside_The_Corpus_Or_Without_A_Signature_Is_Not_Checked()
    {
        var includes = """ "includes": { "def": [ { "localIdentifier": "I", "path": "Elsewhere", "version": "1.0.0" } ] }, """;
        var noSignature = """{ "type": "FunctionRef", "name": "F", "operand": [ { "type": "Null" } ] }""";

        Problems(Library("L", $$"""{ "name": "X", "expression": {{Call("G", Integer, "I")}} }""", includes)).Should().BeEmpty();
        Problems(Library("L", $$"""{ "name": "X", "expression": {{noSignature}} }""")).Should().BeEmpty();
    }
}
