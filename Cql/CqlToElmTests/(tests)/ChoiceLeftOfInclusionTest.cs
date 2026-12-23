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
    /// A choice on the left of <c>in</c>, <c>included in</c>, <c>during</c> or <c>within</c>, with an interval on the
    /// right, is resolved once, to one overload: to the interval overload when only an interval alternative fits, or one
    /// fits at a lower cost than any point alternative, and otherwise to the point overload. The alternatives that do not
    /// fit are left out, so that a value of one of them gives null.
    /// No interval is promoted to a list to make a phrase fit.
    /// </summary>
    [TestClass]
    public class ChoiceLeftOfInclusionTest : Base
    {
        // O.effective is a choice of points and an interval, Imm.occurrence one of points only; the parameters are
        // choices of System types. PeriodObservation and the others hold one value each. The expressions are defined as X0,
        // X1 and so on, in one library, which is translated once.
        private static CqlLibraryString Cql(params string[] expressions) => CqlLibraryString.Parse($$"""
            library ChoiceLeftOfInclusion version '1.0.0'
            using FHIR version '4.0.1'
            include FHIRHelpers version '4.0.1'
            parameter O FHIR.Observation
            parameter Imm FHIR.Immunization
            parameter C FHIR.Condition
            parameter Points Choice<DateTime, Date>
            parameter Intervals Choice<Interval<DateTime>, Interval<Date>>
            parameter Mixed Choice<DateTime, Interval<DateTime>>
            parameter DateOrInterval Choice<Date, Interval<DateTime>>
            parameter Year Interval<DateTime>
            define P: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z }, end: FHIR.dateTime { value: @2020-04-01T00:00:00.000Z } }
            define Y2020: Interval[@2020-01-01T00:00:00.000Z, @2020-12-31T00:00:00.000Z]
            define DateTimeObservation: FHIR.Observation { effective: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z } }
            define LateObservation: FHIR.Observation { effective: FHIR.dateTime { value: @2022-03-01T00:00:00.000Z } }
            define PeriodObservation: FHIR.Observation { effective: P }
            {{string.Join('\n', expressions.Select((expression, index) => $"define X{index}: {expression}"))}}
            """);

        private static Expression X(string expression, params string[] expectedErrors) =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary(Cql(expression).Cql, expectedErrors)
                .ShouldDefine<ExpressionDef>("X0").expression;

        private static string[] Shapes(params string[] expressions)
        {
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary(Cql(expressions).Cql);
            return [.. expressions.Select((_, index) => Shape(library.ShouldDefine<ExpressionDef>($"X{index}").expression))];
        }

        private static object?[] Evaluate(params string[] expressions)
        {
            var cql = Cql(expressions);
            var toolkit = CreateCqlToolkit().AddFHIRHelpers().AddCqlLibraries([cql]);
            toolkit.TranslateToElm().ArtifactsById[cql].ResultElmLibrary!.ShouldSucceed();
            using var invoker = toolkit.CreateLibrarySetInvoker();
            // The backend does not build a FHIR instant from its value, so the one of O is given.
            var observation = new Hl7.Fhir.Model.Observation
            {
                Effective = new Hl7.Fhir.Model.Instant(new DateTimeOffset(2020, 3, 1, 0, 0, 0, TimeSpan.Zero)),
            };
            var context = FhirCqlContext.CreateContext(parameters: new Dictionary<string, object> { ["O"] = observation });
            return [.. expressions.Select((_, index) => invoker.InvokeLibraryDefinition(context, cql.LibraryIdentifier, $"X{index}"))];
        }

        // The nodes of an expression in short, with the type of every cast and type test.
        private static string Shape(Expression expression)
        {
            return expression switch
            {
                FunctionRef call => $"{call.libraryName}.{call.name}({operands(call.operand)})",
                ExpressionRef reference => reference.name,
                ParameterRef reference => reference.name,
                Property property => $"{Shape(property.source)}.{property.path}",
                As cast => $"As<{type(cast.asTypeSpecifier)}>({Shape(cast.operand)})",
                Is test => $"Is<{type(test.isTypeSpecifier)}>({Shape(test.operand)})",
                Case @case => $"Case({string.Join("; ", @case.caseItem.Select(item => $"{Shape(item.when)}: {Shape(item.then)}"))}; else {Shape(@case.@else)})",
                Null @null => $"Null<{type(@null.resultTypeSpecifier)}>",
                List list => $"{{{operands(list.element)}}}",
                Quantity quantity => $"{quantity.value} {quantity.unit}",
                Interval interval => $"Interval{(isClosed(interval.lowClosedExpression, interval.lowClosed) ? "[" : "(")}{Shape(interval.low)}, {Shape(interval.high)}{(isClosed(interval.highClosedExpression, interval.highClosed) ? "]" : ")")}",
                UnaryExpression unary => $"{unary.GetType().Name}({Shape(unary.operand)})",
                In { precisionSpecified: true } @in => $"In.{@in.precision}({operands(@in.operand)})",
                IncludedIn { precisionSpecified: true } includedIn => $"IncludedIn.{includedIn.precision}({operands(includedIn.operand)})",
                BinaryExpression binary => $"{binary.GetType().Name}({operands(binary.operand)})",
                _ => expression.GetType().Name,
            };

            static string operands(IEnumerable<Expression> operands) => string.Join(", ", operands.Select(Shape));
            static bool isClosed(Expression? expression, bool closed) => expression is Literal literal ? literal.value == "true" : closed;
            static string type(TypeSpecifier specifier) => specifier switch
            {
                NamedTypeSpecifier(_, var name) => name,
                IntervalTypeSpecifier interval => $"Interval<{type(interval.pointType)}>",
                _ => specifier.ToString()!,
            };
        }

        private const string EffectivePoint =
            "Case(Is<dateTime>(O.effective): FHIRHelpers.ToDateTime(As<dateTime>(O.effective)); "
            + "Is<instant>(O.effective): FHIRHelpers.ToDateTime(As<instant>(O.effective)); else Null<DateTime>)";

        private const string Around = "Interval[Subtract(Start(Year), 3 days), Add(End(Year), 3 days)]";
        private const string ProperlyAround = "Interval(Subtract(Start(Year), 3 days), Add(End(Year), 3 days))";
        private const string AroundStart = "Interval[Subtract(Start(Year), 3 days), Add(Start(Year), 3 days)]";

        // The choices with a point alternative that fits, and the point each of them is read as.
        private static IEnumerable<object[]> PointChoices =>
        [
            ["O.effective", EffectivePoint],
            ["Imm.occurrence", "FHIRHelpers.ToDateTime(As<dateTime>(Imm.occurrence))"],
            ["C.onset", "FHIRHelpers.ToDateTime(As<dateTime>(C.onset))"],
            ["Points", "As<DateTime>(Points)"],
            ["Mixed", "As<DateTime>(Mixed)"],
        ];

        [TestMethod]
        [DynamicData(nameof(PointChoices))]
        public void A_Choice_With_A_Point_Alternative_Is_Read_As_A_Point(string choice, string point)
        {
            (string Phrase, string Shape)[] expected =
            [
                ("in Year", $"In({point}, Year)"),
                ("in day of Year", $"In.Day({point}, Year)"),
                ("included in Year", $"In({point}, Year)"),
                ("during Year", $"In({point}, Year)"),
                ("occurs during Year", $"In({point}, Year)"),
                ("during day of Year", $"In.Day({point}, Year)"),
                ("properly included in Year", $"ProperIn({point}, Year)"),
                ("properly during Year", $"ProperIn({point}, Year)"),
                ("within 3 days of Year", $"In({point}, {Around})"),
                ("properly within 3 days of Year", $"In({point}, {ProperlyAround})"),
                ("within 3 days of start Year", $"And(In({point}, {AroundStart}), Not(IsNull(Start(Year))))"),
            ];

            Shapes([.. expected.Select(e => $"{choice} {e.Phrase}")])
                .Should().Equal(expected.Select(e => e.Shape));
        }

        [TestMethod]
        public void A_Choice_With_Only_Interval_Alternatives_Is_Read_As_An_Interval()
        {
            const string interval = "As<Interval<DateTime>>(Intervals)";
            (string Phrase, string Shape)[] expected =
            [
                ("included in Year", $"IncludedIn({interval}, Year)"),
                ("during Year", $"IncludedIn({interval}, Year)"),
                ("during day of Year", $"IncludedIn.Day({interval}, Year)"),
                ("properly included in Year", $"ProperIncludedIn({interval}, Year)"),
                ("within 3 days of Year", $"IncludedIn({interval}, {Around})"),
                ("properly within 3 days of Year", $"IncludedIn({interval}, {ProperlyAround})"),
                ("within 3 days of start Year", $"And(IncludedIn({interval}, {AroundStart}), Not(IsNull(Start(Year))))"),
            ];

            Shapes([.. expected.Select(e => $"Intervals {e.Phrase}")])
                .Should().Equal(expected.Select(e => e.Shape));
        }

        // An interval alternative that needs no conversion goes before a point alternative that needs one; in has no
        // interval overload, so there the point is compared.
        [TestMethod]
        [DataRow("DateOrInterval included in Year", "IncludedIn(As<Interval<DateTime>>(DateOrInterval), Year)")]
        [DataRow("DateOrInterval in Year", "In(ToDateTime(As<Date>(DateOrInterval)), Year)")]
        // Only the interval alternative fits.
        [DataRow("(P as Choice<FHIR.Period, Integer>) during Year", "IncludedIn(FHIRHelpers.ToInterval(As<Period>(As<Choice<{http://hl7.org/fhir}Period, Integer>>(P))), Year)")]
        // An interval on the right that is an alternative of a choice, or a FHIR Period.
        [DataRow("Mixed in Mixed", "In(As<DateTime>(Mixed), As<Interval<DateTime>>(Mixed))")]
        [DataRow("O.effective in O.effective", $"In({EffectivePoint}, FHIRHelpers.ToInterval(As<Period>(O.effective)))")]
        [DataRow("O.effective during P", $"In({EffectivePoint}, FHIRHelpers.ToInterval(P))")]
        [DataRow("Intervals during P", "IncludedIn(As<Interval<DateTime>>(Intervals), FHIRHelpers.ToInterval(P))")]
        // The other operators that take a point narrow the choice in the same way.
        [DataRow("O.effective before Year", $"Before({EffectivePoint}, Year)")]
        public void A_Choice_Is_Resolved_To_The_Overload_That_Fits_Best(string expression, string shape) =>
            Shape(X(expression)).Should().Be(shape);

        // A list is demoted, and the choice it holds is then read as in reads a choice.
        [TestMethod]
        [DataRow("{ O.effective } in Year", "Year")]
        [DataRow("{ O.effective } in P", "FHIRHelpers.ToInterval(P)")]
        [DataRow("{ O.effective } in O.effective", "FHIRHelpers.ToInterval(As<Period>(O.effective))")]
        [DataRow("{ O.effective } included in Year", "Year")]
        [DataRow("{ O.effective } during P", "FHIRHelpers.ToInterval(P)")]
        [DataRow("{ O.effective } within 3 days of Year", Around)]
        public void A_List_Of_Fhir_Choices_Is_Demoted_And_Its_Points_Compared(string expression, string right) =>
            Shape(X(expression)).Should().Be($"In({EffectivePoint.Replace("O.effective", "SingletonFrom({O.effective})")}, {right})");

        [TestMethod]
        [DataRow("{ Mixed } in Year", "In(As<DateTime>(SingletonFrom({Mixed})), Year)")]
        [DataRow("{ Mixed } in Mixed", "In(As<DateTime>(SingletonFrom({Mixed})), As<Interval<DateTime>>(Mixed))")]
        [DataRow("{ Points } in Year", "In(As<DateTime>(SingletonFrom({Points})), Year)")]
        [DataRow("{ Mixed } included in Year", "In(As<DateTime>(SingletonFrom({Mixed})), Year)")]
        [DataRow("{ Mixed } properly included in Year", "ProperIn(As<DateTime>(SingletonFrom({Mixed})), Year)")]
        [DataRow("{ Points } during Year", "In(As<DateTime>(SingletonFrom({Points})), Year)")]
        public void A_List_Of_Choices_Is_Demoted_And_Its_Points_Compared(string expression, string shape) =>
            Shape(X(expression)).Should().Be(shape);

        // No interval is taken as an element of the other one promoted to a list; the phrase that tests whether an
        // interval lies within another is suggested where it reads the choice as an interval.
        [TestMethod]
        [DataRow("Intervals in Year", "In(Choice<*>, Interval<DateTime>). The left operand of in must be a point;*'included in'")]
        [DataRow("Intervals in day of Year", "In(Choice<*>, Interval<DateTime>). The left operand of in must be a point;*'included in day of'")]
        [DataRow("(P as Choice<FHIR.Period, Integer>) in P", "In(Choice<*>, *Period). The left operand of in must be a point;*'included in'")]
        [DataRow("Year contains Intervals", "Contains(Interval<DateTime>, Choice<*>). The right operand of contains must be a point;*'includes'")]
        [DataRow("{ Intervals } in Year", "In(List<Choice<*>>, Interval<DateTime>)")]
        [DataRow("{ (if true then P else 5) } in P", "In(List<Choice<*>>, *Period)")]
        [DataRow("{ (if true then P else 5) } in O.effective", "In(List<Choice<*>>, Choice<*>)")]
        [DataRow("{ Intervals } included in Year", "IncludedIn(List<Choice<*>>, Interval<DateTime>)")]
        public void A_Choice_Of_Intervals_Is_Not_Taken_As_An_Element(string expression, string error) =>
            X(expression, $"Could not resolve call to {error}.").Should().BeAssignableTo<BinaryExpression>()
                .Which.operand.Should().NotContain(operand => operand is ToList);

        // Several point types fit equally well, with properly as without it.
        [TestMethod]
        [DataRow("Points during Intervals")]
        [DataRow("Points properly during Intervals")]
        [DataRow("null properly included in Interval[null, null]")]
        public void Point_Types_That_Fit_Equally_Are_Ambiguous(string expression) =>
            X(expression, "*ambiguous*").Should().BeAssignableTo<BinaryExpression>();

        // The value promoted is cast to a string, or to the choice on the left, so its type has no interval
        // alternative.
        [TestMethod]
        [DataRow("(if true then 'a' else Code { code: 'a' }) in O.value", "String")]
        [DataRow("(if true then 'a' else Code { code: 'a' }) included in O.value", "String")]
        [DataRow("(if true then 'a' else Code { code: 'a' }) in (Year as Choice<Interval<DateTime>, String>)", "Choice<String, Code>")]
        public void A_Choice_In_A_Promoted_Point_Alternative_Is_List_Membership(string expression, string element)
        {
            var @in = X(expression).Should().BeOfType<In>().Subject;
            @in.operand[0].resultTypeSpecifier.ToString().Should().Be(element);
            @in.operand[1].Should().BeOfType<ToList>().Which.resultTypeSpecifier.ToString().Should().Be($"List<{element}>");
        }

        // A right operand that is no interval is left to list membership.
        [TestMethod]
        [DataRow("Mixed in { Mixed }", typeof(List))]
        [DataRow("Mixed included in { Mixed }", typeof(List))]
        [DataRow("Intervals in null", typeof(As))]
        public void A_Choice_In_A_List_Is_List_Membership(string expression, Type right)
        {
            var @in = X(expression).Should().BeOfType<In>().Subject;
            @in.operand[1].Should().BeOfType(right).And.BeAssignableTo<Expression>()
                .Which.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>();
        }

        [TestMethod]
        public void A_Fhir_Choice_Evaluates_By_Its_Point_Alternatives()
        {
            string[] phrases =
            [
                "in Y2020", "in day of Y2020", "included in Y2020", "during Y2020", "during day of Y2020", "properly during Y2020",
                "within 3 days of Y2020", "properly within 3 days of Y2020", "within 100 days of start Y2020",
            ];
            shouldAllBe("DateTimeObservation", true);
            shouldAllBe("O", true);
            shouldAllBe("LateObservation", false);
            shouldAllBe("PeriodObservation", null);

            void shouldAllBe(string observation, bool? expected) =>
                Evaluate([.. phrases.Select(phrase => $"{observation}.effective {phrase}")])
                    .Should().Equal(phrases.Select(_ => (object?)expected), observation);
        }

        private const string DateTimes = "Interval[@2020-02-01T00:00:00.000Z, @2020-03-01T00:00:00.000Z]";

        [TestMethod]
        public void A_Choice_Evaluates_By_The_Overload_It_Is_Resolved_To()
        {
            (string Expression, bool? Result)[] expected =
            [
                // Only interval alternatives.
                ($"({DateTimes} as Choice<Interval<DateTime>, Interval<Date>>) included in Y2020", true),
                ($"({DateTimes} as Choice<Interval<DateTime>, Interval<Date>>) during day of Y2020", true),
                ($"({DateTimes} as Choice<Interval<DateTime>, Interval<Date>>) within 3 days of Y2020", true),
                ($"({DateTimes} as Choice<Interval<DateTime>, Interval<Date>>) included in {DateTimes}", true),
                ($"({DateTimes} as Choice<Interval<DateTime>, Interval<Date>>) properly included in {DateTimes}", false),
                ("(Interval[@2020-02-01, @2020-03-01] as Choice<Interval<DateTime>, Interval<Date>>) included in Y2020", null),
                // A point and an interval alternative.
                ($"(if true then @2020-02-01T00:00:00.000Z else {DateTimes}) during Y2020", true),
                ($"(if false then @2020-02-01T00:00:00.000Z else {DateTimes}) during Y2020", null),
                ($"(if true then @2020-02-01T00:00:00.000Z else {DateTimes}) properly included in Y2020", true),
                ($"(if true then @2020-02-01T00:00:00.000Z else {DateTimes}) within 3 days of Y2020", true),
                // Only point alternatives.
                ("(@2020-02-01T00:00:00.000Z as Choice<DateTime, Integer>) in Y2020", true),
                ("(5 as Choice<DateTime, Integer>) in Y2020", null),
                // A list of choices.
                ("{ DateTimeObservation.effective } in Y2020", true),
                ("{ PeriodObservation.effective } in Y2020", null),
                ("{ DateTimeObservation.effective } during P", true),
                ($"{{ (if true then @2020-02-01T00:00:00.000Z else {DateTimes}) }} in Y2020", true),
                ($"{{ (if false then @2020-02-01T00:00:00.000Z else {DateTimes}) }} in Y2020", null),
            ];

            var results = Evaluate([.. expected.Select(e => e.Expression)]);
            expected.Zip(results, (e, result) => (e.Expression, (bool?)result)).Should().Equal(expected);
        }
    }
}
