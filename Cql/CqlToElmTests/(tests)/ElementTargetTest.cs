/*
 * Copyright (c) 2026, Firely, NCQA and contributors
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
    /// <summary>
    /// An element that a profiled model, such as QICore, declares as a System type with the <c>target</c>
    /// <c>%value.value</c> is held in the value of a FHIR primitive. Its read is written as the reference translator writes
    /// it: a <c>Property value</c> on top of the element, which itself is not typed, and for a list of primitives a query
    /// that returns the value of each. A <c>target</c> that names another member than <c>value</c> is read the same way,
    /// on every segment of a path.
    /// </summary>
    [TestClass]
    public class ElementTargetTest : Base
    {
        private const string Fhir = "http://hl7.org/fhir";

        private static CqlToolkit CreateQICoreToolkit() =>
            CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]);

        private static Library QICoreLibrary(CqlToolkit toolkit, string definitions) => toolkit.MakeLibrary($"""
            library ElementTargetTest version '1.0.0'
            using QICore version '6.0.0'
            context Patient
            {definitions}
            """);

        private static Expression Defined(Library library, string name) =>
            library.ShouldDefine<ExpressionDef>(name).expression;

        // The value of the primitive in element `name` of `source`, typed as the model declares the element: the read of
        // `path` on the element, for a target %value.<path>.
        private static Expression ShouldReadTheValueOf(Expression read, string name, TypeSpecifier type, string path = "value")
        {
            var value = read.Should().BeOfType<Property>().Subject;
            value.path.Should().Be(path);
            value.Should().HaveType(type);
            var element = value.source.Should().BeOfType<Property>().Subject;
            element.path.Should().Be(name);
            element.resultTypeSpecifier.Should().BeNull();
            element.resultTypeName.Should().BeNull();
            return element.source;
        }

        [TestMethod]
        public void An_Element_With_Target_Value_Value_Is_The_Value_Of_Its_Primitive()
        {
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define "Status": First([Encounter]).status
                define "Gender": Patient.gender
                """);

            // QICore.EncounterStatus is written as the FHIR type it maps to.
            ShouldReadTheValueOf(Defined(library, "Status"), "status", new NamedTypeSpecifier(Fhir, "EncounterStatus"))
                .Should().BeOfType<First>();
            ShouldReadTheValueOf(Defined(library, "Gender"), "gender", SystemTypes.StringType)
                .Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        public void A_List_Element_With_Target_Value_Value_Is_A_Query_Of_The_Values()
        {
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define "Canonicals": First([CarePlan]).instantiatesCanonical
                """);

            // from <element> $this return $this.value, as the reference translator writes it.
            var query = Defined(library, "Canonicals").Should().BeOfType<Query>().Subject;
            query.Should().HaveType(SystemTypes.StringType.ToListType());
            var source = query.source.Should().ContainSingle().Subject;
            source.alias.Should().Be("$this");
            var element = source.expression.Should().BeOfType<Property>().Subject;
            element.path.Should().Be("instantiatesCanonical");
            element.resultTypeSpecifier.Should().BeNull();
            element.source.Should().BeOfType<First>();
            query.where.Should().BeNull();
            query.@return.distinct.Should().BeFalse();
            var value = query.@return.expression.Should().BeOfType<Property>().Subject;
            value.path.Should().Be("value");
            value.Should().HaveType(SystemTypes.StringType);
            value.source.Should().BeOfType<AliasRef>().Which.name.Should().Be("$this");
        }

        [TestMethod]
        public void An_Element_Read_Through_A_List_Is_The_Value_Of_Each_Primitive()
        {
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define "Family": Patient.name.family
                """);

            // The list of names is navigated with a query whose filter and result both read the value.
            var query = Defined(library, "Family").Should().BeOfType<Query>().Subject;
            query.Should().HaveType(SystemTypes.StringType.ToListType());
            var isNull = query.where.Should().BeOfType<Not>().Subject.operand.Should().BeOfType<IsNull>().Subject;
            ShouldReadTheValueOf(isNull.operand, "family", SystemTypes.StringType)
                .Should().BeOfType<AliasRef>().Which.name.Should().Be("$this");
            ShouldReadTheValueOf(query.@return.expression, "family", SystemTypes.StringType)
                .Should().BeOfType<AliasRef>().Which.name.Should().Be("$this");
        }

        [TestMethod]
        public void An_Element_Of_A_Choice_Whose_Alternatives_Share_The_Target_Is_The_Value_Of_Its_Primitive()
        {
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define function "Recorded"(condition Choice<ConditionEncounterDiagnosis, ConditionProblemsHealthConcerns>):
                  condition.recordedDate
                """);

            var recorded = library.ShouldDefine<FunctionDef>("Recorded").expression;
            ShouldReadTheValueOf(recorded, "recordedDate", SystemTypes.DateTimeType)
                .Should().BeOfType<OperandRef>().Which.name.Should().Be("condition");
        }

        [TestMethod]
        public void An_Element_Of_A_Choice_Whose_Alternatives_Disagree_On_The_Target_Is_Not_Read_As_A_Value()
        {
            // The tuple's birthDate has no target, the Patient's has %value.value. One property cannot read both, so the
            // value is not read: this pins what is written, not what is right, since for the Patient alternative the
            // property holds a FHIR.date typed System.Date. Reading such a choice per alternative belongs to the target
            // interpretation of #407.
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define function "Born"(born Choice<Patient, Tuple { birthDate Date }>):
                  born.birthDate
                """);

            var born = library.ShouldDefine<FunctionDef>("Born").expression.Should().BeOfType<Property>().Subject;
            born.path.Should().Be("birthDate");
            born.Should().HaveType(SystemTypes.DateType);
            born.source.Should().BeOfType<OperandRef>();
        }

        [TestMethod]
        public void An_Element_Of_A_Choice_That_Is_One_Primitive_In_One_Alternative_And_A_List_In_Another_Is_Not_Read_As_A_Value()
        {
            // Task.instantiatesCanonical is one System.String, CarePlan.instantiatesCanonical a list of them, both with
            // the target %value.value. A value property on top would read the value of a list, so the value is not read.
            // This pins what is written, not what is right: the property holds FHIR canonicals typed as System strings.
            // Reading such a choice per alternative belongs to the target interpretation of #407.
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define function "Canonicals"(x Choice<Task, CarePlan>):
                  x.instantiatesCanonical
                """);

            var canonicals = library.ShouldDefine<FunctionDef>("Canonicals").expression.Should().BeOfType<Property>().Subject;
            canonicals.path.Should().Be("instantiatesCanonical");
            canonicals.resultTypeSpecifier.Should().BeOfType<ChoiceTypeSpecifier>().Which.choice.Should()
                .BeEquivalentTo(new TypeSpecifier[] { SystemTypes.StringType, SystemTypes.StringType.ToListType() });
            canonicals.source.Should().BeOfType<OperandRef>();
        }

        [TestMethod]
        public void A_List_Element_Of_A_Choice_Whose_Alternatives_Share_The_Target_Is_A_Query_Of_The_Values()
        {
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define function "Canonicals"(x Choice<CarePlan, ServiceRequest>):
                  x.instantiatesCanonical
                """);

            var query = library.ShouldDefine<FunctionDef>("Canonicals").expression.Should().BeOfType<Query>().Subject;
            query.Should().HaveType(SystemTypes.StringType.ToListType());
            var element = query.source.Should().ContainSingle().Subject.expression.Should().BeOfType<Property>().Subject;
            element.path.Should().Be("instantiatesCanonical");
            element.source.Should().BeOfType<OperandRef>();
            query.@return.expression.Should().BeOfType<Property>().Which.path.Should().Be("value");
        }

        [TestMethod]
        public void An_Element_With_Another_Target_Is_Read_As_Before()
        {
            // Only %value.<member> is interpreted; FHIRHelpers.ToInterval(%value) and FHIRHelpers.ToQuantity(%value) are
            // not, on the last segment or before it (#407).
            var library = QICoreLibrary(CreateQICoreToolkit(), """
                define "Period": First([Encounter]).period
                define "Unit": First([MedicationRequest]).dispenseRequest.quantity.unit
                """);

            var unit = Defined(library, "Unit").Should().BeOfType<Property>().Subject;
            unit.path.Should().Be("unit");
            unit.source.Should().BeOfType<Property>().Which.path.Should().Be("quantity");

            var period = Defined(library, "Period").Should().BeOfType<Property>().Subject;
            period.path.Should().Be("period");
            period.source.Should().BeOfType<First>();
        }

        [TestMethod]
        public void An_Element_Of_FHIR_Has_No_Target_And_Is_Read_As_Before()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library ElementTargetTest version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "Status": First([Encounter]).status
                """);

            var status = Defined(library, "Status").Should().BeOfType<Property>().Subject;
            status.path.Should().Be("status");
            status.Should().HaveType(new NamedTypeSpecifier(Fhir, "EncounterStatus"));
            status.source.Should().BeOfType<First>();
        }

        // A model whose Patient has a class-typed element birth, of type BirthInfo with a System.Date element date, each
        // with the given target, if any. It has no targetUrl, so its types are written as they are.
        private static Hl7.Cql.Model.ModelInfo BirthModel(string? birthTarget, string? dateTarget)
        {
            static string target(string? value) => value is null ? "" : $""" target="{value}" """;
            var modelInfoXml = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="Birth" version="1.0.0" url="urn:example:birth" targetQualifier="birth"
                           patientClassName="Birth.Patient" patientBirthDatePropertyName="birth.date">
                  <typeInfo xsi:type="ClassInfo" namespace="Birth" name="Patient" retrievable="true" baseType="System.Any">
                    <element name="id" elementType="System.String"/>
                    <element name="birth" elementType="Birth.BirthInfo"{target(birthTarget)}/>
                    <element name="births"{target(birthTarget)}>
                      <elementTypeSpecifier xsi:type="ListTypeSpecifier" elementType="Birth.BirthInfo"/>
                    </element>
                  </typeInfo>
                  <typeInfo xsi:type="ClassInfo" namespace="Birth" name="BirthInfo" baseType="System.Any">
                    <element name="date" elementType="System.Date"{target(dateTarget)}/>
                  </typeInfo>
                  <contextInfo name="Patient" keyElement="id">
                    <contextType namespace="Birth" name="Patient"/>
                  </contextInfo>
                </modelInfo>
                """;
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(modelInfoXml));
            return Hl7.Cql.Model.ModelInfo.LoadFromStream(stream);
        }

        private static Library BirthLibrary(Hl7.Cql.Model.ModelInfo model, string definitions) =>
            CreateCqlToolkit(ModelInfos: [model]).MakeLibrary($"""
                library ElementTargetTest version '1.0.0'
                using Birth version '1.0.0'
                context Patient
                {definitions}
                """);

        private static readonly NamedTypeSpecifier BirthInfoType = new("urn:example:birth", "BirthInfo");

        [TestMethod]
        public void A_Class_Element_With_A_Value_Target_Is_Read_Through_The_Target_Before_A_Further_Member()
        {
            // As the reference translator 5.0.0 writes CalculateAgeInYears(Patient.birth.date) on this model, run (#2238,
            // probe MD1): Property(date, Property(wrapped, Property(birth, Patient))), the element itself not typed.
            var library = BirthLibrary(BirthModel("%value.wrapped", null), """
                define "Date": Patient.birth.date
                """);

            var date = Defined(library, "Date").Should().BeOfType<Property>().Subject;
            date.path.Should().Be("date");
            date.Should().HaveType(SystemTypes.DateType);
            var wrapped = date.source.Should().BeOfType<Property>().Subject;
            wrapped.path.Should().Be("wrapped");
            wrapped.Should().HaveType(BirthInfoType);
            var birth = wrapped.source.Should().BeOfType<Property>().Subject;
            birth.path.Should().Be("birth");
            birth.resultTypeSpecifier.Should().BeNull();
            birth.source.Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        public void A_Class_Element_With_A_Value_Target_Is_Read_Through_The_Target_As_The_Last_Member()
        {
            var library = BirthLibrary(BirthModel("%value.wrapped", null), """
                define "Born": Patient.birth
                """);

            ShouldReadTheValueOf(Defined(library, "Born"), "birth", BirthInfoType, path: "wrapped")
                .Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        public void A_List_Class_Element_With_A_Value_Target_Is_A_Query_Of_The_Targets_Before_A_Further_Member()
        {
            var library = BirthLibrary(BirthModel("%value.wrapped", null), """
                define "Dates": Patient.births.date
                """);

            // from (from births $this return $this.wrapped) $this where $this.date is not null return $this.date
            var dates = Defined(library, "Dates").Should().BeOfType<Query>().Subject;
            dates.Should().HaveType(SystemTypes.DateType.ToListType());
            var wrappedQuery = dates.source.Should().ContainSingle().Subject.expression.Should().BeOfType<Query>().Subject;
            wrappedQuery.Should().HaveType(BirthInfoType.ToListType());
            var births = wrappedQuery.source.Should().ContainSingle().Subject.expression.Should().BeOfType<Property>().Subject;
            births.path.Should().Be("births");
            births.resultTypeSpecifier.Should().BeNull();
            var wrapped = wrappedQuery.@return.expression.Should().BeOfType<Property>().Subject;
            wrapped.path.Should().Be("wrapped");
            wrapped.Should().HaveType(BirthInfoType);
            wrapped.source.Should().BeOfType<AliasRef>().Which.name.Should().Be("$this");
            dates.@return.expression.Should().BeOfType<Property>().Which.path.Should().Be("date");
        }

        [TestMethod]
        public void A_Value_Value_Target_After_A_Class_Element_Is_Read_As_The_Value_Of_Its_Primitive()
        {
            // As the reference translator 5.0.0 writes CalculateAgeInYears(Patient.birth.date) on this model, run (#2238,
            // probe MD2): Property(value, Property(date, Property(birth, Patient))).
            var library = BirthLibrary(BirthModel(null, "%value.value"), """
                define "Date": Patient.birth.date
                """);

            var birth = ShouldReadTheValueOf(Defined(library, "Date"), "date", SystemTypes.DateType)
                .Should().BeOfType<Property>().Subject;
            birth.path.Should().Be("birth");
            birth.Should().HaveType(BirthInfoType);
        }

        [TestMethod]
        public void A_Value_Value_Target_On_A_Class_Element_Is_Read_Before_A_Further_Member()
        {
            var library = BirthLibrary(BirthModel("%value.value", null), """
                define "Date": Patient.birth.date
                """);

            var date = Defined(library, "Date").Should().BeOfType<Property>().Subject;
            date.path.Should().Be("date");
            date.Should().HaveType(SystemTypes.DateType);
            ShouldReadTheValueOf(date.source, "birth", BirthInfoType)
                .Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        [DataRow("%value.wrapped.inner")]
        [DataRow("%value.")]
        [DataRow("%value")]
        [DataRow("%parent.wrapped")]
        [DataRow("BirthHelpers.ToBirthInfo(%value)")]
        public void A_Class_Element_With_Another_Target_Is_Read_Without_It_Before_A_Further_Member(string target)
        {
            var library = BirthLibrary(BirthModel(target, null), """
                define "Date": Patient.birth.date
                """);

            var date = Defined(library, "Date").Should().BeOfType<Property>().Subject;
            date.path.Should().Be("date");
            var birth = date.source.Should().BeOfType<Property>().Subject;
            birth.path.Should().Be("birth");
            birth.Should().HaveType(BirthInfoType);
        }

        [TestMethod]
        public void A_Class_Element_With_A_Value_Target_Is_Read_Through_The_Target_In_A_Sort()
        {
            var library = BirthLibrary(BirthModel("%value.wrapped", null), """
                define "Sorted": ({ Patient }) P sort by birth.date
                """);

            var sortedBy = Defined(library, "Sorted").Should().BeOfType<Query>().Subject.sort.by.Should().ContainSingle()
                .Subject.Should().BeOfType<ByExpression>().Subject.expression;
            var date = sortedBy.Should().BeOfType<Property>().Subject;
            date.path.Should().Be("date");
            var wrapped = date.source.Should().BeOfType<Property>().Subject;
            wrapped.path.Should().Be("wrapped");
            wrapped.source.Should().BeOfType<IdentifierRef>().Which.name.Should().Be("birth");
        }

        [TestMethod]
        public void The_Birth_Date_Path_Of_The_Age_Operators_Applies_No_Target()
        {
            // Unlike the explicit Patient.birth.date, as decided on #2238.
            var library = BirthLibrary(BirthModel("%value.wrapped", null), """
                define "Years": AgeInYears()
                """);

            var birthDate = Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject.operand
                .Should().BeOfType<Property>().Subject;
            birthDate.path.Should().Be("birth.date");
            birthDate.source.Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        public void Members_After_A_Class_Element_With_A_Value_Target_Compile_And_Evaluate()
        {
            // A model that maps onto FHIR, so that the backend can bind its types: an organization is the identifier of
            // the reference FHIR holds, and a link is the reference in the link FHIR holds.
            const string modelInfoXml = """
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="Mapped" version="1.0.0" url="urn:example:mapped" targetQualifier="mapped"
                           targetUrl="http://hl7.org/fhir" targetVersion="4.0.1" patientClassName="Patient">
                  <typeInfo xsi:type="ClassInfo" namespace="Mapped" name="Patient" retrievable="true" baseType="System.Any"
                            identifier="http://hl7.org/fhir/StructureDefinition/Patient">
                    <element name="id" elementType="System.String" target="%value.value"/>
                    <element name="managingOrganization" elementType="Mapped.Identifier" target="%value.identifier"/>
                    <element name="link" target="%value.other">
                      <elementTypeSpecifier xsi:type="ListTypeSpecifier" elementType="Mapped.Reference"/>
                    </element>
                  </typeInfo>
                  <typeInfo xsi:type="ClassInfo" namespace="Mapped" name="Identifier" baseType="System.Any">
                    <element name="value" elementType="System.String" target="%value.value"/>
                  </typeInfo>
                  <typeInfo xsi:type="ClassInfo" namespace="Mapped" name="Reference" baseType="System.Any">
                    <element name="display" elementType="System.String" target="%value.value"/>
                  </typeInfo>
                  <contextInfo name="Patient" keyElement="id">
                    <contextType namespace="Mapped" name="Patient"/>
                  </contextInfo>
                </modelInfo>
                """;
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(modelInfoXml));
            var toolkit = CreateCqlToolkit(ModelInfos: [Hl7.Cql.Model.ModelInfo.LoadFromStream(stream)]);
            var library = toolkit.MakeLibrary("""
                library ElementTargetTest version '1.0.0'
                using Mapped version '1.0.0'
                context Patient
                define "Organization": Patient.managingOrganization.value
                define "Links": Patient.link.display
                """);

            var patient = new Hl7.Fhir.Model.Patient
            {
                Id = "p",
                ManagingOrganization = new() { Identifier = new("urn:example:organizations", "org-1") },
                Link =
                [
                    new() { Other = new() { Display = "first" } },
                    new() { Other = new() { Display = "second" } },
                ],
            };
            var bundle = new Hl7.Fhir.Model.Bundle { Type = Hl7.Fhir.Model.Bundle.BundleType.Collection };
            bundle.Entry.Add(new() { Resource = patient });
            var context = FhirCqlContext.ForBundle(bundle);

            using var invoker = toolkit.CreateLibrarySetInvoker();
            var id = library.VersionedLibraryIdentifier!;
            invoker.InvokeLibraryDefinition(context, id, "Organization").Should().Be("org-1");
            invoker.InvokeLibraryDefinition(context, id, "Links").Should().BeAssignableTo<IEnumerable<string>>()
                .Which.Should().Equal("first", "second");
        }

        [TestMethod]
        public void The_Values_Of_Primitives_Compile_And_Evaluate()
        {
            var toolkit = CreateQICoreToolkit();
            var library = QICoreLibrary(toolkit, """
                define "Status": First([Encounter]).status
                define "Family": Patient.name.family
                define "Given": Patient.name.given
                define "Canonicals": First([CarePlan]).instantiatesCanonical
                define "BirthDate": Patient.birthDate
                define function "Canonicals Of"(x Choice<CarePlan, ServiceRequest>): x.instantiatesCanonical
                define "Canonicals Of A Choice": "Canonicals Of"(First([CarePlan]))
                """);

            var bundle = new Hl7.Fhir.Model.Bundle { Type = Hl7.Fhir.Model.Bundle.BundleType.Collection };
            bundle.Entry.Add(new()
            {
                Resource = new Hl7.Fhir.Model.Patient
                {
                    Id = "p",
                    BirthDate = "2000-06-01",
                    Name = [new Hl7.Fhir.Model.HumanName { Family = "Doe", Given = ["John", "Q"] }],
                },
            });
            bundle.Entry.Add(new()
            {
                Resource = new Hl7.Fhir.Model.Encounter
                {
                    Id = "e",
                    Status = Hl7.Fhir.Model.Encounter.EncounterStatus.Finished,
                    Subject = new Hl7.Fhir.Model.ResourceReference("Patient/p"),
                },
            });
            bundle.Entry.Add(new()
            {
                Resource = new Hl7.Fhir.Model.CarePlan
                {
                    Id = "c",
                    Subject = new Hl7.Fhir.Model.ResourceReference("Patient/p"),
                    InstantiatesCanonical = ["http://example.org/plan"],
                },
            });
            var context = FhirCqlContext.ForBundle(bundle);

            using var invoker = toolkit.CreateLibrarySetInvoker();
            var id = library.VersionedLibraryIdentifier!;
            // The value read is typed FHIR.EncounterStatus, as in the reference ELM, and the backend returns a value of
            // that type: the FHIR code, not the string inside it.
            invoker.InvokeLibraryDefinition(context, id, "Status").Should().BeOfType<Hl7.Fhir.Model.Code<Hl7.Fhir.Model.Encounter.EncounterStatus>>()
                .Which.Value.Should().Be(Hl7.Fhir.Model.Encounter.EncounterStatus.Finished);
            invoker.InvokeLibraryDefinition(context, id, "Family").Should().BeAssignableTo<IEnumerable<string>>()
                .Which.Should().Equal("Doe");
            invoker.InvokeLibraryDefinition(context, id, "Given").Should().BeAssignableTo<IEnumerable<string>>()
                .Which.Should().Equal("John", "Q");
            invoker.InvokeLibraryDefinition(context, id, "Canonicals").Should().BeAssignableTo<IEnumerable<string>>()
                .Which.Should().Equal("http://example.org/plan");
            invoker.InvokeLibraryDefinition(context, id, "BirthDate").Should().Be(new CqlDate(2000, 6, 1));
            invoker.InvokeLibraryDefinition(context, id, "Canonicals Of A Choice").Should().BeAssignableTo<IEnumerable<string>>()
                .Which.Should().Equal("http://example.org/plan");
        }
    }
}
