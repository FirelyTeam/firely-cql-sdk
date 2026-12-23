/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The spec's <c>contains</c> takes an interval and a point, or a list and an element; no overload takes two
    /// intervals. An interval on the right of <c>contains</c> with an interval on the left is reported at translation
    /// time, and <c>includes</c> is the operator that tests whether an interval contains another. An interval on the
    /// left is never promoted to a list to make <c>contains</c> fit, the mirror of <c>in</c>
    /// (see <see cref="IntervalInIntervalTest"/>). The precision of <c>contains</c> is written to the ELM.
    /// </summary>
    [TestClass]
    public class IntervalContainsIntervalTest : Base
    {
        private const string DT1 = "Interval[@2020-02-01T00:00:00, @2020-03-01T00:00:00]";
        private const string DT2 = "Interval[@2020-01-01T00:00:00, @2020-12-31T00:00:00]";

        private static Expression X(string expression, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library IntervalContainsInterval version '1.0.0'
                define X: {expression}
                """, expectedErrors).ShouldDefine<ExpressionDef>("X").expression;

        // A library that defines X as expression, over a FHIR Period P, a FHIR Range R, a FHIR Encounter E and a FHIR
        // Observation O.
        private static CqlLibraryString FhirCql(string expression) => CqlLibraryString.Parse($$"""
            library IntervalContainsIntervalFhir version '1.0.0'
            using FHIR version '4.0.1'
            include FHIRHelpers version '4.0.1'
            parameter E FHIR.Encounter
            parameter O FHIR.Observation
            define P: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z }, end: FHIR.dateTime { value: @2020-03-31T00:00:00.000Z } }
            define R: FHIR.Range { low: FHIR.SimpleQuantity { value: FHIR.decimal { value: 1.0 } } }
            define X: {{expression}}
            """);

        private static Library FhirLibrary(string expression, params string[] expectedErrors) =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary(FhirCql(expression).Cql, expectedErrors);

        private static bool? EvaluateFhir(string expression)
        {
            var cql = FhirCql(expression);
            var toolkit = CreateCqlToolkit().AddFHIRHelpers().AddCqlLibraries([cql]);
            toolkit.TranslateToElm().ArtifactsById[cql].ResultElmLibrary!.ShouldSucceed();
            using var invoker = toolkit.CreateLibrarySetInvoker();
            return (bool?)invoker.InvokeLibraryDefinition(FhirCqlContext.CreateContext(), cql.LibraryIdentifier, "X");
        }

        // The error suggests includes, with the precision written, which tests whether an interval contains another.
        private static string SuggestsIncludes(string signature, string includes) =>
            $"Could not resolve call to Contains({signature}). The right operand of contains must be a point; to test whether an interval contains another, write '{includes}'.";

        [TestMethod]
        [DataRow("Interval[1, 4] contains Interval[2, 3]", "Interval<Integer>, Interval<Integer>", "includes")]
        [DataRow($"{DT2} contains {DT1}", "Interval<DateTime>, Interval<DateTime>", "includes")]
        [DataRow($"{DT2} contains day of {DT1}", "Interval<DateTime>, Interval<DateTime>", "includes day of")]
        [DataRow($"{DT2} contains month of {DT1}", "Interval<DateTime>, Interval<DateTime>", "includes month of")]
        [DataRow("Interval[1, 4] contains (null as Interval<Integer>)", "Interval<Integer>, Interval<Integer>", "includes")]
        public void An_Interval_Containing_An_Interval_Is_Reported(string expression, string signature, string includes) =>
            X(expression, SuggestsIncludes(signature, includes))
                .Should().BeOfType<Contains>();

        // A model value that converts to an interval on both sides is an interval on both sides: contains does not
        // promote the left one to a list, which would test whether the two are equal.
        [TestMethod]
        [DataRow("P contains day of P", "*Period, *Period", "includes day of")]
        [DataRow($"P contains {DT1}", "*Period, Interval<DateTime>", "includes")]
        [DataRow($"{DT2} contains P", "Interval<DateTime>, *Period", "includes")]
        // A choice with a Period alternative on the left is an interval too, as includes takes it.
        [DataRow("O.effective contains P", "Choice<*>, *Period", "includes")]
        public void A_Fhir_Period_Containing_A_Fhir_Period_Is_Reported(string expression, string signature, string includes) =>
            FhirLibrary(expression, SuggestsIncludes(signature, includes))
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Contains>();

        // Without a precision, P includes P still translates as list membership, so the error does not suggest includes
        // there. Tracked in #2164.
        [TestMethod]
        [DataRow("P contains P", "*Period, *Period")]
        [DataRow("E.period contains E.period", "*Period, *Period")]
        [DataRow("R contains R", "*Range, *Range")]
        public void A_Fhir_Period_Containing_A_Fhir_Period_Without_A_Precision_Is_Reported_Without_A_Suggestion(string expression, string signature) =>
            FhirLibrary(expression, $"Could not resolve call to Contains({signature}).")
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Contains>();

        // A list of Periods or of intervals on the right is demoted to its element, which contains does not take as an
        // element of the left operand promoted to a list either; as a list is no interval, there is no suggestion.
        [TestMethod]
        [DataRow("P contains { P }", "*Period, List<*Period>")]
        [DataRow("P contains { { P } }", "*Period, List<List<*Period>>")]
        public void A_Fhir_Period_Containing_A_List_Of_Fhir_Periods_Is_Reported(string expression, string signature) =>
            FhirLibrary(expression, $"Could not resolve call to Contains({signature}).")
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Contains>();

        [TestMethod]
        public void An_Interval_Containing_A_List_Of_Intervals_Is_Reported() =>
            X("Interval[1, 4] contains { Interval[2, 3] }", "Could not resolve call to Contains(Interval<Integer>, List<Interval<Integer>>).")
                .Should().BeOfType<Contains>();

        // A list of Periods that contains a Period is list membership; a null element is not in a list without nulls.
        [TestMethod]
        [DataRow("{ P } contains P", true)]
        [DataRow("{ P } contains E.period", false)]
        public void A_List_Of_Fhir_Periods_Containing_A_Fhir_Period_Is_List_Membership(string expression, bool? expected)
        {
            var contains = FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Contains>().Subject;
            contains.operand[0].Should().BeOfType<List>();
            contains.operand[0].resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>()
                .Which.elementType.Should().Be(contains.operand[1].resultTypeSpecifier);

            EvaluateFhir(expression).Should().Be(expected);
        }

        // A list that the match does not demote, but casts to a choice with a list alternative, is not an interval taken
        // as an element, so it is left to list membership.
        [TestMethod]
        [DataRow("(if true then { P } else 5) contains { P }")]
        [DataRow("(if true then { Interval[2, 3] } else 5) contains { Interval[2, 3] }")]
        public void A_Choice_With_A_List_Alternative_Containing_A_List_Is_List_Membership(string expression) =>
            FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Contains>()
                .Which.operand[1].Should().BeOfType<As>()
                .Which.operand.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>();

        // A point on the left of contains is still promoted to a list.
        [TestMethod]
        public void A_Point_Containing_A_Point_Is_List_Membership()
        {
            var contains = X("5 contains 5").Should().BeOfType<Contains>().Subject;
            contains.operand[0].Should().BeOfType<ToList>();

            Run<bool?>(contains, CreateTempLibrary()).Should().BeTrue();
        }

        // A Period that contains a point is interval containment.
        [TestMethod]
        [DataRow("P contains @2020-03-15T00:00:00.000Z", true)]
        [DataRow("P contains P.start.value", true)]
        [DataRow("P contains @2020-04-15T00:00:00.000Z", false)]
        [DataRow("P contains null", null)]
        public void A_Fhir_Period_Containing_A_Point_Is_Interval_Containment(string expression, bool? expected)
        {
            var contains = FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Contains>().Subject;
            contains.operand[0].resultTypeSpecifier.Should().BeOfType<IntervalTypeSpecifier>();

            EvaluateFhir(expression).Should().Be(expected);
        }

        // The precision of contains is written to the ELM, and compares the point with the interval at that precision.
        [TestMethod]
        [DataRow($"{DT2} contains @2020-12-31T10:00:00", null, false)]
        [DataRow($"{DT2} contains day of @2020-12-31T10:00:00", DateTimePrecision.Day, true)]
        [DataRow($"{DT2} contains month of @2020-12-31T10:00:00", DateTimePrecision.Month, true)]
        [DataRow($"{DT2} contains day of @2021-01-01T00:00:00", DateTimePrecision.Day, false)]
        [DataRow("Interval[@2020-01-01, @2020-06-30] contains month of @2020-06", DateTimePrecision.Month, true)]
        public void Contains_With_A_Precision_Keeps_It(string expression, DateTimePrecision? precision, bool expected)
        {
            var contains = X(expression).Should().BeOfType<Contains>().Subject;
            contains.precisionSpecified.Should().Be(precision is not null);
            if (precision is { } p)
                contains.precision.Should().Be(p);

            Run<bool?>(contains, CreateTempLibrary()).Should().Be(expected);
        }

        [TestMethod]
        public void A_Fhir_Period_Containing_A_Point_With_A_Precision_Keeps_It()
        {
            const string expression = "P contains day of @2020-03-31T10:00:00.000Z";
            var contains = FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Contains>().Subject;
            contains.precisionSpecified.Should().BeTrue();
            contains.precision.Should().Be(DateTimePrecision.Day);

            EvaluateFhir(expression).Should().BeTrue();
        }

        // The list overload of contains takes no precision: a list with one, or a point promoted to one, is currently list
        // membership without it, where the reference translator keeps the precision.
        [TestMethod]
        [DataRow("{ 1, 2 } contains day of 1", true)]
        [DataRow("{ @2020-01-01T00:00:00 } contains day of @2020-01-01T10:00:00", false)]
        [DataRow("5 contains day of 5", true)]
        public void A_List_Containing_An_Element_With_A_Precision_Is_List_Membership_Without_It(string expression, bool expected)
        {
            var contains = X(expression).Should().BeOfType<Contains>().Subject;
            contains.precisionSpecified.Should().BeFalse();
            contains.operand[0].resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>();
            contains.GetErrors().Should().BeEmpty();

            Run<bool?>(contains, CreateTempLibrary()).Should().Be(expected);
        }

        // An interval of points that have no precision takes one all the same: Interval[1, 4] contains day of 2 keeps it.
        [TestMethod]
        public void An_Integer_Interval_Containing_A_Point_With_A_Precision_Keeps_It()
        {
            var contains = X("Interval[1, 4] contains day of 2").Should().BeOfType<Contains>().Subject;
            contains.precision.Should().Be(DateTimePrecision.Day);

            Run<bool?>(contains, CreateTempLibrary()).Should().BeTrue();
        }

        // The phrase the error suggests translates to includes and evaluates.
        [TestMethod]
        [DataRow("Interval[1, 4] includes Interval[2, 3]", true)]
        [DataRow("Interval[1, 4] includes Interval[0, 3]", false)]
        [DataRow($"{DT2} includes {DT1}", true)]
        [DataRow($"{DT2} includes day of {DT1}", true)]
        public void The_Suggested_Includes_Is_Includes(string expression, bool expected)
        {
            var includes = X(expression).Should().BeOfType<Includes>().Subject;

            Run<bool?>(includes, CreateTempLibrary()).Should().Be(expected);
        }

        [TestMethod]
        [DataRow("P includes day of P", true)]
        [DataRow($"P includes {DT1}", false)]
        public void The_Suggested_Includes_Is_Includes_For_A_Fhir_Period(string expression, bool expected)
        {
            FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Includes>();

            EvaluateFhir(expression).Should().Be(expected);
        }
    }
}
