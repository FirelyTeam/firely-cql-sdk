/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The function form of ConvertQuantity, CQL 1.5.3, Appendix B - CQL Reference, Type Operators, translated and
    /// evaluated end to end.
    /// </summary>
    [TestClass]
    public class ConvertQuantityTest : Base
    {
        [TestMethod]
        [DataRow("ConvertQuantity(5 'mg', 'g')", "0.005", "g")]
        [DataRow("ConvertQuantity(1.5 'm', 'cm')", "150", "cm")]
        [DataRow("ConvertQuantity(5 'mg', 'mg')", "5", "mg")]
        [DataRow("convert 0.5 '1' to '%'", "50", "%")]
        [DataRow("convert 50 '%' to '1'", "0.5", "1")]
        public void ConvertQuantity_converts_to_the_unit(string expression, string value, string unit)
        {
            var result = Evaluate(expression);
            result.Should().NotBeNull();
            result!.value.Should().Be(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture));
            result.unit.Should().Be(unit);
        }

        [TestMethod]
        [DataRow("ConvertQuantity(5 'mg', 's')")]
        [DataRow("convert 128 '1' to 'mm[Hg]'")]
        [DataRow("convert 128 'mm[Hg]' to '1'")]
        [DataRow("ConvertQuantity(null, 'g')")]
        [DataRow("ConvertQuantity(5 'mg', null)")]
        public void ConvertQuantity_is_null_for_null_or_an_incompatible_unit(string expression) =>
            Evaluate(expression).Should().BeNull();

        [TestMethod]
        public void ConvertQuantity_translates_like_the_convert_syntax()
        {
            var function = CreateCqlToolkit().MakeLibraryFromExpression("ConvertQuantity(5 'mg', 'g')").statements[0].expression;
            var syntax = CreateCqlToolkit().MakeLibraryFromExpression("convert 5 'mg' to 'g'").statements[0].expression;

            function.Should().BeOfType<ConvertQuantity>();
            syntax.Should().BeOfType<ConvertQuantity>();
            function.resultTypeSpecifier.Should().Be(syntax.resultTypeSpecifier);
        }

        [TestMethod]
        public void ConvertQuantity_converts_a_FHIR_Quantity_argument()
        {
            var cql = CqlLibraryString.Parse("""
                library ConvertQuantityFhir version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                define "Result": ConvertQuantity(FHIR.Quantity { value: FHIR.decimal { value: 5.0 }, system: FHIR.uri { value: 'http://unitsofmeasure.org' }, code: FHIR.code { value: 'mg' } }, 'g')
                """);
            var toolkit = CreateCqlToolkit().AddFHIRHelpers().AddCqlLibraries([cql]);
            var lib = toolkit.TranslateToElm().ArtifactsById[cql].ResultElmLibrary!;
            lib.ShouldSucceed();
            using var invoker = toolkit.CreateLibrarySetInvoker();
            var result = (CqlQuantity?)invoker.InvokeLibraryDefinition(FhirCqlContext.CreateContext(), cql.LibraryIdentifier, "Result");

            result.Should().NotBeNull();
            result!.value.Should().Be(0.005m);
            result.unit.Should().Be("g");
        }

        /// <summary>
        /// Translates <paramref name="expression"/>, checks it becomes a ConvertQuantity node with a Quantity result,
        /// and evaluates it.
        /// </summary>
        private static CqlQuantity? Evaluate(string expression)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            lib.Should().NotBeNull();
            lib.statements.Should().ContainSingle();
            var node = lib.statements[0].expression;
            node.Should().BeOfType<ConvertQuantity>();
            node.Should().HaveType(SystemTypes.QuantityType);
            return Run<CqlQuantity?>(node, lib);
        }
    }
}
