/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The operators <c>union</c>, <c>intersect</c> and <c>except</c> invoked as the functions <c>Union(X, Y)</c>,
    /// <c>Intersect(X, Y)</c> and <c>Except(X, Y)</c>: they translate exactly as the infix operators do, including the
    /// choice they cast lists of different element types to. A function of the library's own that the call resolves
    /// to is called instead.
    /// </summary>
    [TestClass]
    public class SetOperatorFunctionTest : Base
    {
        private static Library Translate(string body, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library SetOperatorFunction version '1.0.0'
                {body}
                """, expectedErrors);

        private static Library FhirLibrary(string body) =>
            CreateCqlToolkit(AmbiguousTypeBehavior: AmbiguousTypeBehavior.PreferModel)
                .AddFHIRHelpers()
                .MakeLibrary($"""
                    library SetOperatorFunction version '1.0.0'
                    using FHIR version '4.0.1'
                    include FHIRHelpers version '4.0.1'
                    context Patient
                    {body}
                    """);

        private static Expression Statement(Library library, string name) =>
            library.ShouldDefine<ExpressionDef>(name).expression;

        private static void ShouldTranslateAsTheInfixOperator(Library library)
        {
            var function = Statement(library, "Function");
            var infix = Statement(library, "Infix");
            // A warning, such as the one on an intersect of lists without a common type, is compared with the ELM.
            function.GetErrors().Should().NotContain(e => e.errorSeverity == ErrorSeverity.error);
            infix.GetErrors().Should().NotContain(e => e.errorSeverity == ErrorSeverity.error);
            ShouldBeTheSameElm(function, infix);
        }

        private static void ShouldBeTheSameElm(Expression function, Expression infix)
        {
            var functionJson = WithoutOperatorName(WithoutIdsAndLocators(function));
            var infixJson = WithoutOperatorName(WithoutIdsAndLocators(infix));
            JsonNode.DeepEquals(functionJson, infixJson).Should().BeTrue(
                $"the function is the infix operator.{Environment.NewLine}function: {functionJson}{Environment.NewLine}infix: {infixJson}");
        }

        // A warning names the operator as the author wrote it, so that name is the one place the two forms may differ.
        private static JsonNode WithoutOperatorName(JsonNode node) =>
            JsonNode.Parse(Regex.Replace(node.ToJsonString(), "The operands of \\w+,", "The operands of the operator,"))!;

        [TestMethod]
        // Different element types: both operands are cast to a list of the choice, and intersect and except narrow it.
        [DataRow("Union({1, 2}, {'a', 'b'})", "{1, 2} union {'a', 'b'}")]
        [DataRow("Intersect({1, 2}, {'a', 'b'})", "{1, 2} intersect {'a', 'b'}")]
        [DataRow("Except({1, 2}, {'a', 'b'})", "{1, 2} except {'a', 'b'}")]
        // Element types with an implicit conversion.
        [DataRow("Union({1, 2}, {2.0, 3.0})", "{1, 2} union {2.0, 3.0}")]
        [DataRow("Intersect({1, 2}, {2.0, 3.0})", "{1, 2} intersect {2.0, 3.0}")]
        [DataRow("Except({1, 2}, {2.0, 3.0})", "{1, 2} except {2.0, 3.0}")]
        // A choice on the left.
        [DataRow("Union({1} union {'a'}, {2})", "({1} union {'a'}) union {2}")]
        [DataRow("Intersect({1} union {'a'}, {2})", "({1} union {'a'}) intersect {2}")]
        [DataRow("Except({1} union {'a'}, {2})", "({1} union {'a'}) except {2}")]
        // A choice on the right.
        [DataRow("Union({2}, {1} union {'a'})", "{2} union ({1} union {'a'})")]
        [DataRow("Intersect({2}, {1} union {'a'})", "{2} intersect ({1} union {'a'})")]
        [DataRow("Except({2}, {1} union {'a'})", "{2} except ({1} union {'a'})")]
        // Choices on both sides.
        [DataRow("Intersect({1} union {'a'}, {'a'} union {true})", "({1} union {'a'}) intersect ({'a'} union {true})")]
        // The same element type.
        [DataRow("Union({1, 2}, {2, 3})", "{1, 2} union {2, 3}")]
        [DataRow("Intersect({1, 2}, {2, 3})", "{1, 2} intersect {2, 3}")]
        [DataRow("Except({1, 2}, {2, 3})", "{1, 2} except {2, 3}")]
        // A single value promoted to a list.
        [DataRow("Union({1, 2}, 5)", "{1, 2} union 5")]
        [DataRow("Except({1, 2}, 2)", "{1, 2} except 2")]
        // Intervals.
        [DataRow("Union(Interval[1, 5], Interval[3, 7])", "Interval[1, 5] union Interval[3, 7]")]
        [DataRow("Intersect(Interval[1, 5], Interval[3, 7])", "Interval[1, 5] intersect Interval[3, 7]")]
        [DataRow("Except(Interval[1, 5], Interval[3, 7])", "Interval[1, 5] except Interval[3, 7]")]
        public void Function_Translates_As_The_Infix_Operator(string function, string infix) =>
            ShouldTranslateAsTheInfixOperator(Translate($"""
                define Function: {function}
                define Infix: {infix}
                """));

        [TestMethod]
        [DataRow("Union", "union")]
        [DataRow("Intersect", "intersect")]
        [DataRow("Except", "except")]
        public void Function_Over_Retrieves_Translates_As_The_Infix_Operator(string function, string infix) =>
            ShouldTranslateAsTheInfixOperator(FhirLibrary($"""
                define Function: {function}([Condition], [Procedure])
                define Infix: [Condition] {infix} [Procedure]
                """));

        // FHIR.string converts implicitly to String, so neither form forms a choice.
        [TestMethod]
        [DataRow("Union", "union")]
        [DataRow("Intersect", "intersect")]
        [DataRow("Except", "except")]
        public void Function_Over_A_FHIR_Primitive_And_A_System_Type_Translates_As_The_Infix_Operator(string function, string infix) =>
            ShouldTranslateAsTheInfixOperator(FhirLibrary($$"""
                define Function: {{function}}(Patient.name[0].given, {'a'})
                define Infix: Patient.name[0].given {{infix}} {'a'}
                """));

        [TestMethod]
        [DataRow("Union", "union")]
        [DataRow("Intersect", "intersect")]
        [DataRow("Except", "except")]
        public void Function_Over_A_Choice_Of_FHIR_Types_Translates_As_The_Infix_Operator(string function, string infix) =>
            ShouldTranslateAsTheInfixOperator(FhirLibrary($"""
                define Function: {function}([Condition] union [Procedure], [Condition])
                define Infix: ([Condition] union [Procedure]) {infix} [Condition]
                """));

        [TestMethod]
        [DataRow("Union({1, 2}, {'a'})", new object[] { 1, 2, "a" })]
        [DataRow("Intersect({1, 2, 3}, {2, 3, 4})", new object[] { 2, 3 })]
        [DataRow("Intersect({1, 2}, {'a'})", new object[] { })]
        [DataRow("Except({1, 2, 3}, {2})", new object[] { 1, 3 })]
        [DataRow("Except({1, 2}, {'a'})", new object[] { 1, 2 })]
        // A choice on the right: the union keeps the elements of every alternative.
        [DataRow("Union({2}, {1} union {'a'})", new object[] { 2, 1, "a" })]
        public void Function_Evaluates_As_The_Infix_Operator(string expression, object[] expected)
        {
            var result = Statement(Translate($"define Function: {expression}"), "Function");
            result.GetErrors().Should().NotContain(e => e.errorSeverity == ErrorSeverity.error);

            Run<IEnumerable>(result, CreateTempLibrary())!.Cast<object?>().Should().BeEquivalentTo(expected);
        }

        [TestMethod]
        [DataRow("Intersect({1, 2}, {'a', 'b'})", "The operands of Intersect, lists of Integer and of String, have no type in common, so the result is always empty, apart from a null element both hold.")]
        [DataRow("Except({1, 2}, {'a', 'b'})", "The operands of Except, lists of Integer and of String, have no type in common, so nothing but null elements can be removed from the left operand.")]
        public void Function_Over_Lists_Without_Common_Types_Warns_As_The_Infix_Operator(string expression, string message)
        {
            var library = Translate($"define Function: {expression}");
            var function = Statement(library, "Function");

            var warning = library.GetErrors().Should().ContainSingle().Subject;
            warning.errorSeverity.Should().Be(ErrorSeverity.warning);
            warning.errorType.Should().Be(ErrorType.semantic);
            warning.message.Should().Be(message);
            $"{warning.startLine}:{warning.startChar}-{warning.endLine}:{warning.endChar}".Should().Be(function.locator);
        }

        [TestMethod]
        [DataRow("Union", "List<String>", "{'a'}")]
        [DataRow("Intersect", "List<String>", "{'a'}")]
        [DataRow("Except", "List<String>", "{'a'}")]
        [DataRow("Union", "List<Integer>", "{3}")]
        [DataRow("Intersect", "List<Integer>", "{3}")]
        [DataRow("Except", "List<Integer>", "{3}")]
        public void A_Function_Of_The_Library_With_The_Exact_Signature_Is_Called_Instead(string function, string rightType, string right)
        {
            var library = Translate($$"""
                define function {{function}}(a List<Integer>, b {{rightType}}): a
                define Function: {{function}}({1, 2}, {{right}})
                """);

            var call = Statement(library, "Function").Should().BeOfType<FunctionRef>().Subject;
            call.GetErrors().Should().BeEmpty();
            call.name.Should().Be(function);
            call.libraryName.Should().BeNull();
        }

        [TestMethod]
        [DataRow("Union", "union")]
        [DataRow("Intersect", "intersect")]
        [DataRow("Except", "except")]
        public void A_Function_Of_The_Library_That_Does_Not_Apply_Leaves_The_Set_Operator(string function, string infix) =>
            ShouldTranslateAsTheInfixOperator(Translate($$"""
                define function {{function}}(a List<String>, b List<String>): a
                define Function: {{function}}({1, 2}, {'a'})
                define Infix: {1, 2} {{infix}} {'a'}
                """));

        // A call whose operands the set operator does not take is reported as that operator, as the infix form is.
        [TestMethod]
        [DataRow("Union", "union")]
        [DataRow("Intersect", "intersect")]
        [DataRow("Except", "except")]
        public void Function_Over_Operands_The_Set_Operator_Does_Not_Take_Reports_The_Operator(string function, string infix)
        {
            var error = $"Could not resolve call to {function}(List<Integer>, Interval<Integer>).";
            var library = Translate($$"""
                define Function: {{function}}({1, 2}, Interval[1, 2])
                define Infix: {1, 2} {{infix}} Interval[1, 2]
                """, error, error);

            ShouldBeTheSameElm(Statement(library, "Function"), Statement(library, "Infix"));
        }

        // A call that is ambiguous over the System overloads alone is the infix operator, reported as ambiguous as that is.
        [TestMethod]
        public void Function_Ambiguous_Over_The_System_Overloads_Translates_As_The_Infix_Operator()
        {
            var library = Translate("""
                define Function: Union(null, null)
                define Infix: null union null
                """,
                "Call to Union(*) is ambiguous*",
                "Call to Union(*) is ambiguous*");

            Statement(library, "Function").Should().BeOfType<Union>();
            ShouldBeTheSameElm(Statement(library, "Function"), Statement(library, "Infix"));
        }

        // A call that is ambiguous over the library's functions of the name is reported as ambiguous, as a call of any
        // other name is, rather than left to the set operator.
        [TestMethod]
        public void Functions_Of_The_Library_That_Are_Ambiguous_Are_Reported()
        {
            var library = Translate("""
                define function Union(a List<Integer>, b List<Choice<String, Boolean>>): a
                define function Union(a List<Choice<Integer, Boolean>>, b List<String>): b
                define Function: Union({1, 2}, {'a'})
                """,
                "Call to Union(*) is ambiguous*");

            Statement(library, "Function").Should().BeOfType<FunctionRef>().Which.name.Should().Be("Union");
        }

        [TestMethod]
        public void A_Function_Of_Another_Name_Is_Not_A_Set_Operator() =>
            Translate("define Function: union({1, 2}, {'a'})", "Could not resolve call to union*");
    }
}
