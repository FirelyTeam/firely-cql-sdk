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
    /// No interval is promoted to a list to make a phrase fit. An untyped null there is a point, and a choice on the right
    /// is read as its interval alternative before a list alternative that fits no better.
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
            parameter DateInterval Choice<Interval<Date>, Integer>
            parameter IntervalOrList Choice<Interval<DateTime>, List<DateTime>>
            parameter ListOrInterval Choice<List<DateTime>, Interval<DateTime>>
            parameter DateIntervalOrList Choice<Interval<Date>, List<DateTime>>
            parameter IntervalOrString Choice<Interval<DateTime>, String>
            parameter StringOrCode Choice<String, Code>
            parameter IntegerOrString Choice<Integer, String>
            parameter DecimalIntervalOrIntegers Choice<Interval<Decimal>, List<Integer>>
            parameter DecimalIntervalOrStrings Choice<Interval<Decimal>, List<String>>
            parameter DateTimeOrString Choice<DateTime, String>
            parameter IntervalOrChoices Choice<Interval<DateTime>, List<Choice<DateTime, String>>>
            parameter IntervalOrWiderChoices Choice<Interval<DateTime>, List<Choice<DateTime, String, Code>>>
            parameter DT DateTime
            parameter Year Interval<DateTime>
            define P: FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z }, end: FHIR.dateTime { value: @2020-04-01T00:00:00.000Z } }
            define Y2020: Interval[@2020-01-01T00:00:00.000Z, @2020-12-31T00:00:00.000Z]
            define DateTimeObservation: FHIR.Observation { effective: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z } }
            define LateObservation: FHIR.Observation { effective: FHIR.dateTime { value: @2022-03-01T00:00:00.000Z } }
            define PeriodObservation: FHIR.Observation { effective: P }
            define StringObservation: FHIR.Observation { value: FHIR.string { value: 'a' } }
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
        [DataRow("DateOrInterval properly during Year", "ProperIncludedIn(As<Interval<DateTime>>(DateOrInterval), Year)")]
        [DataRow("DateOrInterval in Year", "In(ToDateTime(As<Date>(DateOrInterval)), Year)")]
        // within is defined for a point, so it takes the point alternative whatever that costs; starts and ends take the interval.
        [DataRow("DateOrInterval within 3 days of Year", $"In(ToDateTime(As<Date>(DateOrInterval)), {Around})")]
        [DataRow("DateOrInterval occurs properly within 3 days of Year", $"In(ToDateTime(As<Date>(DateOrInterval)), {ProperlyAround})")]
        [DataRow("DateOrInterval within 3 days of start Year", $"And(In(ToDateTime(As<Date>(DateOrInterval)), {AroundStart}), Not(IsNull(Start(Year))))")]
        [DataRow("DateOrInterval starts within 3 days of Year", $"In(Start(As<Interval<DateTime>>(DateOrInterval)), {Around})")]
        [DataRow("DateOrInterval ends within 3 days of Year", $"In(End(As<Interval<DateTime>>(DateOrInterval)), {Around})")]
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
        // The ELM-to-C# backend has no properly in with a precision for a point of type Any.
        [DataRow("null properly included in day of Interval[null, null]")]
        public void Point_Types_That_Fit_Equally_Are_Ambiguous(string expression) =>
            X(expression, "*ambiguous*").Should().BeAssignableTo<BinaryExpression>();

        // An untyped null is a point of the point type of the interval on the right. An interval of Any has none, so the
        // null is not cast there.
        [TestMethod]
        [DataRow("Interval[null, null]", "Null<Any>", "Interval[Null<Any>, Null<Any>]")]
        [DataRow("Interval[1, 4]", "As<Integer>(Null<Any>)", "Interval[Literal, Literal]")]
        [DataRow("Year", "As<DateTime>(Null<Any>)", "Year")]
        [DataRow("P", "As<DateTime>(Null<Any>)", "FHIRHelpers.ToInterval(P)")]
        [DataRow("IntervalOrList", "As<DateTime>(Null<Any>)", "As<Interval<DateTime>>(IntervalOrList)")]
        public void A_Null_Is_Read_As_A_Point(string interval, string left, string right) =>
            Shapes(NullIn(interval))
                .Should().Equal(NullPhrases.Select(phrase => $"{(phrase.StartsWith("properly") ? "ProperIn" : "In")}({left}, {right})"));

        private static readonly string[] NullPhrases = ["in", "included in", "during", "properly included in", "properly during"];

        private static string[] NullIn(params string[] intervals) =>
            [.. intervals.SelectMany(interval => NullPhrases.Select(phrase => $"null {phrase} {interval}"))];

        [TestMethod]
        public void A_Null_In_An_Interval_Evaluates_To_Null()
        {
            string[] expressions = [.. NullIn("Interval[null, null]", "Interval[1, 4]", "Y2020", "P"), "null in day of Interval[null, null]"];

            Evaluate(expressions).Should().Equal(expressions.Select(_ => (object?)null));
        }

        // The reference translator lets the uses of an operator earlier in the library decide the overload of a later one.
        [TestMethod]
        public void A_Null_Is_Read_The_Same_Whatever_Is_Defined_Around_It()
        {
            string[] others =
            [
                "3 in Interval[1, 4]", "3.0 in Interval[1.0, 4.0]", "DT in Year", "@2020-01-01 in Interval[@2020-01-01, @2020-01-02]",
                "3.0 properly included in Interval[1.0, 4.0]", "DT properly included in Year", "Year properly included in Year", "1 in { 1 }",
            ];
            var nulls = NullIn("Interval[null, null]", "Interval[1, 4]", "Interval[@2020-01-01, @2020-01-02]", "Year");
            var alone = Shapes(nulls);

            Shapes([.. others, .. nulls])[others.Length..].Should().Equal(alone);
            Shapes([.. nulls, .. others])[..nulls.Length].Should().Equal(alone);
        }

        // The alternatives of the choice on the right are ranked by the conversion they need, and an interval goes before
        // a list, in whichever order the choice names them.
        [TestMethod]
        [DataRow("DT in IntervalOrList", "In(DT, As<Interval<DateTime>>(IntervalOrList))")]
        [DataRow("DT in ListOrInterval", "In(DT, As<Interval<DateTime>>(ListOrInterval))")]
        [DataRow("DT properly included in IntervalOrList", "ProperIn(DT, As<Interval<DateTime>>(IntervalOrList))")]
        [DataRow("Year during IntervalOrList", "IncludedIn(Year, As<Interval<DateTime>>(IntervalOrList))")]
        [DataRow("Mixed in IntervalOrList", "In(As<DateTime>(Mixed), As<Interval<DateTime>>(IntervalOrList))")]
        [DataRow("Mixed in ListOrInterval", "In(As<DateTime>(Mixed), As<Interval<DateTime>>(ListOrInterval))")]
        [DataRow("Mixed during IntervalOrList", "In(As<DateTime>(Mixed), As<Interval<DateTime>>(IntervalOrList))")]
        [DataRow("Mixed properly during IntervalOrList", "ProperIn(As<DateTime>(Mixed), As<Interval<DateTime>>(IntervalOrList))")]
        [DataRow("IntervalOrList contains Mixed", "Contains(As<Interval<DateTime>>(IntervalOrList), As<DateTime>(Mixed))")]
        // The interval alternative needs a conversion here, the list alternative does not.
        [DataRow("DT in DateIntervalOrList", "In(DT, As<List<DateTime>>(DateIntervalOrList))")]
        [DataRow("Mixed in DateIntervalOrList", "In(Mixed, As<List<Choice<DateTime, Interval<DateTime>>>>(DateIntervalOrList))")]
        [DataRow("DateIntervalOrList contains Mixed", "Contains(As<List<Choice<DateTime, Interval<DateTime>>>>(DateIntervalOrList), Mixed)")]
        // Integer fits the list exactly, and the interval only by a conversion. These evaluate to
        // false for a value in the list, as they do for a choice on the right without an interval alternative.
        [DataRow("IntegerOrString in DecimalIntervalOrIntegers", "In(IntegerOrString, As<List<Choice<Integer, String>>>(DecimalIntervalOrIntegers))")]
        [DataRow("DecimalIntervalOrIntegers contains IntegerOrString", "Contains(As<List<Choice<Integer, String>>>(DecimalIntervalOrIntegers), IntegerOrString)")]
        // String fits the list exactly, and no alternative fits the interval without a conversion.
        [DataRow("IntegerOrString in DecimalIntervalOrStrings", "In(IntegerOrString, As<List<Choice<Integer, String>>>(DecimalIntervalOrStrings))")]
        // The list holds the choice itself, or a wider one.
        [DataRow("DateTimeOrString in IntervalOrChoices", "In(DateTimeOrString, As<List<Choice<DateTime, String>>>(IntervalOrChoices))")]
        [DataRow("DateTimeOrString in IntervalOrWiderChoices", "In(DateTimeOrString, As<List<Choice<DateTime, String>>>(IntervalOrWiderChoices))")]
        [DataRow("ListOrInterval contains Mixed", "Contains(As<Interval<DateTime>>(ListOrInterval), As<DateTime>(Mixed))")]
        public void An_Interval_Alternative_On_The_Right_Goes_Before_A_List_That_Fits_No_Better(string expression, string shape) =>
            Shape(X(expression)).Should().Be(shape);

        // A point alternative of the choice on the right is promoted to a list for a list on the left. The list itself is
        // not promoted, and a choice that keeps its interval alternative is not.
        [TestMethod]
        [DataRow("{ 'a' } included in O.value", "IncludedIn({Literal}, ToList(FHIRHelpers.ToString(As<string>(O.value))))")]
        [DataRow("{ 'a' } during O.value", "IncludedIn({Literal}, ToList(FHIRHelpers.ToString(As<string>(O.value))))")]
        [DataRow("{ 'a' } properly included in O.value", "ProperIncludedIn({Literal}, ToList(FHIRHelpers.ToString(As<string>(O.value))))")]
        [DataRow("{ 'a' } in O.value", "In(SingletonFrom({Literal}), ToList(FHIRHelpers.ToString(As<string>(O.value))))")]
        [DataRow("{ 'a' } included in IntervalOrString", "IncludedIn({Literal}, ToList(As<String>(IntervalOrString)))")]
        [DataRow("{ StringOrCode } included in IntervalOrString", "IncludedIn({StringOrCode}, ToList(As<Choice<String, Code>>(IntervalOrString)))")]
        public void A_List_In_A_Choice_With_A_Point_Alternative_Is_List_Inclusion(string expression, string shape) =>
            Shape(X(expression)).Should().Be(shape);

        [TestMethod]
        [DataRow("{ StringOrCode } in IntervalOrString", "In(List<Choice<*>>, Choice<*>)")]
        [DataRow("{ DT } included in IntervalOrString", "IncludedIn(List<DateTime>, Choice<*>)")]
        // The dateTime alternative could be promoted, but that would leave out a Period that the DateTime lies in.
        [DataRow("{ DT } included in O.value", "IncludedIn(List<DateTime>, Choice<*>)")]
        [DataRow("{ { DT } } included in O.value", "IncludedIn(List<List<DateTime>>, Choice<*>)")]
        [DataRow("{ (if true then P else 5) } included in IntervalOrString", "IncludedIn(List<Choice<*>>, Choice<*>)")]
        [DataRow("{ 'a' } included in day of O.value", "IncludedIn(List<String>, Choice<*>) with precision day")]
        public void A_List_That_Fits_No_Alternative_Of_A_Choice_Is_Reported(string expression, string error) =>
            X(expression, $"Could not resolve call to {error}.").GetErrors().Should().ContainSingle();

        // An interval alternative is cast to and then converted by its point type, as an interval that is no choice is.
        [TestMethod]
        [DataRow("DateInterval included in Year", "IncludedIn(Query, Year)")]
        [DataRow("DateInterval during day of Year", "IncludedIn.Day(Query, Year)")]
        [DataRow("DateInterval properly included in Year", "ProperIncludedIn(Query, Year)")]
        [DataRow("DateInterval within 3 days of Year", $"IncludedIn(Query, {Around})")]
        [DataRow("DateInterval during P", "IncludedIn(Query, FHIRHelpers.ToInterval(P))")]
        [DataRow("DateInterval overlaps Year", "Overlaps(Query, Year)")]
        public void An_Interval_Alternative_Is_Converted_By_Its_Point_Type(string expression, string shape)
        {
            var result = X(expression);
            Shape(result).Should().Be(shape);

            var conversion = ((BinaryExpression)result).operand[0].Should().BeOfType<Query>().Subject;
            conversion.resultTypeSpecifier.ToString().Should().Be("Interval<DateTime>");
            Shape(conversion.source.Should().ContainSingle().Subject.expression).Should().Be("As<Interval<Date>>(DateInterval)");
        }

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
                // A choice of a Date and an interval.
                ($"(@2020-01-02 as Choice<Date, Interval<DateTime>>) within 3 days of {DateTimes}", false),
                ($"(@2020-01-31 as Choice<Date, Interval<DateTime>>) within 3 days of {DateTimes}", true),
                ($"({DateTimes} as Choice<Date, Interval<DateTime>>) within 3 days of {DateTimes}", null),
                // A choice on the right.
                ("(@2020-02-01T00:00:00.000Z as Choice<DateTime, Integer>) in (Y2020 as Choice<Interval<DateTime>, List<DateTime>>)", true),
                ("@2020-02-01T00:00:00.000Z in (Y2020 as Choice<Interval<DateTime>, List<DateTime>>)", true),
                ("@2021-02-01T00:00:00.000Z in (Y2020 as Choice<Interval<DateTime>, List<DateTime>>)", false),
                ("@2020-02-01T00:00:00.000Z in ({ @2020-02-01T00:00:00.000Z } as Choice<Interval<DateTime>, List<DateTime>>)", false),
                // The element needs a conversion for the interval alternative on the right, and none for the list.
                ("(@2020-01-02 as Choice<Date, Integer>) in ({ @2020-01-02 } as Choice<Interval<DateTime>, List<Date>>)", true),
                ("({ @2020-01-02 } as Choice<Interval<DateTime>, List<Date>>) contains (@2020-01-02 as Choice<Date, Integer>)", true),
                ("('a' as Choice<Integer, String>) in ({ 'a' } as Choice<Interval<Decimal>, List<String>>)", true),
                ("(@2020-02-01T00:00:00.000Z as Choice<DateTime, String>) in ({ @2020-02-01T00:00:00.000Z } as Choice<Interval<DateTime>, List<Choice<DateTime, String>>>)", true),
                // It needs the same conversion for both.
                ("(5 as Choice<Integer, String>) in (Interval[1.0, 9.0] as Choice<List<Decimal>, Interval<Decimal>>)", true),
                // A list on the left of a choice with a point alternative.
                ("{ 'a' } included in ('a' as Choice<Interval<DateTime>, String>)", true),
                ("{ 'a', 'b' } included in ('a' as Choice<Interval<DateTime>, String>)", false),
                ("{ 'a' } included in StringObservation.value", true),
                ("{ 'b' } included in StringObservation.value", false),
                ("{ 'a' } properly included in StringObservation.value", false),
                // An interval alternative whose points are converted.
                ("(Interval[1, 2] as Choice<Interval<Integer>, String>) included in Interval[1.0, 4.0]", true),
                ("(Interval[1, 7] as Choice<Interval<Integer>, String>) included in Interval[1.0, 4.0]", false),
                ("('a' as Choice<Interval<Integer>, String>) included in Interval[1.0, 4.0]", null),
                ("(Interval[1, 2] as Choice<Interval<Integer>, Interval<Long>>) included in Interval[1.0, 4.0]", true),
                ("(Interval[@2020-02-01, @2020-03-01] as Choice<Interval<Date>, Integer>) during day of Y2020", true),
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
