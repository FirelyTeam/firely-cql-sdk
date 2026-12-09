/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;

namespace Hl7.Cql.CqlToElm.Test
{
    using Tuple = Hl7.Cql.Elm.Tuple;

    [TestClass]
    public class IsTest : Base
    {
        [TestMethod]
        public void Integer_Is_Decimal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Integer_Is_Decimal: 1 is System.Decimal
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Literal));
                var operand = (Literal)@is.operand;
                Assert.AreEqual("1", operand.value);
                Assert.AreEqual($"{{{SystemUri}}}Integer", operand.resultTypeName?.Name);

                Assert.IsInstanceOfType(@is.isTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)@is.isTypeSpecifier;
                Assert.AreEqual($"{{{SystemUri}}}Decimal", nts.name?.Name);

                AssertIs(@is, false);
            }
        }

        [TestMethod]
        public void True_Is_Qualified_Boolean()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private True_Is_Qualified_Boolean: true is System.Boolean
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Literal));
                var operand = (Literal)@is.operand;
                Assert.AreEqual("true", operand.value);
                Assert.AreEqual($"{{{SystemUri}}}Boolean", operand.resultTypeName?.Name);

                Assert.IsInstanceOfType(@is.isTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)@is.isTypeSpecifier;
                Assert.AreEqual($"{{{SystemUri}}}Boolean", nts.name?.Name);

                AssertIs(@is, true);
            }
        }

        [TestMethod]
        public void True_Is_Unqualified_Boolean()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private True_Is_Unqualified_Boolean: true is Boolean
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Literal));
                var operand = (Literal)@is.operand;
                Assert.AreEqual("true", operand.value);
                Assert.AreEqual($"{{{SystemUri}}}Boolean", operand.resultTypeName?.Name);

                Assert.IsInstanceOfType(@is.isTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)@is.isTypeSpecifier;
                Assert.AreEqual($"{{{SystemUri}}}Boolean", nts.name?.Name);

                AssertIs(@is, true);
            }
        }

        [TestMethod]
        public void Null_Is_Boolean()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Null_Is_Boolean: null is Boolean
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Null));
                Assert.IsInstanceOfType(@is.isTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)@is.isTypeSpecifier;
                Assert.AreEqual($"{{{SystemUri}}}Boolean", nts.name?.Name);

                AssertIs(@is, false);
            }
        }

        [TestMethod]
        public void Null_Is_Any()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Null_Is_Any: null is Any
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Null));
                Assert.IsInstanceOfType(@is.isTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)@is.isTypeSpecifier;
                Assert.AreEqual($"{{{SystemUri}}}Any", nts.name?.Name);
                AssertIs(@is, false);
            }
        }

        [TestMethod]
        public void List_Is_List_of_Qualified_Integer()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private List_Is_List_of_Qualified_Integer: { 1,2,3 } is List<System.Integer>
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(List));
                var operand = (List)@is.operand;
                Assert.IsNotNull(operand.resultTypeSpecifier);
                AssertListType(operand.resultTypeSpecifier, $"{{{SystemUri}}}Integer");
                AssertListType(@is.isTypeSpecifier, $"{{{SystemUri}}}Integer");

                AssertIs(@is, true);
            }
        }


        [TestMethod]
        public void Interval_Is_Unqualified_Integer_Interval()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Interval_Is_Unqualified_Integer_Interval: Interval[1, 10] is Interval<Integer>
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Interval));
                var operand = (Interval)@is.operand;
                Assert.IsNotNull(operand.resultTypeSpecifier);
                AssertIntervalType(operand.resultTypeSpecifier, $"{{{SystemUri}}}Integer");
                AssertIntervalType(@is.isTypeSpecifier, $"{{{SystemUri}}}Integer");

                AssertIs(@is, true);
            }
        }

        [TestMethod]
        public void Integer_Interval_Is_Decimal_Interval_False()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Integer_Interval_Is_Decimal_Interval_False: Interval[1, 10] is Interval<Decimal>
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Interval));
                var operand = (Interval)@is.operand;
                Assert.IsNotNull(operand.resultTypeSpecifier);
                AssertIntervalType(operand.resultTypeSpecifier, $"{{{SystemUri}}}Integer");
                AssertIntervalType(@is.isTypeSpecifier, $"{{{SystemUri}}}Decimal");

                AssertIs(@is, false);
            }
        }

        [TestMethod]
        public void Integer_Is_Choice()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Integer_Is_Choice: 1 is Choice<Integer,Decimal>
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Literal));
                var operand = (Literal)@is.operand;
                Assert.IsNotNull(operand.resultTypeSpecifier);
                Assert.AreEqual("1", operand.value);
                Assert.AreEqual($"{{{SystemUri}}}Integer", operand.resultTypeName?.Name);

                AssertChoiceType(@is.isTypeSpecifier, $"{{{SystemUri}}}Integer", $"{{{SystemUri}}}Decimal");

                AssertIs(@is, true);
            }
        }
        [TestMethod]
        public void String_Is_Choice_False()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private String_Is_Choice_False: 'hello' is Choice<Integer,Decimal>
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Literal));
                var operand = (Literal)@is.operand;
                Assert.IsNotNull(operand.resultTypeSpecifier);
                Assert.AreEqual("hello", operand.value);
                Assert.AreEqual($"{{{SystemUri}}}String", operand.resultTypeName?.Name);

                AssertChoiceType(@is.isTypeSpecifier, $"{{{SystemUri}}}Integer", $"{{{SystemUri}}}Decimal");

                AssertIs(@is, false);
            }
        }

        [TestMethod]
        public void Tuple_Is_Tuple()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Tuple_Is_Tuple: { x: 1, y: 2 } is Tuple { x Integer, y Integer }
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Tuple));
                var operand = (Tuple)@is.operand;
                
                AssertTupleType(@is.isTypeSpecifier, ("x", $"{{{SystemUri}}}Integer"), ("y", $"{{{SystemUri}}}Integer"));

                AssertIs(@is, true);
            }
        }

        [TestMethod]
        public void Tuple_Is_Tuple_False()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IsTest version '1.0.0'

                define private Tuple_Is_Tuple: Tuple { x: 1, y: 2 } is Tuple { x Decimal, y Integer }
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Is));
            {
                var @is = (Is)library.statements[0].expression;
                Assert.IsNotNull(@is.operand);
                Assert.IsInstanceOfType(@is.operand, typeof(Tuple));
                var operand = (Tuple)@is.operand;

                AssertTupleType(@is.isTypeSpecifier, ("x", $"{{{SystemUri}}}Decimal"), ("y", $"{{{SystemUri}}}Integer"));

                AssertIs(@is, false);
            }
        }


        [TestMethod]
        [DataRow("Interval[1, 2] is Interval<Any>", true)]
        [DataRow("Interval[@2014-01-01, @2015-01-01] is Interval<Any>", true)]
        [DataRow("{ 1, 2 } is List<Any>", true)]
        [DataRow("{ Interval[1, 2] } is List<Interval<Any>>", true)]
        [DataRow("Tuple { a: 1 } is Tuple { a Any }", true)]
        [DataRow("5 is Any", true)]
        [DataRow("(null as Interval<Integer>) is Interval<Any>", false)]
        public void Operand_Of_Proper_Subtype_Folds_To_Not_IsNull(string cql, bool expected)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library IsTest version '1.0.0'

                define private Subtype: {cql}
                """);
            var expression = library.statements[0].expression;
            Assert.IsInstanceOfType(expression, typeof(Not));
            Assert.IsInstanceOfType(((Not)expression).operand, typeof(IsNull));
            Assert.AreEqual($"{{{SystemUri}}}Boolean", expression.resultTypeName?.Name);
            AssertResult(expression, expected);
        }

        [TestMethod]
        [DataRow("5 is Decimal", false)]
        [DataRow("(null as Integer) is Integer", false)]
        [DataRow("'abc' is List<Any>", false)]
        [DataRow("(Interval[1, 2] as Any) is Interval<Integer>", true)]
        [DataRow("(Interval[1, 2] as Any) is Interval<Any>", true)]
        [DataRow("(Interval[@2014-01-01, @2015-01-01] as Any) is Interval<Any>", true)]
        [DataRow("(Interval[1, 2] as Any) is Interval<Decimal>", false)]
        [DataRow("({ 1, 2 } as Any) is List<Any>", true)]
        [DataRow("({ 1, 2 } as Any) is List<Integer>", true)]
        [DataRow("({ 1, 2 } as Any) is List<String>", false)]
        [DataRow("({ Interval[1, 2] } as Any) is List<Interval<Any>>", true)]
        [DataRow("('abc' as Any) is List<Any>", false)]
        [DataRow("(5 as Any) is Interval<Any>", false)]
        [DataRow("(null as Any) is List<Any>", false)]
        [DataRow("(Interval[1, 2] as Any) is Choice<String, Interval<Any>>", true)]
        [DataRow("({ 'a' } as Any) is Choice<Integer, List<Integer>>", false)]
        public void Operand_Not_Of_Proper_Subtype_Stays_Is(string cql, bool expected)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library IsTest version '1.0.0'

                define private NotSubtype: {cql}
                """);
            var expression = library.statements[0].expression;
            Assert.IsInstanceOfType(expression, typeof(Is));
            AssertResult(expression, expected);
        }

        private void AssertResult(Expression expression, bool? expected)
        {
            var result = Run(expression, CreateTempLibrary(), FhirCqlContext.ForBundle());
            Assert.AreEqual(expected, result);
        }

        private void AssertIs(Is @is, bool? expected)
        {
            var ctx = FhirCqlContext.ForBundle();
            var result = Run(@is, CreateTempLibrary(), ctx);
            Assert.IsNotNull(result);
            Assert.IsInstanceOfType(result, typeof(bool?));
            Assert.AreEqual(expected, result);
        }
    }
}
