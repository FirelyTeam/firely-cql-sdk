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
    /// A timing phrase with a precision, such as <c>before day of</c>, translates to a call that takes the precision as
    /// its last argument. The author wrote the precision as a keyword of the phrase, not as an argument, so the error of
    /// a phrase that does not resolve lists only the types of its operands, as the <c>included in</c> hint of an interval
    /// in an interval does, and names the precision after the call as the phrase writes it. A precision written as an
    /// argument in function syntax is listed, as the author wrote it, unless the precision itself is what is reported.
    /// </summary>
    [TestClass]
    public class TimingPhrasePrecisionMessageTest : Base
    {
        private static Library Translate(string expression, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library TimingPhrasePrecisionMessage version '1.0.0'
                define X: {expression}
                """, expectedErrors);

        [TestMethod]
        [DataRow("1 before day of 'a'", "Before(Integer, String)")]
        [DataRow("1 after day of 'a'", "After(Integer, String)")]
        [DataRow("1 on or before day of 'a'", "SameOrBefore(Integer, String)")]
        [DataRow("1 on or after day of 'a'", "SameOrAfter(Integer, String)")]
        [DataRow("1 during day of 'a'", "In(Integer, String)")]
        [DataRow("1 included in day of 'a'", "In(Integer, String)")]
        [DataRow("1 properly included in day of 'a'", "ProperIn(Integer, String)")]
        [DataRow("'a' includes day of 1", "Includes(String, Integer)")]
        [DataRow("'a' properly includes day of 1", "ProperIncludes(String, Integer)")]
        [DataRow("1 starts day of 'a'", "Starts(Integer, String)")]
        [DataRow("1 ends day of 'a'", "Ends(Integer, String)")]
        [DataRow("1 overlaps day of 'a'", "Overlaps(Integer, String)")]
        [DataRow("1 overlaps before day of 'a'", "OverlapsBefore(Integer, String)")]
        [DataRow("1 same day as 'a'", "SameAs(Integer, String)")]
        [DataRow("1 same day or before 'a'", "SameOrBefore(Integer, String)")]
        [DataRow("1 same day or after 'a'", "SameOrAfter(Integer, String)")]
        [DataRow("1 meets day of 'a'", "Meets(Integer, String)")]
        [DataRow("1 meets before day of 'a'", "MeetsBefore(Integer, String)")]
        [DataRow("1 meets after day of 'a'", "MeetsAfter(Integer, String)")]
        [DataRow("1 in day of 'a'", "In(Integer, String)")]
        [DataRow("Interval[1, 4] contains day of 'a'", "Contains(Interval<Integer>, String)")]
        public void A_Phrase_With_A_Precision_Does_Not_List_The_Precision(string expression, string call) =>
            Translate(expression, $"Could not resolve call to {call} with precision day.");

        // The precision is named as the phrase writes it, whichever it is.
        [TestMethod]
        [DataRow("1 before year of 'a'", "year")]
        [DataRow("1 before millisecond of 'a'", "millisecond")]
        public void The_Precision_Is_Named_As_Written(string expression, string precision) =>
            Translate(expression, $"Could not resolve call to Before(Integer, String) with precision {precision}.");

        // Where the operands alone make a call that resolves, only the precision keeps the phrase from resolving, as no
        // list overload takes one; the error names it, so that it does not read as that call.
        [TestMethod]
        [DataRow("{1, 2} includes day of {1}", "Includes(List<Integer>, List<Integer>)")]
        [DataRow("1 included in day of {1, 2}", "In(Integer, List<Integer>)")]
        [DataRow("1 in day of {1, 2}", "In(Integer, List<Integer>)")]
        public void A_Phrase_That_Resolves_Without_Its_Precision_Names_The_Precision(string expression, string call) =>
            Translate(expression, $"Could not resolve call to {call} with precision day.");

        // Numbers and quantities have no precision, whether or not the backend has an operator that would ignore it.
        [TestMethod]
        [DataRow("Interval[1, 4] same day or before 5", "SameOrBefore(Interval<Integer>, Interval<Integer>)")]
        [DataRow("Interval[1, 4] on or after day of Interval[1, 4]", "SameOrAfter(Interval<Integer>, Interval<Integer>)")]
        [DataRow("Interval[1, 4] same day as Interval[1, 4]", "SameAs(Interval<Integer>, Interval<Integer>)")]
        [DataRow("Interval[1, 4] before day of 5", "Before(Interval<Integer>, Integer)")]
        [DataRow("5.0 after day of Interval[1.0, 4.0]", "After(Decimal, Interval<Decimal>)")]
        [DataRow("Interval[1, 4] overlaps day of Interval[1, 4]", "Overlaps(Interval<Integer>, Interval<Integer>)")]
        [DataRow("Interval[1L, 4L] meets day of Interval[5L, 6L]", "Meets(Interval<Long>, Interval<Long>)")]
        [DataRow("Interval[1 'mg', 4 'mg'] starts day of Interval[1 'mg', 4 'mg']", "Starts(Interval<Quantity>, Interval<Quantity>)")]
        [DataRow("Interval[1, 4] ends day of Interval[1, 4]", "Ends(Interval<Integer>, Interval<Integer>)")]
        [DataRow("5 properly included in day of Interval[1, 4]", "ProperIn(Integer, Interval<Integer>)")]
        [DataRow("5 properly during day of Interval[1, 4]", "ProperIn(Integer, Interval<Integer>)")]
        [DataRow("Interval[1, 4] properly includes day of 5", "ProperContains(Interval<Integer>, Integer)")]
        [DataRow("ProperIn(5, Interval[1, 4], 'Day')", "ProperIn(Integer, Interval<Integer>)")]
        [DataRow("5 3 or less before day of 6", "In(Quantity, Interval<Quantity>)")]
        [DataRow("5 less than 3 before day of 6", "In(Quantity, Interval<Quantity>)")]
        [DataRow("SameOrBefore(5, Interval[1, 4], 'Day')", "SameOrBefore(Interval<Integer>, Interval<Integer>)")]
        [DataRow("Overlaps(Interval[1, 4], Interval[1, 4], 'Day')", "Overlaps(Interval<Integer>, Interval<Integer>)")]
        public void A_Precision_On_Numbers_Is_Reported(string expression, string call) =>
            Translate(expression, $"Could not resolve call to {call} with precision day.");

        // The membership tests are left as in and contains are: their operators take a precision on an
        // interval of any point type.
        [TestMethod]
        [DataRow("3 during day of Interval[1, 4]")]
        [DataRow("3 in day of Interval[1, 4]")]
        [DataRow("Interval[1, 4] includes day of 3")]
        [DataRow("Interval[1, 4] contains day of 3")]
        [DataRow("Interval[2, 3] included in day of Interval[1, 4]")]
        [DataRow("Interval[2, 3] properly included in day of Interval[1, 4]")]
        [DataRow("Interval[1, 4] properly includes day of Interval[2, 3]")]
        [DataRow("3 properly included in day of { 3, 4 }")]
        public void A_Membership_Test_Of_Numbers_Keeps_Its_Precision(string expression)
        {
            var library = Translate(expression);
            library.ShouldDefine<ExpressionDef>("X").expression.Should().BeAssignableTo<IHasPrecision>()
                .Which.precision.Should().Be(DateTimePrecision.Day);
            RunDefinition<bool?>(library, "X").Should().Be(true);
        }

        // The precision adds no error to that of an operand.
        [TestMethod]
        [DataRow("Nope overlaps day of Interval[1, 4]")]
        [DataRow("Interval[1, 4] same day or before Nope")]
        [DataRow("Nope 3 or less before day of 6")]
        [DataRow("Overlaps(Nope, Interval[1, 4], 'Day')")]
        public void An_Operand_With_An_Error_Is_Reported_Once(string expression) =>
            Translate(expression, "Could not resolve identifier Nope*");

        // The precision of the phrase is the argument of the call, as it always was; only the message names it otherwise.
        [TestMethod]
        public void The_Precision_Of_A_Phrase_Is_Still_In_The_Elm()
        {
            var library = Translate("1 before day of 'a'", "Could not resolve call to Before(Integer, String) with precision day.");

            var before = library.ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Before>().Subject;
            before.precisionSpecified.Should().BeTrue();
            before.precision.Should().Be(DateTimePrecision.Day);
            library.SerializeToJson().Should().MatchRegex("\"precision\"\\s*:\\s*\"Day\"");
        }

        // A string written as an argument in function syntax is an argument, whatever it holds.
        [TestMethod]
        public void A_Precision_Written_As_An_Argument_Is_Listed() =>
            Translate("SameAs(1, 'a', 'day')", "Could not resolve call to SameAs(Integer, String, String).");
    }
}
