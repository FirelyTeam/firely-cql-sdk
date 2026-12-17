/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.Json.Nodes;
using Hl7.Cql.CqlToElm.Test.ElmComparison;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The implicit conversion of a model type, such as <c>FHIR.date</c> to <c>Date</c>, calls a function of the helper
    /// library the model info names. As in the reference translator, that library must be included under its own name:
    /// otherwise the conversion is an error at the expression it converts, since the ELM would reference a library it
    /// has no include for.
    /// </summary>
    [TestClass]
    public class ModelConversionIncludeTest : Base
    {
        private const string NotIncluded =
            "The implicit conversion from {http://hl7.org/fhir}date to Date calls FHIRHelpers.ToDate, "
            + "but no library is included as FHIRHelpers. Include FHIRHelpers to use this conversion.";

        [TestMethod]
        public void Conversion_WithoutTheLibraryIncluded_IsAnErrorAtTheConvertedExpression()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define Age: CalculateAgeInYearsAt(Patient.birthDate, Today())
                """,
                NotIncluded);

            var error = library.GetErrors().Should().ContainSingle().Subject;
            error.startLine.Should().Be(4);
            error.startChar.Should().Be(35);

            // The call stays as a placeholder for the conversion, but names no library the ELM does not include.
            var age = library.ShouldDefine<ExpressionDef>("Age").expression.Should().BeOfType<CalculateAgeAt>().Subject;
            var call = age.operand[0].Should().BeOfType<FunctionRef>().Subject;
            call.name.Should().Be("ToDate");
            call.libraryName.Should().BeNull();
        }

        [TestMethod]
        public void Conversion_OfAnExpressionThatAppearsMoreThanOnce_IsReportedOnce()
        {
            // The timing phrase compares the converted birth date with both ends of the interval it builds.
            var library = CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define X: Today() within 3 days of (Patient.birthDate + 1 year)
                """,
                NotIncluded);

            ReferencesToLibrariesNotIncluded(library).Should().BeEmpty();
        }

        [TestMethod]
        public void Conversion_OfEachAlternativeOfAChoice_IsReportedOnce()
        {
            var cql = CqlLibraryString.Parse("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                define function F(o FHIR.Observation): ConvertsToString(o.value)
                """);
            var library = CreateCqlToolkit().AddCqlLibraries([cql]).TranslateToElm().ArtifactsById[cql].ResultElmLibrary!;

            library.GetErrors().Should().ContainSingle()
                .Which.message.Should().StartWith("The implicit conversion from").And.Contain("no library is included as FHIRHelpers");
            // No alternative's conversion names the library, not only the one reported.
            ReferencesToLibrariesNotIncluded(library).Should().BeEmpty();
        }

        private static IReadOnlyList<string> ReferencesToLibrariesNotIncluded(Library library) =>
            ElmOutputCheckers.ReferencesToLibrariesNotIncluded(JsonNode.Parse(library.SerializeToJson(writeIndented: false)));

        [TestMethod]
        public void Conversion_InAFunctionWithoutTheLibraryIncluded_IsAnError()
        {
            CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                define function Age(birthDate FHIR.date): CalculateAgeInYearsAt(birthDate, Today())
                """,
                NotIncluded);
        }

        [TestMethod]
        public void Conversion_WithTheLibraryIncludedUnderAnotherName_IsAnError()
        {
            // The model info names the library FHIRHelpers, and the reference translator resolves that name as a local
            // identifier, so an include called otherwise does not provide the conversion.
            CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1' called FH
                context Patient
                define Age: CalculateAgeInYearsAt(Patient.birthDate, Today())
                """,
                NotIncluded);
        }

        [TestMethod]
        public void Conversion_WithTheLibraryIncluded_CallsIt()
        {
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                context Patient
                define Age: CalculateAgeInYearsAt(Patient.birthDate, Today())
                """);

            var age = library.ShouldDefine<ExpressionDef>("Age").expression
                .Should().BeOfType<CalculateAgeAt>().Subject;
            var call = age.operand[0].Should().BeOfType<FunctionRef>().Subject;
            call.libraryName.Should().Be("FHIRHelpers");
            call.name.Should().Be("ToDate");
        }
    }
}
