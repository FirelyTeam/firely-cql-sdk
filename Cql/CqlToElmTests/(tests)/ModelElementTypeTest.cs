/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using ModelInfo = Hl7.Cql.Model.ModelInfo;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The type of a model element, which the model info declares with an <c>elementTypeSpecifier</c> or
    /// <c>typeSpecifier</c> child, or by name, as seen through property navigation and instance selectors.
    /// </summary>
    [TestClass]
    public class ModelElementTypeTest : Base
    {
        private const string WidgetModelInfo = """
            <?xml version="1.0" encoding="UTF-8"?>
            <modelInfo xmlns="urn:hl7-org:elm-modelinfo:r1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                       name="Widgets" version="1.0.0" url="urn:example:widgets" targetQualifier="widgets">
              <typeInfo xsi:type="ClassInfo" namespace="Widgets" name="Widget" retrievable="true" baseType="System.Any">
                <element name="size" elementType="System.Integer"/>
                <element name="label" type="System.String"/>
                <element name="codes">
                  <typeSpecifier xsi:type="ListTypeSpecifier" elementType="System.Code"/>
                </element>
                <element name="range">
                  <elementTypeSpecifier xsi:type="IntervalTypeSpecifier" pointType="System.Integer"/>
                </element>
                <element name="pair">
                  <elementTypeSpecifier xsi:type="TupleTypeSpecifier">
                    <element name="a">
                      <elementType xsi:type="NamedTypeSpecifier" namespace="System" name="Integer"/>
                    </element>
                  </elementTypeSpecifier>
                </element>
                <element name="tupleNoType">
                  <elementTypeSpecifier xsi:type="TupleTypeSpecifier">
                    <element name="a"/>
                  </elementTypeSpecifier>
                </element>
                <element name="both" elementType="System.String">
                  <typeSpecifier xsi:type="NamedTypeSpecifier" namespace="System" name="Integer"/>
                </element>
                <element name="fallback" elementType="System.String">
                  <elementTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Nowhere" name="Thing"/>
                </element>
                <element name="bound">
                  <elementTypeSpecifier xsi:type="BoundParameterTypeSpecifier" parameterName="T"/>
                </element>
                <element name="modelNameOnly">
                  <elementTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="" modelName="System" name="Integer"/>
                </element>
                <element name="prefixed">
                  <elementTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Widgets" name="Widgets.Gadget"/>
                </element>
                <element name="parts">
                  <elementTypeSpecifier xsi:type="ListTypeSpecifier"/>
                </element>
                <element name="emptyInterval">
                  <elementTypeSpecifier xsi:type="IntervalTypeSpecifier"/>
                </element>
                <element name="unknownList">
                  <elementTypeSpecifier xsi:type="ListTypeSpecifier" elementType="Nowhere.Thing"/>
                </element>
                <element name="unknownNamespace">
                  <elementTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Nowhere" name="Thing"/>
                </element>
                <element name="unknownModel" elementType="Nowhere.Thing"/>
                <element name="unknownType" elementType="Widgets.Nothing"/>
                <element name="unqualified" elementType="Thing"/>
                <element name="untyped"/>
              </typeInfo>
              <typeInfo xsi:type="ClassInfo" namespace="Widgets" name="Gadget" retrievable="true" baseType="System.Any">
                <element name="size" elementType="System.Integer"/>
                <element name="untyped"/>
              </typeInfo>
            </modelInfo>
            """;

        private static ModelInfo LoadWidgets()
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(WidgetModelInfo));
            return ModelInfo.LoadFromStream(stream);
        }

        private static Library Translate(string definition)
        {
            var source = CqlLibraryString.Parse($"""
                library Widgets version '1.0.0'
                using Widgets version '1.0.0'

                define X: {definition}
                """);
            return CreateCqlToolkit(ModelInfos: [LoadWidgets()]).AddCqlLibraries([source]).TranslateToElm()
                                                                  .ArtifactsById[source].ResultElmLibrary!;
        }

        [TestMethod]
        public void A_System_Concept_Element_Declared_With_A_Type_Specifier_Child_Is_Typed()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library ConceptCodes version '1.0.0'

                define X: (null as Concept).codes
                """);

            library.ShouldDefine<ExpressionDef>("X").expression.resultTypeSpecifier.Should()
                   .Be(SystemTypes.CodeType.ToListType());
        }

        [DataTestMethod]
        [DataRow("size", "Integer")]
        [DataRow("label", "String")]
        [DataRow("codes", "List<Code>")]
        [DataRow("range", "Interval<Integer>")]
        [DataRow("pair", "Tuple { a Integer }")]
        [DataRow("both", "String")]      // the elementType comes before the deprecated typeSpecifier
        [DataRow("modelNameOnly", "Integer")]
        public void Navigating_To_An_Element_Gives_Its_Declared_Type(string element, string expectedType)
        {
            var library = Translate($"(null as Widget).{element}");

            library.GetErrors().Should().BeEmpty();
            library.statements.Single().expression.resultTypeSpecifier.ToString().Should().Be(expectedType);
        }

        [DataTestMethod]
        [DataRow("parts", "Element parts does not have any declared type.")]
        [DataRow("emptyInterval", "Element emptyInterval does not have any declared type.")]
        [DataRow("untyped", "Element untyped does not have any declared type.")]
        [DataRow("unknownModel", "The type of element unknownModel could not be resolved: model Nowhere is not available.")]
        [DataRow("unknownType", "The type of element unknownType could not be resolved: model Widgets has no type Nothing.")]
        [DataRow("unqualified", "The type of element unqualified could not be resolved: the type name Thing is not qualified with a model.")]
        [DataRow("unknownList", "The type of element unknownList could not be resolved: model Nowhere is not available.")]
        [DataRow("unknownNamespace", "The type of element unknownNamespace could not be resolved: model Nowhere is not available.")]
        [DataRow("fallback", "The type of element fallback could not be resolved: model Nowhere is not available.")] // no fallback to the elementType
        [DataRow("bound", "The type of element bound could not be resolved: the translator does not support model type specifiers of kind BoundParameterTypeSpecifier.")]
        [DataRow("tupleNoType", "The type of element tupleNoType could not be resolved: the tuple element a gives no type.")]
        public void Navigating_To_An_Element_Whose_Type_Cannot_Be_Resolved_Is_An_Error(string element, string expectedError)
        {
            var library = Translate($"(null as Widget).{element}");

            library.GetErrors().Should().ContainSingle().Which.message.Should().Be(expectedError);
            library.statements.Single().expression.Should().BeOfType<Property>();
        }

        [TestMethod]
        public void An_Instance_Selector_Sets_An_Element_Declared_With_A_Type_Specifier_Child()
        {
            var library = Translate("Widget { codes: { Code { code: 'a' } }, range: Interval[1, 2] }");

            library.GetErrors().Should().BeEmpty();
            var instance = library.statements.Single().expression.Should().BeOfType<Instance>().Subject;
            instance.element.Select(e => e.name).Should().Equal("codes", "range");
        }

        [DataTestMethod]
        [DataRow("unknownList: { 1 }", "The type of element unknownList could not be resolved: model Nowhere is not available.")]
        [DataRow("unknownType: 1", "The type of element unknownType could not be resolved: model Widgets has no type Nothing.")]
        [DataRow("untyped: 1", "Element untyped does not have any declared type.")]
        public void An_Instance_Selector_Setting_An_Element_Whose_Type_Cannot_Be_Resolved_Is_An_Error(string element, string expectedError)
        {
            var library = Translate($"Widget {{ {element} }}");

            library.GetErrors().Should().ContainSingle().Which.message.Should().Be(expectedError);
            library.statements.Single().expression.Should().BeOfType<Instance>();
        }

        [TestMethod]
        public void A_Choice_Member_Whose_Type_Cannot_Be_Resolved_Keeps_Its_Error()
        {
            // Both alternatives declare 'untyped', so the member is not absent: its type error is reported, rather
            // than the alternatives being dropped as if they lacked it.
            var library = Translate("(null as Choice<Widget, Gadget>).untyped");

            library.GetErrors().Should().ContainSingle().Which.message.Should().Be("Element untyped does not have any declared type.");
        }

        [TestMethod]
        public void A_Choice_Member_Declared_By_Every_Alternative_Is_Typed()
        {
            var library = Translate("(null as Choice<Widget, Gadget>).size");

            library.GetErrors().Should().BeEmpty();
            library.statements.Single().expression.resultTypeSpecifier.ToString().Should().Be("Integer");
        }

        [TestMethod]
        public void A_Type_Name_Prefixed_With_Its_Model_Is_Emitted_As_The_Model_Declares_It()
        {
            var library = Translate("(null as Widget).prefixed");

            library.GetErrors().Should().BeEmpty();
            library.statements.Single().expression.resultTypeSpecifier.Should().BeOfType<NamedTypeSpecifier>()
                   .Which.name.Name.Should().Be("{urn:example:widgets}Gadget");
        }

        [DataTestMethod]
        [DataRow("({ Widget { size: 1 } }) W sort by untyped")]
        [DataRow("({ (null as Choice<Widget, Gadget>) }) W sort by untyped")]
        [DataRow("({ { Widget { size: 1 } } }) W sort by untyped")]
        public void A_Member_Of_The_Sorted_Element_Whose_Type_Cannot_Be_Resolved_Keeps_Its_Error(string query)
        {
            var library = Translate(query);

            library.GetErrors().Select(e => e.message).Should().Contain("Element untyped does not have any declared type.")
                   .And.NotContain(m => m.StartsWith("Could not resolve identifier"));
        }

        [TestMethod]
        public void A_Member_The_Sorted_Element_Does_Not_Have_Is_An_Unresolved_Identifier()
        {
            var library = Translate("({ Widget { size: 1 } }) W sort by missing");

            library.GetErrors().Select(e => e.message).Should().Contain("Could not resolve identifier missing in the current library.");
        }
    }
}
