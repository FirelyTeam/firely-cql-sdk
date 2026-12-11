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
    /// A null operand as the reference translator writes it: an <c>As</c> that names its type, over a <c>Null</c>
    /// typed Any. This SDK's translator writes the <c>As</c> with a type specifier, so each test translates the
    /// expression and then rewrites its null operands to the reference form.
    /// </summary>
    [TestClass]
    public class NullOfNamedTypeTest : Base
    {
        /// <summary>
        /// The reference form of <paramref name="nullOperand"/>, which is the null this SDK's translator wrote.
        /// </summary>
        private static As NullAsNamedType(Expression nullOperand)
        {
            var @as = nullOperand.Should().BeOfType<As>().Subject;
            @as.operand.Should().BeOfType<Null>();
            return NullAsNamedType(@as.asTypeSpecifier.Should().BeOfType<NamedTypeSpecifier>().Subject);
        }

        private static As NullAsNamedType(NamedTypeSpecifier type) =>
            new()
            {
                operand = new Null().WithResultType(SystemTypes.AnyType),
                asType = type.name,
            };

        private static T Binary<T>(string expression, params int[] nullOperands) where T : BinaryExpression
        {
            var binary = CreateCqlToolkit().Expression(expression).Should().BeOfType<T>().Subject;
            foreach (var index in nullOperands)
                binary.operand[index] = NullAsNamedType(binary.operand[index]);

            return binary;
        }

        /// <summary>
        /// <paramref name="expression"/> with its right operand replaced by the interval selector the reference
        /// translator writes for two null boundaries beside an interval of <paramref name="pointType"/>.
        /// </summary>
        private static T WithNullIntervalOnTheRight<T>(string expression, NamedTypeSpecifier pointType, bool closed)
            where T : BinaryExpression
        {
            var binary = CreateCqlToolkit().Expression(expression).Should().BeOfType<T>().Subject;
            binary.operand[1] = new Interval
            {
                low = NullAsNamedType(pointType),
                high = NullAsNamedType(pointType),
                lowClosed = closed,
                highClosed = closed,
            }.WithResultType(pointType.ToIntervalType());

            return binary;
        }

        [TestMethod]
        public void And_True_Null_IsNull() =>
            AssertNullResult(Binary<And>("true and null", 1));

        [TestMethod]
        public void And_Null_True_IsNull() =>
            AssertNullResult(Binary<And>("null and true", 0));

        [TestMethod]
        public void And_Null_False_IsFalse() =>
            AssertResult(Binary<And>("null and false", 0), false);

        [TestMethod]
        public void And_Null_Null_IsNull() =>
            AssertNullResult(Binary<And>("null and null", 0, 1));

        [TestMethod]
        public void And_NonLiteral_Null_IsNull() =>
            AssertNullResult(Binary<And>("(Length('a') = 1) and null", 1));

        [TestMethod]
        public void Or_Null_Null_IsNull() =>
            AssertNullResult(Binary<Or>("null or null", 0, 1));

        [TestMethod]
        public void Or_Null_True_IsTrue() =>
            AssertResult(Binary<Or>("null or true", 0), true);

        [TestMethod]
        public void Xor_Null_Null_IsNull() =>
            AssertNullResult(Binary<Xor>("null xor null", 0, 1));

        [TestMethod]
        public void Implies_Null_Null_IsNull() =>
            AssertNullResult(Binary<Implies>("null implies null", 0, 1));

        [TestMethod]
        public void Implies_Null_True_IsTrue() =>
            AssertResult(Binary<Implies>("null implies true", 0), true);

        [TestMethod]
        public void Equal_Interval_OpenIntervalOfNulls_IsNull() =>
            AssertNullResult(WithNullIntervalOnTheRight<Equal>("Interval[1, 10] = Interval(null, null)", SystemTypes.IntegerType, closed: false));

        [TestMethod]
        public void In_Integer_ClosedIntervalOfNulls_IsTrue() =>
            AssertResult(WithNullIntervalOnTheRight<In>("5 in Interval[null, null]", SystemTypes.IntegerType, closed: true), true);

        [TestMethod]
        public void ProperIncludedIn_Interval_ClosedIntervalOfNulls_IsTrue() =>
            AssertResult(
                WithNullIntervalOnTheRight<ProperIncludedIn>(
                    "Interval[1, 10] properly included in Interval[null, null]", SystemTypes.IntegerType, closed: true),
                true);

        [TestMethod]
        public void Ends_Interval_ClosedIntervalOfNulls_IsFalse() =>
            AssertResult(WithNullIntervalOnTheRight<Ends>("Interval[1, 10] ends Interval[null, null]", SystemTypes.IntegerType, closed: true), false);

        [TestMethod]
        public void Equal_DateInterval_ClosedIntervalOfNulls_IsFalse() =>
            AssertResult(
                WithNullIntervalOnTheRight<Equal>(
                    "Interval[@2020-01-01, @2020-12-31] = Interval[null, null]", SystemTypes.DateType, closed: true),
                false);

        /// <summary>
        /// <c>before</c> binds to an overload that takes its operands as objects, so each null reaches the call
        /// through an upcast.
        /// </summary>
        [TestMethod]
        public void Before_NullDate_NullDate_IsNull() =>
            AssertNullResult(Binary<Before>("(null as Date) before (null as Date)", 0, 1));

        [TestMethod]
        public void And_CoalesceOfNulls_True_IsNull()
        {
            var and = CreateCqlToolkit().Expression("Coalesce(null as Boolean, null as Boolean) and true").Should().BeOfType<And>().Subject;
            var coalesce = and.operand[0].Should().BeOfType<Coalesce>().Subject;
            coalesce.operand[0] = NullAsNamedType(coalesce.operand[0]);
            coalesce.operand[1] = NullAsNamedType(coalesce.operand[1]);

            AssertNullResult(and);
        }

        [TestMethod]
        public void IsNull_NullInteger_IsTrue() =>
            AssertResult(
                new IsNull { operand = NullAsNamedType(SystemTypes.IntegerType) }.WithResultType(SystemTypes.BooleanType),
                true);

        [TestMethod]
        public void IsNull_CoalesceOfNulls_IsTrue()
        {
            var coalesce = CreateCqlToolkit().Expression("Coalesce(null as Integer, null as Integer)").Should().BeOfType<Coalesce>().Subject;
            coalesce.operand[0] = NullAsNamedType(coalesce.operand[0]);
            coalesce.operand[1] = NullAsNamedType(coalesce.operand[1]);

            AssertResult(new IsNull { operand = coalesce }.WithResultType(SystemTypes.BooleanType), true);
        }

        [TestMethod]
        public void Property_OfCoalesceOfNulls_IsNull()
        {
            var property = CreateCqlToolkit().Expression("Coalesce(null as Quantity, null as Quantity).value").Should().BeOfType<Property>().Subject;
            var coalesce = property.source.Should().BeOfType<Coalesce>().Subject;
            coalesce.operand[0] = NullAsNamedType(coalesce.operand[0]);
            coalesce.operand[1] = NullAsNamedType(coalesce.operand[1]);

            AssertNullResult(property);
        }

        [TestMethod]
        public void Property_OfNullQuantity_IsNull()
        {
            var property = CreateCqlToolkit().Expression("(null as Quantity).value").Should().BeOfType<Property>().Subject;
            property.source = NullAsNamedType(property.source);

            AssertNullResult(property);
        }

        [TestMethod]
        public void Coalesce_NullString_String_IsTheString()
        {
            var coalesce = CreateCqlToolkit().Expression("Coalesce(null as String, 'a')").Should().BeOfType<Coalesce>().Subject;
            coalesce.operand[0] = NullAsNamedType(coalesce.operand[0]);

            AssertResult(coalesce, "a");
        }

        [TestMethod]
        public void Coalesce_NullInteger_NonLiteral_IsTheValue()
        {
            var coalesce = CreateCqlToolkit().Expression("Coalesce(null as Integer, Length('ab'))").Should().BeOfType<Coalesce>().Subject;
            coalesce.operand[0] = NullAsNamedType(coalesce.operand[0]);

            AssertResult(coalesce, 2);
        }

        /// <summary>
        /// <c>&amp;</c> wraps each operand in a <c>Coalesce</c> with the empty string, so the null is the first
        /// argument of one.
        /// </summary>
        [TestMethod]
        public void Concatenate_String_Null_IsTheString()
        {
            var concatenate = CreateCqlToolkit().Expression("'a' & null").Should().BeOfType<Concatenate>().Subject;
            var coalesce = concatenate.operand[1].Should().BeOfType<Coalesce>().Subject;
            coalesce.operand[0] = NullAsNamedType(coalesce.operand[0]);

            AssertResult(concatenate, "a");
        }

        [TestMethod]
        public void If_NullCondition_IsTheElseBranch()
        {
            var @if = CreateCqlToolkit().Expression("if null then 1 else 2").Should().BeOfType<If>().Subject;
            @if.condition = NullAsNamedType(@if.condition);

            AssertResult(@if, 2);
        }

        [TestMethod]
        public void If_NullCondition_NonLiteralBranches_IsTheElseBranch()
        {
            var @if = CreateCqlToolkit().Expression("if null then Length('a') else Length('ab')").Should().BeOfType<If>().Subject;
            @if.condition = NullAsNamedType(@if.condition);

            AssertResult(@if, 2);
        }
    }
}
