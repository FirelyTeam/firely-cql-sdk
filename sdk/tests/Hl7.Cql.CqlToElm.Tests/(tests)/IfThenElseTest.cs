/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{

    [TestClass]
    public class IfThenElseTest : Base
    {
        [TestMethod]
        public void True_Integer_Integer()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("if true then 4 else 5");
            var ifThenElse = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<If>();

            ifThenElse.condition.Should().BeLiteralBool(true);
            ifThenElse.then.Should().BeLiteralInteger(4);
            ifThenElse.@else.Should().BeLiteralInteger(5);

            AssertResult(ifThenElse, 4);
        }

        [TestMethod]
        public void True_Integer_Decimal()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("if true then 4 else 5.0");
            var ifThenElse = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<If>();

            ifThenElse.condition.Should().BeLiteralBool(true);
            var castLeft = ifThenElse.then.Should().BeOfType<ToDecimal>().Subject;
            castLeft.operand.Should().BeLiteralInteger(4);
            ifThenElse.@else.Should().BeLiteralDecimal(5.0m);
            ifThenElse.resultTypeSpecifier.Should().Be(SystemTypes.DecimalType);

            AssertResult(ifThenElse, 4.0m);
        }

        [TestMethod]
        public void True_Decimal_Integer()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("if false then 4.0 else 5");
            var ifThenElse = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<If>();

            ifThenElse.condition.Should().BeLiteralBool(false);
            var castRight = ifThenElse.@else.Should().BeOfType<ToDecimal>().Subject;
            castRight.operand.Should().BeLiteralInteger(5);
            ifThenElse.then.Should().BeLiteralDecimal(4.0m);
            ifThenElse.resultTypeSpecifier.Should().Be(SystemTypes.DecimalType);

            AssertResult(ifThenElse, 5.0m);
        }

        [TestMethod]
        public void True_Decimal_String()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("if false then 4.0 else 'hello'");
            var ifThenElse = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<If>();
            var expectedType = new ChoiceTypeSpecifier(SystemTypes.DecimalType, SystemTypes.StringType);

            ifThenElse.condition.Should().BeLiteralBool(false);

            var castLeft = ifThenElse.then.Should().BeOfType<As>().Subject;
            castLeft.operand.Should().BeLiteralDecimal(4.0m);
            castLeft.resultTypeSpecifier.Should().Be(expectedType);

            var castRight = ifThenElse.@else.Should().BeOfType<As>().Subject;
            castRight.operand.Should().BeLiteralString("hello");
            castRight.resultTypeSpecifier.Should().Be(expectedType);

            ifThenElse.resultTypeSpecifier.Should().Be(expectedType);

            AssertResult(ifThenElse, "hello");
        }

        [TestMethod]
        public void String_Integer_Integer()
        {
            var fluentCqlToolkit = CreateCqlToolkit();
            string[] expectedErrors = ["Expected an expression of type 'Boolean', but found an expression of type 'String'."];
            var library = fluentCqlToolkit.MakeLibraryFromExpression("if 'hello' then 4 else 5", expectedErrors);

            var @if = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<If>();
            @if.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
        }

        /// <summary>
        /// The null of <c>if c then 43 else null</c> as the reference translator writes it: an <c>As</c> that names
        /// its type, over a <c>Null</c> typed Any. This SDK's translator writes the <c>As</c> with a type specifier.
        /// </summary>
        private static As NullAsNamedInteger() =>
            new()
            {
                operand = new Null().WithResultType(SystemTypes.AnyType),
                asType = SystemTypes.IntegerType.name,
            };

        private static If IfThenIntegerElseNull(string condition) =>
            new If
            {
                condition = CreateCqlToolkit().Expression(condition),
                then = CreateCqlToolkit().Expression("43"),
                @else = NullAsNamedInteger(),
            }.WithResultType(SystemTypes.IntegerType);

        [TestMethod]
        public void Integer_NullAsNamedType_IsTheIntegerWhenTheConditionHolds() =>
            AssertResult(IfThenIntegerElseNull("Length('a') = 1"), 43);

        [TestMethod]
        public void Integer_NullAsNamedType_IsNullWhenTheConditionDoesNotHold() =>
            AssertNullResult(IfThenIntegerElseNull("Length('a') = 2"));

        [TestMethod]
        public void Integer_NullAsNamedType_IsNullWhenTheConditionIsNull() =>
            AssertNullResult(IfThenIntegerElseNull("Length(null as String) = 2"));

        [TestMethod]
        public void NullAsNamedType_Integer_IsNullWhenTheConditionHolds()
        {
            var ifThenElse = IfThenIntegerElseNull("Length('a') = 1");
            (ifThenElse.then, ifThenElse.@else) = (ifThenElse.@else, ifThenElse.then);

            AssertNullResult(ifThenElse);
        }

        /// <summary>
        /// As an argument of <c>Coalesce</c> the conditional is an operand in the generated C#, so no type the
        /// context expects reaches its branches.
        /// </summary>
        [TestMethod]
        public void Integer_NullAsNamedType_InACoalesce_IsNullWhenTheConditionDoesNotHold()
        {
            var coalesce = (Coalesce)CreateCqlToolkit().Expression("Coalesce(First(List<Integer>{}), 1)");
            coalesce.operand[1] = IfThenIntegerElseNull("Length('a') = 2");

            AssertNullResult(coalesce);
        }

        /// <summary>The null branch as a <c>Null</c> that carries the Integer type itself.</summary>
        [TestMethod]
        public void Integer_NullOfTypeInteger_IsNullWhenTheConditionDoesNotHold()
        {
            var ifThenElse = IfThenIntegerElseNull("Length('a') = 2");
            ifThenElse.@else = new Null().WithResultType(SystemTypes.IntegerType);

            AssertNullResult(ifThenElse);
        }

        /// <summary>The null branch as an operator that is null for its null argument.</summary>
        [TestMethod]
        public void Integer_OperatorOverNull_IsNullWhenTheConditionDoesNotHold()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(
                "if Length('a') = 2 then 43 else Width(null as Interval<Any>)");
            var ifThenElse = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<If>();

            AssertNullResult(ifThenElse);
        }
    }
}
