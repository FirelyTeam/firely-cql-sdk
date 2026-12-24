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
using Hl7.Cql.Fhir;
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
            return Load(modelInfoXml);
        }

        private static ModelInfo Load(string modelInfoXml)
        {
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
        public void A_Conversion_Is_Registered_When_A_Simple_Type_Of_The_Same_Name_Comes_First(string style, string fromType)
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

        private const string NamedDate = """<fromTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Dated" name="date"/>""";
        private const string NamedQuantity = """<toTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name="Quantity"/>""";

        private static string ConversionBySpecifiers(string from, string to, string attributes = "") =>
            $"""<conversionInfo functionName="DatedHelpers.Convert" {attributes}>{from}{to}</conversionInfo>""";

        private static string ConversionByNames(string to) =>
            $"""<conversionInfo functionName="DatedHelpers.Convert" fromType="Dated.date" toType="{to.Replace("<", "&lt;")}"/>""";

        [TestMethod]
        [DataRow(NamedDate, NamedQuantity, "System.Quantity")]
        [DataRow("""<fromTypeSpecifier xsi:type="NamedTypeSpecifier" modelName="Dated" name="date"/>""",
            """<toTypeSpecifier xsi:type="NamedTypeSpecifier" modelName="System" name="Quantity"/>""", "System.Quantity")]
        [DataRow("""<fromTypeSpecifier xsi:type="NamedTypeSpecifier" name="Dated.date"/>""",
            """<toTypeSpecifier xsi:type="NamedTypeSpecifier" name="System.Quantity"/>""", "System.Quantity")]
        [DataRow("""<fromTypeSpecifier xsi:type="NamedTypeSpecifier" name="date"/>""", NamedQuantity, "System.Quantity")]
        [DataRow("""<fromTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Dated" name="Dated.date"/>""",
            """<toTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name="System.Quantity"/>""", "System.Quantity")]
        [DataRow(NamedDate, """<toTypeSpecifier xsi:type="IntervalTypeSpecifier" pointType="System.Date"/>""", "Interval<System.Date>")]
        [DataRow(NamedDate, """
            <toTypeSpecifier xsi:type="IntervalTypeSpecifier">
              <pointTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name="Date"/>
            </toTypeSpecifier>
            """, "Interval<System.Date>")]
        [DataRow(NamedDate, """
            <toTypeSpecifier xsi:type="IntervalTypeSpecifier" pointType="System.Quantity">
              <pointTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name="Date"/>
            </toTypeSpecifier>
            """, "Interval<System.Date>")]
        [DataRow(NamedDate, """<toTypeSpecifier xsi:type="ListTypeSpecifier" elementType="System.Date"/>""", "List<System.Date>")]
        [DataRow(NamedDate, """
            <toTypeSpecifier xsi:type="ListTypeSpecifier">
              <elementTypeSpecifier xsi:type="IntervalTypeSpecifier" pointType="System.Date"/>
            </toTypeSpecifier>
            """, "List<Interval<System.Date>>")]
        public void A_Conversion_That_Gives_Only_Type_Specifiers_Is_Registered(string from, string to, string expected)
        {
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1,
                DatedModel(Namespace, "Dated.date", ConversionBySpecifiers(from, to)));

            provider.TryGetConversionFunctions("Dated.date", out var conversions).Should().BeTrue();
            conversions.Should().BeEquivalentTo([(expected, "DatedHelpers.Convert"), ("System.Date", "DatedHelpers.ToDate")]);
        }

        [TestMethod]
        [DataRow(NamedDate, """toType="System.Quantity" """)]
        [DataRow(NamedQuantity, """fromType="Dated.date" """)]
        public void A_Conversion_That_Gives_One_Type_By_Name_And_The_Other_By_Specifier_Is_Registered(string specifier, string attribute)
        {
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1,
                DatedModel(Namespace, "Dated.date", ConversionBySpecifiers(specifier, "", attribute)));

            provider.TryGetConversionFunctionName("Dated.date", "System.Quantity", out var function).Should().BeTrue();
            function.Should().Be("DatedHelpers.Convert");
        }

        [TestMethod]
        [DataRow("birthdate", "date")]
        [DataRow("date", "birthdate")]
        [DataRow("time", "birthdate")] // The name beside the specifier is not read, so it need not name a class.
        public void The_Specifier_Of_The_Type_A_Conversion_Is_From_Wins_Over_The_Name(string name, string specified)
        {
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, DatedModel(Namespace, "Dated.date", ConversionBySpecifiers(
                $"""<fromTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Dated" name="{specified}"/>""",
                "", $"""fromType="Dated.{name}" toType="System.Quantity" """)));

            ((IModelProvider)provider).FindConversions("Dated.birthdate").Should().ContainSingle(conversion => conversion.To == "System.Quantity")
                .Which.From.Should().Be($"Dated.{specified}");
        }

        [TestMethod]
        [DataRow("System.String", "Quantity")]
        [DataRow("System.Quantity", "String")]
        [DataRow("System.Quantty", "String")]
        public void The_Specifier_Of_The_Type_A_Conversion_Is_To_Wins_Over_The_Name(string name, string specified)
        {
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, DatedModel(Namespace, "Dated.date", ConversionBySpecifiers(
                "", $"""<toTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name="{specified}"/>""",
                $"""fromType="Dated.date" toType="{name}" """)));

            provider.TryGetConversionFunctions("Dated.date", out var conversions).Should().BeTrue();
            conversions.Should().BeEquivalentTo([($"System.{specified}", "DatedHelpers.Convert"), ("System.Date", "DatedHelpers.ToDate")]);
        }

        // The type names are given as attributes and the type specifiers as elements; a specifier wins, also when it
        // cannot be used.
        [TestMethod]
        [DataRow("""fromType="Dated.time" toType="System.Quantity" """, "", "converts from Dated.time, which is not a class of the model")]
        [DataRow("""fromType="time" toType="System.Quantity" """, "", "converts from time, which is not a class of the model")]
        [DataRow("""fromType="System.Date" toType="System.Quantity" """, "", "converts from System.Date, which is not a class of the model")]
        [DataRow("""fromType="Dated.date" toType="System.Quantity" """, """<fromTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Dated" name="time"/>""",
            "converts from Dated.time, which is not a class of the model")]
        [DataRow("""fromType="Dated.date" toType="System.Quantity" """, """<toTypeSpecifier xsi:type="ChoiceTypeSpecifier"/>""",
            "gives no type to convert to, or one of a kind the translator does not support")]
        [DataRow("""toType="System.Quantity" """, "", "gives no type to convert from, or one of a kind the translator does not support")]
        [DataRow("""fromType="Dated.date" """, "", "gives no type to convert to, or one of a kind the translator does not support")]
        [DataRow("""fromType="Dated.date" toType="Quantity" """, "", "converts to Quantity, which is not qualified with a model")]
        public void A_Conversion_Whose_Types_Cannot_Be_Used_Is_Reported(string attributes, string specifiers, string problem) =>
            ShouldNotLoad(ConversionBySpecifiers(specifiers, "", attributes), problem);

        [TestMethod]
        [DataRow("System.System.Quantity")]
        [DataRow("System.Quantty")]
        [DataRow("Sytem.Quantity")]
        [DataRow("Dated.time")]
        [DataRow("Interval<System.Quantty>")]
        [DataRow("Interval<Quantity>", "converts to Interval<Quantity>, which is not qualified with a model")]
        [DataRow("List<Interval<System.Quantty>>")]
        [DataRow("Interval<System.Quantity")]
        [DataRow("Interval<Interval<System.Date>>")]
        [DataRow("Interval<List<System.Date>>")]
        [DataRow("Dated.")]
        public void A_Conversion_To_An_Unknown_Type_Is_Reported(string to, string? problem = null)
        {
            problem ??= $"converts to {to}, which is not a type of any of the models that are loaded";
            ShouldNotLoad(ConversionByNames(to), problem);

            // The same through the toolkit, which translates nothing with such a model.
            ShouldReport(() => CreateCqlToolkit(ModelInfos: [DatedModel(Namespace, "Dated.date", ConversionByNames(to))]).MakeLibrary("""
                library ConversionTest version '1'
                using Dated version '1.0.0'
                parameter P Dated.date
                define T: P = 1 'a'
                """), problem);
        }

        [TestMethod]
        [DataRow("""<toTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name="Quantty"/>""", "System.Quantty")]
        [DataRow("""<toTypeSpecifier xsi:type="IntervalTypeSpecifier" pointType="System.Quantty"/>""", "Interval<System.Quantty>")]
        [DataRow("""<toTypeSpecifier xsi:type="ListTypeSpecifier" elementType="Dated.time"/>""", "List<Dated.time>")]
        public void A_Conversion_To_A_Specifier_Of_An_Unknown_Type_Is_Reported(string to, string type) =>
            ShouldNotLoad(ConversionBySpecifiers(NamedDate, to), $"converts to {type}, which is not a type of any of the models that are loaded");

        [TestMethod]
        [DataRow("Dated.birthdate")]
        [DataRow("List<Dated.birthdate>")]
        [DataRow("FHIR.Quantity")]
        [DataRow("Interval<FHIR.Quantity>")]
        [DataRow("System.Boolean")]
        [DataRow("System.Any")]
        public void A_Conversion_To_A_Type_Of_Any_Model_Is_Registered_Whichever_Model_Comes_First(string to)
        {
            var model = DatedModel(Namespace, "Dated.date", ConversionByNames(to));

            foreach (var provider in new BuiltinModelProvider[]
                     {
                         new(Hl7.Cql.Model.Models.ElmR1, Hl7.Cql.Model.Models.Fhir401, model),
                         new(model, Hl7.Cql.Model.Models.ElmR1, Hl7.Cql.Model.Models.Fhir401),
                     })
            {
                provider.TryGetConversionFunctionName("Dated.date", to, out var function).Should().BeTrue();
                function.Should().Be("DatedHelpers.Convert");
            }
        }

        [TestMethod]
        public void White_Space_Around_A_Type_Name_Is_Ignored()
        {
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, DatedModel(Namespace, " Dated.date ", ConversionByNames(" Interval<System.Quantity> ")));

            provider.TryGetConversionFunctions("Dated.date", out var conversions).Should().BeTrue();
            conversions.Should().BeEquivalentTo([("Interval<System.Quantity>", "DatedHelpers.Convert"), ("System.Date", "DatedHelpers.ToDate")]);
        }

        // Dated.birthdate is a class in each of the naming styles, and xs.time and Dated.time, which the model names in two
        // ways, are both Dated.time.
        [TestMethod]
        [DataRow(Namespace, "Dated.birthdate", "{urn:example:dated}birthdate")]
        [DataRow(Prefix, "Dated.birthdate", "{urn:example:dated}birthdate")]
        [DataRow(Bare, "Dated.birthdate", "{urn:example:dated}birthdate")]
        [DataRow(Bare, "Dated.time", "{urn:example:dated}time")]
        [DataRow(Namespace, "FHIR.dateTime", "{http://hl7.org/fhir}dateTime")]
        [DataRow(Namespace, "System.DateTime", "{urn:hl7-org:elm-types:r1}DateTime")]
        [DataRow(Namespace, "Dated.X.day", "{urn:example:dated.x}day")]
        public void A_Conversion_To_A_Type_Of_Any_Model_Or_An_Interval_Of_It_Is_Used(string style, string to, string elmName)
        {
            var dottedModel = Load("""
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="Dated.X" version="1" url="urn:example:dated.x" targetQualifier="x">
                  <typeInfo xsi:type="ClassInfo" namespace="Dated.X" name="day" baseType="System.Any"/>
                </modelInfo>
                """);
            const string times = """
                <typeInfo xsi:type="SimpleTypeInfo" name="xs.time" baseType="System.Any"/>
                <typeInfo xsi:type="SimpleTypeInfo" name="Dated.time" baseType="System.Any"/>
                """;
            var expected = new System.Xml.XmlQualifiedName(elmName).ToNamedType();
            var from = new System.Xml.XmlQualifiedName("{urn:example:dated}birthdate").ToNamedType();
            ModelInfo model(string target) => DatedModel(style, "Dated.date", ConversionByNames(target), times);
            CoercionProvider coercion(string target) => new(
                new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, Hl7.Cql.Model.Models.Fhir401, model(target), dottedModel),
                Microsoft.Extensions.Options.Options.Create(new CqlToElmOptions()));

            coercion(to).GetImplicitConversionTargets(from).Should().Contain(expected);
            coercion($"Interval<{to}>").HasConversionToIntervalThroughModel(from, out var pointType).Should().BeTrue();
            pointType.Should().Be(expected);

            // An expression that looks for an interval to convert to is translated or reported, and throws nothing.
            var translate = () => CreateCqlToolkit(ModelInfos: [model($"Interval<{to}>"), dottedModel]).AddCqlLibraries([CqlLibraryString.Parse("""
                library ConversionTest version '1'
                using Dated version '1.0.0'
                parameter P Dated.date
                define T: P during Interval[1, 2]
                """)]).TranslateToElm().ArtifactsById.Values.Single().ResultElmLibrary!.GetErrors();
            translate.Should().NotThrow().Which.Should().NotBeEmpty();
        }

        [TestMethod]
        public void A_Conversion_Defined_Twice_Is_Reported_With_The_Function_That_Defines_It_First()
        {
            var load = () => new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, DatedModel(Namespace, "Dated.date",
                """<conversionInfo fromType="Dated.date" toType="System.Date" functionName="DatedHelpers.First"/>"""));

            load.Should().Throw<InvalidOperationException>()
                .WithMessage("The conversion from Dated.date to System.Date is already defined by DatedHelpers.First");
        }

        // Loading a Dated model with the given conversion by DatedHelpers.Convert fails with a message that names the problem.
        private static void ShouldNotLoad(string conversion, string problem) =>
            ShouldReport(() => _ = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, DatedModel(Namespace, "Dated.date", conversion,
                typeInfos: """<typeInfo xsi:type="ListTypeInfo" elementType="System.Date"/>""")), problem); // A type info without a name.

        private static void ShouldReport(Action action, string problem) =>
            action.Should().Throw<InvalidOperationException>()
                .WithMessage($"The conversion by DatedHelpers.Convert in model Dated {problem}.");

        [TestMethod]
        [DataRow("", NamedQuantity, "gives no type to convert from, or one of a kind the translator does not support")]
        [DataRow("""<fromTypeSpecifier xsi:type="ChoiceTypeSpecifier"/>""", NamedQuantity, "gives no type to convert from, or one of a kind the translator does not support")]
        [DataRow("""<fromTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Dated" name="time"/>""", NamedQuantity, "converts from Dated.time, which is not a class of the model")]
        [DataRow("""<fromTypeSpecifier xsi:type="ListTypeSpecifier" elementType="Dated.date"/>""", NamedQuantity, "converts from List<Dated.date>, which is not a class of the model")]
        [DataRow(NamedDate, "", "gives no type to convert to, or one of a kind the translator does not support")]
        [DataRow(NamedDate, """<toTypeSpecifier xsi:type="ChoiceTypeSpecifier"/>""", "gives no type to convert to, or one of a kind the translator does not support")]
        [DataRow(NamedDate, """<toTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name=""/>""", "gives no type to convert to, or one of a kind the translator does not support")]
        [DataRow(NamedDate, """<toTypeSpecifier xsi:type="IntervalTypeSpecifier"/>""", "gives no type to convert to, or one of a kind the translator does not support")]
        [DataRow(NamedDate, """<toTypeSpecifier xsi:type="NamedTypeSpecifier" name="Quantity"/>""", "converts to Quantity, which is not qualified with a model")]
        public void A_Conversion_Whose_Type_Specifiers_Cannot_Be_Used_Is_Reported(string from, string to, string problem) =>
            ShouldNotLoad(ConversionBySpecifiers(from, to), problem);

        // A model on top of FHIR, whose types the ELM writes as FHIR types, so that the backend can run it.
        private static ModelInfo OnFhir(string conversion) => Load($"""
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="OnFhir" version="1" url="urn:OnFhir" targetQualifier="OnFhir"
                           targetUrl="http://hl7.org/fhir" targetVersion="4.0.1">
                  <typeInfo xsi:type="ClassInfo" namespace="OnFhir" name="Amount" baseType="FHIR.Element" target="Quantity">
                    <element name="value" elementType="FHIR.decimal"/>
                  </typeInfo>
                  {conversion}
                </modelInfo>
                """);

        private const string AmountSpecifier = """<fromTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="OnFhir" name="Amount"/>""";

        [TestMethod]
        [DataRow("System.Quantity", NamedQuantity, "ToQ", "ValueOf(A)")]
        [DataRow("Interval&lt;System.Quantity&gt;",
            """<toTypeSpecifier xsi:type="IntervalTypeSpecifier" pointType="System.Quantity"/>""", "ToI", "LowOf(A)")]
        [DataRow("List&lt;System.Quantity&gt;",
            """<toTypeSpecifier xsi:type="ListTypeSpecifier" elementType="System.Quantity"/>""", "ToL", "FirstOf(A)")]
        [DataRow("System.Quantity", NamedQuantity, "ToQ", "ValueOf(A)", """fromType="OnFhir.Unknown" toType="System.String" """)]
        public void A_Conversion_By_Type_Specifiers_Gives_The_Elm_Of_One_By_Type_Names_And_Evaluates(
            string toType, string toSpecifier, string function, string expression, string typeNames = "")
        {
            var byName = translate($"""<conversionInfo fromType="OnFhir.Amount" toType="{toType}" functionName="OnFhirHelpers.{function}"/>""");
            var bySpecifier = translate($"""<conversionInfo {typeNames} functionName="OnFhirHelpers.{function}">{AmountSpecifier}{toSpecifier}</conversionInfo>""");

            // MakeLibraries returns the libraries in the order given: the helpers, then the library that converts.
            static Expression converted(Library[] libraries) => Defined(libraries[1], "Converted");
            var call = converted(bySpecifier).Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle()
                .Which.Should().BeOfType<FunctionRef>().Subject;
            call.libraryName.Should().Be("OnFhirHelpers");
            call.name.Should().Be(function);
            WithoutIdsAndLocators(converted(bySpecifier)).ToJsonString()
                .Should().Be(WithoutIdsAndLocators(converted(byName)).ToJsonString());

            object? result = null;
            CreateElmToolkit().AddElmLibraries(bySpecifier).UseLibrarySetInvoker(invoker =>
                result = invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), bySpecifier[1].VersionedLibraryIdentifier!, "Converted"));
            result.Should().Be(5m);

            Library[] translate(string conversion) => CreateCqlToolkit(ModelInfos: [OnFhir(conversion)]).MakeLibraries("""
                library OnFhirHelpers version '1'
                using FHIR version '4.0.1'
                using OnFhir version '1'
                define function ToQ(a OnFhir.Amount): System.Quantity { value: a.value.value, unit: 'a' }
                define function ToI(a OnFhir.Amount): Interval[ToQ(a), ToQ(a)]
                define function ToL(a OnFhir.Amount): { ToQ(a) }
                """, $$"""
                library ConversionTest version '1'
                using FHIR version '4.0.1'
                using OnFhir version '1'
                include OnFhirHelpers version '1'
                define function ValueOf(q System.Quantity): q.value
                define function LowOf(i Interval<System.Quantity>): (start of i).value
                define function FirstOf(l List<System.Quantity>): First(l).value
                define A: OnFhir.Amount { value: FHIR.decimal { value: 5.0 } }
                define Converted: {{expression}}
                """);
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
