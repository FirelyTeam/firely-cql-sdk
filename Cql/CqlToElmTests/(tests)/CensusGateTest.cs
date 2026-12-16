/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Test.ElmComparison;
using static Hl7.Cql.CqlToElm.Test.TranslatorCensusTest;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// The census's ELM gate, from translated ELM and reference ELM to the failures it reports, through the same functions
/// the census calls: the independent checkers, the comparison with the reference ELM and the gate decision.
/// </summary>
[TestClass]
public class CensusGateTest
{
    private const string Integer = "{urn:hl7-org:elm-types:r1}Integer";
    private const string String = "{urn:hl7-org:elm-types:r1}String";

    private static readonly CensusCorpus Gated = new("gated", "cql", [], ReferenceElmDirectory: "elm", ReferenceTranslatorVersion: "5.0.0");

    /// <summary>
    /// A clean translation result with the given ELM.
    /// </summary>
    internal static LibraryResult Clean(string id, string elmJson) => new(id, Outcome.Clean, [], 0, ElmJson: elmJson);

    private static string Info(string version) =>
        $$"""[ { "type": "CqlToElmInfo", "translatorVersion": "{{version}}", "translatorOptions": "EnableLocators,EnableResultTypes", "signatureLevel": "All" } ]""";

    private static string LibraryJson(string statements, string version = "5.0.0") =>
        $$"""{ "library": { "identifier": { "id": "L", "version": "1.0.0" }, "annotation": {{Info(version)}}, "statements": { "def": [ {{statements}} ] } } }""";

    private static string Function(string name, string operandType, string body = """{ "type": "Null" }""") =>
        $$"""{ "type": "FunctionDef", "name": "{{name}}", "operand": [ { "name": "x", "operandTypeSpecifier": { "type": "NamedTypeSpecifier", "name": "{{operandType}}" } } ], "expression": {{body}} }""";

    private static string Call(string name, string signatureType) =>
        $$"""{ "type": "FunctionRef", "name": "{{name}}", "signature": [ { "type": "NamedTypeSpecifier", "name": "{{signatureType}}" } ], "operand": [ { "type": "Null" } ] }""";

    /// <summary>
    /// Runs the gate over one library, as the census does: the checkers, the comparison and the gate decision.
    /// </summary>
    private static IReadOnlyList<string> Gate(CensusCorpus corpus, string actual, string reference, IReadOnlyList<string>? baseline)
    {
        IReadOnlyList<LibraryResult> results = [Clean("L-1.0.0", actual)];
        var checks = CheckLibraries(results, _ => []);
        var comparison = CompareWithReference(corpus, results, checks.NormalizedById,
            new ReferenceIndex(new Dictionary<string, Func<string>> { ["L-1.0.0"] = () => reference }, []));
        return ElmGateFailures(corpus, comparison, checks.Failures, 1, baseline);
    }

    [TestMethod]
    public void A_Library_That_Matches_Every_Listed_Statement_Passes()
    {
        var library = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""");

        Gate(Gated, library, library, ["L-1.0.0|(library)", "L-1.0.0|X"]).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Matching_Statement_That_Is_Not_Listed_Fails()
    {
        var library = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""");

        Gate(Gated, library, library, ["L-1.0.0|(library)"]).Should().ContainSingle()
            .Which.Should().Contain("1 definitions now match").And.Contain("Copy the candidate gated.known-parity.txt");
    }

    [TestMethod]
    public void A_Listed_Statement_That_Diverges_Fails()
    {
        var actual = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""");
        var reference = LibraryJson("""{ "name": "X", "expression": { "type": "Literal", "valueType": "{urn:hl7-org:elm-types:r1}Integer", "value": "1" } }""");

        Gate(Gated, actual, reference, ["L-1.0.0|(library)", "L-1.0.0|X"]).Should().ContainSingle()
            .Which.Should().Contain("no longer match").And.Contain("L-1.0.0|X: ");
    }

    [TestMethod]
    public void A_Wrong_Signature_Fails_The_Gate()
    {
        // Both sides write the same wrong signature, so only the signature check can see it.
        var library = LibraryJson($$"""{{Function("F", Integer)}}, { "name": "X", "expression": {{Call("F", String)}} }""");

        Gate(Gated, library, library, ["L-1.0.0|(library)", "L-1.0.0|F(Integer)", "L-1.0.0|X"]).Should().ContainSingle()
            .Which.Should().Contain("the ELM of 1 of 1 clean libraries");
    }

    [TestMethod]
    public void A_Reference_From_Another_Translator_Version_Fails()
    {
        var actual = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""");
        var reference = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""", version: "4.0.0");

        Gate(Gated, actual, reference, ["L-1.0.0|(library)", "L-1.0.0|X"]).Should().ContainSingle()
            .Which.Should().Contain("the reference ELM was regenerated").And.Contain("L-1.0.0: translator 4.0.0");
    }

    [TestMethod]
    public void A_Gated_Corpus_Without_A_Translator_Version_Fails()
    {
        var library = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""", version: "4.0.0");

        Gate(Gated with { ReferenceTranslatorVersion = null }, library, library, ["L-1.0.0|(library)", "L-1.0.0|X"]).Should().ContainSingle()
            .Which.Should().Contain("must set ReferenceTranslatorVersion");
    }

    [TestMethod]
    public void A_Missing_Known_Parity_File_Fails()
    {
        var library = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""");

        Gate(Gated, library, library, null).Should().ContainSingle().Which.Should().Contain("is missing from Input/Census");
    }

    [TestMethod]
    public void Two_Definitions_Sharing_A_Parity_Key_Fail_When_Either_Diverges()
    {
        // F(fhir.Encounter) and F(qicore.Encounter) are both named F(Encounter) in the known-parity file.
        const string fhir = "{http://hl7.org/fhir}Encounter";
        const string qicore = "{http://hl7.org/fhir/us/qicore}Encounter";
        const string one = """{ "type": "Literal", "valueType": "{urn:hl7-org:elm-types:r1}Integer", "value": "1" }""";
        var actual = LibraryJson($"{Function("F", fhir)}, {Function("F", qicore)}");
        var reference = LibraryJson($"{Function("F", fhir)}, {Function("F", qicore, one)}");

        Gate(Gated, actual, reference, ["L-1.0.0|(library)", "L-1.0.0|F(Encounter)"]).Should().ContainSingle()
            .Which.Should().Contain("L-1.0.0|F(Encounter): ");
    }

    [TestMethod]
    public void Divergences_Added_Under_A_Key_That_Is_Already_Present_Are_Merged()
    {
        var first = new Divergence(DivergenceKind.ValueDifference, "statements[X].expression.value", "\"1\" vs \"2\"");
        var second = new Divergence(DivergenceKind.MissingNode, "statements[X].expression", "absent vs Null");
        var byStatement = new Dictionary<string, IReadOnlyList<Divergence>> { ["L-1.0.0|X"] = [first] };

        AddByStatement(byStatement, "L-1.0.0", new Dictionary<string, IReadOnlyList<Divergence>> { ["X"] = [second], ["Y"] = [] });

        byStatement["L-1.0.0|X"].Should().Equal(first, second);
        byStatement["L-1.0.0|Y"].Should().BeEmpty();
    }

    [TestMethod]
    public void A_Library_That_Cannot_Be_Normalized_Is_A_Check_Failure()
    {
        var checks = CheckLibraries([Clean("L-1.0.0", """{ "notALibrary": {} }""")], _ => []);

        checks.Failures.Should().ContainSingle().Which.Problems.Should().ContainSingle()
            .Which.Should().StartWith("normalize: InvalidOperationException:");
        ElmGateFailures(new CensusCorpus("plain", "cql", []), null, checks.Failures, 1, null).Should().ContainSingle()
            .Which.Should().Contain("the ELM of 1 of 1 clean libraries");
    }

    [TestMethod]
    public void A_Confidential_Failure_Names_No_Library()
    {
        var checks = CheckLibraries([Clean("Licensed-1.0.0", """{ "notALibrary": {} }""")], _ => []);

        ElmGateFailures(new CensusCorpus("licensed", "cql", [], Confidential: true), null, checks.Failures, 1, null).Should().ContainSingle()
            .Which.Should().NotContain("Licensed");
    }

    private static readonly CensusCorpus Confidential = new("licensed", "cql", [], Confidential: true);
    private static readonly CensusCorpus Public = new("public", "cql", []);

    private static IReadOnlyList<LibraryResult> TranslationResults() =>
    [
        new("Secret-1.0.0", Outcome.Errors, ["Secret message"], 0),
        new("Hidden-1.0.0", Outcome.Clean, [], 0),
    ];

    private static IReadOnlyList<CompileResult> CompileResults() =>
    [
        new("Secret-1.0.0", CompileOutcome.Failed, "Secret detail"),
        new("Hidden-1.0.0", CompileOutcome.Compiled),
    ];

    [TestMethod]
    public void A_Confidential_Known_Pass_Check_Names_No_Library()
    {
        var check = KnownPassCheck(Confidential, TranslationResults(), ["Secret-1.0.0"], "local-report.txt");

        check.Failure.Should().Contain("1 libraries").And.Contain("local-report.txt").And.NotContain("Secret");
        check.Warnings.Should().ContainSingle().Which.Should().Contain("1 libraries").And.NotContain("Hidden");
    }

    [TestMethod]
    public void A_Public_Known_Pass_Check_Names_The_Libraries()
    {
        var check = KnownPassCheck(Public, TranslationResults(), ["Secret-1.0.0"], "local-report.txt");

        check.Failure.Should().Contain("Secret-1.0.0: Errors");
        check.Warnings.Should().ContainSingle().Which.Should().Contain("Hidden-1.0.0");
    }

    [TestMethod]
    public void A_Confidential_Known_Compile_Check_Names_No_Library()
    {
        var check = KnownCompileCheck(Confidential, CompileResults(), ["Secret-1.0.0"], "local-report.txt");

        check.Failure.Should().Contain("1 libraries").And.Contain("local-report.txt").And.NotContain("Secret");
        check.Warnings.Should().ContainSingle().Which.Should().Contain("1 libraries").And.NotContain("Hidden");
    }

    [TestMethod]
    public void A_Public_Known_Compile_Check_Names_The_Libraries()
    {
        var check = KnownCompileCheck(Public, CompileResults(), ["Secret-1.0.0"], "local-report.txt");

        check.Failure.Should().Contain("Secret-1.0.0: Failed: Secret detail");
        check.Warnings.Should().ContainSingle().Which.Should().Contain("Hidden-1.0.0");
    }

    [TestMethod]
    public void A_Baseline_Directory_Is_Read_From_The_Repository_Root()
    {
        var root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "repo"));
        var corpus = Confidential with { BaselineDirectory = "submodules/corpus/Census" };

        corpus.BaselinePath(root, corpus.BaselineFileName).Should().Be(Path.Combine(root.FullName, "submodules/corpus/Census", "licensed.known-pass.txt"));
        corpus.BaselineLocation.Should().Be("submodules/corpus/Census");
        Public.BaselinePath(root, Public.BaselineFileName).Should().Be(Path.Combine(AppContext.BaseDirectory, "Input", "Census", "public.known-pass.txt"));
    }

    [TestMethod]
    public void A_Confidential_Parity_Failure_Names_No_Definition()
    {
        var actual = LibraryJson("""{ "name": "Secret definition", "expression": { "type": "Null" } }""");
        var reference = LibraryJson("""{ "name": "Secret definition", "expression": { "type": "Literal", "valueType": "{urn:hl7-org:elm-types:r1}Integer", "value": "1" } }""");
        var confidential = Gated with { Confidential = true };

        Gate(confidential, actual, reference, ["L-1.0.0|(library)", "L-1.0.0|Secret definition"]).Should().ContainSingle()
            .Which.Should().Contain("no longer match").And.Contain("1 statements").And.NotContain("Secret").And.NotContain("L-1.0.0");
    }

    /// <summary>
    /// Runs the gate over library <c>L</c>, as the census does, with the reference ELM indexed from a directory holding
    /// the given files, by their path in it.
    /// </summary>
    private static IReadOnlyList<string> GateWithReferenceFiles(CensusCorpus corpus, string actual, params (string Path, string Json)[] files)
    {
        var directory = Directory.CreateTempSubdirectory("census-reference-");
        try
        {
            foreach (var (path, json) in files)
            {
                var file = new FileInfo(Path.Combine(directory.FullName, path));
                file.Directory!.Create();
                File.WriteAllText(file.FullName, json);
            }

            IReadOnlyList<LibraryResult> results = [Clean("L-1.0.0", actual)];
            var checks = CheckLibraries(results, _ => []);
            var comparison = CompareWithReference(corpus, results, checks.NormalizedById, IndexReferenceElm(directory));
            return ElmGateFailures(corpus, comparison, checks.Failures, 1, ["L-1.0.0|(library)", "L-1.0.0|X"]);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static readonly string MatchingLibrary = LibraryJson("""{ "name": "X", "expression": { "type": "Null" } }""");

    [TestMethod]
    public void A_Reference_Directory_With_One_File_Per_Library_Passes()
    {
        GateWithReferenceFiles(Gated, MatchingLibrary, ("L.json", MatchingLibrary)).Should().BeEmpty();
    }

    [TestMethod]
    public void Two_Reference_Files_Declaring_One_Library_Fail_And_Neither_Is_Compared()
    {
        var failures = GateWithReferenceFiles(Gated, MatchingLibrary, ("b/L.json", MatchingLibrary), ("a/L-copy.json", MatchingLibrary));

        failures.Should().Contain(f => f.Contains("reference ELM files cannot be read") && f.Contains("L-1.0.0: declared by 2 files: a/L-copy.json, b/L.json"));
        failures.Should().Contain(f => f.Contains("no longer match") && f.Contains("not compared"));
    }

    [TestMethod]
    public void A_Reference_File_Is_Found_Whatever_The_Case_Of_Its_Extension()
    {
        GateWithReferenceFiles(Gated, MatchingLibrary, ("L.json", MatchingLibrary), ("L-copy.JSON", MatchingLibrary)).Should()
            .Contain(f => f.Contains("L-1.0.0: declared by 2 files: L-copy.JSON, L.json"));
    }

    [TestMethod]
    public void A_Hidden_Reference_File_Is_Not_Left_Out()
    {
        GateWithReferenceFiles(Gated, MatchingLibrary, ("L.json", MatchingLibrary), (".hidden/L-copy.json", MatchingLibrary)).Should()
            .Contain(f => f.Contains("L-1.0.0: declared by 2 files: .hidden/L-copy.json, L.json"));
    }

    [TestMethod]
    public void An_Unreadable_Reference_File_Fails()
    {
        GateWithReferenceFiles(Gated, MatchingLibrary, ("L.json", MatchingLibrary), ("broken.json", "{ not json")).Should().ContainSingle()
            .Which.Should().Contain("reference ELM files cannot be read").And.Contain("broken.json: cannot be read: ");
    }

    [TestMethod]
    public void A_Reference_File_That_Declares_No_Library_Fails()
    {
        GateWithReferenceFiles(Gated, MatchingLibrary, ("L.json", MatchingLibrary), ("other.json", """{ "library": {} }""")).Should().ContainSingle()
            .Which.Should().Contain("other.json: declares no library identifier");
    }

    [TestMethod]
    public void A_Confidential_Reference_File_Failure_Names_No_File_Or_Library()
    {
        var confidential = Gated with { Confidential = true };

        var failures = GateWithReferenceFiles(confidential, MatchingLibrary,
            ("Secret.json", MatchingLibrary), ("Secret-copy.json", MatchingLibrary), ("Hidden.json", "{ not json"));

        failures.Should().Contain(f => f.Contains("reference ELM files cannot be read") && f.Contains("2 problems with reference files"));
        failures.Should().AllSatisfy(f => f.Should().NotContain("Secret").And.NotContain("Hidden").And.NotContain("L-1.0.0"));
    }
}
