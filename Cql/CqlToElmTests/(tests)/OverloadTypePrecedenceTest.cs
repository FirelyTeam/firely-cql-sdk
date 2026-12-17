/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// Overloads that convert the arguments at the same cost are ranked by the types of their operands, as in the
    /// reference translator: a simple type before a tuple, a class, an interval, a list and a choice. A choice argument
    /// with both a point and an interval alternative is then cast to the point, as the reference ELM writes
    /// <c>Before(As(onset, DateTime), End(...))</c> and <c>In(As(value, Quantity), Interval[...])</c>.
    /// </summary>
    [TestClass]
    public class OverloadTypePrecedenceTest : Base
    {
        private static Library Translate(string body, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library OverloadTypePrecedence version '1.0.0'
                {body}
                """, expectedErrors);

        private static Expression FunctionBody(Library library) =>
            library.statements.OfType<FunctionDef>().Single(f => f.name == "F").expression;

        private static void ShouldBeCastTo(Expression operand, TypeSpecifier type)
        {
            var cast = operand.Should().BeOfType<As>().Subject;
            cast.asTypeSpecifier.Should().Be(type);
            cast.operand.Should().BeOfType<OperandRef>();
        }

        [TestMethod]
        [DataRow("x before @2020-01-01T")]
        [DataRow("x before day of @2020-01-01T")]
        public void Before_Over_A_Choice_Of_A_DateTime_And_An_Interval_Takes_The_DateTime(string expression)
        {
            var library = Translate($"define function F(x Choice<DateTime, Quantity, Interval<DateTime>, Interval<Quantity>>): {expression}");
            var before = FunctionBody(library).Should().BeOfType<Before>().Subject;

            before.GetErrors().Should().BeEmpty();
            ShouldBeCastTo(before.operand[0], SystemTypes.DateTimeType);
            before.operand[1].resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
        }

        [TestMethod]
        public void In_Over_A_Choice_Of_A_Quantity_And_An_Interval_Takes_The_Quantity()
        {
            var library = Translate("define function F(x Choice<Quantity, String, Interval<Quantity>>): x in Interval[1 'mm[Hg]', 120 'mm[Hg]')");
            var @in = FunctionBody(library).Should().BeOfType<In>().Subject;

            @in.GetErrors().Should().BeEmpty();
            ShouldBeCastTo(@in.operand[0], SystemTypes.QuantityType);
            @in.operand[1].resultTypeSpecifier.Should().Be(SystemTypes.QuantityType.ToIntervalType());
        }

        [TestMethod]
        [DataRow("true", true)]
        [DataRow("false", null)]
        public void In_Over_A_Choice_Evaluates_The_Point_And_Gives_Null_For_The_Interval(string condition, bool? expected)
        {
            // The choice is cast to Quantity: an interval value of it gives null, as the Choice Types section of the
            // developer's guide specifies.
            var library = Translate($"define X: (if {condition} then 5 'mm' else Interval[1 'mm', 2 'mm']) in Interval[1 'mm', 10 'mm']");
            var @in = library.statements.Single(s => s.name == "X").expression.Should().BeOfType<In>().Subject;

            @in.GetErrors().Should().BeEmpty();
            Run<bool?>(@in, library).Should().Be(expected);
        }

        [TestMethod]
        public void Overloads_Of_The_Same_Rank_Stay_Ambiguous()
        {
            Translate("""
                define function G(x Integer): 1
                define function G(x String): 2
                define function F(x Choice<Integer, String>): G(x)
                """,
                "Call to operator G(Choice<Integer, String>) is ambiguous with:*");
        }
    }
}
