/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// An argument that converts implicitly to an alternative of a choice operand is converted to that alternative, as
    /// the reference translator writes <c>QICoreCommon.earliest(ToDateTime(date))</c> for an operand of
    /// <c>Choice&lt;DateTime, Quantity, Interval&lt;DateTime&gt;, Interval&lt;Quantity&gt;&gt;</c>.
    /// </summary>
    [TestClass]
    public class ImplicitConversionToChoiceTest : Base
    {
        private static Library Translate(string body, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library ImplicitConversionToChoice version '1.0.0'
                {body}
                """, expectedErrors);

        private static Expression Statement(Library library, string name) =>
            library.statements.Single(s => s.name == name).expression;

        // The single argument of the call to F in X: the conversion, cast to the choice F declares, so that the
        // signature of the call names F.
        private static Expression ConvertedArgument(Library library)
        {
            var call = Statement(library, "X").Should().BeOfType<FunctionRef>().Subject;
            call.GetErrors().Should().BeEmpty();
            var operandType = library.statements.OfType<FunctionDef>().Single(f => f.name == call.name).operand.Single().operandTypeSpecifier;
            call.signature.Should().ContainSingle().Which.Should().Be(operandType);
            var cast = call.operand.Should().ContainSingle().Subject.Should().BeOfType<As>().Subject;
            cast.asTypeSpecifier.Should().Be(operandType);
            return cast.operand;
        }

        [TestMethod]
        public void A_Date_Converts_To_The_DateTime_Alternative()
        {
            var library = Translate("""
                define function F(x Choice<DateTime, Quantity, Interval<DateTime>>): x as DateTime
                define X: F(@2020-03-04)
                """);

            var argument = ConvertedArgument(library).Should().BeOfType<ToDateTime>().Subject;
            argument.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            argument.operand.resultTypeSpecifier.Should().Be(SystemTypes.DateType);
            Run<CqlDateTime>(argument, library)!.ToString().Should().Be("2020-03-04");
        }

        [TestMethod]
        public void An_Interval_Of_Dates_Converts_To_The_Interval_Of_DateTimes_Alternative()
        {
            // As QICoreCommon.toInterval is called on CumulativeMedicationDuration's Interval<Date>.
            var library = Translate("""
                define function F(x Choice<DateTime, Quantity, Interval<DateTime>, Interval<Quantity>>): x as Interval<DateTime>
                define X: F(Interval[@2020-03-04, @2020-04-05])
                """);

            var argument = ConvertedArgument(library).Should().BeOfType<Interval>().Subject;
            argument.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType.ToIntervalType());
            argument.low.Should().BeOfType<ToDateTime>();
            argument.high.Should().BeOfType<ToDateTime>();
            Run<CqlInterval<CqlDateTime>>(argument, library)!.high!.ToString().Should().Be("2020-04-05");
        }

        [TestMethod]
        public void A_Fluent_Call_On_A_Date_Converts_Too()
        {
            var library = Translate("""
                define fluent function earliest(x Choice<DateTime, Quantity>): x as DateTime
                define X: @2020-03-04.earliest()
                """);

            ConvertedArgument(library).Should().BeOfType<ToDateTime>();
        }

        [TestMethod]
        [DataRow("Choice<Decimal, Quantity>", typeof(ToDecimal))]
        [DataRow("Choice<Quantity, Decimal>", typeof(ToQuantity))]
        public void The_First_Alternative_It_Converts_To_Is_Taken(string choice, Type conversion)
        {
            var library = Translate($"""
                define function F(x {choice}): x
                define X: F(5)
                """);

            ConvertedArgument(library).Should().BeOfType(conversion);
        }

        [TestMethod]
        [DataRow("DateTime", "Choice<DateTime, String>", "@2020-03-04")]
        [DataRow("Quantity", "Choice<Decimal, String>", "5")]
        public void A_Conversion_To_A_Choice_Ranks_After_The_Conversion_Alone(string preferred, string choice, string argument)
        {
            // The conversion to a choice is a conversion followed by a cast, as the reference translator scores it: it
            // ranks after the conversion to the alternative itself, and after a costlier conversion to a class type.
            var library = Translate($"""
                define function F(x {preferred}): 1
                define function F(x {choice}): 2
                define X: F({argument})
                """);
            var call = Statement(library, "X").Should().BeOfType<FunctionRef>().Subject;
            var operandType = library.statements.OfType<FunctionDef>().First(f => f.name == "F").operand.Single().operandTypeSpecifier;

            call.GetErrors().Should().BeEmpty();
            call.signature.Should().ContainSingle().Which.Should().Be(operandType);
        }

        [TestMethod]
        public void A_Conversion_To_A_Choice_Ranks_Before_A_List_Promotion()
        {
            // As in the reference translator, a conversion and a cast costs less than a promotion to a list.
            var library = Translate("""
                define function F(x Choice<Quantity, String>): 1
                define function F(x List<Integer>): 2
                define X: F(5)
                """);
            var call = Statement(library, "X").Should().BeOfType<FunctionRef>().Subject;

            call.GetErrors().Should().BeEmpty();
            call.operand.Single().Should().BeOfType<As>().Which.operand.Should().BeOfType<ToQuantity>();
        }

        [TestMethod]
        [DataRow("true", "=", null)]
        [DataRow("true", "!=", null)]
        [DataRow("false", "=", true)]
        [DataRow("false", "!=", false)]
        public void A_Generic_Operator_Does_Not_Bind_Its_Parameter_To_The_Choice_The_Other_Argument_Converts_To(string condition, string @operator, bool? expected)
        {
            // = between a Choice<Quantity, DateTime> and a Date compares DateTimes: the choice is cast to DateTime and
            // the Date converted, so a Quantity value gives null.
            var library = Translate($"define X: (if {condition} then 5 'mm' else @2020-01-01T) {@operator} @2020-01-01");
            var comparison = Statement(library, "X");
            var equal = comparison.Should().BeAssignableTo<BinaryExpression>().Subject;

            equal.GetErrors().Should().BeEmpty();
            equal.operand[0].Should().BeOfType<As>().Which.asTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            equal.operand[1].Should().BeOfType<ToDateTime>();
            Run<bool?>(comparison, library).Should().Be(expected);
        }

        [TestMethod]
        public void A_Generic_Operand_Is_Bound_To_A_Choice_When_Only_Another_Operand_Converts()
        {
            // Message(T, Boolean, ...) binds T to the choice; the conversion of the FHIR.boolean to Boolean is for an
            // operand that does not mention T.
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library ImplicitConversionToChoice version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define function F(d Choice<FHIR.boolean, FHIR.dateTime>, a FHIR.boolean): Message(d, a, 'c', 'Message', 'x')
                """);
            var message = library.statements.OfType<FunctionDef>().Single().expression.Should().BeOfType<Message>().Subject;

            message.GetErrors().Should().BeEmpty();
            message.resultTypeSpecifier.Should().BeOfType<ChoiceTypeSpecifier>();
        }

        [TestMethod]
        [DataRow("false", true)]
        [DataRow("true", null)]
        public void An_Interval_Contains_A_Choice_Of_Its_Point_Type(string condition, bool? expected)
        {
            var library = Translate($"define X: Interval[@2020-01-01, @2020-02-01] contains (if {condition} then 5 'mm' else @2020-01-15T)");
            var contains = Statement(library, "X").Should().BeOfType<Contains>().Subject;

            contains.GetErrors().Should().BeEmpty();
            contains.operand[0].resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType.ToIntervalType());
            Run<bool?>(contains, library).Should().Be(expected);
        }

        [TestMethod]
        public void A_Value_Without_A_Conversion_To_Any_Alternative_Still_Fails()
        {
            Translate("""
                define function F(x Choice<DateTime, Quantity>): x
                define X: F('text')
                """,
                "Could not resolve call to operator F with signature (String).");
        }
    }
}
