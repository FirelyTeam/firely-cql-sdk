/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections;
using System.Text.Json.Nodes;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The FHIRPath methods <c>X.union(Y)</c>, <c>X.intersect(Y)</c> and <c>X.exclude(Y)</c>, which the FHIRPath
    /// translation appendix of the spec defines as <c>X union Y</c>, <c>X intersect Y</c> and <c>X except Y</c>: they
    /// translate exactly as those infix operators do, including the choice they cast lists of different element types
    /// to. A fluent function of the same name that applies to the arguments is called instead.
    /// </summary>
    [TestClass]
    public class SetOperatorMethodTest : Base
    {
        private static Library Translate(string body, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library SetOperatorMethod version '1.0.0'
                {body}
                """, expectedErrors);

        private static Expression Statement(Library library, string name) =>
            library.ShouldDefine<ExpressionDef>(name).expression;

        private static void ShouldTranslateAsTheInfixOperator(Library library, string methodName = "Method", string infixName = "Infix")
        {
            var method = Statement(library, methodName);
            var infix = Statement(library, infixName);
            // A warning, such as the one on an intersect of lists without a common type, is compared with the ELM.
            method.GetErrors().Should().NotContain(e => e.errorSeverity == ErrorSeverity.error);
            infix.GetErrors().Should().NotContain(e => e.errorSeverity == ErrorSeverity.error);
            ShouldBeTheSameElm(method, infix);
        }

        private static void ShouldBeTheSameElm(Expression method, Expression infix)
        {
            var methodJson = WithoutOperatorName(WithoutIdsAndLocators(method));
            var infixJson = WithoutOperatorName(WithoutIdsAndLocators(infix));
            JsonNode.DeepEquals(methodJson, infixJson).Should().BeTrue(
                $"the method is the infix operator.{Environment.NewLine}method: {methodJson}{Environment.NewLine}infix: {infixJson}");
        }

        [TestMethod]
        // The same element type.
        [DataRow("{1, 2}.union({2, 3})", "{1, 2} union {2, 3}")]
        [DataRow("{1, 2}.intersect({2, 3})", "{1, 2} intersect {2, 3}")]
        [DataRow("{1, 2}.exclude({2, 3})", "{1, 2} except {2, 3}")]
        // Element types with an implicit conversion.
        [DataRow("{1, 2}.union({2.0, 3.0})", "{1, 2} union {2.0, 3.0}")]
        // Different element types: both operands are cast to a list of the choice, and intersect and except narrow it.
        [DataRow("{1, 2}.union({'a', 'b'})", "{1, 2} union {'a', 'b'}")]
        [DataRow("{1, 2}.intersect({'a', 'b'})", "{1, 2} intersect {'a', 'b'}")]
        [DataRow("{1, 2}.exclude({'a', 'b'})", "{1, 2} except {'a', 'b'}")]
        [DataRow("({1} union {'a'}).intersect({'a'} union {true})", "({1} union {'a'}) intersect ({'a'} union {true})")]
        // A single value promoted to a list.
        [DataRow("{1, 2}.union(5)", "{1, 2} union 5")]
        [DataRow("{1, 2}.exclude(2)", "{1, 2} except 2")]
        // Intervals.
        [DataRow("Interval[1, 5].union(Interval[3, 7])", "Interval[1, 5] union Interval[3, 7]")]
        [DataRow("Interval[1, 5].intersect(Interval[3, 7])", "Interval[1, 5] intersect Interval[3, 7]")]
        [DataRow("Interval[1, 5].exclude(Interval[3, 7])", "Interval[1, 5] except Interval[3, 7]")]
        public void Method_Translates_As_The_Infix_Operator(string method, string infix) =>
            ShouldTranslateAsTheInfixOperator(Translate($"""
                define Method: {method}
                define Infix: {infix}
                """));

        [TestMethod]
        [DataRow("union", "union")]
        [DataRow("intersect", "intersect")]
        [DataRow("exclude", "except")]
        public void Method_On_An_Expression_Reference_Translates_As_The_Infix_Operator(string method, string infix) =>
            ShouldTranslateAsTheInfixOperator(Translate($$"""
                define A: {1, 2}
                define B: {'a', 'b'}
                define Method: A.{{method}}(B)
                define Infix: A {{infix}} B
                """));

        [TestMethod]
        [DataRow("union", "union")]
        [DataRow("intersect", "intersect")]
        [DataRow("exclude", "except")]
        public void Method_On_Retrieves_Translates_As_The_Infix_Operator(string method, string infix)
        {
            var library = CreateCqlToolkit()
                .AddFHIRHelpers()
                .MakeLibrary($"""
                    library SetOperatorMethod version '1.0.0'
                    using FHIR version '4.0.1'
                    include FHIRHelpers version '4.0.1'
                    context Patient
                    define SameType: ([Condition]).{method}([Condition])
                    define SameTypeInfix: [Condition] {infix} [Condition]
                    define Method: ([Condition]).{method}([Procedure])
                    define Infix: [Condition] {infix} [Procedure]
                    """);

            ShouldTranslateAsTheInfixOperator(library);
            ShouldTranslateAsTheInfixOperator(library, "SameType", "SameTypeInfix");
        }

        [TestMethod]
        [DataRow("{1, 2}.union({'a'})", new object[] { 1, 2, "a" })]
        [DataRow("{1, 2, 3}.intersect({2, 3, 4})", new object[] { 2, 3 })]
        [DataRow("{1, 2, 3}.exclude({2})", new object[] { 1, 3 })]
        [DataRow("{1, 2}.exclude({'a'})", new object[] { 1, 2 })]
        public void Method_Evaluates_As_The_Infix_Operator(string expression, object[] expected)
        {
            var result = Statement(Translate($"define Method: {expression}"), "Method");
            result.GetErrors().Should().NotContain(e => e.errorSeverity == ErrorSeverity.error);

            Run<IEnumerable>(result, CreateTempLibrary())!.Cast<object?>().Should().BeEquivalentTo(expected);
        }

        [TestMethod]
        [DataRow("{1, 2}.intersect({'a', 'b'})", "The operands of intersect, lists of Integer and of String, have no type in common, so the result is always empty, apart from a null element both hold.")]
        [DataRow("{1, 2}.exclude({'a', 'b'})", "The operands of exclude, lists of Integer and of String, have no type in common, so nothing but null elements can be removed from the left operand.")]
        public void Method_Over_Lists_Without_Common_Types_Warns_As_The_Infix_Operator(string expression, string message)
        {
            var library = Translate($"define Method: {expression}");
            var method = Statement(library, "Method");

            var warning = library.GetErrors().Should().ContainSingle().Subject;
            warning.errorSeverity.Should().Be(ErrorSeverity.warning);
            warning.errorType.Should().Be(ErrorType.semantic);
            warning.message.Should().Be(message);
            $"{warning.startLine}:{warning.startChar}-{warning.endLine}:{warning.endChar}".Should().Be(method.locator);
        }

        [TestMethod]
        [DataRow("union")]
        [DataRow("intersect")]
        [DataRow("exclude")]
        public void An_Applicable_Fluent_Function_Of_The_Same_Name_Is_Called_Instead(string method)
        {
            var library = Translate($$"""
                define fluent function {{method}}(a List<Integer>, b List<Integer>): a
                define Method: {1, 2}.{{method}}({3})
                """);

            var call = Statement(library, "Method").Should().BeOfType<FunctionRef>().Subject;
            call.GetErrors().Should().BeEmpty();
            call.name.Should().Be(method);
        }

        [TestMethod]
        public void An_Applicable_Fluent_Function_Of_The_Same_Name_In_An_Include_Is_Called_Instead()
        {
            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary("""
                library Included version '1.0.0'
                define fluent function union(a List<Integer>, b List<Integer>): a
                """);
            var library = toolkit.MakeLibrary("""
                library SetOperatorMethod version '1.0.0'
                include Included version '1.0.0'
                define Method: {1, 2}.union({3})
                """);

            var call = Statement(library, "Method").Should().BeOfType<FunctionRef>().Subject;
            call.GetErrors().Should().BeEmpty();
            call.libraryName.Should().Be("Included");
        }

        [TestMethod]
        public void A_Fluent_Function_Of_The_Same_Name_That_Does_Not_Apply_Leaves_The_Set_Operator() =>
            ShouldTranslateAsTheInfixOperator(Translate("""
                define fluent function union(a List<String>, b List<String>): a
                define Method: {1, 2}.union({3})
                define Infix: {1, 2} union {3}
                """));

        // A call that is ambiguous over the fluent functions of the same name is reported as ambiguous, as a call of
        // any other name is, rather than left to the set operator.
        [TestMethod]
        public void Fluent_Functions_Of_The_Same_Name_That_Are_Ambiguous_Are_Reported()
        {
            var library = Translate("""
                define fluent function union(a List<Integer>, b List<Decimal>): a
                define fluent function union(a List<Decimal>, b List<Integer>): b
                define fluent function other(a List<Integer>, b List<Decimal>): a
                define fluent function other(a List<Decimal>, b List<Integer>): b
                define Method: {1, 2}.union({3})
                define Other: {1, 2}.other({3})
                """,
                "Function union(*) hides the FHIRPath method union:*",
                "Function union(*) hides the FHIRPath method union:*",
                "Call to union(*) is ambiguous*",
                "Call to other(*) is ambiguous*");

            Statement(library, "Method").Should().BeOfType<FunctionRef>().Which.name.Should().Be("union");
        }

        // With more than one library defining the name, such a call is reported as ambiguous over the functions of the first
        // library where it is, again as for any other name.
        [TestMethod]
        public void Fluent_Functions_Of_The_Same_Name_In_Two_Libraries_That_Are_Ambiguous_Are_Reported()
        {
            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary("""
                library Included version '1.0.0'
                define fluent function union(a String): a
                define fluent function other(a String): a
                """);
            toolkit.MakeLibrary("""
                library SetOperatorMethod version '1.0.0'
                include Included version '1.0.0'
                define fluent function union(a List<Integer>, b List<Decimal>): a
                define fluent function union(a List<Decimal>, b List<Integer>): b
                define fluent function other(a List<Integer>, b List<Decimal>): a
                define fluent function other(a List<Decimal>, b List<Integer>): b
                define Method: {1, 2}.union({3})
                define Other: {1, 2}.other({3})
                """,
                "Function union(*) hides the FHIRPath method union:*",
                "Function union(*) hides the FHIRPath method union:*",
                "Call to union(List<Integer>, List<Integer>) is ambiguous with:*",
                "Call to other(List<Integer>, List<Integer>) is ambiguous with:*");
        }

        // A set method whose operands the set operator does not take translates as the infix form does, but its error names
        // the method as the author wrote it, as the warnings do; the error of the infix form names the operator.
        [TestMethod]
        [DataRow("{1, 2}.union(Interval[1, 2])", "{1, 2} union Interval[1, 2]",
            "Could not resolve call to union(List<Integer>, Interval<Integer>).", "Could not resolve call to Union(List<Integer>, Interval<Integer>).")]
        [DataRow("{1, 2}.intersect(Interval[1, 2])", "{1, 2} intersect Interval[1, 2]",
            "Could not resolve call to intersect(List<Integer>, Interval<Integer>).", "Could not resolve call to Intersect(List<Integer>, Interval<Integer>).")]
        [DataRow("{1, 2}.exclude(Interval[1, 2])", "{1, 2} except Interval[1, 2]",
            "Could not resolve call to exclude(List<Integer>, Interval<Integer>).", "Could not resolve call to Except(List<Integer>, Interval<Integer>).")]
        public void Method_Over_Operands_The_Set_Operator_Does_Not_Take_Reports_The_Method(string method, string infix, string methodError, string infixError)
        {
            var library = Translate($"""
                define Method: {method}
                define Infix: {infix}
                """, methodError, infixError);

            Statement(library, "Method").GetErrors().Should().ContainSingle().Which.message.Should().Be(methodError);
            Statement(library, "Infix").GetErrors().Should().ContainSingle().Which.message.Should().Be(infixError);
            ShouldBeTheSameElm(Statement(library, "Method"), Statement(library, "Infix"));
        }

        // The functions Union, Intersect and Except are written as the operators are named, so their error names them so.
        [TestMethod]
        [DataRow("Union({1, 2}, Interval[1, 2])", "Could not resolve call to Union(List<Integer>, Interval<Integer>).")]
        [DataRow("Intersect({1, 2}, Interval[1, 2])", "Could not resolve call to Intersect(List<Integer>, Interval<Integer>).")]
        [DataRow("Except({1, 2}, Interval[1, 2])", "Could not resolve call to Except(List<Integer>, Interval<Integer>).")]
        public void Function_Over_Operands_The_Set_Operator_Does_Not_Take_Reports_The_Function(string function, string error) =>
            Translate($"define Function: {function}", error);

        // FHIRPath has no except method, and a set method takes exactly one argument.
        [TestMethod]
        [DataRow("{1, 2}.except({2})", "Could not resolve call to except(List<Integer>, List<Integer>).")]
        [DataRow("{1, 2}.union()", "Could not resolve call to union(List<Integer>).")]
        [DataRow("{1, 2}.union({2}, {3})", "Could not resolve call to union(List<Integer>, List<Integer>, List<Integer>).")]
        public void Other_Methods_Do_Not_Resolve(string expression, string error) =>
            Statement(Translate($"define Method: {expression}", error), "Method").Should().BeOfType<FunctionRef>();
    }
}
