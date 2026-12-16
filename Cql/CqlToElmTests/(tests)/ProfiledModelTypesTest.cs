/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Xml;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// A library that uses a profiled model, such as QICore, is type-checked against the profiles, and its ELM writes
    /// each type as the type it maps to: the model's <c>targetUrl</c> namespace, and a class's <c>target</c> where it has one.
    /// </summary>
    [TestClass]
    public class ProfiledModelTypesTest : Base
    {
        private const string Fhir = "http://hl7.org/fhir";

        private static CqlToolkit CreateQICoreToolkit() =>
            CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]);

        private static NamedTypeSpecifier FhirType(string name) => new(Fhir, name);

        [TestMethod]
        public void A_Retrieve_Names_The_Target_Type_And_The_Profile()
        {
            var library = CreateQICoreToolkit().MakeLibrary("""
                library RetrieveTest version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define Diagnoses: [ConditionEncounterDiagnosis]
                """);

            var diagnoses = library.statements.Single(s => s.name == "Diagnoses");
            var retrieve = diagnoses.expression.Should().BeOfType<Retrieve>().Subject;
            retrieve.dataType.Should().Be(new XmlQualifiedName($"{{{Fhir}}}Condition"));
            retrieve.templateId.Should().Be("http://hl7.org/fhir/us/qicore/StructureDefinition/qicore-condition-encounter-diagnosis");
            retrieve.resultTypeSpecifier.Should().Be(FhirType("Condition").ToListType());
            diagnoses.resultTypeSpecifier.Should().Be(FhirType("Condition").ToListType());

            var patient = library.statements.Single(s => s.name == "Patient").expression.Should().BeOfType<SingletonFrom>().Subject;
            var patientRetrieve = patient.operand.Should().BeOfType<Retrieve>().Subject;
            patientRetrieve.dataType.Should().Be(new XmlQualifiedName($"{{{Fhir}}}Patient"));
            patientRetrieve.templateId.Should().Be("http://hl7.org/fhir/us/qicore/StructureDefinition/qicore-patient");
        }

        [TestMethod]
        public void A_Using_Of_A_Profiled_Model_Names_The_Model_It_Maps_To()
        {
            var library = CreateQICoreToolkit().MakeLibrary("""
                library UsingTest version '1.0.0'
                using QICore version '6.0.0'
                define X: 1
                """);

            // QICore declares no targetVersion, so the using names no version.
            var qiCore = library.usings.Single(u => u.localIdentifier == "QICore");
            qiCore.uri.Should().Be(Fhir);
            qiCore.version.Should().BeNull();
        }

        [TestMethod]
        public void Each_Member_Of_A_Choice_Is_Mapped_On_Its_Own()
        {
            var library = CreateQICoreToolkit().MakeLibrary("""
                library ChoiceTest version '1.0.0'
                using QICore version '6.0.0'
                define function Identity(condition Choice<ConditionEncounterDiagnosis, ConditionProblemsHealthConcerns>):
                  condition
                """);

            var function = library.statements.OfType<FunctionDef>().Single();
            var operandType = function.operand.Single().operandTypeSpecifier.Should().BeOfType<ChoiceTypeSpecifier>().Subject;
            operandType.choice.Should().Equal(FhirType("Condition"), FhirType("Condition"));
            function.resultTypeSpecifier.Should().BeOfType<ChoiceTypeSpecifier>()
                .Which.choice.Should().Equal(FhirType("Condition"), FhirType("Condition"));
        }

        [TestMethod]
        public void A_Cast_Names_The_Target_Type()
        {
            var library = CreateQICoreToolkit().MakeLibrary("""
                library CastTest version '1.0.0'
                using QICore version '6.0.0'
                define Diagnosis: null as ConditionEncounterDiagnosis
                """);

            var cast = library.statements.Single(s => s.name == "Diagnosis").expression.Should().BeOfType<As>().Subject;
            (cast.asTypeSpecifier ?? cast.asType.ToNamedType()).Should().Be(FhirType("Condition"));
            cast.resultTypeSpecifier.Should().Be(FhirType("Condition"));
        }

        [TestMethod]
        public void A_Function_On_One_Profile_Rejects_Another_Profile_Of_The_Same_Base_Type()
        {
            // LaboratoryResultObservation and ObservationClinicalResult are both written as fhir.Observation, but the
            // translator checks the call against the profiles.
            CreateQICoreToolkit().MakeLibrary("""
                library TypeCheckTest version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define function LabResult(observation LaboratoryResultObservation): observation
                define Wrong: LabResult(First([ObservationClinicalResult]))
                """,
                "Could not resolve call to operator LabResult with signature ({http://hl7.org/fhir/us/qicore}ObservationClinicalResult).");
        }

        [TestMethod]
        public void A_Function_In_An_Included_Library_Is_Checked_Against_Its_Profiles_After_That_Library_Is_Built()
        {
            // The libraries are translated in the order of their identifiers, so A is built before B resolves its calls.
            var a = CqlLibraryString.Parse("""
                library A version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define function LabResult(observation LaboratoryResultObservation): observation
                """);
            var b = CqlLibraryString.Parse("""
                library B version '1.0.0'
                using QICore version '6.0.0'
                include A version '1.0.0'
                context Patient
                define Right: A.LabResult(First([LaboratoryResultObservation]))
                define Wrong: A.LabResult(First([ObservationClinicalResult]))
                """);
            var artifacts = CreateQICoreToolkit().AddCqlLibraries([a, b]).TranslateToElm().ArtifactsById;

            var libraryA = artifacts[a].ResultElmLibrary!;
            libraryA.ShouldSucceed();
            libraryA.statements.OfType<FunctionDef>().Single().operand.Single().operandTypeSpecifier.Should().Be(FhirType("Observation"));

            var libraryB = artifacts[b].ResultElmLibrary!;
            libraryB.GetErrors().Should().ContainSingle()
                .Which.message.Should().Be("Could not resolve call to operator LabResult with signature ({http://hl7.org/fhir/us/qicore}ObservationClinicalResult).");
            var right = libraryB.statements.Single(s => s.name == "Right").expression.Should().BeOfType<FunctionRef>().Subject;
            right.signature.Should().Equal(FhirType("Observation"));
            right.resultTypeSpecifier.Should().Be(FhirType("Observation"));
        }

        [TestMethod]
        public void A_Library_On_Another_Model_Writes_The_Profiled_Types_It_Reaches_Through_An_Include_As_Mapped()
        {
            // B uses only FHIR, but its references into A are typed by A's QICore definitions.
            var a = CqlLibraryString.Parse("""
                library A version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define Diagnoses: [ConditionEncounterDiagnosis]
                define function Identity(condition ConditionEncounterDiagnosis): condition
                """);
            var b = CqlLibraryString.Parse("""
                library B version '1.0.0'
                using FHIR version '4.0.1'
                include A version '1.0.0'
                context Patient
                define X: A.Diagnoses
                define Y: A.Identity(First(A.Diagnoses))
                """);
            var artifacts = CreateQICoreToolkit().AddCqlLibraries([a, b]).TranslateToElm().ArtifactsById;

            var libraryB = artifacts[b].ResultElmLibrary!;
            libraryB.ShouldSucceed();
            libraryB.statements.Single(s => s.name == "X").resultTypeSpecifier.Should().Be(FhirType("Condition").ToListType());
            var y = libraryB.statements.Single(s => s.name == "Y").expression.Should().BeOfType<FunctionRef>().Subject;
            y.signature.Should().Equal(FhirType("Condition"));
            y.resultTypeSpecifier.Should().Be(FhirType("Condition"));
            libraryB.SerializeToJson(writeIndented: false).Should().NotContain("http://hl7.org/fhir/us/qicore}");
        }

        [TestMethod]
        public void Overloads_That_Differ_Only_By_Profile_Are_An_Error_On_The_Later_One()
        {
            var library = CreateQICoreToolkit().MakeLibrary("""
                library OverloadTest version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define function Result(observation ObservationClinicalResult): observation
                define function Result(observation LaboratoryResultObservation): observation
                """,
                "Function Result({http://hl7.org/fhir/us/qicore}LaboratoryResultObservation) differs only by profile from an overload defined before it: " +
                "both are written as Result({http://hl7.org/fhir}Observation) in ELM, so a call cannot tell them apart.");

            library.GetErrors().Single().startLine.Should().Be(5);
        }

        [TestMethod]
        public void Overloads_On_Different_Base_Types_Are_Not_An_Error()
        {
            CreateQICoreToolkit().MakeLibrary("""
                library OverloadTest version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define function Code(observation ObservationClinicalResult): observation.code
                define function Code(condition ConditionEncounterDiagnosis): condition.code
                """);
        }

        [TestMethod]
        public void A_Retrieve_Of_A_Class_That_Is_Not_Retrievable_Is_An_Error()
        {
            CreateQICoreToolkit().MakeLibrary("""
                library RetrievableTest version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define Addresses: [Address]
                """,
                "Specified data type {http://hl7.org/fhir/us/qicore}Address does not support retrieval.");
        }

        [TestMethod]
        public void Types_Of_A_Model_Without_A_Target_Are_Written_As_They_Are()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library FhirTest version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define Encounters: [Encounter]
                """);

            var fhirUsing = library.usings.Single(u => u.localIdentifier == "FHIR");
            fhirUsing.uri.Should().Be(Fhir);
            fhirUsing.version.Should().Be("4.0.1");
            var retrieve = library.statements.Single(s => s.name == "Encounters").expression.Should().BeOfType<Retrieve>().Subject;
            retrieve.dataType.Should().Be(new XmlQualifiedName($"{{{Fhir}}}Encounter"));
            retrieve.templateId.Should().Be("http://hl7.org/fhir/StructureDefinition/Encounter");
        }
    }
}
