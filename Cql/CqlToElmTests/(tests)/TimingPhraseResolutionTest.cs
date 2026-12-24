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
    /// The timing phrases <c>same as</c>, <c>same or before</c>, <c>same or after</c>, <c>meets</c>, <c>meets before</c>
    /// and <c>meets after</c> resolve their operator through overload resolution: an operand that fits through a
    /// conversion gets it, and operands that do not fit are reported. The shapes and the errors are those of the
    /// reference translator, except where a test says otherwise.
    /// </summary>
    [TestClass]
    public class TimingPhraseResolutionTest : Base
    {
        private static CqlLibraryString Cql(params string[] expressions) => CqlLibraryString.Parse($$"""
            library TimingPhraseResolution version '1.0.0'
            using FHIR version '4.0.1'
            include FHIRHelpers version '4.0.1'
            parameter O FHIR.Observation
            define D: @2020-01-02
            define DT: @2020-01-02T10:00:00.000Z
            define FD: FHIR.date { value: @2020-01-02 }
            define FDT: FHIR.dateTime { value: @2020-01-02T08:00:00.000Z }
            define Jan: Interval[@2020-01-01T00:00:00.000Z, @2020-01-31T23:59:59.999Z]
            define Feb: Interval[@2020-02-01T00:00:00.000Z, @2020-02-29T23:59:59.999Z]
            define P: FHIR.Period { start: FHIR.dateTime { value: @2020-01-01T00:00:00.000Z }, end: FHIR.dateTime { value: @2020-01-31T23:59:59.999Z } }
            define R: FHIR.Range { low: FHIR.Quantity { value: FHIR.decimal { value: 5.0 } }, high: FHIR.Quantity { value: FHIR.decimal { value: 8.0 } } }
            define Mixed: if true then DT else Jan
            define NoDT: if true then null else DT
            define NoStart: Interval(null as DateTime, @2020-01-31T00:00:00.000Z]
            define NoEnd: Interval[@2020-01-01T00:00:00.000Z, null as DateTime)
            define LIv: { Jan }
            {{string.Join('\n', expressions.Select((expression, index) => $"define X{index}: {expression}"))}}
            """);

        private static Expression X(string expression, params string[] expectedErrors) =>
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary(Cql(expression).Cql, expectedErrors)
                .ShouldDefine<ExpressionDef>("X0").expression;

        private static string Shape(Expression expression)
        {
            return expression switch
            {
                FunctionRef call => $"{call.name}({operands(call.operand)})",
                ExpressionRef reference => reference.name,
                Property property => property.path,
                Literal literal => literal.value,
                As cast => $"As<{cast.asTypeSpecifier}>({Shape(cast.operand)})",
                Null => "Null",
                If @if => $"If({Shape(@if.condition)}, {Shape(@if.then)}, {Shape(@if.@else)})",
                Interval interval => $"{(interval.lowClosed ? "[" : "(")}{Shape(interval.low)}, {Shape(interval.high)}{(interval.highClosed ? "]" : ")")}",
                UnaryExpression unary => $"{unary.GetType().Name}({Shape(unary.operand)})",
                BinaryExpression binary => $"{binary.GetType().Name}{precision(binary)}({operands(binary.operand)})",
                _ => expression.GetType().Name,
            };

            static string operands(IEnumerable<Expression> operands) => string.Join(", ", operands.Select(Shape));
            static string precision(Expression call) => call is IHasPrecision { precisionSpecified: true } hasPrecision ? $".{hasPrecision.precision}" : "";
        }

        // The point interval a point compared with an interval becomes.
        private static string PointInterval(string point) => $"If(IsNull({point}), Null, [{point}, {point}])";

        private static IEnumerable<object?[]> Resolved =>
        [
            // Points.
            ["DT same as DT", "SameAs(DT, DT)", true],
            ["FDT same day as DT", "SameAs.Day(ToDateTime(FDT), DT)", true],
            ["DT same as FDT", "SameAs(DT, ToDateTime(FDT))", false],
            ["FD same day as D", "SameAs.Day(ToDate(FD), D)", true],
            ["FDT same or before DT", "SameOrBefore(ToDateTime(FDT), DT)", true],
            ["DT same hour or before FDT", "SameOrBefore.Hour(DT, ToDateTime(FDT))", false],
            ["FDT same or after DT", "SameOrAfter(ToDateTime(FDT), DT)", false],
            ["FDT same day or after DT", "SameOrAfter.Day(ToDateTime(FDT), DT)", true],
            ["Jan starts same day as FDT", "SameAs.Day(Start(Jan), ToDateTime(FDT))", false],
            ["FDT same month as start P", "SameAs.Month(ToDateTime(FDT), Start(ToInterval(P)))", true],
            ["DT same day as null", "SameAs.Day(DT, As<DateTime>(Null))", null],
            // Intervals.
            ["Jan same as Jan", "SameAs(Jan, Jan)", true],
            ["P same as Jan", "SameAs(ToInterval(P), Jan)", true],
            ["Feb same day as P", "SameAs.Day(Feb, ToInterval(P))", false],
            ["P same month as P", "SameAs.Month(ToInterval(P), ToInterval(P))", true],
            ["P same or before Feb", "SameOrBefore(ToInterval(P), Feb)", true],
            ["P same day or after Feb", "SameOrAfter.Day(ToInterval(P), Feb)", false],
            ["Interval[1, 4] same or before Interval[4.0, 8.0]", "SameOrBefore([ToDecimal(1), ToDecimal(4)], [4.0, 8.0])", true],
            ["Jan meets Feb", "Meets(Jan, Feb)", true],
            ["P meets Feb", "Meets(ToInterval(P), Feb)", true],
            ["Feb meets day of P", "Meets.Day(Feb, ToInterval(P))", true],
            ["P meets before Feb", "MeetsBefore(ToInterval(P), Feb)", true],
            ["Feb meets before day of P", "MeetsBefore.Day(Feb, ToInterval(P))", false],
            ["Feb meets after P", "MeetsAfter(Feb, ToInterval(P))", true],
            ["P meets after day of Feb", "MeetsAfter.Day(ToInterval(P), Feb)", false],
            ["Interval[1, 4] meets Interval[5.0, 8.0]", "Meets([ToDecimal(1), ToDecimal(4)], [5.0, 8.0])", false],
            ["P meets null", "Meets(ToInterval(P), As<Interval<DateTime>>(Null))", null],
            ["Mixed meets Feb", "Meets(As<Interval<DateTime>>(Mixed), Feb)", null],
            // A point and an interval: same or before and same or after take the point as a point interval.
            ["DT same day or before Feb", $"SameOrBefore.Day({PointInterval("DT")}, Feb)", true],
            ["Feb same or after DT", $"SameOrAfter(Feb, {PointInterval("DT")})", true],
            ["NoDT same or before Feb", $"SameOrBefore({PointInterval("NoDT")}, Feb)", null],
            ["Jan same day or after NoDT", $"SameOrAfter.Day(Jan, {PointInterval("NoDT")})", null],
            ["P same day or before DT", $"SameOrBefore.Day(ToInterval(P), {PointInterval("DT")})", false],
            ["DT same or before P", $"SameOrBefore({PointInterval("DT")}, ToInterval(P))", false],
            ["D same day or before P", $"SameOrBefore.Day({PointInterval("ToDateTime(D)")}, ToInterval(P))", false],
            ["P same or after D", $"SameOrAfter(ToInterval(P), {PointInterval("ToDateTime(D)")})", false],
            ["D on or before P", $"SameOrBefore({PointInterval("ToDateTime(D)")}, ToInterval(P))", false],
            // The reference translator reports a FHIR dateTime with a Period; before and after take it here, and so do these.
            ["P same day or after FDT", $"SameOrAfter.Day(ToInterval(P), {PointInterval("ToDateTime(FDT)")})", false],
            ["1 same or before R", $"SameOrBefore({PointInterval("ToQuantity(1)")}, ToInterval(R))", true],
            ["P ends same day or before Feb", $"SameOrBefore.Day({PointInterval("End(ToInterval(P))")}, Feb)", true],
            // The reference translator takes the point from the interval here (PointFrom), which fails at run time for an
            // interval of more than one point; this translator makes the point an interval, as for on or before.
            ["FDT same day or before Feb", $"SameOrBefore.Day({PointInterval("ToDateTime(FDT)")}, Feb)", true],
            // The function syntax takes a point and an interval as the phrase does.
            ["SameOrBefore(DT, Feb)", $"SameOrBefore({PointInterval("DT")}, Feb)", true],
            ["SameOrAfter(Feb, DT)", $"SameOrAfter(Feb, {PointInterval("DT")})", true],
            ["SameOrAfter(D, P)", $"SameOrAfter({PointInterval("ToDateTime(D)")}, ToInterval(P))", false],
            ["SameOrBefore(DT, Feb, 'Day')", $"SameOrBefore.Day({PointInterval("DT")}, Feb)", true],
            // A FHIR instant with a Period, as a FHIR dateTime: the reference translator reports the dateTime (#2321).
            ["O.issued same month or before P", $"SameOrBefore.Month({PointInterval("ToDateTime(issued)")}, ToInterval(P))", true],
            ["O.issued on or before P", $"SameOrBefore({PointInterval("ToDateTime(issued)")}, ToInterval(P))", false],
            ["P same month or after O.issued", $"SameOrAfter.Month(ToInterval(P), {PointInterval("ToDateTime(issued)")})", true],
            // The null guard tests the point the interval is made from, which can be null when the interval is not.
            ["DT 3 days or less on or before NoStart", "And(In(DT, [Subtract(Start(NoStart), Quantity), Start(NoStart)]), Not(IsNull(Start(NoStart))))", false],
            ["DT 3 days or less before start NoStart", "And(In(DT, [Subtract(Start(NoStart), Quantity), Start(NoStart))), Not(IsNull(Start(NoStart))))", false],
            ["DT less than 3 days on or after NoEnd", "And(In(DT, [End(NoEnd), Add(End(NoEnd), Quantity))), Not(IsNull(End(NoEnd))))", false],
            ["DT less than 3 days before NoStart", "In(DT, (Subtract(Start(NoStart), Quantity), Start(NoStart)))", null],
            // A list of intervals is demoted, as any operand that takes a single value demotes one; the reference
            // translator reports these.
            ["LIv meets Feb", "Meets(SingletonFrom(LIv), Feb)", true],
            ["LIv overlaps Feb", "Overlaps(SingletonFrom(LIv), Feb)", false],
            ["LIv same as Jan", "SameAs(SingletonFrom(LIv), Jan)", true],
            ["LIv same or before Feb", "SameOrBefore(SingletonFrom(LIv), Feb)", true],
            // An interval of nulls takes the point type of the other one, and equality needs none.
            ["Interval[null, null] meets Feb", "Meets([As<DateTime>(Null), As<DateTime>(Null)], Feb)", false],
            ["Interval[null, null] same as Interval[null, null]", "SameAs([Null, Null], [Null, Null])", true],
        ];

        [TestMethod]
        public void An_Operand_That_Fits_Through_A_Conversion_Gets_It_And_The_Phrase_Evaluates()
        {
            // One library with all the phrases, translated once.
            var rows = Resolved.ToArray();
            var cql = Cql([.. rows.Select(row => (string)row[0]!)]);
            var toolkit = CreateCqlToolkit().AddFHIRHelpers().AddCqlLibraries([cql]);
            var library = toolkit.TranslateToElm().ArtifactsById[cql].ResultElmLibrary!.ShouldSucceed();
            rows.Select((row, index) => (row[0], Shape(library.ShouldDefine<ExpressionDef>($"X{index}").expression)))
                .Should().Equal(rows.Select(row => (row[0], (string)row[1]!)));

            using var invoker = toolkit.CreateLibrarySetInvoker();
            // The backend does not build a FHIR instant from its value, so the one of O is given.
            var observation = new Hl7.Fhir.Model.Observation { Issued = new DateTimeOffset(2020, 1, 2, 8, 0, 0, TimeSpan.Zero) };
            var context = FhirCqlContext.CreateContext(parameters: new Dictionary<string, object> { ["O"] = observation });
            rows.Select((row, index) => (row[0], invoker.InvokeLibraryDefinition(context, cql.LibraryIdentifier, $"X{index}")))
                .Should().Equal(rows.Select(row => (row[0], row[2])));
        }

        // The specification compares two points or two intervals with same as, and only intervals with meets.
        [TestMethod]
        [DataRow("1 same as 'a'", "SameAs(Integer, String)")]
        [DataRow("1 same as 1", "SameAs(Integer, Integer)")]
        [DataRow("DT same as Jan", "SameAs(DateTime, Interval<DateTime>)")]
        [DataRow("Jan same day as DT", "SameAs(Interval<DateTime>, DateTime) with precision day")]
        [DataRow("Jan starts same day as Jan", "SameAs(DateTime, Interval<DateTime>) with precision day")]
        [DataRow("Jan same as start Jan", "SameAs(Interval<DateTime>, DateTime)")]
        [DataRow("1 same or before 'a'", "SameOrBefore(Integer, String)")]
        [DataRow("Interval[1, 4] same or before 'a'", "SameOrBefore(Interval<Integer>, String)")]
        [DataRow("SameOrBefore(DT, Jan, 'abc')", "SameOrBefore(DateTime, Interval<DateTime>, String)")]
        [DataRow("SameOrBefore(DT, Interval[1, 4])", "SameOrBefore(DateTime, Interval<Integer>)")]
        [DataRow("1 same or after 'a'", "SameOrAfter(Integer, String)")]
        [DataRow("P same or before 1", "SameOrBefore({http://hl7.org/fhir}Period, Integer)")]
        [DataRow("null meets null", "Meets(Any, Any)")]
        // One conversion is applied, not the two from a FHIR date through a Date to a DateTime, as for before and after.
        [DataRow("FD same day as DT", "SameAs({http://hl7.org/fhir}date, DateTime) with precision day")]
        [DataRow("DT same or before FD", "SameOrBefore(DateTime, {http://hl7.org/fhir}date)")]
        [DataRow("1 meets 'a'", "Meets(Integer, String)")]
        [DataRow("DT meets Jan", "Meets(DateTime, Interval<DateTime>)")]
        [DataRow("Interval[1, 4] meets Jan", "Meets(Interval<Integer>, Interval<DateTime>)")]
        [DataRow("1 meets before 'a'", "MeetsBefore(Integer, String)")]
        [DataRow("Jan meets before DT", "MeetsBefore(Interval<DateTime>, DateTime)")]
        [DataRow("1 meets after 'a'", "MeetsAfter(Integer, String)")]
        [DataRow("DT meets after hour of Jan", "MeetsAfter(DateTime, Interval<DateTime>) with precision hour")]
        public void A_Mismatch_Is_Reported(string expression, string call) =>
            X(expression, $"Could not resolve call to {call}.").resultTypeSpecifier.Should().Be(SystemTypes.AnyType);

        // Without a type there is nothing to choose an overload by; a cast of one of the operands settles it.
        [TestMethod]
        public void Two_Untyped_Nulls_Are_Ambiguous()
        {
            X("null same as null", "Call to SameAs(Any, Any) is ambiguous with:*");
            Shape(X("null same as (null as DateTime)")).Should().Be("SameAs(As<DateTime>(Null), As<DateTime>(Null))");
        }

        // The comparison built on an operand without a start or end adds no error of its own.
        [TestMethod]
        [DataRow("1 starts same day as 'a'", "Start(Integer)")]
        [DataRow("1 ends same day or before Jan", "End(Integer)")]
        [DataRow("1 same or after start 'a'", "Start(String)")]
        public void An_Operand_Without_A_Start_Or_End_Is_Reported_Once(string expression, string call) =>
            X(expression, $"Could not resolve call to {call}.");

        [TestMethod]
        public void Both_Operands_Without_A_Start_Or_End_Are_Reported() =>
            X("1 starts same day as end 'a'", "Could not resolve call to Start(Integer).", "Could not resolve call to End(String).");

        // The null check of the right operand resolves too, and adds no error to that of the comparison.
        [TestMethod]
        public void A_Mismatch_Within_An_Offset_Is_Reported_Once()
        {
            Shape(X("DT 3 days or less before Feb")).Should().StartWith("And(In(DT, ").And.EndWith(", Not(IsNull(Start(Feb))))");
            X("'a' 3 days or less before Feb", "Could not resolve call to In(String, Interval<DateTime>).");
        }

        // The operators are declared as overlaps is, so the function syntax gives the ELM of the phrase.
        [TestMethod]
        [DataRow("Meets", "meets")]
        [DataRow("MeetsBefore", "meets before")]
        [DataRow("MeetsAfter", "meets after")]
        public void The_Function_Syntax_Of_Meets_Gives_The_Phrase(string function, string phrase) =>
            WithoutIdsAndLocators(X($"{function}(P, Feb)")).ToJsonString()
                .Should().Be(WithoutIdsAndLocators(X($"P {phrase} Feb")).ToJsonString());

        // Of a choice of a Period and a Range either could be meant, in function syntax as in the phrase.
        [TestMethod]
        [DataRow("Meets(if true then P else R, null)", "Meets")]
        [DataRow("Overlaps(if true then P else R, null)", "Overlaps")]
        [DataRow("(if true then P else R) meets null", "Meets")]
        public void A_Choice_Of_Intervals_Is_Ambiguous(string expression, string function) =>
            X(expression, $"Call to {function}(Choice<*>, Any) is ambiguous with:*");

        // Two intervals of Any have no point type to find a successor or an order by.
        [TestMethod]
        [DataRow("Interval[null, null] meets Interval[null, null]", "Meets(Interval<Any>, Interval<Any>)")]
        [DataRow("Interval[null, null] meets before Interval[null, null]", "MeetsBefore(Interval<Any>, Interval<Any>)")]
        [DataRow("Interval[null, null] meets after day of Interval[null, null]", "MeetsAfter(Interval<Any>, Interval<Any>) with precision day")]
        [DataRow("Interval[null, null] overlaps Interval[null, null]", "Overlaps(Interval<Any>, Interval<Any>)")]
        [DataRow("Interval[null, null] same or before Interval[null, null]", "SameOrBefore(Interval<Any>, Interval<Any>)")]
        [DataRow("Interval[null, null] on or after Interval[null, null]", "SameOrAfter(Interval<Any>, Interval<Any>)")]
        [DataRow("Meets(Interval[null, null], Interval[null, null])", "Meets(Interval<Any>, Interval<Any>)")]
        public void Two_Intervals_Without_A_Point_Type_Are_Reported(string expression, string call) =>
            X(expression, $"Could not resolve call to {call}.").resultTypeSpecifier.Should().Be(SystemTypes.AnyType);

        [TestMethod]
        public void A_List_Of_Intervals_Is_Reported_Without_List_Demotion() =>
            CreateCqlToolkit(DisableListDemotion: true).AddFHIRHelpers()
                .MakeLibrary(Cql("LIv meets Feb").Cql, "Could not resolve call to Meets(List<Interval<DateTime>>, Interval<DateTime>).");

        // An own function that takes the point and the interval comes before the System operator, which would convert the point.
        [TestMethod]
        public void An_Own_SameOrBefore_Takes_The_Operands_As_Written()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library OwnSameOrBefore version '1.0.0'
                define function SameOrBefore(value Integer, other Interval<Integer>): 'own'
                define X: SameOrBefore(1, Interval[1, 4])
                """);
            library.ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<FunctionRef>()
                .Which.operand[0].Should().BeOfType<Literal>();
        }

        // An own function that does not apply leaves the System operator its own error.
        [TestMethod]
        public void An_Own_SameOrBefore_That_Does_Not_Apply_Keeps_The_Ambiguity() =>
            CreateCqlToolkit().MakeLibrary("""
                library OwnSameOrBefore version '1.0.0'
                define function SameOrBefore(value Integer): 'own'
                define X: SameOrBefore(null, null)
                """, "Call to SameOrBefore(Any, Any) is ambiguous with:*");

        // The point is made an interval for the System operator only, not for an own function that takes two intervals.
        [TestMethod]
        public void An_Own_SameOrBefore_Of_Intervals_Does_Not_Take_A_Point() =>
            CreateCqlToolkit().MakeLibrary("""
                library OwnSameOrBefore version '1.0.0'
                define function SameOrBefore(one Interval<Integer>, other Interval<DateTime>): 'own'
                define X: SameOrBefore(1, null as Interval<DateTime>)
                """, "Could not resolve call to SameOrBefore(Integer, Interval<DateTime>).");
    }
}
