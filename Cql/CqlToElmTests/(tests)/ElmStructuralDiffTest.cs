/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Xml.Linq;
using Hl7.Cql.CqlToElm.Test.ElmComparison;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// Each kind of divergence on hand-built ELM pairs, and the rules that keep one difference from being counted more
/// than once.
/// </summary>
[TestClass]
public class ElmStructuralDiffTest
{
    private const string Integer = "{urn:hl7-org:elm-types:r1}Integer";
    private const string Decimal = "{urn:hl7-org:elm-types:r1}Decimal";

    private const string One = """{ "type": "Literal", "valueType": "{urn:hl7-org:elm-types:r1}Integer", "value": "1" }""";
    private const string Two = """{ "type": "Literal", "valueType": "{urn:hl7-org:elm-types:r1}Integer", "value": "2" }""";

    [TestMethod]
    public void Identical_Libraries_Have_No_Divergences()
    {
        Compare(Expression(One), Expression(One)).Should().BeEmpty();
    }

    [TestMethod]
    public void Libraries_That_Differ_Only_In_Spelling_Have_No_Divergences()
    {
        Compare(
                Expression($$"""{ "type": "Literal", "localId": "1", "locator": "1:1", "resultTypeName": "{{Integer}}", "valueType": "{{Integer}}", "value": "1" }"""),
                Expression($$"""{ "type": "Literal", "resultTypeSpecifier": { "type": "NamedTypeSpecifier", "name": "{{Integer}}" }, "valueType": "{{Integer}}", "value": "1" }"""))
            .Should().BeEmpty();
    }

    [TestMethod]
    public void A_Conversion_On_This_Side_Only_Is_Reported_Once_And_Its_Operand_Compared()
    {
        var divergences = Compare(
            Expression($$"""{ "type": "ToDecimal", "operand": {{Two}} }"""),
            Expression(One));

        divergences.Select(d => d.Kind).Should().Equal(DivergenceKind.ConversionPlacement, DivergenceKind.ValueDifference);
        divergences[0].Detail.Should().Be("ToDecimal vs none");
        divergences[1].Path.Should().Be("statements[X].expression.value");
    }

    [TestMethod]
    public void A_Conversion_On_The_Reference_Side_Only_Is_Reported()
    {
        var divergences = Compare(
            Expression(One),
            Expression($$"""{ "type": "As", "asType": "{{Decimal}}", "operand": {{One}} }"""));

        divergences.Should().ContainSingle().Which.Should().Be(
            new Divergence(DivergenceKind.ConversionPlacement, "statements[X].expression", "none vs As"));
    }

    [TestMethod]
    public void Two_Different_Conversions_Of_The_Same_Operand_Are_One_Conversion_Divergence()
    {
        Compare(
                Expression($$"""{ "type": "As", "asType": "{{Decimal}}", "operand": {{One}} }"""),
                Expression($$"""{ "type": "ToDecimal", "operand": {{One}} }"""))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ConversionPlacement);
    }

    [TestMethod]
    public void A_Model_Conversion_Function_Counts_As_A_Conversion()
    {
        Compare(
                Expression($$"""{ "type": "FunctionRef", "libraryName": "FHIRHelpers", "name": "ToDecimal", "operand": [ {{One}} ] }"""),
                Expression(One))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ConversionPlacement);
    }

    [TestMethod]
    public void Another_Function_Does_Not_Count_As_A_Conversion()
    {
        Compare(
                Expression($$"""{ "type": "FunctionRef", "libraryName": "Common", "name": "ToDecimal", "operand": [ {{One}} ] }"""),
                Expression(One))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ReplacedNode);
    }

    [TestMethod]
    public void A_Replaced_Node_Is_Reported_Once_Without_Comparing_What_Is_Below_It()
    {
        Compare(
                Expression($$"""{ "type": "Add", "operand": [ {{One}}, {{One}} ] }"""),
                Expression($$"""{ "type": "Multiply", "operand": [ {{Two}}, {{Two}} ] }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.ReplacedNode, "statements[X].expression", "Add vs Multiply"));
    }

    [TestMethod]
    public void A_Missing_And_An_Extra_Definition_Are_Reported_By_Name()
    {
        var divergences = Compare(
            """{ "statements": { "def": [ { "name": "A", "expression": { "type": "Null" } } ] } }""",
            """{ "statements": { "def": [ { "name": "B", "expression": { "type": "Null" } } ] } }""");

        divergences.Should().Equal(
            new Divergence(DivergenceKind.ExtraNode, "statements[A]", "ExpressionDef A vs absent"),
            new Divergence(DivergenceKind.MissingNode, "statements[B]", "absent vs ExpressionDef B"));
    }

    [TestMethod]
    public void A_Function_Whose_Operand_Types_Differ_Is_Compared_With_Its_Counterpart()
    {
        // The only function F with one operand on each side: it is compared, and differs in its operand type.
        var divergences = Compare(
            Function("F", Integer),
            Function("F", Decimal));

        divergences.Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.TypeDifference);
        divergences[0].Path.Should().StartWith("statements[F(Decimal)]");
    }

    [TestMethod]
    public void Overloads_That_Cannot_Be_Told_Apart_By_Their_Number_Of_Operands_Are_Not_Paired()
    {
        // Two overloads of F with one operand on each side, none with the same types: which pairs with which is not
        // known, so they are missing and extra rather than compared.
        var divergences = Compare(
            Functions(("F", Integer), ("F", "{urn:hl7-org:elm-types:r1}String")),
            Functions(("F", Decimal), ("F", "{urn:hl7-org:elm-types:r1}Boolean")));

        divergences.Select(d => d.Kind).Should().BeEquivalentTo([DivergenceKind.ExtraNode, DivergenceKind.ExtraNode, DivergenceKind.MissingNode, DivergenceKind.MissingNode]);
    }

    [TestMethod]
    public void Divergences_Are_Listed_Per_Statement_With_An_Entry_For_Every_Statement()
    {
        var byDefinition = ElmStructuralDiff.CompareByDefinition(
            ElmNormalizer.NormalizeLibraryJson($$"""{ "library": { "identifier": { "id": "L" }, "statements": { "def": [ { "name": "A", "expression": {{One}} }, { "name": "B", "expression": {{One}} } ] } } }"""),
            ElmNormalizer.NormalizeLibraryJson($$"""{ "library": { "identifier": { "id": "M" }, "statements": { "def": [ { "name": "A", "expression": {{One}} }, { "name": "B", "expression": {{Two}} } ] } } }"""));

        byDefinition.Keys.Should().BeEquivalentTo([ElmStructuralDiff.LibraryKey, "A", "B"]);
        byDefinition["A"].Should().BeEmpty();
        byDefinition["B"].Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ValueDifference);
        byDefinition[ElmStructuralDiff.LibraryKey].Should().ContainSingle().Which.Path.Should().Be("identifier.id");
    }

    [TestMethod]
    public void A_Function_Is_Named_With_Its_Operand_Types_Without_Their_Model()
    {
        var function = System.Text.Json.Nodes.JsonNode.Parse($$"""
            { "type": "FunctionDef", "name": "isActive", "operand": [ { "name": "c", "operandTypeSpecifier": { "type": "ChoiceTypeSpecifier", "choice": [
              { "type": "NamedTypeSpecifier", "name": "{http://hl7.org/fhir}Condition" },
              { "type": "ListTypeSpecifier", "elementType": { "type": "NamedTypeSpecifier", "name": "{{Integer}}" } } ] } } ] }
            """);

        ElmNormalizer.DisplayKey(function).Should().Be("isActive(Choice<Condition, List<Integer>>)");
    }

    [TestMethod]
    public void A_Different_Signature_Is_A_Type_Difference()
    {
        // The signature names the overload a call binds to.
        var call = (string type) => $$"""{ "type": "FunctionRef", "name": "F", "signature": [ { "type": "NamedTypeSpecifier", "name": "{{type}}" } ], "operand": [ {{One}} ] }""";

        Compare(Expression(call(Integer)), Expression(call(Decimal))).Should().ContainSingle().Which.Should().Be(
            new Divergence(DivergenceKind.TypeDifference, "statements[X].expression.signature", "(Integer) vs (Decimal)"));
    }

    [TestMethod]
    public void The_Signature_Of_A_Call_To_Another_Function_Is_Not_Reported_Again()
    {
        // The name already differs; the signature of a call to another function says nothing more.
        var call = (string name, string type) => $$"""{ "type": "FunctionRef", "name": "{{name}}", "signature": [ { "type": "NamedTypeSpecifier", "name": "{{type}}" } ], "operand": [ {{One}} ] }""";

        Compare(Expression(call("F", Integer)), Expression(call("G", Decimal))).Should().ContainSingle()
            .Which.Path.Should().Be("statements[X].expression.name");
    }

    [TestMethod]
    public void A_Signature_On_One_Side_Only_Is_Not_A_Divergence()
    {
        // The reference writes no signature on the model conversions it inserts itself, such as FHIRHelpers.ToConcept.
        var withSignature = $$"""{ "type": "FunctionRef", "name": "F", "signature": [ { "type": "NamedTypeSpecifier", "name": "{{Integer}}" } ], "operand": [ {{One}} ] }""";
        var withEmptySignature = $$"""{ "type": "FunctionRef", "name": "F", "signature": [], "operand": [ {{One}} ] }""";

        Compare(Expression(withSignature), Expression(withEmptySignature)).Should().BeEmpty();
    }

    [TestMethod]
    public void A_Call_Without_A_Signature_Where_The_Reference_Writes_One_Is_A_Type_Difference()
    {
        // Without a signature, the call is not known to bind to the overload the reference names.
        var withSignature = $$"""{ "type": "FunctionRef", "name": "F", "signature": [ { "type": "NamedTypeSpecifier", "name": "{{Integer}}" } ], "operand": [ {{One}} ] }""";
        var withoutSignature = $$"""{ "type": "FunctionRef", "name": "F", "operand": [ {{One}} ] }""";

        Compare(Expression(withoutSignature), Expression(withSignature)).Should().ContainSingle().Which.Should().Be(
            new Divergence(DivergenceKind.TypeDifference, "statements[X].expression.signature", "absent vs (Integer)"));
    }

    [TestMethod]
    public void A_Signature_The_Reference_Writes_On_An_Operator_Is_Not_Compared()
    {
        // The reference writes signatures on operators too; this translator writes none there.
        var withSignature = $$"""{ "type": "Add", "signature": [ { "type": "NamedTypeSpecifier", "name": "{{Integer}}" }, { "type": "NamedTypeSpecifier", "name": "{{Integer}}" } ], "operand": [ {{One}}, {{One}} ] }""";
        var withoutSignature = $$"""{ "type": "Add", "operand": [ {{One}}, {{One}} ] }""";

        Compare(Expression(withoutSignature), Expression(withSignature)).Should().BeEmpty();
    }

    [TestMethod]
    public void Definitions_Are_Matched_By_Name_Not_Position()
    {
        Compare(
                """{ "statements": { "def": [ { "name": "A", "expression": { "type": "Null" } }, { "name": "B", "expression": { "type": "Null" } } ] } }""",
                """{ "statements": { "def": [ { "name": "B", "expression": { "type": "Null" } }, { "name": "A", "expression": { "type": "Null" } } ] } }""")
            .Should().BeEmpty();
    }

    [TestMethod]
    public void A_Missing_Or_Extra_Operand_Is_Reported()
    {
        Compare(
                Expression($$"""{ "type": "Concatenate", "operand": [ {{One}} ] }"""),
                Expression($$"""{ "type": "Concatenate", "operand": [ {{One}}, {{Two}} ] }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.MissingNode, "statements[X].expression.operand[1]", "absent vs Literal"));
        Compare(
                Expression($$"""{ "type": "Concatenate", "operand": [ {{One}}, {{Two}} ] }"""),
                Expression($$"""{ "type": "Concatenate", "operand": [ {{One}} ] }"""))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ExtraNode);
    }

    [TestMethod]
    public void A_Different_Type_Is_A_Type_Difference()
    {
        Compare(
                Expression($$"""{ "type": "Null", "resultTypeName": "{{Integer}}" }"""),
                Expression($$"""{ "type": "Null", "resultTypeName": "{{Decimal}}" }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.TypeDifference, "statements[X].expression.resultTypeSpecifier", "Integer vs Decimal"));
    }

    [TestMethod]
    public void Types_Of_The_Same_Name_In_Different_Models_Are_Told_Apart()
    {
        Compare(
                Expression("""{ "type": "Null", "resultTypeName": "{http://hl7.org/fhir}Encounter" }"""),
                Expression("""{ "type": "Null", "resultTypeName": "{http://hl7.org/fhir/us/qicore}Encounter" }"""))
            .Should().ContainSingle().Which.Detail.Should().Be("fhir.Encounter vs qicore.Encounter");
    }

    [TestMethod]
    public void A_Model_Conversion_Around_A_Function_Call_On_One_Side_Only_Is_A_Conversion_Divergence()
    {
        // Both sides are a FunctionRef, so the node types alone do not show the extra conversion.
        const string call = """{ "type": "FunctionRef", "libraryName": "Common", "name": "F", "operand": [ { "type": "Null" } ] }""";
        Compare(
                Expression($$"""{ "type": "FunctionRef", "libraryName": "FHIRHelpers", "name": "ToConcept", "operand": [ {{call}} ] }"""),
                Expression(call))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.ConversionPlacement, "statements[X].expression", "FunctionRef ToConcept vs none"));
    }

    [TestMethod]
    public void Two_Different_Model_Conversions_Of_The_Same_Operand_Are_One_Conversion_Divergence()
    {
        Compare(
                Expression("""{ "type": "FunctionRef", "libraryName": "FHIRHelpers", "name": "ToDate", "operand": [ { "type": "Null" } ] }"""),
                Expression("""{ "type": "FunctionRef", "libraryName": "FHIRHelpers", "name": "ToDateTime", "operand": [ { "type": "Null" } ] }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.ConversionPlacement, "statements[X].expression", "FunctionRef ToDate vs FunctionRef ToDateTime"));
    }

    [TestMethod]
    public void A_System_And_A_Model_Conversion_Of_A_Function_Call_Are_One_Conversion_Divergence()
    {
        // The operand is a FunctionRef, like the model conversion, so the node types alone do not pair the conversions.
        const string call = """{ "type": "FunctionRef", "libraryName": "Common", "name": "F", "operand": [ { "type": "Null" } ] }""";
        Compare(
                Expression($$"""{ "type": "ToDecimal", "operand": {{call}} }"""),
                Expression($$"""{ "type": "FunctionRef", "libraryName": "FHIRHelpers", "name": "ToDecimal", "operand": [ {{call}} ] }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.ConversionPlacement, "statements[X].expression", "ToDecimal vs FunctionRef ToDecimal"));
        Compare(
                Expression($$"""{ "type": "FunctionRef", "libraryName": "FHIRHelpers", "name": "ToDecimal", "operand": [ {{call}} ] }"""),
                Expression($$"""{ "type": "ToDecimal", "operand": {{call}} }"""))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ConversionPlacement);
    }

    [TestMethod]
    public void A_Nested_Conversion_On_One_Side_Only_Is_A_Conversion_Divergence()
    {
        Compare(
                Expression($$"""{ "type": "As", "asType": "{{Integer}}", "operand": { "type": "As", "asType": "{{Decimal}}", "operand": { "type": "Null" } } }"""),
                Expression($$"""{ "type": "As", "asType": "{{Decimal}}", "operand": { "type": "Null" } }"""))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ConversionPlacement);
    }

    [TestMethod]
    public void The_Same_Conversion_Of_Different_Operands_Is_Compared_Below_It()
    {
        Compare(
                Expression($$"""{ "type": "As", "asType": "{{Integer}}", "operand": {{One}} }"""),
                Expression($$"""{ "type": "As", "asType": "{{Integer}}", "operand": {{Two}} }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.ValueDifference, "statements[X].expression.operand.value", "\"1\" vs \"2\""));
    }

    [TestMethod]
    public void A_Convert_Counts_As_A_Conversion()
    {
        Compare(
                Expression($$"""{ "type": "Convert", "toType": "{{Decimal}}", "operand": {{One}} }"""),
                Expression(One))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ConversionPlacement);
    }

    [TestMethod]
    public void A_Malformed_Type_Name_Is_Reported_As_Written()
    {
        Compare(
                Expression("""{ "type": "Literal", "valueType": "}X", "value": "1" }"""),
                Expression($$"""{ "type": "Literal", "valueType": "{{Integer}}", "value": "1" }"""))
            .Should().ContainSingle().Which.Detail.Should().Be("}X vs Integer");
    }

    [TestMethod]
    public void A_Result_Type_On_One_Side_Only_Is_Not_A_Divergence()
    {
        Compare(
                Expression($$"""{ "type": "Null", "resultTypeName": "{{Integer}}" }"""),
                Expression("""{ "type": "Null" }"""))
            .Should().BeEmpty();
    }

    [TestMethod]
    public void A_Converted_Type_On_One_Side_Only_Is_A_Type_Difference()
    {
        Compare(
                Expression("""{ "type": "As", "operand": { "type": "Null" } }"""),
                Expression($$"""{ "type": "As", "asType": "{{Decimal}}", "operand": { "type": "Null" } }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.TypeDifference, "statements[X].expression.asTypeSpecifier", "absent vs Decimal"));
    }

    [TestMethod]
    public void A_Different_Literal_Type_Is_A_Type_Difference()
    {
        Compare(
                Expression($$"""{ "type": "Literal", "valueType": "{{Integer}}", "value": "1" }"""),
                Expression($$"""{ "type": "Literal", "valueType": "{{Decimal}}", "value": "1" }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.TypeDifference, "statements[X].expression.valueType", "Integer vs Decimal"));
    }

    [TestMethod]
    public void A_List_On_One_Side_Only_Is_A_Missing_Or_Extra_Node()
    {
        Compare(
                Expression("""{ "type": "Tuple" }"""),
                Expression($$"""{ "type": "Tuple", "element": [ { "name": "a", "value": {{One}} } ] }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.MissingNode, "statements[X].expression.element", "absent vs array of 1"));
        Compare(
                Expression($$"""{ "type": "Tuple", "element": [ { "name": "a", "value": {{One}} } ] }"""),
                Expression("""{ "type": "Tuple" }"""))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ExtraNode);
    }

    [TestMethod]
    public void A_Different_Attribute_Is_A_Value_Difference()
    {
        Compare(
                Expression("""{ "type": "Property", "path": "birthDate", "source": { "type": "AliasRef", "name": "P" } }"""),
                Expression("""{ "type": "Property", "path": "birthDate.value", "scope": "P" }"""))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.ValueDifference, "statements[X].expression.path", "\"birthDate\" vs \"birthDate.value\""));
    }

    [TestMethod]
    public void The_Conversion_Nodes_Are_The_Unary_Type_Operators_Of_The_Schema()
    {
        var repositoryRoot = new DirectoryInfo(AppContext.BaseDirectory).FindParentDirectoryContaining("Cql-Sdk.slnf")
                             ?? throw new InvalidOperationException("Could not find the repository root.");
        var schema = XDocument.Load(Path.Combine(repositoryRoot.FullName, "Cql", "Elm", "Schema", "expression.xsd"));
        XNamespace xs = "http://www.w3.org/2001/XMLSchema";

        // The complex types between the schema's Type Operators comment and the next section comment.
        var section = "";
        var unaryTypeOperators = new List<string>();
        foreach (var node in schema.Root!.Nodes())
        {
            if (node is XComment comment && comment.Value.Trim().EndsWith("Operators", StringComparison.Ordinal))
                section = comment.Value.Trim();
            else if (section == "Type Operators" && node is XElement { Name.LocalName: "complexType" } type
                     && type.Descendants(xs + "extension").Single().Attribute("base")?.Value == "UnaryExpression")
                unaryTypeOperators.Add(type.Attribute("name")!.Value);
        }

        unaryTypeOperators.Should().Contain(["As", "ToChars", "ConvertsToBoolean"], "the section must be found");
        ElmStructuralDiff.ConversionNodes.Should().BeEquivalentTo(unaryTypeOperators.Except(ElmStructuralDiff.UnaryTypeOperatorsThatAreNotConversions));
        ElmStructuralDiff.UnaryTypeOperatorsThatAreNotConversions.Should().BeSubsetOf(unaryTypeOperators);
    }

    [TestMethod]
    public void A_Conversion_Test_On_One_Side_Only_Is_A_Conversion_Placement()
    {
        Compare(Expression($$"""{ "type": "ConvertsToInteger", "operand": {{One}} }"""), Expression(One))
            .Should().ContainSingle().Which.Should().Be(
                new Divergence(DivergenceKind.ConversionPlacement, "statements[X].expression", "ConvertsToInteger vs none"));
    }

    [TestMethod]
    public void A_List_Operator_On_One_Side_Only_Is_Not_A_Conversion()
    {
        Compare(Expression($$"""{ "type": "SingletonFrom", "operand": {{One}} }"""), Expression(One))
            .Should().ContainSingle().Which.Kind.Should().Be(DivergenceKind.ReplacedNode);
    }

    private static string Expression(string expression) =>
        $$"""{ "statements": { "def": [ { "name": "X", "expression": {{expression}} } ] } }""";

    private static string Function(string name, string operandType) => Functions((name, operandType));

    private static string Functions(params (string Name, string OperandType)[] functions) =>
        $$"""{ "statements": { "def": [ {{string.Join(", ", functions.Select(f => $$"""{ "type": "FunctionDef", "name": "{{f.Name}}", "operand": [ { "name": "x", "operandType": "{{f.OperandType}}" } ], "expression": { "type": "Null" } }"""))}} ] } }""";

    private static List<Divergence> Compare(string actual, string reference) =>
        ElmStructuralDiff.Compare(
            ElmNormalizer.NormalizeLibraryJson($$"""{ "library": {{actual}} }"""),
            ElmNormalizer.NormalizeLibraryJson($$"""{ "library": {{reference}} }""")).ToList();
}
