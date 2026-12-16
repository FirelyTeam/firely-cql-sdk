/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The implicit conversion of a model type, such as <c>FHIR.id</c> to <c>String</c>, calls a function of the included
    /// helper library. The call names the overload it resolves to in that library.
    /// </summary>
    [TestClass]
    public class ModelConversionSignatureTest : Base
    {
        private const string FhirNamespace = "http://hl7.org/fhir";

        private static FunctionRef ConvertedOperand(string helperFunctions)
        {
            var helpers = $"""
                library FHIRHelpers version '4.0.1'

                using FHIR version '4.0.1'

                {helperFunctions}
                """;
            var library = CreateCqlToolkit()
                .AddCqlLibraries([CqlLibraryString.Parse(helpers)])
                .MakeLibrary("""
                    library ConversionTest version '1.0.0'

                    using FHIR version '4.0.1'

                    include FHIRHelpers version '4.0.1'

                    define function "Is A"(value FHIR.id): value = 'a'
                    """);
            var function = library.statements.OfType<FunctionDef>().Single(f => f.name == "Is A");
            var equal = function.expression.Should().BeOfType<Equal>().Subject;
            return equal.operand[0].Should().BeOfType<FunctionRef>().Subject;
        }

        [TestMethod]
        public void Conversion_WithOverloadForTheArgumentType_NamesThatType()
        {
            var call = ConvertedOperand("""
                define function ToString(value FHIR.string): value.value
                define function ToString(value FHIR.id): value.value
                """);

            call.name.Should().Be("ToString");
            call.libraryName.Should().Be("FHIRHelpers");
            call.signature.Should().ContainSingle()
                .Which.Should().BeOfType<NamedTypeSpecifier>()
                .Which.name.ToString().Should().Be($"{{{FhirNamespace}}}id");
        }

        [TestMethod]
        public void Conversion_WithOverloadForABaseType_NamesTheBaseType()
        {
            var call = ConvertedOperand("""
                define function ToString(value FHIR.string): value.value
                define function ToString(value FHIR.uri): value.value
                """);

            call.signature.Should().ContainSingle()
                .Which.Should().BeOfType<NamedTypeSpecifier>()
                .Which.name.ToString().Should().Be($"{{{FhirNamespace}}}string");
            // The argument is passed as it is: it is not cast to the type the overload declares.
            call.operand.Should().ContainSingle().Which.Should().BeOfType<OperandRef>();
        }

        [TestMethod]
        public void Conversion_WithoutApplicableOverload_HasNoSignature()
        {
            var call = ConvertedOperand("""
                define function ToString(value FHIR.uri): value.value
                """);

            call.signature.Should().BeNull();
        }
    }
}
