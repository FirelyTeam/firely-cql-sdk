/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text;
using Hl7.Cql.Elm;
using ModelInfo = Hl7.Cql.Model.ModelInfo;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The type of a model element, which the model info declares with a <c>typeSpecifier</c> or
    /// <c>elementTypeSpecifier</c> child, or by name, as seen through property navigation and instance selectors.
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
                <element name="codes">
                  <typeSpecifier xsi:type="ListTypeSpecifier" elementType="System.Code"/>
                </element>
                <element name="range">
                  <elementTypeSpecifier xsi:type="IntervalTypeSpecifier" pointType="System.Integer"/>
                </element>
                <element name="parts">
                  <elementTypeSpecifier xsi:type="ListTypeSpecifier"/>
                </element>
                <element name="unknownList">
                  <elementTypeSpecifier xsi:type="ListTypeSpecifier" elementType="Nowhere.Thing"/>
                </element>
                <element name="unknownNamespace">
                  <elementTypeSpecifier xsi:type="NamedTypeSpecifier" namespace="Nowhere" name="Thing"/>
                </element>
                <element name="unknownModel" elementType="Nowhere.Thing"/>
                <element name="unqualified" elementType="Thing"/>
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
        [DataRow("codes", "List<Code>")]
        [DataRow("range", "Interval<Integer>")]
        public void Navigating_To_An_Element_Gives_Its_Declared_Type(string element, string expectedType)
        {
            var library = Translate($"(null as Widget).{element}");

            library.GetErrors().Should().BeEmpty();
            library.statements.Single().expression.resultTypeSpecifier.ToString().Should().Be(expectedType);
        }

        [DataTestMethod]
        [DataRow("parts", "Element parts does not have any declared type.")]
        [DataRow("untyped", "Element untyped does not have any declared type.")]
        [DataRow("unknownModel", "The named type 'Nowhere.Thing' for element unknownModel could not be resolved to any model type.")]
        [DataRow("unqualified", "The type of element unqualified could not be resolved: *")]
        [DataRow("unknownList", "The type of element unknownList could not be resolved: *")]
        [DataRow("unknownNamespace", "The type of element unknownNamespace could not be resolved: *")]
        public void Navigating_To_An_Element_Whose_Type_Cannot_Be_Resolved_Is_An_Error(string element, string expectedError)
        {
            var library = Translate($"(null as Widget).{element}");

            library.GetErrors().Should().ContainSingle().Which.message.Should().Match(expectedError);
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
        [DataRow("unknownList: { 1 }", "The type of element unknownList could not be resolved: *")]
        [DataRow("unknownNamespace: 1", "The type of element unknownNamespace could not be resolved: *")]
        [DataRow("untyped: 1", "Element untyped does not have any declared type.")]
        public void An_Instance_Selector_Setting_An_Element_Whose_Type_Cannot_Be_Resolved_Is_An_Error(string element, string expectedError)
        {
            var library = Translate($"Widget {{ {element} }}");

            library.GetErrors().Should().ContainSingle().Which.message.Should().Match(expectedError);
            library.statements.Single().expression.Should().BeOfType<Instance>();
        }
    }
}
