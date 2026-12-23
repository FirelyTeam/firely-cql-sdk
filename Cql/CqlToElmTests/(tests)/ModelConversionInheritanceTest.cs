/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using ModelInfo = Hl7.Cql.Model.ModelInfo;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// A class of a model takes the conversion its model declares for it, or else the conversion of its nearest base class
    /// that has one, at any depth and in any model the library has a <c>using</c> for.
    /// </summary>
    [TestClass]
    public class ModelConversionInheritanceTest : Base
    {
        private static ModelInfo Model(string name, string content, string attributes = "")
        {
            var modelInfoXml = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           name="{name}" version="1" url="urn:{name}" targetQualifier="{name}" {attributes}>
                  {content}
                </modelInfo>
                """;
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(modelInfoXml));
            return ModelInfo.LoadFromStream(stream);
        }

        private static string Class(string model, string name, string baseType, string attributes = "") =>
            $"""<typeInfo xsi:type="ClassInfo" namespace="{model}" name="{name}" baseType="{baseType}" {attributes}/>""";

        private static string Conversion(string from, string function, string to = "System.Quantity") =>
            $"""<conversionInfo fromType="{from}" toType="{to}" functionName="{function}"/>""";

        // M.Leaf derives from M.Mid, and that from M.Base, which converts to System.Quantity; M.Other derives from none.
        private static ModelInfo M(params string[] conversions) => Model("M", $"""
            <typeInfo xsi:type="ClassInfo" namespace="M" name="Base" baseType="System.Any">
              <element name="v" elementType="System.Decimal"/>
            </typeInfo>
            {Class("M", "Mid", "M.Base")}
            {Class("M", "Leaf", "M.Mid")}
            {Class("M", "Other", "System.Any")}
            {string.Concat(conversions.Append(Conversion("M.Base", "MHelpers.ToQ")))}
            """);

        // N.SubSub derives from N.Sub, and that from M.Base, a class of another model.
        private static ModelInfo N(params string[] conversions) => Model("N", $"""
            {Class("N", "Sub", "M.Base")}
            {Class("N", "SubSub", "N.Sub")}
            {string.Concat(conversions)}
            """);

        private static readonly CqlLibraryString MHelpers = CqlLibraryString.Parse("""
            library MHelpers version '1'
            using M version '1'
            define function ToQ(b M.Base): System.Quantity { value: b.v, unit: 'a' }
            define function ToQMid(m M.Mid): System.Quantity { value: m.v, unit: 'a' }
            """);

        private static readonly CqlLibraryString NHelpers = CqlLibraryString.Parse("""
            library NHelpers version '1'
            using M version '1'
            using N version '1'
            define function ToQSub(s N.Sub): System.Quantity { value: s.v, unit: 'a' }
            define function ToS(s N.Sub): 'sub'
            define function Make(): null as N.SubSub
            """);

        private static string? FunctionFor(BuiltinModelProvider provider, string from)
        {
            // Both lookups give the same conversion.
            provider.TryGetConversionFunctionName(from, "System.Quantity", out var function);
            provider.TryGetConversionFunctions(from, out var conversions);
            (conversions ?? []).Should().Equal(function is null ? [] : [("System.Quantity", function)]);
            return function;
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void A_Conversion_Is_Inherited_At_Any_Depth_And_Across_Models_In_Any_Load_Order(bool baseModelFirst)
        {
            var provider = baseModelFirst
                ? new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1, M(), N())
                : new BuiltinModelProvider(N(), M(), Hl7.Cql.Model.Models.ElmR1);

            foreach (var from in new[] { "M.Base", "M.Mid", "M.Leaf", "N.Sub", "N.SubSub" })
                FunctionFor(provider, from).Should().Be("MHelpers.ToQ", from);
            FunctionFor(provider, "M.Other").Should().BeNull();
        }

        [TestMethod]
        public void The_Conversion_Of_The_Nearest_Class_Is_Taken()
        {
            var provider = new BuiltinModelProvider(Hl7.Cql.Model.Models.ElmR1,
                M(Conversion("M.Mid", "MHelpers.ToQMid")), N(Conversion("N.Sub", "NHelpers.ToQSub")));

            FunctionFor(provider, "M.Base").Should().Be("MHelpers.ToQ");
            FunctionFor(provider, "M.Mid").Should().Be("MHelpers.ToQMid");
            FunctionFor(provider, "M.Leaf").Should().Be("MHelpers.ToQMid");
            FunctionFor(provider, "N.Sub").Should().Be("NHelpers.ToQSub");
            FunctionFor(provider, "N.SubSub").Should().Be("NHelpers.ToQSub");
        }

        private static CqlToolkit Toolkit(params ModelInfo[] models) =>
            CreateCqlToolkit(ModelInfos: [.. models]).AddCqlLibraries([MHelpers]);

        private static Library Translate(CqlToolkit toolkit, string header, string type, params string[] expectedErrors) =>
            toolkit.MakeLibrary($"""
                library InheritanceTest version '1'
                {header}
                include MHelpers version '1'
                parameter P {type}
                define function G(q System.Quantity): q
                define Compared: P < 5 'a'
                define Passed: G(P)
                """, expectedErrors);

        // P converted by the function of the library, whose overload takes the given type.
        private static void ShouldConvert(Library library, string libraryName, string function, string signature)
        {
            var compared = library.ShouldDefine<ExpressionDef>("Compared").expression.Should().BeOfType<Less>().Subject;
            var passed = library.ShouldDefine<ExpressionDef>("Passed").expression.Should().BeOfType<FunctionRef>().Subject;
            passed.name.Should().Be("G");
            foreach (var converted in new[] { compared.operand[0], passed.operand.Single() })
            {
                var call = converted.Should().BeOfType<FunctionRef>().Subject;
                call.libraryName.Should().Be(libraryName);
                call.name.Should().Be(function);
                call.signature.Should().ContainSingle().Which.Should().BeOfType<NamedTypeSpecifier>()
                    .Which.name.Name.Should().Be(signature);
                call.operand.Should().ContainSingle().Which.Should().BeOfType<ParameterRef>();
                call.Should().HaveType(SystemTypes.QuantityType);
            }
        }

        [TestMethod]
        [DataRow("M.Mid")]
        [DataRow("M.Leaf")]
        public void A_Value_Is_Converted_With_The_Conversion_Of_A_Base_Class(string type) =>
            ShouldConvert(Translate(Toolkit(M()), "using M version '1'", type), "MHelpers", "ToQ", "{urn:M}Base");

        [TestMethod]
        [DataRow("M.Mid")]
        [DataRow("M.Leaf")]
        public void A_Value_Is_Converted_With_The_Conversion_Of_The_Nearest_Class(string type) =>
            ShouldConvert(Translate(Toolkit(M(Conversion("M.Mid", "MHelpers.ToQMid"))), "using M version '1'", type),
                "MHelpers", "ToQMid", "{urn:M}Mid");

        [TestMethod]
        [DataRow("using M version '1'\nusing N version '1'", "N.Sub")]
        [DataRow("using N version '1'\nusing M version '1'", "N.Sub")]
        [DataRow("using M version '1'\nusing N version '1'", "N.SubSub")]
        [DataRow("using N version '1'\nusing M version '1'", "N.SubSub")]
        public void A_Value_Is_Converted_With_The_Conversion_Of_A_Base_Class_In_Another_Model(string usings, string type) =>
            ShouldConvert(Translate(Toolkit(M(), N()), usings, type), "MHelpers", "ToQ", "{urn:M}Base");

        [TestMethod]
        [DataRow("N.Sub")]
        [DataRow("N.SubSub")]
        public void A_Class_Keeps_The_Conversion_Of_Its_Own_Model_Over_That_Of_Another(string type) =>
            ShouldConvert(
                Translate(Toolkit(M(), N(Conversion("N.Sub", "NHelpers.ToQSub"))).AddCqlLibraries([NHelpers]),
                    "using M version '1'\nusing N version '1'\ninclude NHelpers version '1'", type),
                "NHelpers", "ToQSub", "{urn:N}Sub");

        [TestMethod]
        public void A_Class_That_Derives_From_No_Class_With_A_Conversion_Is_Not_Converted() =>
            Translate(Toolkit(M()), "using M version '1'", "M.Other",
                "Could not resolve call to Less({urn:M}Other, Quantity).",
                "Could not resolve call to G({urn:M}Other).");

        [TestMethod]
        public void A_Conversion_Of_A_Model_The_Library_Has_No_Using_For_Is_Not_Available() =>
            // The included MHelpers uses M, which does not make the conversions of M available here.
            Translate(Toolkit(M(), N()), "using N version '1'", "N.Sub",
                "Could not resolve call to Less({urn:N}Sub, Quantity).",
                "Could not resolve call to G({urn:N}Sub).");

        [TestMethod]
        public void A_Conversion_Of_A_Model_The_Library_Has_No_Using_For_Does_Not_Hide_That_Of_A_Base_Class()
        {
            // The value is an N.SubSub, whose nearest conversion is that of N.Sub; the library only uses M.
            var library = Toolkit(M(), N(Conversion("N.Sub", "NHelpers.ToQSub"))).AddCqlLibraries([NHelpers]).MakeLibrary("""
                library InheritanceTest version '1'
                using M version '1'
                include MHelpers version '1'
                include NHelpers version '1'
                define Compared: NHelpers.Make() < 5 'a'
                """);

            var call = library.ShouldDefine<ExpressionDef>("Compared").expression.Should().BeOfType<Less>()
                .Which.operand[0].Should().BeOfType<FunctionRef>().Subject;
            call.libraryName.Should().Be("MHelpers");
            call.name.Should().Be("ToQ");
        }

        [TestMethod]
        public void A_Model_Used_Under_Another_Name_Provides_Its_Conversions() =>
            ShouldConvert(Translate(Toolkit(M()), "using M version '1' called Models", "Models.Leaf"), "MHelpers", "ToQ", "{urn:M}Base");

        // A library that has no using for M, unless given, and gets a value of N.SubSub from the included NHelpers.
        private static Library WithIncludedValue(string usings, string definitions, params string[] expectedErrors) =>
            Toolkit(M(), N()).AddCqlLibraries([NHelpers]).MakeLibrary($"""
                library InheritanceTest version '1'
                {usings}
                include MHelpers version '1'
                include NHelpers version '1'
                {definitions}
                """, expectedErrors);

        [TestMethod]
        [DataRow("parameter D System.Quantity default NHelpers.Make()", "Expected an expression of type 'Quantity', but found an expression of type '{urn:N}SubSub'.")]
        [DataRow("define function R() returns System.Quantity: NHelpers.Make()", "Function R has declared return type Quantity but the function body returns incompatible type {urn:N}SubSub.")]
        [DataRow("define function R(): NHelpers.Make() < 5 'a'", "Could not resolve call to Less({urn:N}SubSub, Quantity).")]
        public void Every_Definition_Converts_Only_With_The_Models_The_Library_Uses(string definition, string error)
        {
            WithIncludedValue("using N version '1'\nusing M version '1'", definition);
            WithIncludedValue("using N version '1'", definition, error);
        }

        [TestMethod]
        [DataRow("if true then NHelpers.Make() else 5 'a'", typeof(ChoiceTypeSpecifier))]
        [DataRow("case when true then NHelpers.Make() else 5 'a' end", typeof(ChoiceTypeSpecifier))]
        [DataRow("First({ NHelpers.Make() } union { 5 'a' })", typeof(ChoiceTypeSpecifier))]
        [DataRow("First({ NHelpers.Make(), 5 'a' })", typeof(NamedTypeSpecifier))]
        public void Values_Are_Unified_Only_With_The_Conversions_Of_The_Models_The_Library_Uses(string expression, Type unconverted)
        {
            WithIncludedValue("using M version '1'", $"define T: {expression}").ShouldDefine<ExpressionDef>("T")
                .expression.Should().HaveType(SystemTypes.QuantityType);
            // Without the conversion the result is the choice of both types, and for a list selector System.Any.
            var result = WithIncludedValue("using N version '1'", $"define T: {expression}").ShouldDefine<ExpressionDef>("T").expression;
            result.resultTypeSpecifier.Should().BeOfType(unconverted).And.NotBe(SystemTypes.QuantityType);
        }

        [TestMethod]
        [DataRow("using M version '1'")]
        [DataRow("using N version '1'")]
        public void A_ConvertsTo_Operator_Converts_Whatever_Models_The_Library_Uses(string usings) =>
            WithIncludedValue(usings, "define T: ConvertsToString(NHelpers.Make())")
                .SerializeToJson().Should().Contain("\"ToQ\"");

        [TestMethod]
        [DataRow("using M version '1'")]
        [DataRow("using N version '1'")]
        [DataRow("using M version '1'\nusing N version '1'")]
        public void A_ConvertsTo_Operator_Takes_The_Conversion_Of_The_Nearest_Class(string usings)
        {
            // N.Sub converts to String and its base class M.Base to Quantity.
            var library = Toolkit(M(), N(Conversion("N.Sub", "NHelpers.ToS", "System.String"))).AddCqlLibraries([NHelpers]).MakeLibrary($"""
                library InheritanceTest version '1'
                {usings}
                include MHelpers version '1'
                include NHelpers version '1'
                define T: ConvertsToString(NHelpers.Make())
                """);

            // The conversion of a model the library uses goes before a nearer one of a model it does not use.
            library.SerializeToJson().Should().Contain(usings.Contains("using N") ? "\"ToS\"" : "\"ToQ\"");
        }

        [TestMethod]
        public void A_ConvertsTo_Operator_Passes_Over_A_Conversion_To_An_Interval()
        {
            // N.Sub converts to an interval, which no ConvertsTo operator takes, and its base class M.Base to Quantity.
            var library = Toolkit(M(), N(Conversion("N.Sub", "NHelpers.ToI", "Interval&lt;System.Quantity&gt;")))
                .AddCqlLibraries([NHelpers]).MakeLibrary("""
                    library InheritanceTest version '1'
                    using M version '1'
                    using N version '1'
                    include MHelpers version '1'
                    include NHelpers version '1'
                    define T: ConvertsToString(NHelpers.Make())
                    """);

            library.SerializeToJson().Should().Contain("\"ToQ\"");
        }

        [TestMethod]
        public void A_ConvertsTo_Operator_Takes_No_Conversion_When_The_Used_Models_Give_Several()
        {
            // M.Base converts to Quantity and to String; N.Sub to String, but the library does not use N.
            var library = Toolkit(M(Conversion("M.Base", "MHelpers.ToS", "System.String")), N(Conversion("N.Sub", "NHelpers.ToS", "System.String")))
                .AddCqlLibraries([NHelpers]).MakeLibrary("""
                    library InheritanceTest version '1'
                    using M version '1'
                    include MHelpers version '1'
                    include NHelpers version '1'
                    define T: ConvertsToString(NHelpers.Make())
                    """);

            library.SerializeToJson().Should().NotContain("\"ToS\"").And.NotContain("\"ToQ\"");
        }

        [TestMethod]
        public void A_Function_Hides_No_System_Operator_Through_A_Conversion_That_Is_Not_Available()
        {
            const string definition = "define function Abs(s N.SubSub): 1";

            WithIncludedValue("using N version '1'\nusing M version '1'", definition).GetErrors().Should().NotBeEmpty();
            WithIncludedValue("using N version '1'", definition).GetErrors().Should().BeEmpty();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void A_Library_Available_As_Elm_That_Uses_No_Mapped_Model_Provides_No_Conversions(bool withElm)
        {
            static CqlToolkit qiCoreToolkit() =>
                CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]).AddFHIRHelpers();
            var elm = qiCoreToolkit().MakeLibrary("""
                library Unrelated version '1'
                using FHIR version '4.0.1'
                define X: 1
                """);
            var common = CqlLibraryString.Parse("""
                library Common version '1'
                using FHIR version '4.0.1'
                define S: FHIR.string { value: 'abc' }
                """);

            var toolkit = qiCoreToolkit().AddCqlLibraries([common]);
            (withElm ? toolkit.AddReferenceLibraries([elm]) : toolkit).MakeLibrary($"""
                library Including version '1'
                using QICore version '6.0.0'
                include FHIRHelpers version '4.0.1'
                include Common version '1'
                {(withElm ? "include Unrelated version '1'" : "")}
                define Same: Common.S = 'abc'
                """, "Could not resolve call to Equal({http://hl7.org/fhir}string, String).");
        }

        [TestMethod]
        [DataRow("Included")]
        [DataRow("Middle")]
        [DataRow("MiddleAsElm")]
        public void A_Value_Of_A_Library_Available_As_Elm_Is_Converted_When_The_Used_Model_Maps_Onto_Its_Model(string source)
        {
            // The ELM of the included library writes its QICore types as FHIR types.
            static CqlToolkit qiCoreToolkit() =>
                CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]).AddFHIRHelpers();
            var elm = qiCoreToolkit().MakeLibrary("""
                library Included version '1'
                using QICore version '6.0.0'
                context Patient
                define Visit: First([Encounter])
                """);
            var middle = CqlLibraryString.Parse("""
                library Middle version '1'
                using QICore version '6.0.0'
                include Included version '1'
                context Patient
                define Visit: Included.Visit
                """);

            // This one uses no model that maps onto another, but passes on a value of one that does.
            var middleElm = qiCoreToolkit().AddReferenceLibraries([elm]).MakeLibrary("""
                library MiddleAsElm version '1'
                using FHIR version '4.0.1'
                include Included version '1'
                context Patient
                define Visit: Included.Visit
                """);

            var library = qiCoreToolkit().AddReferenceLibraries([elm, middleElm]).AddCqlLibraries([middle]).MakeLibrary($"""
                library Including version '1'
                using QICore version '6.0.0'
                include FHIRHelpers version '4.0.1'
                include {source} version '1'
                context Patient
                define SameId: {source}.Visit.id = 'abc'
                """);

            var call = library.ShouldDefine<ExpressionDef>("SameId").expression.Should().BeOfType<Equal>()
                .Which.operand[0].Should().BeOfType<FunctionRef>().Subject;
            call.libraryName.Should().Be("FHIRHelpers");
            call.name.Should().Be("ToString");
        }

        // A model on top of FHIR, whose types the ELM writes as FHIR types, so that the backend can run it: Sub and Leaf
        // derive from FHIR.Quantity, one and two levels deep, and Own and OwnLeaf do too, but Own has its own conversion.
        private static ModelInfo OnFhir() => Model("OnFhir", $"""
            {Class("OnFhir", "Sub", "FHIR.Quantity", """target="Quantity" """)}
            {Class("OnFhir", "Leaf", "OnFhir.Sub", """target="Age" """)}
            {Class("OnFhir", "Own", "FHIR.Quantity", """target="Quantity" """)}
            {Class("OnFhir", "OwnLeaf", "OnFhir.Own", """target="Age" """)}
            {Conversion("OnFhir.Own", "OnFhirHelpers.ToOwn")}
            """, """targetUrl="http://hl7.org/fhir" targetVersion="4.0.1" """);

        [TestMethod]
        [DataRow("OnFhir.Sub", 5)]
        [DataRow("OnFhir.Leaf", 5)]
        [DataRow("OnFhir.Own", 105)]
        [DataRow("OnFhir.OwnLeaf", 105)]
        public void An_Inherited_Conversion_Evaluates(string type, int expected)
        {
            var helpers = CqlLibraryString.Parse("""
                library OnFhirHelpers version '1'
                using FHIR version '4.0.1'
                using OnFhir version '1'
                define function ToOwn(own OnFhir.Own): System.Quantity { value: own.value.value + 100, unit: 'a' }
                """);
            var test = CqlLibraryString.Parse($$"""
                library InheritanceTest version '1'
                using FHIR version '4.0.1'
                using OnFhir version '1'
                include FHIRHelpers version '4.0.1'
                include OnFhirHelpers version '1'
                define function ValueOf(quantity System.Quantity): quantity.value
                define Converted: ValueOf({{type}} { value: FHIR.decimal { value: 5.0 }, unit: FHIR.string { value: 'a' } })
                """);
            var libraries = CreateCqlToolkit(ModelInfos: [OnFhir()]).AddFHIRHelpers().AddCqlLibraries([helpers, test])
                .TranslateToElm().ArtifactsById.Values.Select(artifact => artifact.ResultElmLibrary!).ToArray();
            foreach (var library in libraries)
                library.ShouldSucceed();

            object? result = null;
            CreateElmToolkit().AddElmLibraries(libraries).UseLibrarySetInvoker(invoker =>
                result = invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(),
                    libraries.Single(library => library.identifier.id == "InheritanceTest").VersionedLibraryIdentifier!, "Converted"));

            result.Should().Be((decimal)expected);
        }
    }
}
