/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{

    [TestClass]
    public class AgeTest : Base
    {
        // Translates a library on FHIR with the given statements. A FHIR type converts to a System type through
        // FHIRHelpers, which the library then includes.
        private static Library MakeAgeLibrary(string type, string statements)
        {
            var fhirType = type.StartsWith("FHIR.", StringComparison.Ordinal);
            var toolkit = fhirType ? CreateCqlToolkit().AddFHIRHelpers() : CreateCqlToolkit();
            return toolkit.MakeLibrary($"""
                library AgeTest version '1.0.0'

                using FHIR version '4.0.1'
                {(fhirType ? "include FHIRHelpers version '4.0.1'" : "")}

                {statements}
                """);
        }

        private void TestCalculateAgeAt(string type, DateTimePrecision unit)
        {
            var lib = MakeAgeLibrary(type, $"""
                define function CalculateAgeAt(birthDate {type}, at {type}):
                    CalculateAgeIn{Enum.GetName(unit)}sAt(birthDate,at)
                """);
            var caa = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<CalculateAgeAt>();
            caa.precisionSpecified.Should().BeTrue();
            caa.precision.Should().Be(unit);
        }

        private void TestAgeAt(string type, DateTimePrecision unit)
        {
            var lib = MakeAgeLibrary(type, $"""
                context Patient

                define function AgeAt(at {type}):
                    AgeIn{Enum.GetName(unit)}sAt(at)
                """);
            var caa = lib.ShouldDefine<FunctionDef>("AgeAt").expression.Should().BeOfType<CalculateAgeAt>().Subject;
            caa.precisionSpecified.Should().BeTrue();
            caa.precision.Should().Be(unit);
        }

        private void TestCalculateAge(string type, DateTimePrecision unit)
        {
            var lib = MakeAgeLibrary(type, $"""
                define function CalculateAge(birthDate {type}):
                    CalculateAgeIn{Enum.GetName(unit)}s(birthDate)
                """);
            var caa = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<CalculateAge>();
            caa.precisionSpecified.Should().BeTrue();
            caa.precision.Should().Be(unit);
        }

        private void TestAge(string type, DateTimePrecision unit)
        {
            var lib = CreateCqlToolkit().MakeLibrary($"""
                library AgeTest version '1.0.0'

                using FHIR version '4.0.1'

                context Patient

                define value: AgeIn{Enum.GetName(unit)}s()
                """);
            var caa = lib.ShouldDefine<ExpressionDef>("value").expression.Should().BeOfType<CalculateAge>().Subject;
            caa.precisionSpecified.Should().BeTrue();
            caa.precision.Should().Be(unit);
        }

        [TestMethod]
        public void CalculateAgeAt_Date_FHIRTypes()
        {
            TestCalculateAgeAt("FHIR.date", DateTimePrecision.Year);
            TestCalculateAgeAt("FHIR.date", DateTimePrecision.Month);
            TestCalculateAgeAt("FHIR.date", DateTimePrecision.Week);
            TestCalculateAgeAt("FHIR.date", DateTimePrecision.Day);
        }
        [TestMethod]
        public void CalculateAgeAt_Date_SystemTypes()
        {
            TestCalculateAgeAt("System.Date", DateTimePrecision.Year);
            TestCalculateAgeAt("System.Date", DateTimePrecision.Month);
            TestCalculateAgeAt("System.Date", DateTimePrecision.Week);
            TestCalculateAgeAt("System.Date", DateTimePrecision.Day);
        }


        [TestMethod]
        public void CalculateAgeAt_DateTime_FHIRTypes()
        {
            TestCalculateAgeAt("FHIR.dateTime", DateTimePrecision.Year);
            TestCalculateAgeAt("FHIR.dateTime", DateTimePrecision.Month);
            TestCalculateAgeAt("FHIR.dateTime", DateTimePrecision.Week);
            TestCalculateAgeAt("FHIR.dateTime", DateTimePrecision.Day);
            TestCalculateAgeAt("FHIR.dateTime", DateTimePrecision.Hour);
            TestCalculateAgeAt("FHIR.dateTime", DateTimePrecision.Minute);
            TestCalculateAgeAt("FHIR.dateTime", DateTimePrecision.Second);
        }

        [TestMethod]
        public void CalculateAgeAt_DateTime_SystemTypes()
        {
            TestCalculateAgeAt("System.DateTime", DateTimePrecision.Year);
            TestCalculateAgeAt("System.DateTime", DateTimePrecision.Month);
            TestCalculateAgeAt("System.DateTime", DateTimePrecision.Week);
            TestCalculateAgeAt("System.DateTime", DateTimePrecision.Day);
            TestCalculateAgeAt("System.DateTime", DateTimePrecision.Hour);
            TestCalculateAgeAt("System.DateTime", DateTimePrecision.Minute);
            TestCalculateAgeAt("System.DateTime", DateTimePrecision.Second);
        }

        [TestMethod]
        public void AgeAt_Date_FHIRTypes()
        {
            TestAgeAt("FHIR.date", DateTimePrecision.Year);
            TestAgeAt("FHIR.date", DateTimePrecision.Month);
            TestAgeAt("FHIR.date", DateTimePrecision.Week);
            TestAgeAt("FHIR.date", DateTimePrecision.Day);
        }

        [TestMethod]
        public void AgeAt_Date_SystemTypes()
        {
            TestAgeAt("System.Date", DateTimePrecision.Year);
            TestAgeAt("System.Date", DateTimePrecision.Month);
            TestAgeAt("System.Date", DateTimePrecision.Week);
            TestAgeAt("System.Date", DateTimePrecision.Day);
        }

        [TestMethod]
        public void AgeAt_DateTime_FHIRTypes()
        {
            TestAgeAt("FHIR.dateTime", DateTimePrecision.Year);
            TestAgeAt("FHIR.dateTime", DateTimePrecision.Month);
            TestAgeAt("FHIR.dateTime", DateTimePrecision.Week);
            TestAgeAt("FHIR.dateTime", DateTimePrecision.Day);
            TestAgeAt("FHIR.dateTime", DateTimePrecision.Hour);
            TestAgeAt("FHIR.dateTime", DateTimePrecision.Minute);
            TestAgeAt("FHIR.dateTime", DateTimePrecision.Second);
        }

        [TestMethod]
        public void AgeAt_DateTime_SystemTypes()
        {
            TestAgeAt("System.DateTime", DateTimePrecision.Year);
            TestAgeAt("System.DateTime", DateTimePrecision.Month);
            TestAgeAt("System.DateTime", DateTimePrecision.Week);
            TestAgeAt("System.DateTime", DateTimePrecision.Day);
            TestAgeAt("System.DateTime", DateTimePrecision.Hour);
            TestAgeAt("System.DateTime", DateTimePrecision.Minute);
            TestAgeAt("System.DateTime", DateTimePrecision.Second);
        }

        [TestMethod]
        public void CalculateAge_Date_FHIRTypes()
        {
            TestCalculateAge("FHIR.date", DateTimePrecision.Year);
            TestCalculateAge("FHIR.date", DateTimePrecision.Month);
            TestCalculateAge("FHIR.date", DateTimePrecision.Week);
            TestCalculateAge("FHIR.date", DateTimePrecision.Day);
        }
        [TestMethod]
        public void CalculateAge_Date_SystemTypes()
        {
            TestCalculateAge("System.Date", DateTimePrecision.Year);
            TestCalculateAge("System.Date", DateTimePrecision.Month);
            TestCalculateAge("System.Date", DateTimePrecision.Week);
            TestCalculateAge("System.Date", DateTimePrecision.Day);
        }


        [TestMethod]
        public void CalculateAge_DateTime_FHIRTypes()
        {
            TestCalculateAge("FHIR.dateTime", DateTimePrecision.Year);
            TestCalculateAge("FHIR.dateTime", DateTimePrecision.Month);
            TestCalculateAge("FHIR.dateTime", DateTimePrecision.Week);
            TestCalculateAge("FHIR.dateTime", DateTimePrecision.Day);
            TestCalculateAge("FHIR.dateTime", DateTimePrecision.Hour);
            TestCalculateAge("FHIR.dateTime", DateTimePrecision.Minute);
            TestCalculateAge("FHIR.dateTime", DateTimePrecision.Second);
        }
        [TestMethod]
        public void CalculateAge_DateTime_SystemTypes()
        {
            TestCalculateAge("System.DateTime", DateTimePrecision.Year);
            TestCalculateAge("System.DateTime", DateTimePrecision.Month);
            TestCalculateAge("System.DateTime", DateTimePrecision.Week);
            TestCalculateAge("System.DateTime", DateTimePrecision.Day);
            TestCalculateAge("System.DateTime", DateTimePrecision.Hour);
            TestCalculateAge("System.DateTime", DateTimePrecision.Minute);
            TestCalculateAge("System.DateTime", DateTimePrecision.Second);
        }


        [TestMethod]
        public void Age_Date_SystemTypes()
        {
            TestAge("System.Date", DateTimePrecision.Year);
            TestAge("System.Date", DateTimePrecision.Month);
            TestAge("System.Date", DateTimePrecision.Week);
            TestAge("System.Date", DateTimePrecision.Day);
        }

        [TestMethod]
        public void Age_DateTime_FHIRTypes()
        {
            TestAge("FHIR.dateTime", DateTimePrecision.Year);
            TestAge("FHIR.dateTime", DateTimePrecision.Month);
            TestAge("FHIR.dateTime", DateTimePrecision.Week);
            TestAge("FHIR.dateTime", DateTimePrecision.Day);
            TestAge("FHIR.dateTime", DateTimePrecision.Hour);
            TestAge("FHIR.dateTime", DateTimePrecision.Minute);
            TestAge("FHIR.dateTime", DateTimePrecision.Second);
        }

        #region The birth date of the patient

        private static readonly CqlModel[] USCoreModels = [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610];
        private static readonly CqlModel[] QICoreModels = [.. USCoreModels, CqlModel.QICore600];

        // The birth date as the reference translator writes it: one Property with the element's path, read from the
        // Patient definition, typed by the model. The ELM writes a profile's class as the FHIR resource it maps to.
        private static void ShouldReadTheBirthDate(Expression birthDate, string path)
        {
            var property = birthDate.Should().BeOfType<Property>().Subject;
            property.path.Should().Be(path);
            property.Should().HaveType(SystemTypes.DateType);
            ShouldBeThePatient(property.source);
        }

        // The Patient definition, typed as the FHIR resource.
        private static void ShouldBeThePatient(Expression expression)
        {
            var source = expression.Should().BeOfType<ExpressionRef>().Subject;
            source.name.Should().Be("Patient");
            source.libraryName.Should().BeNull();
            source.Should().HaveType(new System.Xml.XmlQualifiedName("{http://hl7.org/fhir}Patient").ToNamedType());
        }

        // The birth date of QICore and US Core as the reference translator writes it: their birthDate is a System.Date
        // with the target %value.value, so it is the value property of the FHIR.date element, which is not typed.
        // Returns what the birth date is read from; by default it must be the Patient definition.
        private static Expression ShouldReadTheValueOfTheBirthDate(Expression birthDate, bool ofThePatientDefinition = true)
        {
            var value = birthDate.Should().BeOfType<Property>().Subject;
            value.path.Should().Be("value");
            value.Should().HaveType(SystemTypes.DateType);
            var element = value.source.Should().BeOfType<Property>().Subject;
            element.path.Should().Be("birthDate");
            element.resultTypeSpecifier.Should().BeNull();
            element.resultTypeName.Should().BeNull();
            if (ofThePatientDefinition)
                ShouldBeThePatient(element.source);
            return element.source;
        }

        // The birth date converted to a DateTime with the System operator, not with a model conversion.
        private static Expression ShouldConvertToDateTime(Expression expression)
        {
            var toDateTime = expression.Should().BeOfType<ToDateTime>().Subject;
            toDateTime.resultTypeSpecifier.Should().Be(SystemTypes.DateTimeType);
            return toDateTime.operand;
        }

        private static Library AgeLibrary(string usingAndDefinitions, CqlModel[]? models = null) =>
            CreateCqlToolkit(Models: models?.ToImmutableHashSet()).MakeLibrary($"""
                library AgeTest version '1.0.0'

                {usingAndDefinitions}
                """);

        private static Expression Defined(Library library, string name) =>
            library.ShouldDefine<ExpressionDef>(name).expression;

        [TestMethod]
        public void AgeIn_On_Fhir_Reads_The_Value_Of_The_BirthDate_Element()
        {
            var library = AgeLibrary("""
                using FHIR version '4.0.1'

                context Patient

                define "Years": AgeInYears()
                define "Months": AgeInMonths()
                define "YearsAtDate": AgeInYearsAt(@2024-01-01)
                """);

            // FHIR declares birthDate.value, a System.Date, so the CalculateAge needs no conversion.
            foreach (var name in new[] { "Years", "Months" })
                ShouldReadTheBirthDate(Defined(library, name).Should().BeOfType<CalculateAge>().Subject.operand, "birthDate.value");
            var at = Defined(library, "YearsAtDate").Should().BeOfType<CalculateAgeAt>().Subject;
            ShouldReadTheBirthDate(at.operand[0], "birthDate.value");
            at.operand[1].Should().HaveType(SystemTypes.DateType);
        }

        [TestMethod]
        public void AgeIn_On_Fhir_Converts_The_BirthDate_To_A_DateTime_Where_The_Operator_Needs_One()
        {
            var library = AgeLibrary("""
                using FHIR version '4.0.1'

                context Patient

                define "Weeks": AgeInWeeks()
                define "Days": AgeInDays()
                define "Hours": AgeInHours()
                define "Seconds": AgeInSeconds()
                define "YearsAtDateTime": AgeInYearsAt(@2024-01-01T00:00:00.0)
                define "HoursAt": AgeInHoursAt(@2024-01-01T00:00:00.0)
                """);

            // Below Month precision the birth date is a DateTime and the age is counted to Now() (09-b, Age), as the
            // reference translator writes it: CalculateAge(ToDateTime(birthDate)).
            foreach (var name in new[] { "Weeks", "Days", "Hours", "Seconds" })
            {
                var age = Defined(library, name).Should().BeOfType<CalculateAge>().Subject;
                ShouldReadTheBirthDate(ShouldConvertToDateTime(age.operand), "birthDate.value");
            }
            foreach (var name in new[] { "YearsAtDateTime", "HoursAt" })
            {
                var at = Defined(library, name).Should().BeOfType<CalculateAgeAt>().Subject;
                ShouldReadTheBirthDate(ShouldConvertToDateTime(at.operand[0]), "birthDate.value");
                at.operand[1].Should().HaveType(SystemTypes.DateTimeType);
            }
        }

        [TestMethod]
        public void AgeIn_On_QICore_Reads_The_Value_Of_The_BirthDate_Element_Without_A_Conversion()
        {
            // QICore declares birthDate as a System.Date with the target %value.value: the value of the FHIR.date.
            var library = AgeLibrary("""
                using QICore version '6.0.0'

                context Patient

                define "Years": AgeInYears()
                define "YearsAtDate": AgeInYearsAt(@2024-01-01)
                define "YearsAtDateTime": AgeInYearsAt(@2024-01-01T00:00:00.0)
                """, QICoreModels);

            ShouldReadTheValueOfTheBirthDate(Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject.operand);
            ShouldReadTheValueOfTheBirthDate(Defined(library, "YearsAtDate").Should().BeOfType<CalculateAgeAt>().Subject.operand[0]);
            ShouldReadTheValueOfTheBirthDate(
                ShouldConvertToDateTime(Defined(library, "YearsAtDateTime").Should().BeOfType<CalculateAgeAt>().Subject.operand[0]));
        }

        [DataTestMethod]
        [DataRow("AgeInYears()"), DataRow("AgeInMonths()"), DataRow("AgeInWeeks()"), DataRow("AgeInDays()")]
        [DataRow("AgeInHours()"), DataRow("AgeInMinutes()"), DataRow("AgeInSeconds()")]
        [DataRow("AgeInYearsAt(@2020-06-15)"), DataRow("AgeInMonthsAt(@2020-06-15)"), DataRow("AgeInWeeksAt(@2020-06-15)")]
        [DataRow("AgeInDaysAt(@2020-06-15)"), DataRow("AgeInYearsAt(@2020-06-15T00:00:00.0)")]
        [DataRow("AgeInMonthsAt(@2020-06-15T00:00:00.0)"), DataRow("AgeInWeeksAt(@2020-06-15T00:00:00.0)")]
        [DataRow("AgeInDaysAt(@2020-06-15T00:00:00.0)"), DataRow("AgeInHoursAt(@2020-06-15T00:00:00.0)")]
        [DataRow("AgeInMinutesAt(@2020-06-15T00:00:00.0)"), DataRow("AgeInSecondsAt(@2020-06-15T00:00:00.0)")]
        public void Every_AgeIn_Operator_Reads_The_Value_Of_The_BirthDate_On_QICore(string call)
        {
            var library = AgeLibrary($$"""
                using QICore version '6.0.0'

                context Patient

                define "Age": {{call}}
                """, QICoreModels);

            var age = Defined(library, "Age");
            var birthDate = age switch
            {
                CalculateAge ca => ca.operand,
                CalculateAgeAt caa => caa.operand[0],
                _ => throw new AssertFailedException($"{call} is a {age.GetType().Name}."),
            };
            ShouldReadTheValueOfTheBirthDate(birthDate is ToDateTime ? ShouldConvertToDateTime(birthDate) : birthDate);
        }

        [TestMethod]
        public void AgeInYearsAt_Of_The_BirthDate_On_QICore_Reads_The_Value_Of_The_BirthDate_At_Both_Operands()
        {
            // The age operators read the birth date as any read of the element is written, so both operands agree.
            var library = AgeLibrary("""
                using QICore version '6.0.0'

                context Patient

                define "Age": AgeInYearsAt(Patient.birthDate)
                define "BirthDate": Patient.birthDate
                """, QICoreModels);

            var at = Defined(library, "Age").Should().BeOfType<CalculateAgeAt>().Subject;
            ShouldReadTheValueOfTheBirthDate(at.operand[0]);
            ShouldReadTheValueOfTheBirthDate(at.operand[1]);
            ShouldReadTheValueOfTheBirthDate(Defined(library, "BirthDate"));
        }

        [TestMethod]
        public void AgeIn_On_QICore_Reads_The_Value_Of_The_BirthDate_Of_Whatever_Patient_Resolves_To()
        {
            // Patient is resolved as any identifier: an alias or an operand of that name, here a Practitioner, whose
            // birthDate has the same target, and the Patient definition from a later Practitioner context.
            var library = AgeLibrary("""
                using QICore version '6.0.0'
                using USCore version '6.1.0'

                context Patient

                define "Alias": [Practitioner] Patient return AgeInYears()
                define function "Operand"(Patient Practitioner): AgeInYearsAt(@2020-06-15)

                context Practitioner

                define "Later Context": AgeInYears()
                """, QICoreModels);

            var alias = Defined(library, "Alias").Should().BeOfType<Query>().Subject;
            ShouldReadTheValueOfTheBirthDate(alias.@return.expression.Should().BeOfType<CalculateAge>().Subject.operand, false)
                .Should().BeOfType<AliasRef>().Which.name.Should().Be("Patient");
            var operand = library.ShouldDefine<FunctionDef>("Operand").expression.Should().BeOfType<CalculateAgeAt>().Subject;
            ShouldReadTheValueOfTheBirthDate(operand.operand[0], false)
                .Should().BeOfType<OperandRef>().Which.name.Should().Be("Patient");
            ShouldReadTheValueOfTheBirthDate(Defined(library, "Later Context").Should().BeOfType<CalculateAge>().Subject.operand);
        }

        [TestMethod]
        public void Patient_BirthDate_On_Fhir_Is_The_FHIR_Date_Element()
        {
            // FHIR declares no target: its birthDate is a FHIR.date, read as one property.
            var library = AgeLibrary("""
                using FHIR version '4.0.1'

                context Patient

                define "BirthDate": Patient.birthDate
                """);

            var birthDate = Defined(library, "BirthDate").Should().BeOfType<Property>().Subject;
            birthDate.path.Should().Be("birthDate");
            birthDate.Should().HaveType(new System.Xml.XmlQualifiedName("{http://hl7.org/fhir}date").ToNamedType());
            ShouldBeThePatient(birthDate.source);
        }

        [TestMethod]
        public void AgeIn_On_USCore_Reads_The_BirthDate_Element_Of_The_Context_Class()
        {
            // The Patient context of US Core is its PatientProfile class.
            var library = AgeLibrary("""
                using USCore version '6.1.0'

                context Patient

                define "Years": AgeInYears()
                """, USCoreModels);

            ShouldReadTheValueOfTheBirthDate(Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject.operand);
        }

        [TestMethod]
        public void AgeIn_Without_A_BirthDate_Element_In_The_Model_Is_An_Error()
        {
            // The model declares a Patient context, but no birth date element for it, nor a patientBirthDatePropertyName.
            const string modelInfoXml = """
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="Ageless" version="1.0.0" url="urn:example:ageless" targetQualifier="ageless">
                  <typeInfo xsi:type="ClassInfo" namespace="Ageless" name="Patient" retrievable="true" baseType="System.Any">
                    <element name="id" elementType="System.String"/>
                    <element name="birthDate" elementType="System.Date"/>
                  </typeInfo>
                  <contextInfo name="Patient" keyElement="id">
                    <contextType namespace="Ageless" name="Patient"/>
                  </contextInfo>
                </modelInfo>
                """;
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(modelInfoXml));
            var modelInfo = Hl7.Cql.Model.ModelInfo.LoadFromStream(stream);

            var library = CreateCqlToolkit(ModelInfos: [modelInfo]).MakeLibrary("""
                library AgeTest version '1.0.0'

                using Ageless version '1.0.0'

                context Patient

                define "Years": AgeInYears()
                """,
                "Could not determine the birth date element of Patient, of type {urn:example:ageless}Patient.");

            // The error is reported at the call, and nothing is read from the patient.
            var age = Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject;
            age.operand.Should().BeOfType<Null>();
            var error = library.GetErrors().Should().ContainSingle().Subject;
            error.startLine.Should().Be(7);
            error.startChar.Should().Be(17);
        }

        [TestMethod]
        public void AgeIn_Without_A_Patient_Definition_Is_An_Error()
        {
            // As in the reference translator, the birth date is read from the Patient definition, which only a Patient
            // context statement defines.
            CreateCqlToolkit().MakeLibrary("""
                library AgeTest version '1.0.0'

                using FHIR version '4.0.1'

                define "Years": AgeInYears()
                """,
                "Could not resolve identifier Patient in the current library.");
        }

        [TestMethod]
        public void AgeIn_With_Patient_Of_A_System_Type_Names_That_Type()
        {
            // As the reference translator resolves an identifier, a let named Patient hides the Patient definition.
            var library = CreateCqlToolkit().MakeLibrary("""
                library AgeTest version '1.0.0'

                using FHIR version '4.0.1'

                context Patient

                define "Years": [Encounter] E let Patient: 1 return AgeInYears()
                """,
                "Could not determine the birth date element of Patient, of type Integer.");

            // Nothing is read from the let.
            var query = Defined(library, "Years").Should().BeOfType<Query>().Subject;
            query.@return.expression.Should().BeOfType<CalculateAge>().Which.operand.Should().BeOfType<Null>();
        }

        [DataTestMethod]
        [DataRow("AgeInYears()"), DataRow("AgeInMonths()"), DataRow("AgeInWeeks()"), DataRow("AgeInDays()")]
        [DataRow("AgeInHours()"), DataRow("AgeInMinutes()"), DataRow("AgeInSeconds()")]
        [DataRow("AgeInYearsAt(@2024-01-01)"), DataRow("AgeInMonthsAt(@2024-01-01)"), DataRow("AgeInWeeksAt(@2024-01-01)")]
        [DataRow("AgeInDaysAt(@2024-01-01)"), DataRow("AgeInHoursAt(@2024-01-01T00:00:00.0)")]
        [DataRow("AgeInMinutesAt(@2024-01-01T00:00:00.0)"), DataRow("AgeInSecondsAt(@2024-01-01T00:00:00.0)")]
        public void Every_AgeIn_Operator_Reads_The_BirthDate_On_Fhir(string call)
        {
            var library = AgeLibrary($$"""
                using FHIR version '4.0.1'

                context Patient

                define "Age": {{call}}
                """);

            var age = Defined(library, "Age");
            var birthDate = age switch
            {
                CalculateAge ca => ca.operand,
                CalculateAgeAt caa => caa.operand[0],
                _ => throw new AssertFailedException($"{call} is a {age.GetType().Name}."),
            };
            ShouldReadTheBirthDate(birthDate is ToDateTime ? ShouldConvertToDateTime(birthDate) : birthDate, "birthDate.value");
        }

        // A patient born on 1 June 2000, evaluated on 1 June 2025.
        private static Hl7.Cql.Runtime.CqlContext ContextOfPatientBornOn2000_06_01()
        {
            var bundle = new Hl7.Fhir.Model.Bundle { Type = Hl7.Fhir.Model.Bundle.BundleType.Collection };
            bundle.Entry.Add(new() { Resource = new Hl7.Fhir.Model.Patient { Id = "p", BirthDate = "2000-06-01" } });
            return FhirCqlContext.ForBundle(bundle, now: new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero));
        }

        /// <summary>
        /// On FHIR, without an include of FHIRHelpers, <c>AgeInYears()</c> and <c>AgeInYearsAt(…)</c>
        /// call no FHIRHelpers function, so the library compiles to an assembly, and both evaluate.
        /// </summary>
        [TestMethod]
        public void AgeIn_On_Fhir_Without_FHIRHelpers_Compiles_And_Evaluates()
        {
            var toolkit = CreateCqlToolkit();
            var library = toolkit.MakeLibrary("""
                library AgeInYears version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "Age": AgeInYears()
                define "AgeAt": AgeInYearsAt(@2024-01-01T00:00:00.0)
                define "Weeks": AgeInWeeks()
                define "Days": AgeInDays()
                """);

            library.includes.Should().BeNullOrEmpty();
            ShouldReadTheBirthDate(Defined(library, "Age").Should().BeOfType<CalculateAge>().Subject.operand, "birthDate.value");
            ShouldReadTheBirthDate(ShouldConvertToDateTime(Defined(library, "AgeAt").Should().BeOfType<CalculateAgeAt>().Subject.operand[0]),
                "birthDate.value");

            using var invoker = toolkit.CreateLibrarySetInvoker();
            var context = ContextOfPatientBornOn2000_06_01();
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Age").Should().Be(25);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "AgeAt").Should().Be(23);
            // 25 years of 365 days and the 6 leap days from 2004 to 2024.
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Days").Should().Be(9131);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Weeks").Should().Be(1304);
        }

        [TestMethod]
        public void AgeIn_On_QICore_Compiles_And_Evaluates()
        {
            var toolkit = CreateCqlToolkit(Models: [.. QICoreModels]);
            var library = toolkit.MakeLibrary("""
                library AgeOnQICore version '1.0.0'
                using QICore version '6.0.0'
                context Patient
                define "Age": AgeInYears()
                define "AgeAt": AgeInYearsAt(@2024-01-01)
                define "AgeInHoursAt": AgeInHoursAt(@2000-06-02T00:00:00.0)
                define "AgeAtBirth": AgeInDaysAt(Patient.birthDate)
                define "BirthDate": Patient.birthDate
                define "Weeks": AgeInWeeks()
                define "Days": [Encounter] E return AgeInDays()
                """);

            // What is evaluated is the value of the birth date element, as the reference ELM reads it.
            ShouldReadTheValueOfTheBirthDate(Defined(library, "Age").Should().BeOfType<CalculateAge>().Subject.operand);
            ShouldReadTheValueOfTheBirthDate(Defined(library, "BirthDate"));
            ShouldReadTheValueOfTheBirthDate(ShouldConvertToDateTime(Defined(library, "Weeks").Should().BeOfType<CalculateAge>().Subject.operand));
            var days = Defined(library, "Days").Should().BeOfType<Query>().Subject;
            ShouldReadTheValueOfTheBirthDate(ShouldConvertToDateTime(days.@return.expression.Should().BeOfType<CalculateAge>().Subject.operand));

            using var invoker = toolkit.CreateLibrarySetInvoker();
            var context = ContextOfPatientBornOn2000_06_01();
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Age").Should().Be(25);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "AgeAt").Should().Be(23);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "AgeInHoursAt").Should().Be(24);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "AgeAtBirth").Should().Be(0);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "BirthDate").Should().Be(new CqlDate(2000, 6, 1));
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Weeks").Should().Be(1304);
        }

        [DataTestMethod]
        [DataRow("AgeInDays()", 2025, 6, 2, 1)]
        [DataRow("AgeInWeeks()", 2025, 6, 8, 1)]
        public void AgeInDays_And_AgeInWeeks_Count_At_The_Offset_Of_The_Evaluation_Request(string call, int year, int month, int day, int expected)
        {
            // ToDateTime gives the birth date the offset of the evaluation request (09-b, ToDateTime), so a patient born on
            // 1 June 2025 is a day old at half past midnight on 2 June at +02:00, although it is still 1 June in UTC.
            var toolkit = CreateCqlToolkit();
            var library = toolkit.MakeLibrary($$"""
                library AgeAtAnOffset version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "Age": {{call}}
                """);
            ShouldReadTheBirthDate(ShouldConvertToDateTime(Defined(library, "Age").Should().BeOfType<CalculateAge>().Subject.operand),
                "birthDate.value");

            var bundle = new Hl7.Fhir.Model.Bundle { Type = Hl7.Fhir.Model.Bundle.BundleType.Collection };
            bundle.Entry.Add(new() { Resource = new Hl7.Fhir.Model.Patient { Id = "p", BirthDate = "2025-06-01" } });
            var context = FhirCqlContext.ForBundle(bundle, now: new DateTimeOffset(year, month, day, 0, 30, 0, TimeSpan.FromHours(2)));

            using var invoker = toolkit.CreateLibrarySetInvoker();
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Age").Should().Be(expected);
        }

        [TestMethod]
        public void Hour_Minute_And_Second_Precision_Convert_A_Date_To_A_DateTime()
        {
            // AgeInHoursAt, CalculateAgeInHours and the rest take a DateTime only (09-b), and CalculateAgeAt on Dates
            // allows no precision below Day (04), so a Date argument and the birth date are converted to DateTime. The
            // reference translator writes CalculateAgeAt(Date, Date) with precision Hour here instead: a deliberate
            // difference.
            var toolkit = CreateCqlToolkit();
            var library = toolkit.MakeLibrary("""
                library AgeInHoursAtDate version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "Hours": AgeInHoursAt(@2000-06-02)
                define "Minutes": AgeInMinutesAt(@2000-06-02)
                define "Seconds": AgeInSecondsAt(@2000-06-02)
                define "Null": AgeInHoursAt(null)
                define "CalculateHours": CalculateAgeInHoursAt(@2000-06-01, @2000-06-02)
                define "CalculateHoursToNow": CalculateAgeInHours(@2025-05-31)
                """);

            foreach (var name in new[] { "Hours", "Minutes", "Seconds" })
            {
                var at = Defined(library, name).Should().BeOfType<CalculateAgeAt>().Subject;
                ShouldReadTheBirthDate(ShouldConvertToDateTime(at.operand[0]), "birthDate.value");
                ShouldConvertToDateTime(at.operand[1]).Should().HaveType(SystemTypes.DateType);
            }
            var atNull = Defined(library, "Null").Should().BeOfType<CalculateAgeAt>().Subject;
            ShouldReadTheBirthDate(ShouldConvertToDateTime(atNull.operand[0]), "birthDate.value");
            atNull.operand[1].Should().BeOfType<As>().Which.Should().HaveType(SystemTypes.DateTimeType);
            var calculate = Defined(library, "CalculateHours").Should().BeOfType<CalculateAgeAt>().Subject;
            calculate.precision.Should().Be(DateTimePrecision.Hour);
            calculate.operand.Should().AllSatisfy(operand => ShouldConvertToDateTime(operand).Should().HaveType(SystemTypes.DateType));
            ShouldConvertToDateTime(Defined(library, "CalculateHoursToNow").Should().BeOfType<CalculateAge>().Subject.operand)
                .Should().HaveType(SystemTypes.DateType);

            using var invoker = toolkit.CreateLibrarySetInvoker();
            var context = ContextOfPatientBornOn2000_06_01();
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Hours").Should().Be(24);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Minutes").Should().Be(24 * 60);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Seconds").Should().Be(24 * 60 * 60);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Null").Should().BeNull();
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "CalculateHours").Should().Be(24);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "CalculateHoursToNow").Should().Be(24);
        }

        [TestMethod]
        public void Patient_In_Unfiltered_Context_After_A_Patient_Context_Is_A_Single_Patient()
        {
            // The spec makes a reference from Unfiltered context to a Patient-context definition a list (02, Context),
            // and the reference translator types Patient so here. This translator types it as the definition's own
            // type, as it does every cross-context reference, so the AgeIn… operators and Patient.birthDate read a
            // single patient. A known difference until cross-context references are typed as lists: tracked in #2256.
            var toolkit = CreateCqlToolkit();
            var library = toolkit.MakeLibrary("""
                library AgeInUnfiltered version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "InPatient": 1
                context Unfiltered
                define "Years": AgeInYears()
                define "YearsAt": AgeInYearsAt(@2024-01-01)
                define "BirthDate": Patient.birthDate
                """);

            library.ShouldDefine<ExpressionDef>("Years").context.Should().Be("Unfiltered");
            ShouldReadTheBirthDate(Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject.operand, "birthDate.value");
            ShouldReadTheBirthDate(Defined(library, "YearsAt").Should().BeOfType<CalculateAgeAt>().Subject.operand[0], "birthDate.value");
            var birthDate = Defined(library, "BirthDate").Should().BeOfType<Property>().Subject;
            birthDate.path.Should().Be("birthDate");
            birthDate.Should().HaveType(new System.Xml.XmlQualifiedName("{http://hl7.org/fhir}date").ToNamedType());
            ShouldBeThePatient(birthDate.source);

            using var invoker = toolkit.CreateLibrarySetInvoker();
            var context = ContextOfPatientBornOn2000_06_01();
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "Years").Should().Be(25);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "YearsAt").Should().Be(23);
            invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, "BirthDate")
                .Should().BeOfType<Hl7.Fhir.Model.Date>().Which.Value.Should().Be("2000-06-01");
        }

        [TestMethod]
        public void AgeIn_In_Unfiltered_Context_After_A_Patient_Context_On_QICore_Reads_The_Value_Of_The_BirthDate()
        {
            // A single patient, as on FHIR; the reference translator writes SingletonFrom over a literal %value.value
            // path here. Tracked in #2256 with the typing of cross-context references.
            var library = AgeLibrary("""
                using QICore version '6.0.0'

                context Patient

                context Unfiltered

                define "Years": AgeInYears()
                """, QICoreModels);

            ShouldReadTheValueOfTheBirthDate(Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject.operand);
        }

        [TestMethod]
        public void AgeIn_With_A_Tuple_Named_Patient_Is_An_Error()
        {
            // The birth date element is the one the model of Patient's type declares; a tuple has no model. The
            // reference translator reads the first model's birthDate.value from the tuple instead: a deliberate
            // difference.
            CreateCqlToolkit().MakeLibrary("""
                library AgeTest version '1.0.0'

                using FHIR version '4.0.1'

                define "Patient": Tuple { birthDate: Tuple { value: @2000-01-01 } }
                define "Years": AgeInYears()
                """,
                "Could not determine the birth date element of Patient, of type Tuple { birthDate Tuple { value Date } }.");
        }

        #endregion
    }
}
