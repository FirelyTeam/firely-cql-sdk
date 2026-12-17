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
        // Two overloads of F, told apart by the result, whose operands differ only in the element or point type.
        private static Library Translate(string operandShape, string call, CqlToolkit? toolkit = null)
        {
            var library = (toolkit ?? CreateCqlToolkit()).MakeLibrary($"""
                library PromotionRanking version '1.0.0'

                define function F(x {string.Format(operandShape, "Integer")}): 'Integer'
                define function F(x {string.Format(operandShape, "Decimal")}): 'Decimal'

                define Result: {call}
                """);
            library.GetErrors().Should().BeEmpty();
            return library;
        }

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
        public void List_Promotion_Prefers_The_Element_Type_That_Needs_No_Conversion()
        {
            var library = Translate("List<{0}>", "F(5)");

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<ToList>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType.ToListType());
            Run<string>(library, "Result").Should().Be("Integer");
        }

        [TestMethod]
        public void List_Demotion_Prefers_The_Type_That_Needs_No_Conversion()
        {
            var library = Translate("{0}", "F({ 5 })");

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<SingletonFrom>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            Run<string>(library, "Result").Should().Be("Integer");
        }

        [TestMethod]
        public void Interval_Promotion_Prefers_The_Point_Type_That_Needs_No_Conversion()
        {
            var library = Translate("Interval<{0}>", "F(5)", CreateCqlToolkit(EnableIntervalPromotion: true));

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<Interval>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType.ToIntervalType());
            Run<string>(library, "Result").Should().Be("Integer");
        }

        [TestMethod]
        public void Interval_Demotion_Prefers_The_Type_That_Needs_No_Conversion()
        {
            var library = Translate("{0}", "F(Interval[5, 5])", CreateCqlToolkit(EnableIntervalDemotion: true));

            Statement(library).Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<Start>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            Run<string>(library, "Result").Should().Be("Integer");
        }

        // A single function F, whose operand needs a promotion or demotion and then ToDecimal on the element or point.
        private static (Library Library, Expression Argument) TranslateConverting(string operandType, string call, CqlToolkit? toolkit = null)
        {
            var library = (toolkit ?? CreateCqlToolkit()).MakeLibrary($"""
                library ElementConversion version '1.0.0'

                define function F(x {operandType}): x

                define Result: {call}
                """);
            library.GetErrors().Should().BeEmpty();
            var argument = Statement(library).Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle().Subject;
            return (library, argument);
        }

        private static void ShouldBeToDecimalOf<T>(Expression expression) where T : Expression =>
            expression.Should().BeOfType<ToDecimal>()
                .Which.operand.Should().BeOfType<T>();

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

            ShouldBeToDecimalOf<SingletonFrom>(argument);
            ((SingletonFrom)((ToDecimal)argument).operand).resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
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
        public void A_Promoted_Subtype_Element_Is_Not_Converted()
        {
            var (_, argument) = TranslateConverting("List<Any>", "F(5)");

            argument.Should().BeOfType<ToList>().Which.operand.Should().BeOfType<As>();
        }
    }
}
