/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Elm;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// <c>start of</c> and <c>end of</c> over a choice that has an interval alternative, or an alternative that converts
    /// implicitly to an interval: the choice is cast to that alternative, as the Choice Types section of the developer's
    /// guide prescribes, and converted where its model says so, as the reference translator writes
    /// <c>Start(FHIRHelpers.ToInterval(As(effective, FHIR.Period)))</c>.
    /// </summary>
    [TestClass]
    public class StartEndChoiceTest : Base
    {
        private static Library Translate(string body, params string[] expectedErrors) =>
            CreateCqlToolkit(AmbiguousTypeBehavior: AmbiguousTypeBehavior.PreferModel)
                .AddFHIRHelpers()
                .MakeLibrary($"""
                    library StartEndChoice version '1.0.0'
                    using FHIR version '4.0.1'
                    include FHIRHelpers version '4.0.1'
                    context Patient
                    {body}
                    """, expectedErrors);

        // Three libraries of the demo corpus, translated once for all the rows that read them.
        private static readonly Lazy<CqlToolkit> DemoCorpus = new(() =>
        {
            var corpus = new DirectoryInfo(AppContext.BaseDirectory).FindParentDirectoryContaining("Cql-Sdk.slnf")!
                .GetDirectories("Cql/CoreTests/Input/LibrarySets/Demo/Cql").Single();
            var files = new[] { "FHIRHelpers", "MATGlobalCommonFunctionsFHIR4", "CumulativeMedicationDurationFHIR4" }
                .Select(name => new FileInfo(Path.Combine(corpus.FullName, $"{name}.cql")));
            return CreateCqlToolkit(AmbiguousTypeBehavior: AmbiguousTypeBehavior.PreferModel)
                .AddCqlLibraryFiles(files)
                .TranslateToElm();
        });

        private static Expression FunctionBody(Library library) =>
            library.statements.OfType<FunctionDef>().Single(f => f.name == "N").expression;

        private static Expression ShouldCastTo(Expression operand, TypeSpecifier type)
        {
            var cast = operand.Should().BeOfType<As>().Subject;
            cast.asTypeSpecifier.Should().Be(type);
            cast.resultTypeSpecifier.Should().Be(type);
            return cast.operand;
        }

        [TestMethod]
        [DataRow("start of", typeof(Start), "Interval<DateTime>, Interval<Date>")]
        [DataRow("end of", typeof(End), "Interval<DateTime>, Interval<Date>")]
        [DataRow("start of", typeof(Start), "Interval<Date>, Interval<DateTime>")]
        [DataRow("end of", typeof(End), "Interval<Date>, Interval<DateTime>")]
        public void Over_A_Choice_Of_Two_Interval_Types_Casts_To_The_One_The_Other_Converts_To(string op, Type expected, string alternatives)
        {
            var library = Translate($"define function N(x Choice<{alternatives}>): {op} x");
            var body = FunctionBody(library);

            body.GetErrors().Should().BeEmpty();
            body.Should().BeOfType(expected);
            body.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            ShouldCastTo(((UnaryExpression)body).operand, SystemTypes.DateTimeType.ToIntervalType())
                .Should().BeOfType<OperandRef>();
        }

        [TestMethod]
        [DataRow("start of", "Start", "FHIR.Range, FHIR.Period")]
        [DataRow("end of", "End", "FHIR.Period, FHIR.Range")]
        [DataRow("start of", "Start", "Interval<Integer>, Interval<Time>")]
        public void Over_A_Choice_Of_Intervals_Of_Unrelated_Point_Types_Is_Ambiguous(string op, string name, string alternatives)
        {
            var library = Translate($"define function N(x Choice<{alternatives}>): {op} x",
                $"Call to operator {name}(Choice<*>) is ambiguous with:*");

            FunctionBody(library).GetErrors().Should().ContainSingle();
        }

        [TestMethod]
        public void An_Overloaded_Operator_Over_A_Tied_Choice_Is_Ambiguous_Rather_Than_Taking_Another_Overload()
        {
            // The List<T> overload of IncludedIn would match too, by promoting both choices to lists.
            var library = Translate("define function N(x Choice<FHIR.Range, FHIR.Period>, y Choice<FHIR.Range, FHIR.Period>): IncludedIn(x, y)",
                "Call to operator IncludedIn(Choice<*>, Choice<*>) is ambiguous with:*");

            FunctionBody(library).GetErrors().Should().ContainSingle();
        }

        [TestMethod]
        public void Over_A_Condition_Onset_Is_Ambiguous()
        {
            var library = Translate("define X: end of First([Condition]).onset", "Call to operator End(Choice<*>) is ambiguous with:*");

            library.statements.Single(s => s.name == "X").GetErrors().Should().ContainSingle();
        }

        [TestMethod]
        public void Over_An_Observation_Value_Is_Ambiguous()
        {
            var library = Translate("define X: start of First([Observation]).value", "Call to operator Start(Choice<*>) is ambiguous with:*");

            library.statements.Single(s => s.name == "X").GetErrors().Should().ContainSingle();
        }

        [TestMethod]
        [DataRow("start of", typeof(Start))]
        [DataRow("end of", typeof(End))]
        public void Over_A_Choice_With_One_Interval_Alternative_Casts_To_It(string op, Type expected)
        {
            var library = Translate($"define function N(x Choice<Interval<DateTime>, Integer>): {op} x");
            var body = FunctionBody(library);

            body.GetErrors().Should().BeEmpty();
            body.Should().BeOfType(expected);
            body.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            ShouldCastTo(((UnaryExpression)body).operand, SystemTypes.DateTimeType.ToIntervalType())
                .Should().BeOfType<OperandRef>();
        }

        [TestMethod]
        [DataRow("start of", typeof(Start), "Choice<FHIR.dateTime, FHIR.Period>")]
        [DataRow("end of", typeof(End), "Choice<FHIR.dateTime, FHIR.Period>")]
        [DataRow("start of", typeof(Start), "Choice<FHIR.Period, FHIR.dateTime>")]
        [DataRow("end of", typeof(End), "Choice<FHIR.Period, FHIR.dateTime>")]
        public void Over_A_Choice_Of_DateTime_And_Period_Casts_To_Period_And_Converts(string op, Type expected, string choice)
        {
            var library = Translate($"define function N(x {choice}): {op} x");
            var body = FunctionBody(library);

            body.GetErrors().Should().BeEmpty();
            body.Should().BeOfType(expected);
            body.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            var toInterval = ((UnaryExpression)body).operand.Should().BeOfType<FunctionRef>().Subject;
            toInterval.libraryName.Should().Be("FHIRHelpers");
            toInterval.name.Should().Be("ToInterval");
            toInterval.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType.ToIntervalType());
            var cast = toInterval.operand.Should().ContainSingle().Subject.Should().BeOfType<As>().Subject;
            cast.asType.Should().Be(TestExtensions.ForFhir("Period").name);
            cast.operand.Should().BeOfType<OperandRef>();
        }

        [TestMethod]
        public void Over_A_FHIR_Choice_Element_Translates_As_The_Reference_Translator_Does()
        {
            // The definition of CumulativeMedicationDurationFHIR4 that the reference ELM writes as
            // Start(FHIRHelpers.ToInterval(As(effective, FHIR.Period))); the Add over the start is typed
            // DateTime.
            var library = Translate("""
                define function N(Administration MedicationAdministration):
                  Administration M
                    let startDate: start of Administration.effective
                    return startDate + 1 day
                """);
            var body = FunctionBody(library);

            library.GetErrors().Should().BeEmpty();
            var query = body.Should().BeOfType<Query>().Subject;
            var start = query.let.Should().ContainSingle().Subject.expression.Should().BeOfType<Start>().Subject;
            start.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            var toInterval = start.operand.Should().BeOfType<FunctionRef>().Subject;
            toInterval.name.Should().Be("ToInterval");
            var cast = toInterval.operand.Should().ContainSingle().Subject.Should().BeOfType<As>().Subject;
            cast.asType.Should().Be(TestExtensions.ForFhir("Period").name);
            cast.operand.Should().BeOfType<Property>().Which.path.Should().Be("effective");
            query.@return.expression.Should().BeOfType<Add>().Which.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
        }

        [TestMethod]
        [DataRow("start of")]
        [DataRow("end of")]
        public void Over_A_Choice_Without_An_Interval_Alternative_Still_Fails(string op)
        {
            var library = Translate($"define function N(x Choice<Integer, String>): {op} x",
                $"Could not resolve call to operator {(op == "start of" ? "Start" : "End")} with signature (Choice<Integer, String>).");

            FunctionBody(library).GetErrors().Should().ContainSingle();
        }

        [TestMethod]
        [DataRow("start of Interval[@2020-01-01T, @2021-01-01T]")]
        [DataRow("start of Period { start: dateTime { value: @2020-01-01T } }")]
        public void Over_A_Non_Choice_Is_Unchanged(string expression)
        {
            var library = Translate($"define X: {expression}");
            var start = library.statements.Single(s => s.name == "X").expression.Should().BeOfType<Start>().Subject;

            start.GetErrors().Should().BeEmpty();
            start.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            start.operand.Should().NotBeOfType<As>();
        }

        [TestMethod]
        public void Another_Generic_Interval_Operator_Over_A_Choice_Casts_Too()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("width of (if true then Interval[1, 5] else 'a')");
            var width = library.statements.Single(s => s.name != "Patient").expression.Should().BeOfType<Width>().Subject;

            width.GetErrors().Should().BeEmpty();
            width.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            ShouldCastTo(width.operand, SystemTypes.IntegerType.ToIntervalType());
            Run<int?>(width, library).Should().Be(4);
        }

        [TestMethod]
        [DataRow("CumulativeMedicationDurationFHIR4-1.0.000", "MedicationAdministrationPeriod")]
        [DataRow("MATGlobalCommonFunctionsFHIR4-6.1.000", "Normalize Abatement")]
        [DataRow("MATGlobalCommonFunctionsFHIR4-6.1.000", "Prevalence Period")]
        [DataRow("MATGlobalCommonFunctionsFHIR4-6.1.000", "Latest")]
        [DataRow("MATGlobalCommonFunctionsFHIR4-6.1.000", "Earliest")]
        public void Definitions_Of_The_Demo_Corpus_Translate_Without_Errors(string library, string definition)
        {
            var elm = DemoCorpus.Value.ArtifactsById.Single(artifact => artifact.Key.ToString() == library).Value.ResultElmLibrary!;

            var statements = elm.statements.Where(s => s.name == definition).ToArray();
            statements.Should().NotBeEmpty();
            statements.SelectMany(s => s.GetErrors()).Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("start of", 2020)]
        [DataRow("end of", 2021)]
        public void Over_A_Choice_Evaluates_To_The_Boundary_Of_The_Interval(string op, int year)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(
                $"{op} (if true then Interval[@2020-01-01T, @2021-01-01T] else 5)");
            var boundary = library.statements.Single(s => s.name != "Patient").expression;

            boundary.GetErrors().Should().BeEmpty();
            ((UnaryExpression)boundary).operand.Should().BeOfType<As>();
            Run<CqlDateTime>(boundary, library)!.Value.Year.Should().Be(year);
        }

        [TestMethod]
        [DataRow("start of")]
        [DataRow("end of")]
        public void Over_A_Choice_Holding_Another_Alternative_Evaluates_To_Null(string op)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(
                $"{op} (if false then Interval[@2020-01-01T, @2021-01-01T] else 5)");
            var boundary = library.statements.Single(s => s.name != "Patient").expression;

            boundary.GetErrors().Should().BeEmpty();
            Run(boundary, library).Should().BeNull();
        }
    }
}
