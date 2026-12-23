/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using ModelInfo = Hl7.Cql.Model.ModelInfo;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The <c>conversionInfo</c> entries of a model info, whichever of the styles of the published model infos it names
    /// its classes in: with a <c>namespace</c> attribute (<c>namespace="Dated" name="date"</c>, FHIR 4.0.1), or with
    /// no namespace and the model prefix in the <c>name</c> (<c>name="Dated.date"</c>, FHIR 1.0.2 to 1.6) or without
    /// it (<c>name="date"</c>, FHIR 1.8 to 4.0.0).
    /// </summary>
    [TestClass]
    public class ModelConversionInfoTest : Base
    {
        public const string Namespace = "namespace", Prefix = "prefix", Bare = "bare";

        // A model Dated whose Patient has a birthDate of the class Dated.date, with a subclass Dated.birthdate, and a
        // conversion from Dated.date to System.Date by DatedHelpers.ToDate. The classes are named in the given style;
        // the conversion names its fromType as given. The classes have no identifier, as the FHIR model infos before
        // 4.0.1 give none, unless dateIdentifier gives one to Dated.date. The further type infos come before the classes.
        private static ModelInfo DatedModel(string style, string fromType, string conversionInfos = "",
            string typeInfos = "", bool dateIdentifier = false)
        {
            string Class(string name) => style switch
            {
                Namespace => $"""namespace="Dated" name="{name}" """,
                Prefix => $"""name="Dated.{name}" """,
                _ => $"""name="{name}" """,
            };
            var modelInfoXml = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="Dated" version="1.0.0" url="urn:example:dated" targetQualifier="dated"
                           patientClassName="Dated.Patient" patientBirthDatePropertyName="birthDate">
                  {typeInfos}
                  <typeInfo xsi:type="ClassInfo" {Class("Patient")} retrievable="true" baseType="System.Any">
                    <element name="id" elementType="System.String"/>
                    <element name="birthDate" elementType="Dated.date"/>
                    <element name="registered" elementType="Dated.birthdate"/>
                  </typeInfo>
                  <typeInfo xsi:type="ClassInfo" {Class("date")} {(dateIdentifier ? """identifier="urn:example:dated:date" """ : "")}baseType="System.Any">
                    <element name="value" elementType="System.Date"/>
                  </typeInfo>
                  <typeInfo xsi:type="ClassInfo" {Class("birthdate")} baseType="Dated.date"/>
                  {conversionInfos}
                  <conversionInfo fromType="{fromType}" toType="System.Date" functionName="DatedHelpers.ToDate"/>
                </modelInfo>
                """;
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(modelInfoXml));
            return ModelInfo.LoadFromStream(stream);
        }

        private static readonly CqlLibraryString DatedHelpers = CqlLibraryString.Parse("""
            library DatedHelpers version '1.0.0'

            using Dated version '1.0.0'

            define function ToDate(value Dated.date): value.value
            """);

        [TestMethod]
        [DataRow(Namespace, "Dated.date")]
        [DataRow(Prefix, "Dated.date")]
        [DataRow(Bare, "Dated.date")]
        [DataRow(Bare, "date")]
        public void The_Conversions_Of_A_Model_Are_Registered_For_Its_Class_And_Its_Subclasses(string style, string fromType)
        {
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, DatedModel(style, fromType));

            foreach (var from in new[] { "Dated.date", "Dated.birthdate" })
            {
                provider.TryGetConversionFunctionName(from, "System.Date", out var function).Should().BeTrue(from);
                function.Should().Be("DatedHelpers.ToDate");
            }
        }

        [TestMethod]
        [DataRow(Namespace, "Dated.date")]
        [DataRow(Prefix, "Dated.date")]
        [DataRow(Bare, "Dated.date")]
        public void A_Conversion_Is_Found_For_The_Class_And_Not_For_A_Simple_Type_Of_The_Same_Name(string style, string fromType)
        {
            // As in FHIR 1.6, where xs.base64Binary comes before FHIR.base64Binary.
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, DatedModel(style, fromType,
                typeInfos: """<typeInfo xsi:type="SimpleTypeInfo" name="xs.date" baseType="System.Any"/>"""));

            provider.TryGetConversionFunctionName("Dated.date", "System.Date", out var function).Should().BeTrue();
            function.Should().Be("DatedHelpers.ToDate");
        }

        [TestMethod]
        [DataRow(Namespace, "Dated.date", true)]
        [DataRow(Namespace, "Dated.date", false)]
        [DataRow(Prefix, "Dated.date", false)]
        [DataRow(Bare, "Dated.date", false)]
        public void A_Subclass_That_Declares_A_Conversion_To_The_Same_Type_Keeps_Its_Own(string style, string fromType, bool dateIdentifier)
        {
            // The subclass's own conversion is listed before that of its base class; the order does not matter, and
            // the model loads, as FHIR 3.0.1 does with FHIR.positiveInt and its base class FHIR.integer.
            var model = DatedModel(style, fromType,
                """<conversionInfo fromType="Dated.birthdate" toType="System.Date" functionName="DatedHelpers.BirthToDate"/>""",
                dateIdentifier: dateIdentifier);
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, model);

            provider.TryGetConversionFunctionName("Dated.birthdate", "System.Date", out var own).Should().BeTrue();
            own.Should().Be("DatedHelpers.BirthToDate");
            provider.TryGetConversionFunctionName("Dated.date", "System.Date", out var inherited).Should().BeTrue();
            inherited.Should().Be("DatedHelpers.ToDate");
        }

        [TestMethod]
        [DataRow(Namespace, "Dated.date")]
        [DataRow(Prefix, "Dated.date")]
        [DataRow(Bare, "Dated.date")]
        [DataRow(Bare, "date")]
        public void An_Argument_Of_A_Model_Class_Is_Converted_With_The_Conversion_Function_Of_Its_Model(string style, string fromType)
        {
            var library = CreateCqlToolkit(ModelInfos: [DatedModel(style, fromType)]).AddCqlLibraries([DatedHelpers]).MakeLibrary("""
                library ConversionTest version '1.0.0'

                using Dated version '1.0.0'
                include DatedHelpers version '1.0.0'

                context Patient

                define "Explicit": CalculateAgeInYears(Patient.birthDate)
                define "Subclass": CalculateAgeInYears(Patient.registered)
                define "Years": AgeInYears()
                define "YearsAt": AgeInYearsAt(@2024-01-01)
                """);

            ShouldConvert(Defined(library, "Explicit").Should().BeOfType<CalculateAge>().Subject.operand, "birthDate", "date");
            ShouldConvert(Defined(library, "Subclass").Should().BeOfType<CalculateAge>().Subject.operand, "registered", "birthdate");
            ShouldConvert(Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject.operand, "birthDate", "date");
            var at = Defined(library, "YearsAt").Should().BeOfType<CalculateAgeAt>().Subject;
            ShouldConvert(at.operand[0], "birthDate", "date");
            at.operand[1].Should().BeOfType<Date>();
        }

        // DatedHelpers.ToDate applied to the element of the Patient, of the class Dated.<type>.
        private static void ShouldConvert(Expression expression, string element, string type)
        {
            var toDate = expression.Should().BeOfType<FunctionRef>().Subject;
            toDate.libraryName.Should().Be("DatedHelpers");
            toDate.name.Should().Be("ToDate");
            toDate.Should().HaveType(SystemTypes.DateType);
            var property = toDate.operand.Should().ContainSingle().Subject.Should().BeOfType<Property>().Subject;
            property.path.Should().Be(element);
            property.Should().HaveType(new System.Xml.XmlQualifiedName($"{{urn:example:dated}}{type}").ToNamedType());
        }

        private static Expression Defined(Library library, string name) =>
            library.ShouldDefine<ExpressionDef>(name).expression;
    }
}
