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
    /// Overloads that differ only in the element or point type a promotion or demotion converts to rank by the
    /// conversion that element or point needs, as the reference translator scores them: the overload whose element
    /// needs no conversion wins, and one that needs an implicit conversion ranks after it.
    /// </summary>
    /// <seealso href="https://cql.hl7.org/03-developersguide.html#conversion-precedence"/>
    [TestClass]
    public class PromotionRankingTest : Base
    {
        private static Library Translate(string functions, string call, CqlToolkit? toolkit = null)
        {
            var library = (toolkit ?? CreateCqlToolkit()).MakeLibrary($"""
                library PromotionRanking version '1.0.0'

                {functions}

                define Result: {call}
                """);
            library.GetErrors().Should().BeEmpty();
            return library;
        }

        // Two overloads of F, told apart by the result, whose operands differ only in the element or point type.
        private static Library TranslateOverloads(string operandShape, string call, CqlToolkit? toolkit = null) =>
            Translate($"""
                define function F(x {string.Format(operandShape, "Integer")}): 'Integer'
                define function F(x {string.Format(operandShape, "Decimal")}): 'Decimal'
                """, call, toolkit);

        private static Expression Statement(Library library, string name = "Result") =>
            library.statements.Single(s => s.name == name).expression;

        private static T? Run<T>(Library library, string member)
        {
            T? result = default;
            CreateElmToolkit()
                .AddElmLibraries(library)
                .UseLibrarySetInvoker(librarySetInvoker =>
                    result = (T?)librarySetInvoker.InvokeLibraryDefinition(
                        FhirCqlContext.ForBundle(),
                        library.VersionedLibraryIdentifier!,
                        member));
            return result;
        }

        [TestMethod]
        public void Sum_Of_A_Single_Integer_Promotes_To_A_List_Of_Integer()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library ListPromotionRanking version '1.0.0'

                define Total: Sum(5)
                """);
            library.GetErrors().Should().BeEmpty();

            var sum = Statement(library, "Total").Should().BeOfType<Sum>().Subject;
            sum.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            // The translator writes no signature on a System operator, so the overload shows in the operand type.
            var toList = sum.source.Should().BeOfType<ToList>().Subject;
            toList.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType.ToListType());
            toList.operand.Should().BeOfType<Literal>();
            Run<int?>(library, "Total").Should().Be(5);
        }

        [TestMethod]
        [DataRow("Max(5)", "Integer", "5")]
        [DataRow("Product(5)", "Integer", "5")]
        [DataRow("Abs({ 1 })", "Integer", "1")]
        [DataRow("Avg(5)", "Decimal", "5")]
        [DataRow("Coalesce(5, { 1.0 })", "Decimal", "5")]
        public void A_System_Operator_Ranks_Its_Overloads_By_The_Element_Conversion(string call, string resultType, string expected)
        {
            var library = Translate("", call);

            Statement(library).resultTypeSpecifier.Should().Be(new System.Xml.XmlQualifiedName($"{{{SystemUri}}}{resultType}").ToNamedType());
            System.Convert.ToDecimal(Run<object>(library, "Result"), System.Globalization.CultureInfo.InvariantCulture)
                .Should().Be(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
        }

        [TestMethod]
        public void List_Promotion_Prefers_The_Element_Type_That_Needs_No_Conversion()
        {
            var library = TranslateOverloads("List<{0}>", "F(5)");

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<ToList>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType.ToListType());
            Run<string>(library, "Result").Should().Be("Integer");
        }

        [TestMethod]
        public void List_Demotion_Prefers_The_Type_That_Needs_No_Conversion()
        {
            var library = TranslateOverloads("{0}", "F({ 5 })");

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<SingletonFrom>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            Run<string>(library, "Result").Should().Be("Integer");
        }

        [TestMethod]
        public void Interval_Promotion_Prefers_The_Point_Type_That_Needs_No_Conversion()
        {
            var library = TranslateOverloads("Interval<{0}>", "F(5)", CreateCqlToolkit(EnableIntervalPromotion: true));

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<Interval>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType.ToIntervalType());
            Run<string>(library, "Result").Should().Be("Integer");
        }

        [TestMethod]
        public void Interval_Demotion_Prefers_The_Type_That_Needs_No_Conversion()
        {
            var library = TranslateOverloads("{0}", "F(Interval[5, 5])", CreateCqlToolkit(EnableIntervalDemotion: true));

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<Start>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            Run<string>(library, "Result").Should().Be("Integer");
        }

        // A single function F, whose operand needs a promotion or demotion and then ToDecimal on the element or point.
        private static (Library Library, Expression Argument) TranslateConverting(string operandType, string call, CqlToolkit? toolkit = null)
        {
            var library = Translate($"define function F(x {operandType}): x", call, toolkit);
            var argument = Statement(library).Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle().Subject;
            return (library, argument);
        }

        private static T ShouldBeToDecimalOf<T>(Expression expression) where T : Expression =>
            expression.Should().BeOfType<ToDecimal>()
                .Which.operand.Should().BeOfType<T>().Subject;

        [TestMethod]
        public void List_Promotion_Converts_The_Element()
        {
            var (library, argument) = TranslateConverting("List<Decimal>", "F(5)");

            ShouldBeToDecimalOf<Literal>(argument.Should().BeOfType<ToList>().Subject.operand);
            Run<IEnumerable<decimal?>>(library, "Result").Should().Equal(5m);
        }

        [TestMethod]
        public void List_Demotion_Converts_The_Element()
        {
            var (library, argument) = TranslateConverting("Decimal", "F({ 5 })");

            ShouldBeToDecimalOf<SingletonFrom>(argument).resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            Run<decimal?>(library, "Result").Should().Be(5m);
        }

        [TestMethod]
        public void Interval_Promotion_Converts_The_Point()
        {
            var (library, argument) = TranslateConverting("Interval<Decimal>", "F(5)", CreateCqlToolkit(EnableIntervalPromotion: true));

            var interval = argument.Should().BeOfType<Interval>().Subject;
            ShouldBeToDecimalOf<Literal>(interval.low);
            ShouldBeToDecimalOf<Literal>(interval.high);
            Run<CqlInterval<decimal?>>(library, "Result")!.low.Should().Be(5m);
        }

        [TestMethod]
        public void Interval_Demotion_Converts_The_Point()
        {
            var (library, argument) = TranslateConverting("Decimal", "F(Interval[5, 5])", CreateCqlToolkit(EnableIntervalDemotion: true));

            ShouldBeToDecimalOf<Start>(argument);
            Run<decimal?>(library, "Result").Should().Be(5m);
        }

        [TestMethod]
        public void List_Promotion_Prefers_A_Cast_Element_To_An_Implicit_Conversion()
        {
            var library = TranslateOverloads("List<{0}>", "F(if true then 1 else 'a')");

            var toList = Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<ToList>().Subject;
            toList.operand.Should().BeOfType<As>().Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            Run<string>(library, "Result").Should().Be("Integer");
        }

        [TestMethod]
        public void List_Demotion_Converts_A_Model_Element_Through_Its_Model_Conversion()
        {
            var toolkit = CreateCqlToolkit().AddFHIRHelpers();
            var library = toolkit
                .MakeLibrary("""
                    library ModelElementConversion version '1.0.0'
                    using FHIR version '4.0.1'
                    include FHIRHelpers version '4.0.1'
                    context Patient

                    define function F(x String): x

                    define Result: F(Patient.name[0].given)
                    """);
            library.GetErrors().Should().BeEmpty();

            var conversion = Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<FunctionRef>().Subject;
            conversion.libraryName.Should().Be("FHIRHelpers");
            conversion.name.Should().Be("ToString");
            conversion.operand.Should().ContainSingle().Which.Should().BeOfType<SingletonFrom>()
                .Which.resultTypeSpecifier.Should().Be(new System.Xml.XmlQualifiedName("{http://hl7.org/fhir}string").ToNamedType());

            var patient = new Hl7.Fhir.Model.Patient { Id = "p", Name = [new() { Given = ["Ann"] }] };
            var bundle = new Hl7.Fhir.Model.Bundle { Entry = [new() { Resource = patient }] };
            object? result = null;
            toolkit.CompileToAssemblies().UseLibrarySetInvoker(invoker =>
                result = invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(bundle), library.VersionedLibraryIdentifier!, "Result"));
            result.Should().Be("Ann");
        }

        [TestMethod]
        public void A_Cast_Element_Ranks_After_A_Subtype_Element()
        {
            var library = Translate("""
                define function F(x List<Integer>): 'Integer'
                define function F(x List<Any>): 'Any'
                """, "F(if true then 1 else 'a')");

            Run<string>(library, "Result").Should().Be("Any");
        }

        [TestMethod]
        public void Collapse_Without_A_Per_Quantity_Is_Written_As_Collapse_Without_Per()
        {
            var function = Statement(Translate("", "Collapse({ Interval[1, 2], Interval[2, 3] })")).Should().BeOfType<Collapse>().Subject;
            var keyword = Statement(Translate("", "collapse { Interval[1, 2], Interval[2, 3] }")).Should().BeOfType<Collapse>().Subject;

            function.operand.Select(operand => operand.GetType()).Should().Equal(keyword.operand.Select(operand => operand.GetType()));
            function.operand[1].resultTypeSpecifier.Should().Be(keyword.operand[1].resultTypeSpecifier);
        }

        [TestMethod]
        public void Collapse_Of_A_Single_Interval_Promotes_It_To_A_List()
        {
            var library = Translate("", "Collapse(Interval[1, 2])");

            var collapse = Statement(library).Should().BeOfType<Collapse>().Subject;
            collapse.operand.Should().HaveCount(2);
            collapse.operand[0].Should().BeOfType<ToList>();
            collapse.operand[1].Should().BeOfType<Null>().Which.resultTypeSpecifier.Should().Be(SystemTypes.QuantityType);
            var interval = Run<IEnumerable<CqlInterval<int?>>>(library, "Result").Should().ContainSingle().Subject;
            (interval.low, interval.high).Should().Be((1, 2));
        }

        [TestMethod]
        public void A_Promoted_Subtype_Element_Is_Not_Converted()
        {
            var (_, argument) = TranslateConverting("List<Any>", "F(5)");

            argument.Should().BeOfType<ToList>().Which.operand.Should().BeOfType<As>();
        }
    }
}
