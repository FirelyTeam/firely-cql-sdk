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
    /// A type qualified with the name of a model the library does not use, such as <c>FHIR.string</c> in a library
    /// that uses only QICore, resolves when a used model maps onto that model, as in the reference translator, with a
    /// warning, because the specification requires a <c>using</c> for it. Otherwise it stays an error.
    /// </summary>
    [TestClass]
    public class UnusedModelQualifierTest : Base
    {
        private static CqlToolkit CreateToolkit() =>
            CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]);

        private static Library Translate(string usings, string body, params string[] expectedErrors) =>
            CreateToolkit().MakeLibrary($"""
                library UnusedModel version '1.0.0'
                {usings}
                context Patient
                {body}
                """, expectedErrors);

        private static OperandDef OperandOf(Library library, string function) =>
            library.statements.OfType<FunctionDef>().Single(f => f.name == function).operand.Single();

        private static string FhirWarning(string usedModel) =>
            $"FHIR is not a model this library uses. The type FHIR.string was resolved through {usedModel}, a model the " +
            "library uses in the namespace http://hl7.org/fhir, but the specification requires a using declaration for FHIR.";

        [TestMethod]
        [DataRow("using QICore version '6.0.0'", "QICore")]
        [DataRow("using USCore version '6.1.0'", "USCore")]
        public void A_FHIR_Type_Resolves_Through_A_Used_Model_In_The_FHIR_Namespace(string usings, string usedModel)
        {
            // The library includes no library that uses FHIR. The Java translator, as run by the spec expert (#2180),
            // reports an error here; this translator follows the decision on #2180 and resolves the type with a warning.
            var library = Translate(usings, "define function GetId(uri FHIR.string): uri");

            var warning = library.ShouldHaveSingleWarning(FhirWarning(usedModel));
            // The position of the type name in the operand.
            warning.Span().Should().Be("4:27-4:37");

            OperandOf(library, "GetId").operandTypeSpecifier.Should().BeOfType<NamedTypeSpecifier>()
                .Which.name.Name.Should().Be("{http://hl7.org/fhir}string");
        }

        [TestMethod]
        public void A_FHIR_Type_Resolved_Through_A_Used_Model_Adds_No_Using()
        {
            var library = Translate("using QICore version '6.0.0'", "define function GetId(uri FHIR.string): uri");

            // As in the reference ELM: the QICore using is written with the FHIR namespace, and FHIR gets none of its own.
            library.usings.Select(u => u.localIdentifier).Should().Equal("System", "QICore");
            library.usings.Single(u => u.localIdentifier == "QICore").uri.Should().Be("http://hl7.org/fhir");
        }

        [TestMethod]
        public void A_FHIR_Type_With_A_Using_For_FHIR_Does_Not_Warn()
        {
            var library = Translate("using FHIR version '4.0.1'\nusing QICore version '6.0.0'",
                "define function GetId(uri FHIR.string): uri");

            library.GetErrors().Should().BeEmpty();
            OperandOf(library, "GetId").operandTypeSpecifier.Should().BeOfType<NamedTypeSpecifier>()
                .Which.name.Name.Should().Be("{http://hl7.org/fhir}string");
        }

        [TestMethod]
        public void A_FHIR_Type_Without_A_Used_Model_In_The_FHIR_Namespace_Is_An_Error()
        {
            CreateToolkit().MakeLibrary("""
                library UnusedModel version '1.0.0'
                define function GetId(uri FHIR.string): uri
                """, "Could not resolve model name FHIR");
        }

        [TestMethod]
        public void A_FHIR_Type_In_A_Library_That_Only_Includes_A_Library_Using_FHIR_Is_An_Error()
        {
            // Models are not included from referenced libraries, so an include that uses FHIR does not make the name
            // available. The Java translator, as run by the spec expert (#2180), translates this library; this
            // translator follows the decision on #2180 and keeps the error.
            var helpers = CqlLibraryString.Parse("""
                library FhirUser version '1.0.0'
                using FHIR version '4.0.1'
                define function Id(s FHIR.string): s
                """);

            CreateToolkit().AddCqlLibraries(helpers).MakeLibrary("""
                library UnusedModel version '1.0.0'
                include FhirUser version '1.0.0'
                define function GetId(uri FHIR.string): uri
                """, "Could not resolve model name FHIR");
        }

        [TestMethod]
        public void A_FHIR_Type_The_FHIR_Model_Does_Not_Declare_Is_An_Error()
        {
            Translate("using QICore version '6.0.0'", "define function GetId(uri FHIR.nosuchtype): uri",
                "Could not resolve model name FHIR");
        }

        [TestMethod]
        public void A_Model_The_Used_Model_Does_Not_Map_Onto_Is_An_Error()
        {
            // QICore maps onto FHIR, not onto US Core.
            Translate("using QICore version '6.0.0'", "define function F(p USCore.PatientProfile): p",
                "Could not resolve model name USCore");
        }
    }
}
