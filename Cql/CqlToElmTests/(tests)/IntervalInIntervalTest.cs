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
    /// The spec's <c>in</c> takes a point and an interval, or an element and a list; no overload takes two intervals.
    /// An interval on the left of <c>in</c>, with or without a precision, is reported at translation time, and
    /// <c>included in</c> and <c>during</c> are the operators that test whether an interval lies within another. The
    /// reference translator accepts the phrase instead, promoting the right interval to a list, so that it tests whether
    /// the left interval equals the right one.
    /// </summary>
    [TestClass]
    public class IntervalInIntervalTest : Base
    {
        private const string DT1 = "Interval[@2020-02-01T00:00:00, @2020-03-01T00:00:00]";
        private const string DT2 = "Interval[@2020-01-01T00:00:00, @2020-12-31T00:00:00]";

        private static Expression X(string expression, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library IntervalInInterval version '1.0.0'
                define X: {expression}
                """, expectedErrors).ShouldDefine<ExpressionDef>("X").expression;

        [TestMethod]
        [DataRow("Interval[2, 3] in Interval[1, 4]", "Interval<Integer>, Interval<Integer>")]
        [DataRow($"{DT1} in {DT2}", "Interval<DateTime>, Interval<DateTime>")]
        [DataRow($"{DT1} in day of {DT2}", "Interval<DateTime>, Interval<DateTime>")]
        [DataRow("Interval[2, 3] in day of Interval[1, 4]", "Interval<Integer>, Interval<Integer>")]
        [DataRow("(null as Interval<Integer>) in Interval[1, 4]", "Interval<Integer>, Interval<Integer>")]
        public void An_Interval_In_An_Interval_Is_Reported(string expression, string signature) =>
            X(expression, $"Could not resolve call to operator In with signature ({signature}).")
                .Should().BeOfType<In>();

        // A model value that converts to an interval is an interval here too.
        [TestMethod]
        [DataRow("in")]
        [DataRow("in day of")]
        public void A_Fhir_Period_In_An_Interval_Is_Reported(string phrase) =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary($$"""
                library IntervalInInterval version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define X: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z } } {{phrase}} {{DT2}}
                """, "Could not resolve call to operator In with signature (*Period, Interval<DateTime>).")
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>();

        // A Period in a timing phrase with a quantity offset is not reduced to its start or end, so it reaches in as an
        // interval and is reported. What the phrase should give for a Period is tracked in #2164.
        [TestMethod]
        public void A_Fhir_Period_With_A_Quantity_Offset_Is_Reported() =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library IntervalInInterval version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define X: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z } } 3 days or less before @2020-05-02T00:00:00.000Z
                """, "Could not resolve call to operator In with signature (*Period, Interval<DateTime>).");

        [TestMethod]
        [DataRow("Interval[2, 3] during Interval[1, 4]", true)]
        [DataRow("Interval[2, 3] included in Interval[1, 4]", true)]
        [DataRow("Interval[0, 3] included in Interval[1, 4]", false)]
        [DataRow($"{DT1} during {DT2}", true)]
        [DataRow($"{DT1} included in day of {DT2}", true)]
        public void An_Interval_Included_In_An_Interval_Is_IncludedIn(string expression, bool expected)
        {
            var includedIn = X(expression).Should().BeOfType<IncludedIn>().Subject;

            Run<bool?>(includedIn, CreateTempLibrary()).Should().Be(expected);
        }

        [TestMethod]
        [DataRow("2 in Interval[1, 4]", true)]
        [DataRow("5 in Interval[1, 4]", false)]
        [DataRow($"@2020-02-01T10:00:00 in day of {DT2}", true)]
        public void A_Point_In_An_Interval_Is_In(string expression, bool expected)
        {
            var @in = X(expression).Should().BeOfType<In>().Subject;
            @in.operand[1].resultTypeSpecifier.Should().BeOfType<IntervalTypeSpecifier>();

            Run<bool?>(@in, CreateTempLibrary()).Should().Be(expected);
        }
    }
}
