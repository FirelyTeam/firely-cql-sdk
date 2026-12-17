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
        public void An_Overload_Of_The_Alternative_Itself_Is_Preferred()
        {
            // The conversion to a choice is a conversion followed by a cast, so it ranks below the conversion alone.
            var library = Translate("""
                define function F(x DateTime): 1
                define function F(x Choice<DateTime, Integer>): 2
                define X: F(@2020-03-04)
                """);
            var call = Statement(library, "X").Should().BeOfType<FunctionRef>().Subject;

            call.GetErrors().Should().BeEmpty();
            call.signature.Should().ContainSingle().Which.Should().Be(SystemTypes.DateTimeType);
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
