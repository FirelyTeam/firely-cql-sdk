/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using System.Xml;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// Translates libraries against the QICore and US Core model infos that ship with the SDK.
    /// </summary>
    [TestClass]
    public class BundledModelTest : Base
    {
        [DataTestMethod]
        [DataRow("4.1.1", CqlModel.USCore311, CqlModel.QICore411)]
        [DataRow("6.0.0", CqlModel.USCore610, CqlModel.QICore600)]
        public void QICore_Model_Resolves_And_Retrieve_Translates(string version, CqlModel usCore, CqlModel qiCore)
        {
            var cqlToolkit = CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, usCore, qiCore]);
            var library = cqlToolkit.MakeLibrary($"""
                                                 library QICoreTest version '1.0.0'

                                                 using QICore version '{version}'

                                                 context Patient

                                                 define Encounters: [Encounter]
                                                 """);

            var retrieve = library.statements.Single(s => s.name == "Encounters").expression.Should().BeOfType<Retrieve>().Subject;
            retrieve.dataType.Should().Be(new XmlQualifiedName("{http://hl7.org/fhir}Encounter"));
            retrieve.templateId.Should().Be("http://hl7.org/fhir/us/qicore/StructureDefinition/qicore-encounter");
        }

        [DataTestMethod]
        [DataRow("3.1.1", CqlModel.USCore311)]
        [DataRow("6.1.0", CqlModel.USCore610)]
        public void USCore_Model_Resolves_And_Retrieve_Translates(string version, CqlModel usCore)
        {
            var cqlToolkit = CreateCqlToolkit(Models: [CqlModel.ElmR1, usCore]);
            var library = cqlToolkit.MakeLibrary($"""
                                                 library USCoreTest version '1.0.0'

                                                 using USCore version '{version}'

                                                 context Patient

                                                 define Encounters: [EncounterProfile]
                                                 """);

            var retrieve = library.statements.Single(s => s.name == "Encounters").expression.Should().BeOfType<Retrieve>().Subject;
            retrieve.dataType.Should().Be(new XmlQualifiedName("{http://hl7.org/fhir}Encounter"));
            retrieve.templateId.Should().Be("http://hl7.org/fhir/us/core/StructureDefinition/us-core-encounter");
        }

        [DataTestMethod]
        [DataRow("3.1.1", CqlModel.USCore311)]
        [DataRow("6.1.0", CqlModel.USCore610)]
        public void A_Context_Is_The_Class_The_Model_Declares_For_It(string version, CqlModel usCore)
        {
            // US Core declares PatientProfile as the class of its Patient context.
            var cqlToolkit = CreateCqlToolkit(Models: [CqlModel.ElmR1, usCore]);
            var library = cqlToolkit.MakeLibrary($"""
                                                 library USCoreContextTest version '1.0.0'

                                                 using USCore version '{version}'

                                                 context Patient

                                                 define Me: Patient
                                                 """);

            library.contexts.Should().ContainSingle().Which.name.Should().Be("Patient");
            var patient = library.statements.Single(s => s.name == "Patient");
            var retrieve = patient.expression.Should().BeOfType<SingletonFrom>().Which.operand.Should().BeOfType<Retrieve>().Subject;
            retrieve.dataType.Should().Be(new XmlQualifiedName("{http://hl7.org/fhir}Patient"));
            retrieve.templateId.Should().Be("http://hl7.org/fhir/us/core/StructureDefinition/us-core-patient");
        }

        [TestMethod]
        public void Selecting_Two_Versions_Of_One_Model_Is_Refused()
        {
            var create = () => CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore311, CqlModel.QICore411, CqlModel.USCore610, CqlModel.QICore600]);

            create.Should().Throw<ArgumentException>()
                  .WithMessage("*http://hl7.org/fhir/us/core*more than one version ('3.1.1', '6.1.0')*Select one version of each model per toolkit*");
        }
    }
}
