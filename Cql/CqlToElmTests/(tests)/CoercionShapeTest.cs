/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.RegularExpressions;
using Hl7.Cql.Elm;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The ELM written where an argument is converted to the type of its operand, in the shapes the reference
    /// translator writes: an interval selector converted to another point type converts each of its boundaries, and
    /// an argument of an operand declared <c>Any</c> is passed without a cast.
    /// </summary>
    [TestClass]
    public class CoercionShapeTest : Base
    {
        #region An interval converted to another point type

        // Q10O11 and Q10O12: Java writes Union(Interval[ToDecimal(1), ToDecimal(2)], Interval[2.0, 3.0]).
        [DataTestMethod]
        [DataRow("Interval[1, 2] union Interval[2.0, 3.0]", DisplayName = "Q10O11: infix")]
        [DataRow("Union(Interval[1, 2], Interval[2.0, 3.0])", DisplayName = "Q10O12: function syntax")]
        public void Interval_Selector_Converted_To_Decimal_Converts_Each_Boundary(string expression)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var union = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Union>();
            var converted = union.operand[0].Should().BeOfType<Elm.Interval>().Subject;
            converted.Should().HaveType(SystemTypes.DecimalType.ToIntervalType());
            converted.low.Should().BeOfType<ToDecimal>().Which.operand.Should().BeLiteralInteger(1);
            converted.high.Should().BeOfType<ToDecimal>().Which.operand.Should().BeLiteralInteger(2);
            converted.lowClosed.Should().BeTrue();
            converted.highClosed.Should().BeTrue();
            converted.lowClosedExpression.Should().BeNull();
            converted.highClosedExpression.Should().BeNull();

            var result = Run<CqlInterval<decimal?>>(union, library)!;
            result.low.Should().Be(1m);
            result.high.Should().Be(3m);
            result.lowClosed.Should().BeTrue();
            result.highClosed.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("1.5 in Interval[null as Integer, 2]", true, true, DisplayName = "a closed null low boundary is unbounded")]
        [DataRow("1.5 in Interval(null as Integer, 2]", false, null, DisplayName = "an open null low boundary is unknown")]
        [DataRow("1.0 in Interval(1, 2]", false, false, DisplayName = "an open low boundary")]
        [DataRow("2.0 in Interval[1, 2)", true, false, DisplayName = "an open high boundary")]
        public void Interval_Selector_Converted_Keeps_Its_Closedness_And_A_Null_Boundary(string expression, bool lowClosed, bool? expected)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var @in = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var converted = @in.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            converted.Should().HaveType(SystemTypes.DecimalType.ToIntervalType());
            converted.lowClosed.Should().Be(lowClosed);
            converted.highClosed.Should().Be(!expression.EndsWith(')'));
            converted.low.Should().BeOfType<ToDecimal>();
            converted.high.Should().BeOfType<ToDecimal>().Which.operand.Should().BeLiteralInteger(2);
            CountNodes(@in, "Property").Should().Be(0);

            Run<bool?>(@in, library).Should().Be(expected);
        }

        [TestMethod]
        public void Interval_Selector_Converted_Evaluates_Each_Boundary_Expression_Once()
        {
            // Reading the boundaries through Property low and high of the selector would repeat it, and with it each
            // boundary expression.
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[1 + 1, 2 + 2] union Interval[2.0, 5.0]");
            var union = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Union>();
            var converted = union.operand[0].Should().BeOfType<Elm.Interval>().Subject;
            converted.low.Should().BeOfType<ToDecimal>().Which.operand.Should().BeOfType<Add>();
            converted.high.Should().BeOfType<ToDecimal>().Which.operand.Should().BeOfType<Add>();
            CountNodes(union, "Add").Should().Be(2);
            CountNodes(union, "Property").Should().Be(0);

            var result = Run<CqlInterval<decimal?>>(union, library)!;
            result.low.Should().Be(2m);
            result.high.Should().Be(5m);
        }

        [TestMethod]
        public void Date_Point_Within_Of_A_DateTime_Converts_The_Boundaries_Of_Its_Interval()
        {
            // W11_DtDate: Java writes In(DT1, Interval[ToDateTime(Subtract(D2, 3 days)), ToDateTime(Add(D2, 3 days))])
            // and Not(IsNull(D2)).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-01-05T00:00:00.000Z within 3 days of @2020-01-03");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            var bounds = and.operand[0].Should().BeOfType<In>().Which.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            bounds.Should().HaveType(SystemTypes.DateTimeType.ToIntervalType());
            bounds.low.Should().BeOfType<ToDateTime>().Which.operand.Should().BeOfType<Subtract>();
            bounds.high.Should().BeOfType<ToDateTime>().Which.operand.Should().BeOfType<Add>();
            bounds.lowClosedExpression.Should().BeNull();
            bounds.highClosedExpression.Should().BeNull();
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>()
                .Which.operand.Should().BeOfType<Elm.Date>();

            Run<bool?>(and, library).Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("Interval[@2020-01-01, @2020-01-02]", typeof(ToDateTime), "2020-01-01", "2020-01-02", DisplayName = "Q11D07: Interval<Date> to Interval<DateTime>")]
        [DataRow("Interval[1, 2]", typeof(ToQuantity), "1 '1'", "2 '1'", DisplayName = "Q11D08: Interval<Integer> to Interval<Quantity>")]
        public void Interval_Selector_Converted_To_A_Choice_Converts_Each_Boundary(string interval, Type conversion, string low, string high)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library ChoiceArgument version '1.0.0'

                define function F(c Choice<DateTime, Quantity, Interval<DateTime>, Interval<Quantity>>): c
                define T: F({interval})
                """);
            var call = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<FunctionRef>().Subject;
            var argument = call.operand.Should().ContainSingle().Subject;
            var converted = (argument is As { operand: { } cast } ? cast : argument).Should().BeOfType<Elm.Interval>().Subject;
            converted.low.Should().BeOfType(conversion);
            converted.high.Should().BeOfType(conversion);
            converted.lowClosedExpression.Should().BeNull();
            converted.highClosedExpression.Should().BeNull();
            CountNodes(call, "Property").Should().Be(0);

            // The interval of the converted boundaries, closed at both ends.
            var result = RunDefinition<object>(library, "T");
            var (resultLow, resultHigh, lowClosed, highClosed) = result switch
            {
                CqlInterval<CqlDateTime> dateTimes => (dateTimes.low?.ToString(), dateTimes.high?.ToString(), dateTimes.lowClosed, dateTimes.highClosed),
                CqlInterval<CqlQuantity> quantities => (quantities.low?.ToString(), quantities.high?.ToString(), quantities.lowClosed, quantities.highClosed),
                _ => throw new AssertFailedException($"Expected an interval of DateTime or Quantity, but found {result?.GetType().Name ?? "null"}."),
            };
            resultLow.Should().Be(low);
            resultHigh.Should().Be(high);
            lowClosed.Should().BeTrue();
            highClosed.Should().BeTrue();
        }

        [TestMethod]
        public void Interval_Selector_Converted_Keeps_The_Errors_Reported_On_It()
        {
            CreateCqlToolkit().MakeLibraryFromExpression("Interval[1, 'a'] union Interval[2.0, 3.0]",
                ["Could not resolve call to operator Interval with signature (Integer, String)*"]);
        }

        [TestMethod]
        public void Interval_That_Is_Not_A_Selector_Is_Read_Through_Its_Boundary_Properties()
        {
            // As the reference translator does for an interval that is not a selector: its boundaries and closedness
            // are read through Property low, high, lowClosed and highClosed, and a null interval stays null.
            var library = CreateCqlToolkit().MakeLibrary("""
                library NotASelector version '1.0.0'

                define function I(n Integer): if n is null then null else Interval[1, n]
                define T: I(2) union Interval[2.0, 3.0]
                define N: I(null) union Interval[2.0, 3.0]
                """);
            var union = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<Union>().Subject;
            var guard = union.operand[0].Should().BeOfType<If>().Subject;
            guard.condition.Should().BeOfType<IsNull>().Which.operand.Should().BeOfType<FunctionRef>();
            var converted = guard.@else.Should().BeOfType<Elm.Interval>().Subject;
            converted.low.Should().BeOfType<ToDecimal>().Which.operand.Should().BeOfType<Property>()
                .Which.source.Should().BeOfType<FunctionRef>();
            converted.lowClosedExpression.Should().BeOfType<Property>().Which.path.Should().Be("lowClosed");
            converted.highClosedExpression.Should().BeOfType<Property>().Which.path.Should().Be("highClosed");

            var result = RunDefinition<CqlInterval<decimal?>>(library, "T")!;
            result.low.Should().Be(1m);
            result.lowClosed.Should().BeTrue();
            result.high.Should().Be(3m);

            RunDefinition<CqlInterval<decimal?>>(library, "N").Should().BeNull();
        }

        #endregion

        #region An argument of an operand declared Any

        [TestMethod]
        public void Within_Guard_Passes_The_Point_To_IsNull_Without_A_Cast()
        {
            // W01_DtDt: Java writes Not(IsNull(DT2)).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-01-05T00:00:00.000Z within 3 days of @2020-01-03T00:00:00.000Z");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>()
                .Which.operand.Should().BeOfType<Elm.DateTime>();
            CountNodes(and, "As").Should().Be(0);

            Run<bool?>(and, library).Should().BeTrue();
        }

        [TestMethod]
        public void Within_Start_Of_An_Interval_Passes_The_Start_To_IsNull_Without_A_Cast()
        {
            // W21_DtStartIv: Java writes Not(IsNull(Start(IvB))).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-01-03 within 3 days of start Interval[@2020-01-01, @2020-01-31]");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>()
                .Which.operand.Should().BeOfType<Start>();

            Run<bool?>(and, library).Should().BeTrue();
        }

        [TestMethod]
        public void Within_A_Choice_Property_Passes_It_To_IsNull_Without_A_Cast()
        {
            // W72_FhirDtOnsetChoice: Java writes Not(IsNull(Property .onset(C))).
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library WithinChoice version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'

                context Patient

                define T: [Condition] C where @2020-01-01T00:00:00.000Z within 3 days of C.onset
                """);
            var where = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<Query>().Which.where;
            var isNull = where.Should().BeOfType<And>().Which.operand[1].Should().BeOfType<Not>()
                .Which.operand.Should().BeOfType<IsNull>().Subject;
            isNull.operand.Should().NotBeOfType<As>();
        }

        [TestMethod]
        public void Descendents_Takes_Its_Operand_Without_A_Cast()
        {
            // Q5C02: Java writes Descendents(Tuple(...)).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Tuple { a: 1, b: Tuple { c: 'x' } }.descendents()");
            var descendents = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Descendents>();
            descendents.source.Should().BeOfType<Elm.Tuple>();
        }

        [TestMethod]
        public void ConvertsToInteger_Takes_Its_Operand_Without_A_Cast()
        {
            // Q10E26: Java writes ConvertsToInteger('1').
            var library = CreateCqlToolkit().MakeLibraryFromExpression("ConvertsToInteger('1')");
            var convertsTo = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<ConvertsToInteger>();
            convertsTo.operand.Should().BeLiteralString("1");

            AssertResult(convertsTo, true);
        }

        [DataTestMethod]
        [DataRow("1", false)]
        [DataRow("null", true)]
        public void Choice_Is_Null_Takes_Its_Operand_Without_A_Cast(string argument, bool expected)
        {
            // Q11G28: Java writes IsNull(c).
            var library = CreateCqlToolkit().MakeLibrary($"""
                library ChoiceIsNull version '1.0.0'

                define function F(c Choice<Integer, String>): c is null
                define T: F({argument})
                """);
            var function = library.statements.OfType<FunctionDef>().Single(d => d.name == "F");
            function.expression.Should().BeOfType<IsNull>().Which.operand.Should().BeOfType<OperandRef>();

            RunDefinition<bool?>(library, "T").Should().Be(expected);
        }

        [TestMethod]
        public void Function_Operand_Declared_Any_Takes_Its_Argument_Without_A_Cast()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library AnyOperand version '1.0.0'

                define function G(x Any): x is null
                define T: G(1)
                """);
            var call = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<FunctionRef>().Subject;
            call.operand.Should().ContainSingle().Which.Should().BeLiteralInteger(1);
            // The signature still names the overload called: G(Any).
            call.signature.Should().ContainSingle().Which.Should().Be(SystemTypes.AnyType);

            RunDefinition<bool?>(library, "T").Should().BeFalse();
        }

        [TestMethod]
        public void Overloaded_Function_With_An_Operand_Declared_Any_Is_Called_By_Its_Signature()
        {
            // An Integer does not convert to a String, so G(1) calls G(Any); the signature names it, so that the
            // compiler picks that overload, not the one the argument's own type would suggest.
            var library = CreateCqlToolkit().MakeLibrary("""
                library AnyOverload version '1.0.0'

                define function G(x Any): 'any'
                define function G(x String): 'string'
                define T: G(1)
                """);
            var call = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<FunctionRef>().Subject;
            call.operand.Should().ContainSingle().Which.Should().BeLiteralInteger(1);
            call.signature.Should().ContainSingle().Which.Should().Be(SystemTypes.AnyType);

            RunDefinition<string>(library, "T").Should().Be("any");
        }

        #endregion

        // The number of nodes of an ELM type in the JSON of an expression.
        private static int CountNodes(Expression expression, string type) =>
            Regex.Count(WithoutIdsAndLocators(expression).ToJsonString(), $"\"type\":\"{type}\"");
    }
}
