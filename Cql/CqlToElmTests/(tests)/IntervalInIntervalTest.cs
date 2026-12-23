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

        // A library that defines X as expression, over a FHIR Period P, a FHIR Range R, a FHIR Encounter E and a FHIR
        // Observation O.
        private static CqlLibraryString FhirCql(string expression) => CqlLibraryString.Parse($$"""
            library IntervalInIntervalFhir version '1.0.0'
            using FHIR version '4.0.1'
            include FHIRHelpers version '4.0.1'
            parameter E FHIR.Encounter
            parameter O FHIR.Observation
            define P: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z } }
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

        // The error suggests included in, with the precision written, which tests whether an interval lies within another.
        private static string SuggestsIncludedIn(string signature, string includedIn) =>
            $"Could not resolve call to In({signature}). The left operand of in must be a point; to test whether an interval lies within another, write '{includedIn}'.";

        [TestMethod]
        [DataRow("Interval[2, 3] in Interval[1, 4]", "Interval<Integer>, Interval<Integer>", "included in")]
        [DataRow($"{DT1} in {DT2}", "Interval<DateTime>, Interval<DateTime>", "included in")]
        [DataRow($"{DT1} in day of {DT2}", "Interval<DateTime>, Interval<DateTime>", "included in day of")]
        [DataRow($"{DT1} in month of {DT2}", "Interval<DateTime>, Interval<DateTime>", "included in month of")]
        [DataRow("Interval[2, 3] in day of Interval[1, 4]", "Interval<Integer>, Interval<Integer>", "included in day of")]
        // Included in takes a choice on the left as an interval when only an interval alternative fits.
        [DataRow($"(if true then {DT1} else 5) in day of {DT2}", "Choice<*>, Interval<DateTime>", "included in day of")]
        [DataRow("(null as Interval<Integer>) in Interval[1, 4]", "Interval<Integer>, Interval<Integer>", "included in")]
        public void An_Interval_In_An_Interval_Is_Reported(string expression, string signature, string includedIn) =>
            X(expression, SuggestsIncludedIn(signature, includedIn))
                .Should().BeOfType<In>();

        // A model value that converts to an interval is an interval here too.
        [TestMethod]
        [DataRow("in", "included in")]
        [DataRow("in day of", "included in day of")]
        public void A_Fhir_Period_In_An_Interval_Is_Reported(string phrase, string includedIn) =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary($$"""
                library IntervalInInterval version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define X: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z } } {{phrase}} {{DT2}}
                """, SuggestsIncludedIn("*Period, Interval<DateTime>", includedIn))
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>();

        // A model value that converts to an interval on the right is an interval too.
        [TestMethod]
        [DataRow("in", "included in")]
        [DataRow("in day of", "included in day of")]
        public void An_Interval_In_A_Fhir_Period_Is_Reported(string phrase, string includedIn) =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary($$"""
                library IntervalInInterval version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define X: {{DT1}} {{phrase}} FHIR.Period { start: FHIR.dateTime { value: @2020-01-01T00:00:00.000Z } }
                """, SuggestsIncludedIn("Interval<DateTime>, *Period", includedIn))
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>();

        // A choice with an interval alternative on the right is an interval too, as included in takes it.
        [TestMethod]
        [DataRow("in", "included in")]
        [DataRow("in day of", "included in day of")]
        public void An_Interval_In_A_Choice_With_An_Interval_Alternative_Is_Reported(string phrase, string includedIn) =>
            X($"{DT1} {phrase} (if true then @2020-01-01T00:00:00 else {DT2})",
                SuggestsIncludedIn("Interval<DateTime>, Choice<*>", includedIn))
                .Should().BeOfType<In>();

        // Without a precision too, where the list overload would cast the interval to the choice.
        [TestMethod]
        public void An_Interval_In_A_Choice_With_An_Interval_Or_A_Point_Is_Reported() =>
            X("Interval[2, 3] in (if true then Interval[1, 4] else 5)",
                SuggestsIncludedIn("Interval<Integer>, Choice<*>", "included in"))
                .Should().BeOfType<In>();

        [TestMethod]
        [DataRow("in", "included in")]
        [DataRow("in day of", "included in day of")]
        public void An_Interval_In_A_Fhir_Choice_With_A_Period_Alternative_Is_Reported(string phrase, string includedIn) =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary($$"""
                library IntervalInInterval version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                parameter O FHIR.Observation
                define X: {{DT1}} {{phrase}} O.effective
                """, SuggestsIncludedIn("Interval<DateTime>, Choice<*>", includedIn))
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>();

        // A model value that converts to an interval on both sides is an interval on both sides: in does not promote the
        // right one to a list, which would test whether the two are equal.
        [TestMethod]
        [DataRow("P in P", "*Period, *Period", "included in")]
        [DataRow("E.period in E.period", "*Period, *Period", "included in")]
        [DataRow("P in day of P", "*Period, *Period", "included in day of")]
        [DataRow("R in R", "*Range, *Range", "included in")]
        // A choice with a Period alternative on the right is an interval too, as included in takes it.
        [DataRow("P in O.effective", "*Period, Choice<*>", "included in")]
        public void A_Fhir_Period_In_A_Fhir_Period_Is_Reported(string expression, string signature, string includedIn) =>
            FhirLibrary(expression, SuggestsIncludedIn(signature, includedIn))
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>();

        // A list of Periods or of intervals on the left is demoted to its element, which in does not take as an element
        // of the right operand promoted to a list either; as a list is no interval, there is no suggestion.
        [TestMethod]
        [DataRow("{ P } in P", "List<*Period>, *Period")]
        [DataRow("{ { P } } in P", "List<List<*Period>>, *Period")]
        [DataRow("{ P } in O.effective", "List<*Period>, Choice<*>")]
        public void A_List_Of_Fhir_Periods_In_A_Fhir_Period_Is_Reported(string expression, string signature) =>
            FhirLibrary(expression, $"Could not resolve call to In({signature}).")
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>();

        [TestMethod]
        [DataRow("{ Interval[2, 3] } in Interval[1, 4]", "List<Interval<Integer>>, Interval<Integer>")]
        [DataRow("{ Interval[2, 3] } in (if true then Interval[1, 4] else 5)", "List<Interval<Integer>>, Choice<*>")]
        public void A_List_Of_Intervals_In_An_Interval_Is_Reported(string expression, string signature) =>
            X(expression, $"Could not resolve call to In({signature}).")
                .Should().BeOfType<In>();

        // A list that the match does not demote, but casts to a choice with a list alternative, is not an interval taken
        // as an element, so it is left to list membership.
        [TestMethod]
        [DataRow("{ P } in (if true then { P } else 5)")]
        [DataRow("{ Interval[2, 3] } in (if true then { Interval[2, 3] } else 5)")]
        public void A_List_In_A_Choice_With_A_List_Alternative_Is_List_Membership(string expression) =>
            FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>()
                .Which.operand[0].Should().BeOfType<As>()
                .Which.operand.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>();

        // A Period in a list of Periods is list membership; so is a Period or an interval in a null, which the list
        // overload takes as a null list, so that the result is false. Neither has a right operand that is promoted.
        [TestMethod]
        [DataRow("P in { P }", typeof(List), true)]
        [DataRow("P in null", typeof(As), false)]
        public void A_Fhir_Period_In_A_List_Is_List_Membership(string expression, Type right, bool expected)
        {
            var @in = FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>().Subject;
            @in.operand[0].Should().BeOfType<ExpressionRef>();
            @in.operand[1].Should().BeOfType(right);
            @in.operand[1].resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>()
                .Which.elementType.Should().Be(@in.operand[0].resultTypeSpecifier);

            EvaluateFhir(expression).Should().Be(expected);
        }

        [TestMethod]
        [DataRow("Interval[2, 3] in null")]
        [DataRow("(null as Interval<Integer>) in null")]
        public void An_Interval_In_A_Null_Is_List_Membership(string expression)
        {
            var @in = X(expression).Should().BeOfType<In>().Subject;
            @in.operand[1].Should().BeOfType<As>()
                .Which.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>();

            Run<bool?>(@in, CreateTempLibrary()).Should().BeFalse();
        }

        // A point on the right of in is still promoted to a list.
        [TestMethod]
        public void A_Point_In_A_Point_Is_List_Membership()
        {
            var @in = X("5 in 5").Should().BeOfType<In>().Subject;
            @in.operand[1].Should().BeOfType<ToList>();

            Run<bool?>(@in, CreateTempLibrary()).Should().BeTrue();
        }

        [TestMethod]
        public void A_Fhir_Point_In_A_Fhir_Point_Is_List_Membership() =>
            FhirLibrary("P.start in P.start")
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<In>()
                .Which.operand[1].Should().BeOfType<ToList>();

        // Only an interval on the left of in with an interval on the right is told to write included in; the other
        // operands in does not take are reported as any call that does not resolve, naming the precision written as the
        // other timing phrases do.
        [TestMethod]
        [DataRow("Interval[2, 3] in {1, 2}", "Interval<Integer>, List<Integer>)")]
        // Included in would take a list of intervals or a null as an interval, but neither is one.
        [DataRow($"{DT1} in day of {{ {DT2} }}", "Interval<DateTime>, List<Interval<DateTime>>) with precision day")]
        [DataRow($"{DT1} in day of {{ {DT2}, {DT2} }}", "Interval<DateTime>, List<Interval<DateTime>>) with precision day")]
        [DataRow($"{DT1} in day of null", "Interval<DateTime>, Any) with precision day")]
        [DataRow($"{{ {DT1} }} in {DT2}", "List<Interval<DateTime>>, Interval<DateTime>)")]
        [DataRow($"{{ {DT1} }} in day of {DT2}", "List<Interval<DateTime>>, Interval<DateTime>) with precision day")]
        [DataRow("'a' in Interval[1, 4]", "String, Interval<Integer>)")]
        public void Other_Operands_In_Does_Not_Take_Are_Reported_Without_A_Suggestion(string expression, string signature) =>
            X(expression, $"Could not resolve call to In({signature}.");

        // A Period in a timing phrase with a quantity offset is not reduced to its start or end, so it reaches in as an
        // interval and is reported. What the phrase should give for a Period is tracked in #2164.
        [TestMethod]
        public void A_Fhir_Period_With_A_Quantity_Offset_Is_Reported() =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library IntervalInInterval version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define X: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z } } 3 days or less before @2020-05-02T00:00:00.000Z
                """, "Could not resolve call to In(*Period, Interval<DateTime>).");

        // A list of Periods on the left of included in or during, with or without a precision, is neither included in a
        // Period on the right promoted to a list, which would test whether the list holds only that Period, nor demoted
        // to the Period it holds; it is reported.
        [TestMethod]
        [DataRow("{ P } included in P", "IncludedIn(List<*Period>, *Period)")]
        [DataRow("{ P } during P", "IncludedIn(List<*Period>, *Period)")]
        [DataRow("{ E.period } during E.period", "IncludedIn(List<*Period>, *Period)")]
        [DataRow("{ R } included in R", "IncludedIn(List<*Range>, *Range)")]
        [DataRow("{ P } properly included in P", "ProperIncludedIn(List<*Period>, *Period)")]
        [DataRow("{ P } included in day of P", "IncludedIn(List<*Period>, *Period) with precision day")]
        [DataRow("{ P } during day of P", "IncludedIn(List<*Period>, *Period) with precision day")]
        // A choice with a Period alternative on the right is an interval too, as for in.
        [DataRow("{ P } during O.effective", "IncludedIn(List<*Period>, Choice<*>)")]
        public void A_List_Of_Fhir_Periods_Included_In_A_Fhir_Period_Is_Reported(string expression, string signature) =>
            FhirLibrary(expression, $"Could not resolve call to {signature}.")
                .ShouldDefine<ExpressionDef>("X").expression.Should().BeAssignableTo<BinaryExpression>()
                .Which.operand[1].Should().NotBeOfType<ToList>();

        [TestMethod]
        [DataRow("{ Interval[2, 3] } included in Interval[1, 4]", "List<Interval<Integer>>, Interval<Integer>)")]
        [DataRow("{ Interval[2, 3] } during Interval[1, 4]", "List<Interval<Integer>>, Interval<Integer>)")]
        [DataRow($"{{ {DT1} }} included in day of {DT2}", "List<Interval<DateTime>>, Interval<DateTime>) with precision day")]
        public void A_List_Of_Intervals_Included_In_An_Interval_Is_Reported(string expression, string signature) =>
            X(expression, $"Could not resolve call to IncludedIn({signature}.")
                .Should().BeOfType<IncludedIn>();

        // A list included in a list is list inclusion.
        [TestMethod]
        public void A_List_Of_Fhir_Periods_Included_In_A_List_Is_List_Inclusion()
        {
            const string expression = "{ P } included in { P }";
            var includedIn = FhirLibrary(expression).ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<IncludedIn>().Subject;
            includedIn.operand[0].Should().BeOfType<List>();
            includedIn.operand[1].Should().BeOfType<List>();

            EvaluateFhir(expression).Should().BeTrue();
        }

        // A list of points included in an interval of them does not resolve: the right interval is not promoted to a list
        // of points.
        [TestMethod]
        [DataRow("{ 1 } included in Interval[1, 2]")]
        [DataRow("{ 1 } during Interval[1, 2]")]
        public void A_List_Of_Points_Included_In_An_Interval_Is_Reported(string expression) =>
            X(expression, "Could not resolve call to IncludedIn(List<Integer>, Interval<Integer>).")
                .Should().BeOfType<IncludedIn>();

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
