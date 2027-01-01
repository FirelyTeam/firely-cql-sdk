/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// Unary <c>-</c> and <c>+</c> take an Integer, Long, Decimal or Quantity operand (spec §9.B, Negate).
    /// Any other operand type is an error of the translation.
    /// </summary>
    [TestClass]
    public class UnarySignTest : Base
    {
        [TestMethod]
        [DataRow("-'me'", "Negate", "String")]
        [DataRow("-true", "Negate", "Boolean")]
        [DataRow("-@2014-01-01", "Negate", "Date")]
        [DataRow("-@2014-01-01T10:00:00", "Negate", "DateTime")]
        [DataRow("-@T10:00:00", "Negate", "Time")]
        [DataRow("-Interval[1, 2]", "Negate", "Interval<Integer>")]
        [DataRow("+'me'", "+", "String")]
        [DataRow("+true", "+", "Boolean")]
        [DataRow("+@2014-01-01", "+", "Date")]
        [DataRow("+@2014-01-01T10:00:00", "+", "DateTime")]
        [DataRow("+@T10:00:00", "+", "Time")]
        [DataRow("+Interval[1, 2]", "+", "Interval<Integer>")]
        public void Sign_On_Unsupported_Type_Is_A_Semantic_Error(string expression, string @operator, string type)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(expression,
                [$"Could not resolve call to operator {@operator} with signature ({type})."]);

            var errors = library.GetErrors();
            errors.Should().ContainSingle(e => e.errorSeverity == ErrorSeverity.error)
                .Which.errorType.Should().Be(ErrorType.semantic);
        }

        [TestMethod]
        public void Minus_On_String_Or_Boolean_Literal_Leaves_The_Literal_Text_Alone()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("-'me'",
                ["Could not resolve call to operator Negate with signature (String)."]);

            var negate = library.statements[0].expression.Should().BeOfType<Negate>().Subject;
            negate.operand.Should().BeOfType<Literal>().Which.value.Should().Be("me");
        }

        [TestMethod]
        public void Plus_Error_Is_Located_At_The_Sign()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library UnarySignTest version '1.0.0'

                define E: +'me'
                """, "Could not resolve call to operator + with signature (String).");

            var error = library.GetErrors().Single();
            (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((3, 11, 3, 15));
        }

        [TestMethod]
        [DataRow("-5", "-5", "Integer")]
        [DataRow("+5", "5", "Integer")]
        [DataRow("-5L", "-5", "Long")]
        [DataRow("+5L", "5", "Long")]
        [DataRow("-5.0", "-5.0", "Decimal")]
        [DataRow("+5.0", "5.0", "Decimal")]
        [DataRow("-2147483648", "-2147483648", "Integer")]
        [DataRow("-9223372036854775808L", "-9223372036854775808", "Long")]
        public void Sign_On_A_Number_Literal_Is_Part_Of_The_Literal(string expression, string value, string type)
        {
            var literal = CreateCqlToolkit().Expression(expression).Should().BeOfType<Literal>().Subject;
            literal.value.Should().Be(value);
            literal.resultTypeName.Name.Should().Be($"{{{SystemUri}}}{type}");
        }

        [TestMethod]
        [DataRow("-5 'mg'", -5)]
        [DataRow("+5 'mg'", 5)]
        public void Sign_On_A_Quantity_Literal_Is_Part_Of_The_Quantity(string expression, int value)
        {
            var quantity = CreateCqlToolkit().Expression(expression).Should().BeOfType<Quantity>().Subject;
            quantity.value.Should().Be(value);
            quantity.unit.Should().Be("mg");
        }

        [TestMethod]
        [DataRow("-(1 + 2)", "Integer")]
        [DataRow("-(1L + 2L)", "Long")]
        [DataRow("-(1.0 + 2.0)", "Decimal")]
        [DataRow("-(1 'mg' + 2 'mg')", "Quantity")]
        public void Minus_On_A_Number_Expression_Is_A_Negate_Of_Its_Type(string expression, string type)
        {
            var negate = CreateCqlToolkit().Expression(expression).Should().BeOfType<Negate>().Subject;
            negate.resultTypeName.Name.Should().Be($"{{{SystemUri}}}{type}");
            negate.operand.Should().BeOfType<Add>();
            negate.locator.Should().NotBeNull();
        }

        [TestMethod]
        [DataRow("+(1 + 2)")]
        [DataRow("+(1L + 2L)")]
        [DataRow("+(1.0 + 2.0)")]
        [DataRow("+(1 'mg' + 2 'mg')")]
        public void Plus_On_A_Number_Expression_Gives_The_Operand(string expression) =>
            CreateCqlToolkit().Expression(expression).Should().BeOfType<Add>();

        [TestMethod]
        [DataRow("-null", "Call to operator Negate(Any) is ambiguous with*")]
        [DataRow("-{ 1, 2 }", "Call to operator Negate(List<Integer>) is ambiguous with*")]
        public void Minus_On_An_Operand_That_Fits_Several_Overloads_Is_An_Error(string expression, string error) =>
            CreateCqlToolkit().MakeLibraryFromExpression(expression, [error]);

        [TestMethod]
        [DataRow("+null", typeof(Null))]
        [DataRow("+{ 1, 2 }", typeof(List))]
        [DataRow("+(1 as Choice<Integer, Decimal>)", typeof(As))]
        public void Plus_On_An_Operand_That_Fits_Several_Overloads_Gives_The_Operand(string expression, Type node) =>
            CreateCqlToolkit().Expression(expression).Should().BeOfType(node);

        [TestMethod]
        [DataRow("-(null as Integer)", typeof(Negate))]
        [DataRow("+(null as Integer)", typeof(As))]
        public void Sign_On_A_Typed_Null_Translates(string expression, Type node) =>
            CreateCqlToolkit().Expression(expression).Should().BeOfType(node);

        [TestMethod]
        public void Signs_Evaluate()
        {
            var toolkit = CreateCqlToolkit();
            var library = toolkit.MakeLibrary("""
                library UnarySignTest version '1.0.0'

                define NegatedSum: -(1 + 2)
                define PlusSum: +(1 + 2)
                define NegatedQuantity: -(1 'mg' + 2 'mg')
                define DoubleMinus: -(-(1 + 2))
                define NegatedMinimum: -(minimum Integer)
                """);

            object? run(string name) => Run(library.statements.Single(s => s.name == name).expression, library);

            run("NegatedSum").Should().Be(-3);
            run("PlusSum").Should().Be(3);
            run("NegatedQuantity").Should().BeOfType<CqlQuantity>().Which.Should().BeEquivalentTo(new { value = -3m, unit = "mg" });
            run("DoubleMinus").Should().Be(3);
            run("NegatedMinimum").Should().BeNull();
        }

        [TestMethod]
        [DataRow("-FHIR.integer { value: 5 }", -5)]
        [DataRow("+FHIR.integer { value: 5 }", 5)]
        [DataRow("-(5 as Choice<Integer, String>)", -5)]
        public void Sign_On_A_Model_Or_Choice_Operand_Evaluates(string expression, int expected)
        {
            var result = EvaluateWithFhir(expression);
            if (result is Hl7.Fhir.Model.Integer fhir) result = fhir.Value;
            result.Should().Be(expected);
        }

        [TestMethod]
        public void Minus_On_A_FHIR_Quantity_Gives_A_System_Quantity()
        {
            var result = EvaluateWithFhir(
                "-FHIR.Quantity { value: FHIR.decimal { value: 5.0 }, system: FHIR.uri { value: 'http://unitsofmeasure.org' }, code: FHIR.code { value: 'mg' } }");
            var quantity = result.Should().BeOfType<CqlQuantity>().Subject;
            quantity.value.Should().Be(-5.0m);
            quantity.unit.Should().Be("mg");
        }

        [TestMethod]
        public void Minus_On_A_FHIR_String_Is_An_Error()
        {
            var cql = FhirLibrary("-FHIR.string { value: 'me' }");
            var library = CreateCqlToolkit().AddFHIRHelpers().AddCqlLibraries([cql])
                .TranslateToElm().ArtifactsById[cql].ResultElmLibrary!;
            library.ShouldReportError("Could not resolve call to operator Negate with signature (*string).");
        }

        private static CqlLibraryString FhirLibrary(string expression) =>
            CqlLibraryString.Parse($$"""
                library UnarySignFhir version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define "Result": {{expression}}
                """);

        private static object? EvaluateWithFhir(string expression)
        {
            var cql = FhirLibrary(expression);
            var toolkit = CreateCqlToolkit().AddFHIRHelpers().AddCqlLibraries([cql]);
            toolkit.TranslateToElm().ArtifactsById[cql].ResultElmLibrary!.ShouldSucceed();
            using var invoker = toolkit.CreateLibrarySetInvoker();
            return invoker.InvokeLibraryDefinition(FhirCqlContext.CreateContext(), cql.LibraryIdentifier, "Result");
        }
    }
}
