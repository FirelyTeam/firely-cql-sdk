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

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// An unqualified type name that more than one explicitly declared model declares resolves to the first model the
    /// library declares, its default model, when that model is one of them, as in the reference translator.
    /// </summary>
    [TestClass]
    public class MultipleModelTypeNameTest : Base
    {
        private const string QICoreTemplate = "http://hl7.org/fhir/us/qicore/StructureDefinition/qicore-allergyintolerance";
        private const string USCoreTemplate = "http://hl7.org/fhir/us/core/StructureDefinition/us-core-allergyintolerance";

        private static CqlToolkit CreateToolkit() =>
            CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]);

        private static Library Translate(string usings, string body, params string[] expectedErrors) =>
            CreateToolkit().MakeLibrary($"""
                library MultipleModels version '1.0.0'
                {usings}
                context Patient
                {body}
                """, expectedErrors);

        private static Retrieve RetrieveOf(Library library, string name) =>
            library.statements.Single(s => s.name == name).expression.Should().BeOfType<Retrieve>().Subject;

        [TestMethod]
        [DataRow("using QICore version '6.0.0'\nusing USCore version '6.1.0'", QICoreTemplate)]
        [DataRow("using USCore version '6.1.0'\nusing QICore version '6.0.0'", USCoreTemplate)]
        public void A_Name_Both_Models_Declare_Resolves_To_The_First_Declared(string usings, string template)
        {
            var library = Translate(usings, "define Allergies: [AllergyIntolerance]");

            RetrieveOf(library, "Allergies").templateId.Should().Be(template);
        }

        [TestMethod]
        [DataRow("using QICore version '6.0.0'\nusing USCore version '6.1.0'", "QICore", "USCore")]
        [DataRow("using USCore version '6.1.0'\nusing QICore version '6.0.0'", "USCore", "QICore")]
        public void A_Name_Both_Models_Declare_Warns_On_The_Type_Name(string usings, string first, string second)
        {
            var library = Translate(usings, "define Allergies: [AllergyIntolerance]");

            var warning = library.ShouldHaveSingleWarning(AmbiguityWarning("AllergyIntolerance", first, second));
            // The position of the type name inside the retrieve brackets.
            warning.Span().Should().Be("5:20-5:37");
        }

        [TestMethod]
        [DataRow("define function F(x AllergyIntolerance): x")]
        [DataRow("define function F(x Choice<Integer, AllergyIntolerance>): x")]
        [DataRow("define F: null is AllergyIntolerance")]
        [DataRow("define F: null as AllergyIntolerance")]
        [DataRow("define F: cast null as AllergyIntolerance")]
        [DataRow("define F: List<AllergyIntolerance> { }")]
        [DataRow("define F: AllergyIntolerance { clinicalStatus: null }")]
        public void A_Name_Both_Models_Declare_Warns_Wherever_It_Is_Used(string body)
        {
            Translate("using QICore version '6.0.0'\nusing USCore version '6.1.0'", body)
                .ShouldHaveSingleWarning(AmbiguityWarning("AllergyIntolerance", "QICore", "USCore"));
        }

        [TestMethod]
        public void A_Name_Both_Models_Declare_Warns_In_A_Parameter_Type()
        {
            CreateToolkit().MakeLibrary("""
                library MultipleModels version '1.0.0'
                using QICore version '6.0.0'
                using USCore version '6.1.0'
                parameter P AllergyIntolerance
                """).ShouldHaveSingleWarning(AmbiguityWarning("AllergyIntolerance", "QICore", "USCore"));
        }

        [TestMethod]
        public void A_Name_Only_One_Model_And_System_Declare_Does_Not_Warn()
        {
            // FHIR and System both declare Quantity: AmbiguousTypeBehavior decides that, without a warning.
            var library = Translate("using FHIR version '4.0.1'", "define function F(x Quantity): x");

            library.GetErrors().Should().BeEmpty();
            library.statements.OfType<FunctionDef>().Single().operand.Single().operandTypeSpecifier
                .Should().BeOfType<NamedTypeSpecifier>().Which.name.Name.Should().Be("{http://hl7.org/fhir}Quantity");
        }

        [TestMethod]
        public void A_Name_Both_Models_Declare_Warns_In_An_Is_That_Only_Tests_For_Null()
        {
            // The operand is a proper subtype of the tested type, so the is becomes a test for null and the type is not
            // written into the ELM; the warning stays.
            var library = Translate("using QICore version '6.0.0'\nusing USCore version '6.1.0'",
                "define function G(x QICore.AllergyIntolerance): x is DomainResource");

            library.ShouldHaveSingleWarning(AmbiguityWarning("DomainResource", "QICore", "USCore"));
            library.statements.OfType<FunctionDef>().Single().expression.Should().BeOfType<Not>()
                .Which.operand.Should().BeOfType<IsNull>();
        }

        [TestMethod]
        public void An_Unresolved_Type_In_An_Is_That_Only_Tests_For_Null_Is_An_Error()
        {
            // An unresolved type falls back to Any, of which every type is a subtype, so the is becomes a test for null.
            CreateToolkit().MakeLibrary("""
                library MultipleModels version '1.0.0'
                define G: 5 is Foo.Bar
                """, "Could not resolve model name Foo");
        }

        [TestMethod]
        [DataRow("QICore.AllergyIntolerance", "AllergyIntolerance")]
        [DataRow("AllergyIntolerance", "QICore.AllergyIntolerance")]
        public void A_Function_Redefined_With_A_Name_Both_Models_Declare_Is_An_Error(string first, string second)
        {
            var cql = CqlLibraryString.Parse($"""
                library MultipleModels version '1.0.0'
                using QICore version '6.0.0'
                using USCore version '6.1.0'
                context Patient
                define function F(x {first}): x
                define function F(x {second}): x
                """);
            var library = CreateToolkit().AddCqlLibraries(cql).TranslateToElm().ArtifactsById[cql].ResultElmLibrary!;

            library.statements.OfType<FunctionDef>().Should().ContainSingle(f => f.name == "F");
            var errors = library.GetErrors();
            errors.Should().ContainSingle(e => e.errorSeverity == ErrorSeverity.error)
                .Which.message.Should().Be("A function named F with the same type of arguments is already defined in this library.");
            errors.Should().ContainSingle(e => e.errorSeverity == ErrorSeverity.warning)
                .Which.message.Should().Be(AmbiguityWarning("AllergyIntolerance", "QICore", "USCore"));
        }

        [TestMethod]
        public void A_Qualified_Name_Both_Models_Declare_Does_Not_Warn()
        {
            var library = Translate("using QICore version '6.0.0'\nusing USCore version '6.1.0'",
                "define Allergies: [QICore.AllergyIntolerance]");

            library.GetErrors().Should().BeEmpty();
        }

        private static string AmbiguityWarning(string typeName, string first, string second) =>
            $"The type name {typeName} is declared by more than one model this library uses: {first}.{typeName}, {second}.{typeName}. " +
            $"{first}.{typeName} was taken, from the first model the library declares, but the specification requires a " +
            "qualifier on a type name that more than one used model declares.";

        [TestMethod]
        public void A_Qualified_Name_Resolves_To_Its_Model()
        {
            var library = Translate("using QICore version '6.0.0'\nusing USCore version '6.1.0'",
                "define Allergies: [USCore.AllergyIntolerance]");

            RetrieveOf(library, "Allergies").templateId.Should().Be(USCoreTemplate);
        }

        [TestMethod]
        public void A_Name_Only_The_Second_Model_Declares_Resolves_To_It()
        {
            var library = Translate("using QICore version '6.0.0'\nusing USCore version '6.1.0'",
                "define Encounters: [EncounterProfile]");

            RetrieveOf(library, "Encounters").templateId.Should().Be("http://hl7.org/fhir/us/core/StructureDefinition/us-core-encounter");
        }

        [TestMethod]
        public void A_Name_The_Default_Model_Does_Not_Declare_Is_Still_Ambiguous()
        {
            // FHIR is the default model here, and it has no completionMode; QICore and US Core both do.
            Translate("using FHIR version '4.0.1'\nusing QICore version '6.0.0'\nusing USCore version '6.1.0'",
                "define function F(x completionMode): x",
                "The type completionMode is ambiguous between QICore.completionMode, USCore.completionMode.");
        }

        [TestMethod]
        public void A_Function_Over_The_Default_Model_Type_Is_Called_With_It_From_Another_Library()
        {
            // As in the CMS corpus: a library declaring QICore and US Core defines a fluent function over an unqualified
            // AllergyIntolerance, and a library declaring only QICore calls it with a QICore retrieve.
            var helpers = CqlLibraryString.Parse("""
                library AllergyHelpers version '1.0.0'
                using QICore version '6.0.0'
                using USCore version '6.1.0'
                context Patient
                define fluent function isRecorded(AllergyIntolerance AllergyIntolerance):
                  AllergyIntolerance.verificationStatus is not null
                """);

            var library = CreateToolkit().AddCqlLibraries(helpers).MakeLibrary("""
                library AllergyCaller version '1.0.0'
                using QICore version '6.0.0'
                include AllergyHelpers version '1.0.0'
                context Patient
                define Recorded: [AllergyIntolerance] A where A.isRecorded()
                """);

            library.statements.Single(s => s.name == "Recorded").GetErrors().Should().BeEmpty();
        }
    }
}
