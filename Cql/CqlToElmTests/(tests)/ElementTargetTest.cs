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
    /// that returns the value of each. A <c>target</c> that names another member than <c>value</c>, or a dotted path
    /// of members, is read the same way, as one <c>Property</c>, on every segment of a path.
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
            // Only %value.<path> is interpreted; FHIRHelpers.ToInterval(%value) and FHIRHelpers.ToQuantity(%value) are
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
        // with the given target, if any; the System.Date elements born and moments of Patient have the target of date. It has
        // no targetUrl, so its types are written as they are.
        private static Hl7.Cql.Model.ModelInfo BirthModel(string? birthTarget, string? dateTarget, string birthDateProperty)
        {
            static string target(string? value) => value is null ? "" : $""" target="{value}" """;
            var modelInfoXml = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="Birth" version="1.0.0" url="urn:example:birth" targetQualifier="birth"
                           patientClassName="Birth.Patient" patientBirthDatePropertyName="{birthDateProperty}">
                  <typeInfo xsi:type="ClassInfo" namespace="Birth" name="Patient" retrievable="true" baseType="System.Any">
                    <element name="id" elementType="System.String"/>
                    <element name="born" elementType="System.Date"{target(dateTarget)}/>
                    <element name="moments"{target(dateTarget)}>
                      <elementTypeSpecifier xsi:type="ListTypeSpecifier" elementType="System.Date"/>
                    </element>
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
            return LoadModelInfo(modelInfoXml);
        }

        private static Hl7.Cql.Model.ModelInfo LoadModelInfo(string modelInfoXml)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(modelInfoXml));
            return Hl7.Cql.Model.ModelInfo.LoadFromStream(stream);
        }

        private static Library BirthLibrary(string definitions, string? birthTarget = null, string? dateTarget = null,
            string birthDateProperty = "birth.date") =>
            CreateCqlToolkit(ModelInfos: [BirthModel(birthTarget, dateTarget, birthDateProperty)]).MakeLibrary($"""
                library ElementTargetTest version '1.0.0'
                using Birth version '1.0.0'
                context Patient
                {definitions}
                """);

        private static readonly NamedTypeSpecifier BirthInfoType = new("urn:example:birth", "BirthInfo");

        [TestMethod]
        [DataRow("wrapped")]
        [DataRow("value")]
        [DataRow("wrapped.inner")]
        [DataRow("a.b.c")]
        public void A_Class_Element_With_A_Value_Target_Is_Read_Through_The_Target_Before_A_Further_Member(string member)
        {
            // As the reference translator 5.0.0 writes CalculateAgeInYears(Patient.birth.date) with %value.wrapped, run (#2238,
            // probe MD1): Property(date, Property(wrapped, Property(birth, Patient))), the element itself not typed.
            var library = BirthLibrary("""
                define "Date": Patient.birth.date
                """, birthTarget: $"%value.{member}");

            var date = Defined(library, "Date").Should().BeOfType<Property>().Subject;
            date.path.Should().Be("date");
            date.Should().HaveType(SystemTypes.DateType);
            ShouldReadTheValueOf(date.source, "birth", BirthInfoType, path: member)
                .Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        public void A_Class_Element_With_A_Value_Target_Is_Read_Through_The_Target_As_The_Last_Member()
        {
            var library = BirthLibrary("""
                define "Born": Patient.birth
                """, birthTarget: "%value.wrapped");

            ShouldReadTheValueOf(Defined(library, "Born"), "birth", BirthInfoType, path: "wrapped")
                .Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        public void A_List_Class_Element_With_A_Value_Target_Is_A_Query_Of_The_Targets_Before_A_Further_Member()
        {
            var library = BirthLibrary("""
                define "Dates": Patient.births.date
                """, birthTarget: "%value.wrapped");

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
            var library = BirthLibrary("""
                define "Date": Patient.birth.date
                """, dateTarget: "%value.value");

            var birth = ShouldReadTheValueOf(Defined(library, "Date"), "date", SystemTypes.DateType)
                .Should().BeOfType<Property>().Subject;
            birth.path.Should().Be("birth");
            birth.Should().HaveType(BirthInfoType);
        }

        [TestMethod]
        [DataRow("%value.")]
        [DataRow("%value.wrapped.")]
        [DataRow("%value..inner")]
        [DataRow("%value.wrapped..inner")]
        [DataRow("%value. wrapped")]
        [DataRow("%value.wrapped. inner")]
        [DataRow("%value.wrapped[k='u']")]
        [DataRow("%value.wrapped[k='u'].inner")]
        [DataRow("%value.wrapped[x]")]
        [DataRow("%value.wrapped[0]")]
        [DataRow("%value")]
        [DataRow("%parent.wrapped")]
        [DataRow("BirthHelpers.ToBirthInfo(%value)")]
        public void A_Class_Element_With_Another_Target_Is_Read_Without_It_Before_A_Further_Member(string target)
        {
            // Only %value.<path> is interpreted, where the path is names with dots between them. For a target of another
            // form this pins what is written, not what is right: those belong to the target interpretation of #407.
            var library = BirthLibrary("""
                define "Date": Patient.birth.date
                """, birthTarget: target);

            var date = Defined(library, "Date").Should().BeOfType<Property>().Subject;
            date.path.Should().Be("date");
            var birth = date.source.Should().BeOfType<Property>().Subject;
            birth.path.Should().Be("birth");
            birth.Should().HaveType(BirthInfoType);
        }

        [TestMethod]
        public void A_Class_Element_With_A_Value_Target_Is_Read_Through_The_Target_In_A_Sort()
        {
            var library = BirthLibrary("""
                define "Sorted": ({ Patient }) P sort by birth.date
                """, birthTarget: "%value.wrapped");

            var sortedBy = Defined(library, "Sorted").Should().BeOfType<Query>().Subject.sort.by.Should().ContainSingle()
                .Subject.Should().BeOfType<ByExpression>().Subject.expression;
            var date = sortedBy.Should().BeOfType<Property>().Subject;
            date.path.Should().Be("date");
            var wrapped = date.source.Should().BeOfType<Property>().Subject;
            wrapped.path.Should().Be("wrapped");
            wrapped.source.Should().BeOfType<IdentifierRef>().Which.name.Should().Be("birth");
        }

        [TestMethod]
        public void An_Element_With_A_Dotted_Target_Is_Read_As_One_Property()
        {
            // As the reference translator 5.0.0 writes it for the target %value.a.b, run (#2308, elements eAB and lAB): one
            // Property with the path a.b on top of the element, and for a list a query that returns it of each.
            var library = BirthLibrary("""
                define "Born": Patient.born
                define "Moments": Patient.moments
                define "By Alias": ({ Patient }) P return P.born
                define "List By Alias": ({ Patient }) P return P.moments
                define "Where": ({ Patient }) P where P.born = @2000-01-01
                define "List Where": ({ Patient }) P where P.moments contains @2000-01-01
                define "Sorted": ({ Patient }) P sort by born
                """, dateTarget: "%value.a.b");

            ShouldReadTheValueOf(Defined(library, "Born"), "born", SystemTypes.DateType, path: "a.b")
                .Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
            shouldReadEach(Defined(library, "Moments")).source.Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");

            ShouldReadTheValueOf(query("By Alias").@return.expression, "born", SystemTypes.DateType, path: "a.b");
            query("By Alias").Should().HaveType(SystemTypes.DateType.ToListType());
            shouldReadEach(query("List By Alias").@return.expression);

            ShouldReadTheValueOf(query("Where").where.Should().BeOfType<Equal>().Subject.operand[0], "born", SystemTypes.DateType, path: "a.b");
            shouldReadEach(query("List Where").where.Should().BeOfType<Contains>().Subject.operand[0]);

            var sorted = query("Sorted").sort.by.Should().ContainSingle().Subject.Should().BeOfType<ByExpression>()
                .Subject.expression.Should().BeOfType<Property>().Subject;
            sorted.path.Should().Be("a.b");
            sorted.Should().HaveType(SystemTypes.DateType);
            var born = sorted.source.Should().BeOfType<IdentifierRef>().Subject;
            born.name.Should().Be("born");
            born.resultTypeSpecifier.Should().BeNull();

            Query query(string name) => Defined(library, name).Should().BeOfType<Query>().Subject;

            // from moments $this return all $this.a.b
            static Property shouldReadEach(Expression read)
            {
                var values = read.Should().BeOfType<Query>().Subject;
                values.Should().HaveType(SystemTypes.DateType.ToListType());
                values.@return.distinct.Should().BeFalse();
                var value = values.@return.expression.Should().BeOfType<Property>().Subject;
                value.path.Should().Be("a.b");
                value.Should().HaveType(SystemTypes.DateType);
                value.source.Should().BeOfType<AliasRef>().Which.name.Should().Be("$this");
                var moments = values.source.Should().ContainSingle().Subject.expression.Should().BeOfType<Property>().Subject;
                moments.path.Should().Be("moments");
                moments.resultTypeSpecifier.Should().BeNull();
                return moments;
            }
        }

        [TestMethod]
        [DataRow("%value.other", "other")]
        [DataRow("%value.a.b", "a.b")]
        public void A_Birth_Date_Element_Of_One_Name_Is_Read_Through_Its_Target_By_The_Age_Operators(string target, string path)
        {
            // As the reference translator 5.0.0 writes it, run (#2308, models PO and PAB).
            var library = BirthLibrary("""
                define "Years": AgeInYears()
                """, dateTarget: target, birthDateProperty: "born");

            ShouldReadTheValueOf(Defined(library, "Years").Should().BeOfType<CalculateAge>().Subject.operand, "born",
                    SystemTypes.DateType, path)
                .Should().BeOfType<ExpressionRef>().Which.name.Should().Be("Patient");
        }

        [TestMethod]
        [DataRow("%value.wrapped", null)]
        [DataRow(null, "%value.other")]
        [DataRow("%value.wrapped", "%value.value")]
        [DataRow("%value.a.b", "%value.c.d")]
        public void The_Birth_Date_Path_Of_The_Age_Operators_Applies_No_Target(string? birthTarget, string? dateTarget)
        {
            // Unlike the explicit Patient.birth.date, as decided on #2238, and as the reference translator 5.0.0 writes it,
            // run (#2308, models PDHead, PDLeaf and PDBoth).
            var library = BirthLibrary("""
                define "Years": AgeInYears()
                """, birthTarget, dateTarget);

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
            var toolkit = CreateCqlToolkit(ModelInfos: [LoadModelInfo(modelInfoXml)]);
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
        public void Elements_With_A_Dotted_Target_Compile_And_Evaluate()
        {
            // A model that maps onto FHIR, so that the backend can bind its types: an organization is the value of the
            // identifier of the reference FHIR holds, and a link the display of the reference in the link FHIR holds.
            const string modelInfoXml = """
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="Mapped" version="1.0.0" url="urn:example:mapped" targetQualifier="mapped"
                           targetUrl="http://hl7.org/fhir" targetVersion="4.0.1" patientClassName="Patient">
                  <typeInfo xsi:type="ClassInfo" namespace="Mapped" name="Patient" retrievable="true" baseType="System.Any"
                            identifier="http://hl7.org/fhir/StructureDefinition/Patient">
                    <element name="id" elementType="System.String" target="%value.value"/>
                    <element name="managingOrganization" elementType="System.String" target="%value.identifier.value.value"/>
                    <element name="link" target="%value.other.display.value">
                      <elementTypeSpecifier xsi:type="ListTypeSpecifier" elementType="System.String"/>
                    </element>
                    <element name="contact" target="%value.organization.identifier">
                      <elementTypeSpecifier xsi:type="ListTypeSpecifier" elementType="Mapped.Identifier"/>
                    </element>
                  </typeInfo>
                  <typeInfo xsi:type="ClassInfo" namespace="Mapped" name="Identifier" baseType="System.Any">
                    <element name="value" elementType="System.String" target="%value.value"/>
                    <element name="assigner" elementType="System.String" target="%value.identifier.value.value"/>
                  </typeInfo>
                  <contextInfo name="Patient" keyElement="id">
                    <contextType namespace="Mapped" name="Patient"/>
                  </contextInfo>
                </modelInfo>
                """;
            var toolkit = CreateCqlToolkit(ModelInfos: [LoadModelInfo(modelInfoXml)]);
            var library = toolkit.MakeLibrary("""
                library ElementTargetTest version '1.0.0'
                using Mapped version '1.0.0'
                context Patient
                define "Organization": Patient.managingOrganization
                define "Links": Patient.link
                define "Contacts": Patient.contact.value
                define "Assigners": Patient.contact.assigner
                context Unfiltered
                define "Organizations": [Patient] P return all P.managingOrganization
                define "Links By Alias": flatten ([Patient] P return all P.link)
                define "Where": [Patient] P where P.managingOrganization = 'org-1' return P.id
                define "List Where": [Patient] P where P.link contains 'third' return P.id
                define "Sorted": ([Patient] P sort by managingOrganization desc) S return all S.id
                """);

            var bundle = new Hl7.Fhir.Model.Bundle { Type = Hl7.Fhir.Model.Bundle.BundleType.Collection };
            bundle.Entry.Add(new() { Resource = patient("p1", "org-1", "first", "second") });
            bundle.Entry.Add(new() { Resource = patient("p2", "org-2", "third") });
            // Without the identifier that the path of the target goes through.
            bundle.Entry.Add(new() { Resource = new Hl7.Fhir.Model.Patient { Id = "p3", ManagingOrganization = new("Organization/3") } });

            using var invoker = toolkit.CreateLibrarySetInvoker();
            var id = library.VersionedLibraryIdentifier!;
            var context = FhirCqlContext.ForBundle(bundle);
            strings("Organizations").Should().Equal("org-1", "org-2", null);
            strings("Links By Alias").Should().Equal("first", "second", "third");
            strings("Where").Should().Equal("p1");
            strings("List Where").Should().Equal("p2");
            strings("Sorted").Should().Equal("p2", "p1", "p3");

            context = FhirCqlContext.ForBundle(new() { Entry = [bundle.Entry[0]] });
            invoker.InvokeLibraryDefinition(context, id, "Organization").Should().Be("org-1");
            strings("Links").Should().Equal("first", "second");
            strings("Contacts").Should().Equal("contact of p1");
            strings("Assigners").Should().Equal("assigner of p1");

            context = FhirCqlContext.ForBundle(new() { Entry = [bundle.Entry[2]] });
            invoker.InvokeLibraryDefinition(context, id, "Organization").Should().BeNull();

            IEnumerable<string?> strings(string name) =>
                invoker.InvokeLibraryDefinition(context, id, name).Should().BeAssignableTo<IEnumerable<string?>>().Subject;

            static Hl7.Fhir.Model.Patient patient(string id, string organization, params string[] links) => new()
            {
                Id = id,
                ManagingOrganization = new() { Identifier = new("urn:example:organizations", organization) },
                Link = [.. links.Select(link => new Hl7.Fhir.Model.Patient.LinkComponent { Other = new() { Display = link } })],
                Contact =
                [
                    new()
                    {
                        Organization = new()
                        {
                            Identifier = new("urn:example:contacts", $"contact of {id}")
                            {
                                Assigner = new() { Identifier = new("urn:example:assigners", $"assigner of {id}") },
                            },
                        },
                    },
                ],
            };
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
