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
