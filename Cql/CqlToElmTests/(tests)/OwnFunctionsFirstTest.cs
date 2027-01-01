/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections;
using System.Text.RegularExpressions;
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Extensions;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// A library function that shares its name with a System function, operator or FHIRPath method. A name is resolved
    /// in the library's own functions first (local, or in the named library for a qualified call), and a System
    /// function or method comes into view only when no own function applies: the name matches case-sensitively, the
    /// arguments fit, through an implicit conversion if need be, and in method syntax the function is defined as
    /// fluent. A FHIRPath method that the specification defines as a System function with the target as its first
    /// argument, as <c>X.toString()</c> is <c>ToString(X)</c>, is resolved as that call in function syntax is, once no
    /// fluent function of the method's name applies. An infix operator always means the System operator. A function
    /// that hides a System operator or FHIRPath method of its name is reported with a warning. The probes are those of
    /// the spec expert's report on the fluent functions.
    /// </summary>
    [TestClass]
    public class OwnFunctionsFirstTest : Base
    {
        private const string LibraryName = "OwnFunctions";

        private static Library Translate(string body, params string[] expectedErrors) =>
            CreateCqlToolkit().MakeLibrary($"""
                library {LibraryName} version '1.0.0'
                {body}
                """, expectedErrors);

        // The library that the probes with an include include, and the library that includes it.
        private static (Library Included, Library Library) TranslateWithInclude(string included, string body)
        {
            var toolkit = CreateCqlToolkit();
            var includedLibrary = toolkit.MakeLibrary($"""
                library Included version '1.0.0'
                {included}
                """);
            var library = toolkit.MakeLibrary($"""
                library {LibraryName} version '1.0.0'
                include Included version '1.0.0'
                {body}
                """);
            return (includedLibrary, library);
        }

        private static Expression Statement(Library library, string name = "T") =>
            library.ShouldDefine<ExpressionDef>(name).expression;

        // A warning that a function hides the System operator or FHIRPath method of its name, as Warnings writes it.
        private static string Warning(string name, string hidden) => $"{name} hides {hidden}";

        // The same warning, as a pattern for the expected errors of a translation.
        private static string WarningPattern(string name, string hidden) => $"Function {name}(*) hides {hidden}*";

        // The warnings of a library, which every probe that defines a function of a hidden name carries: a warning that a
        // function hides something is written as Warning writes it, without the operand types.
        private static string[] Warnings(Library library) =>
            library.GetErrors().Where(e => e.errorSeverity == ErrorSeverity.warning)
                .Select(e => Regex.Match(e.message, @"^Function (\w+)\(.*?\) hides (the System operator|the FHIRPath method)") is { Success: true } match
                    ? Warning(match.Groups[1].Value, match.Groups[2].Value)
                    : e.message)
                .ToArray();

        private static object? Evaluate(string definition, params Library[] libraries)
        {
            object? result = null;
            CreateElmToolkit()
                .AddElmLibraries(libraries)
                .UseLibrarySetInvoker(invoker =>
                    result = invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(),
                        libraries[^1].VersionedLibraryIdentifier!, definition));
            return result;
        }

        private static IEnumerable<object?> EvaluateList(string definition, params Library[] libraries) =>
            ((IEnumerable)Evaluate(definition, libraries)!).Cast<object?>();

        private static FunctionRef ShouldCallOwnFunction(Expression expression, string name, string? libraryName, params string[] signature)
        {
            var call = expression.Should().BeOfType<FunctionRef>().Subject;
            call.GetErrors().Should().BeEmpty();
            call.name.Should().Be(name);
            call.libraryName.Should().Be(libraryName);
            call.signature.Select(type => type.ToString()).Should().Equal(signature);
            return call;
        }

        #region Class 1: an own fluent function in lower case, called in method syntax, is called

        [TestMethod]
        public void Q5D01_An_Own_Fluent_Union_Is_Called()
        {
            var library = Translate("""
                define fluent function union(a List<Integer>, b List<Integer>): a
                define T: {1}.union({2})
                """);

            ShouldCallOwnFunction(Statement(library), "union", null, "List<Integer>", "List<Integer>")
                .operand.Should().AllBeOfType<List>();
            Warnings(library).Should().Equal(Warning("union", "the FHIRPath method"));
            EvaluateList("T", library).Should().Equal(1);
        }

        [TestMethod]
        public void Q5D04_Q5D05_An_Included_Fluent_Function_Is_Called()
        {
            var (included, library) = TranslateWithInclude("""
                define fluent function union(a List<Integer>, b List<Integer>): a
                define fluent function count(L List<Integer>): 42
                """, """
                define T: {1}.union({2})
                define C: {1, 2}.count()
                """);

            ShouldCallOwnFunction(Statement(library), "union", "Included", "List<Integer>", "List<Integer>");
            ShouldCallOwnFunction(Statement(library, "C"), "count", "Included", "List<Integer>");
            Warnings(included).Should().Equal(Warning("union", "the FHIRPath method"), Warning("count", "the FHIRPath method"));
            Warnings(library).Should().BeEmpty();
            EvaluateList("T", included, library).Should().Equal(1);
            Evaluate("C", included, library).Should().Be(42);
        }

        [TestMethod]
        [DataRow("first(L List<Integer>): 42", "{1}.first()", "first", 42, new[] { "List<Integer>" })]
        [DataRow("intersect(a List<Integer>, b List<Integer>): 42", "{1}.intersect({2})", "intersect", 42, new[] { "List<Integer>", "List<Integer>" })]
        [DataRow("where(a List<Integer>, b Boolean): 42", "{1}.where(true)", "where", 42, new[] { "List<Integer>", "Boolean" })]
        public void Q5D06_Q5D16_Q5D19_An_Own_Fluent_Function_Named_Like_A_FHIRPath_Method_Is_Called(string function, string call, string name, int expected, string[] signature)
        {
            var library = Translate($"""
                define fluent function {function}
                define T: {call}
                """);

            ShouldCallOwnFunction(Statement(library), name, null, signature);
            Warnings(library).Should().Equal(Warning(name, "the FHIRPath method"));
            Evaluate("T", library).Should().Be(expected);
        }

        #endregion

        #region Class 2: an own function that is not fluent is not called in method syntax

        [TestMethod]
        [DataRow("define function Union(a List<Integer>, b List<Integer>): a", "{1}.union({2})", "{1} union {2}", "Union")]        // Q5D12
        [DataRow("define function Union(a List<Decimal>, b List<Decimal>): a", "{1}.union({2})", "{1} union {2}", "Union")]        // Q5D26
        [DataRow("define function Except(a List<Integer>, b List<Integer>): a", "{1}.exclude({2})", "{1} except {2}", "Except")]   // Q5D30
        // The same name in the same case, but not fluent: it hides neither the FHIRPath method nor a System function.
        [DataRow("define function union(a List<Integer>, b List<Integer>): a", "{1}.union({2})", "{1} union {2}", null)]
        public void Q5D12_Q5D26_Q5D30_An_Own_Function_That_Is_Not_Fluent_Leaves_The_FHIRPath_Method(string function, string method, string infix, string? hides)
        {
            var library = Translate($"""
                {function}
                define T: {method}
                define Infix: {infix}
                """);

            var expression = Statement(library);
            expression.GetErrors().Should().BeEmpty();
            Warnings(library).Should().Equal(hides is null ? [] : [Warning(hides, "the System operator")]);
            ShouldBeTheSameElm(expression, Statement(library, "Infix"));
            Evaluate("T", library).Should().BeAssignableTo<IEnumerable>();
        }

        [TestMethod]
        public void Q5D25_An_Own_Function_Is_Called_In_Function_Syntax_And_Not_In_Method_Syntax()
        {
            var library = Translate("""
                define H: Union({3}, {4})
                define T: {1}.union({2})
                define function Union(a List<Integer>, b List<Integer>): a
                """);

            ShouldCallOwnFunction(Statement(library, "H"), "Union", null, "List<Integer>", "List<Integer>");
            Statement(library).Should().BeOfType<Union>();
            Warnings(library).Should().Equal(Warning("Union", "the System operator"));
            EvaluateList("H", library).Should().Equal(3);
            EvaluateList("T", library).Should().Equal(1, 2);
        }

        #endregion

        #region Class 3: a FHIRPath method that is a System function with the target as its first argument

        // X.first() is First(X), and is resolved as that call in function syntax is: the own function of that name takes
        // it, although it is not fluent and its name differs in case from the method's.
        [TestMethod]
        public void Q5D22_An_Own_First_That_Is_Not_Fluent_Takes_The_Method_As_It_Takes_The_Function_Call()
        {
            ShouldBeTheSameElm(Statement(Translate("define T: {1}.first()")), Statement(Translate("define T: First({1})")));

            var library = Translate("""
                define function First(L List<Integer>): 42
                define T: {1}.first()
                define F: First({1})
                """, WarningPattern("First", "the System operator"));

            ShouldCallOwnFunction(Statement(library), "First", null, "List<Integer>");
            ShouldBeTheSameElm(Statement(library), Statement(library, "F"));
            Evaluate("T", library).Should().Be(42);
        }

        [TestMethod]
        public void An_Own_ToString_That_Is_Not_Fluent_Takes_The_Method_toString()
        {
            var library = Translate("""
                define function ToString(x Integer): 'local'
                define T: 5.toString()
                define S: true.toString()
                """, WarningPattern("ToString", "the System operator"));

            ShouldCallOwnFunction(Statement(library), "ToString", null, "Integer");
            Evaluate("T", library).Should().Be("local");
            // The own function does not take a Boolean, so this is the System function.
            Statement(library, "S").Should().BeOfType<Elm.ToString>();
        }

        // An own fluent function of the method's own name comes before the method, as it does for every method.
        [TestMethod]
        public void An_Own_Fluent_toString_Comes_Before_An_Own_ToString_That_Is_Not_Fluent()
        {
            var library = Translate("""
                define function ToString(x Integer): 'function'
                define fluent function toString(x Integer): 'fluent'
                define T: 5.toString()
                """, WarningPattern("ToString", "the System operator"), WarningPattern("toString", "the FHIRPath method"));

            ShouldCallOwnFunction(Statement(library), "toString", null, "Integer");
        }

        [TestMethod]
        [DataRow("(-1).abs()", "Abs(-1)")]
        [DataRow("{true}.allTrue()", "AllTrue({true})")]
        [DataRow("{true}.anyTrue()", "AnyTrue({true})")]
        [DataRow("(1.5).ceiling()", "Ceiling(1.5)")]
        [DataRow("'true'.convertsToBoolean()", "ConvertsToBoolean('true')")]
        [DataRow("'2020'.convertsToDate()", "ConvertsToDate('2020')")]
        [DataRow("'2020'.convertsToDateTime()", "ConvertsToDateTime('2020')")]
        [DataRow("'1'.convertsToDecimal()", "ConvertsToDecimal('1')")]
        [DataRow("'1'.convertsToInteger()", "ConvertsToInteger('1')")]
        [DataRow("'1'.convertsToQuantity()", "ConvertsToQuantity('1')")]
        [DataRow("'T10'.convertsToTime()", "ConvertsToTime('T10')")]
        [DataRow("{1, 2}.count()", "Count({1, 2})")]
        [DataRow("'ab'.endsWith('b')", "EndsWith('ab', 'b')")]
        [DataRow("(0.0).exp()", "Exp(0.0)")]
        [DataRow("{7}.first()", "First({7})")]
        [DataRow("(1.5).floor()", "Floor(1.5)")]
        [DataRow("{8}.last()", "Last({8})")]
        [DataRow("'abc'.length()", "Length('abc')")]
        [DataRow("(1.0).ln()", "Ln(1.0)")]
        [DataRow("(8.0).log(2.0)", "Log(8.0, 2.0)")]
        [DataRow("'AB'.lower()", "Lower('AB')")]
        [DataRow("'ab'.matches('a.')", "Matches('ab', 'a.')")]
        [DataRow("(2).power(3)", "Power(2, 3)")]
        [DataRow("'ab'.replaceMatches('a', 'c')", "ReplaceMatches('ab', 'a', 'c')")]
        [DataRow("(1.5).round()", "Round(1.5)")]
        [DataRow("(1.26).round(1)", "Round(1.26, 1)")]
        [DataRow("'ab'.startsWith('a')", "StartsWith('ab', 'a')")]
        [DataRow("'abc'.substring(1)", "Substring('abc', 1)")]
        [DataRow("'abc'.substring(1, 1)", "Substring('abc', 1, 1)")]
        [DataRow("'true'.toBoolean()", "ToBoolean('true')")]
        [DataRow("'ab'.toChars()", "ToChars('ab')")]
        [DataRow("'2020'.toDate()", "ToDate('2020')")]
        [DataRow("'2020'.toDateTime()", "ToDateTime('2020')")]
        [DataRow("'1.5'.toDecimal()", "ToDecimal('1.5')")]
        [DataRow("'5'.toInteger()", "ToInteger('5')")]
        [DataRow("'1'.toQuantity()", "ToQuantity('1')")]
        [DataRow("5.toString()", "ToString(5)")]
        [DataRow("'T10'.toTime()", "ToTime('T10')")]
        [DataRow("(1.7).truncate()", "Truncate(1.7)")]
        [DataRow("'ab'.upper()", "Upper('ab')")]
        public void A_FHIRPath_Method_That_Is_A_System_Function_Translates_As_The_Call_To_That_Function(string method, string function)
        {
            var expected = Statement(Translate($"define T: {function}"));

            expected.Should().NotBeOfType<FunctionRef>();
            ShouldBeTheSameElm(Statement(Translate($"define T: {method}")), expected);
        }

        [TestMethod]
        [DataRow("'a'.abs()", "abs(String)")]
        [DataRow("5.toString(1)", "toString(Integer, Integer)")]
        public void A_FHIRPath_Method_With_Arguments_Its_System_Function_Does_Not_Take_Is_Not_Resolved(string call, string written) =>
            Translate($"define T: {call}", $"Could not resolve call to {written}.");

        // Integer converts implicitly to both Long and Decimal, and both are implicit conversions to a simple type, of
        // the same precedence: both own functions apply, so the System method does not come into view, and the call
        // is ambiguous between the two.
        [TestMethod]
        public void Q5D08_Two_Own_Fluent_Overloads_That_Apply_Equally_Are_Ambiguous()
        {
            var library = Translate("""
                define fluent function union(a List<Decimal>, b List<Decimal>): a
                define fluent function union(a List<Long>, b List<Long>): a
                define T: {1}.union({2})
                """,
                WarningPattern("union", "the FHIRPath method"),
                WarningPattern("union", "the FHIRPath method"),
                "Call to union(List<Integer>, List<Integer>) is ambiguous with:*");

            Statement(library).Should().BeOfType<FunctionRef>().Which.name.Should().Be("union");
        }

        #endregion

        #region Class 4: an own function of another case or other operand types

        // A fluent function whose name differs in case does not apply: the FHIRPath method is called. In function syntax
        // the fluent function takes the call, which is reported as one that needs method syntax (#2290).
        [TestMethod]
        [DataRow("define fluent function Union(a List<Integer>, b List<Integer>): a")]   // Q5D10
        [DataRow("define fluent function Union(a List<Decimal>, b List<Decimal>): a")]   // Q5D24
        public void Q5D10_Q5D24_An_Own_Fluent_Function_Of_Another_Case_Leaves_The_FHIRPath_Method(string function)
        {
            var library = Translate($"""
                {function}
                define T: {"{1}.union({2})"}
                define Infix: {"{1} union {2}"}
                define F: Union({"{3}"}, {"{4}"})
                """,
                WarningPattern("Union", "the System operator"),
                "Function Union(List<Integer>, List<Integer>) is a fluent function and can only be invoked with fluent syntax.");

            ShouldBeTheSameElm(Statement(library), Statement(library, "Infix"));
            Statement(library, "F").Should().BeOfType<FunctionRef>();
            EvaluateList("T", Translate($"""
                {function}
                define T: {"{1}.union({2})"}
                """, WarningPattern("Union", "the System operator"))).Should().Equal(1, 2);
        }

        // An own fluent function that takes the arguments is called, whatever the FHIRPath method would make of them.
        [TestMethod]
        [DataRow("union(a List<Integer>, b List<String>): 42", "{1}.union({'a'})", "union", new[] { "List<Integer>", "List<String>" })]   // Q5D02
        [DataRow("first(L List<Integer>, n Integer): 42", "{1}.first(1)", "first", new[] { "List<Integer>", "Integer" })]                  // Q5D07
        public void Q5D02_Q5D07_An_Own_Fluent_Function_With_Other_Operands_Is_Called(string function, string call, string name, string[] signature)
        {
            var library = Translate($"""
                define fluent function {function}
                define T: {call}
                """);

            ShouldCallOwnFunction(Statement(library), name, null, signature);
            Warnings(library).Should().Equal(Warning(name, "the FHIRPath method"));
            Evaluate("T", library).Should().Be(42);
        }

        #endregion

        #region Function syntax and System functions in method syntax

        // An own function that applies only through an implicit conversion is called rather than the System function,
        // which takes the argument without one.
        [TestMethod]
        [DataRow("First")]
        [DataRow("Count")]
        public void An_Own_Function_That_Applies_Through_A_Conversion_Is_Called_In_Function_Syntax(string name)
        {
            var library = Translate($"""
                define function {name}(L List<Decimal>): 42
                define T: {name}({"{1}"})
                """);

            ShouldCallOwnFunction(Statement(library), name, null, "List<Decimal>");
            Warnings(library).Should().Equal(Warning(name, "the System operator"));
            Evaluate("T", library).Should().Be(42);
        }

        // An own function that does not take the arguments leaves the System function.
        [TestMethod]
        public void An_Own_Function_That_Does_Not_Apply_Leaves_The_System_Function()
        {
            var library = Translate("""
                define function First(L List<String>): 'own'
                define T: First({1})
                """);

            Statement(library).Should().BeOfType<First>();
            // First({'a'}) would go to the own function.
            Warnings(library).Should().Equal(Warning("First", "the System operator"));
            Evaluate("T", library).Should().Be(1);
        }

        // An infix operator is a keyword and always the System operator.
        [TestMethod]
        public void An_Infix_Operator_Is_The_System_Operator()
        {
            var library = Translate("""
                define function Union(a List<Integer>, b List<Integer>): a
                define T: {1} union {2}
                """);

            Statement(library).Should().BeOfType<Union>();
        }

        // A fluent function of an included library is called in method syntax, also where a System function of its name
        // takes the arguments: the System function is not fluent.
        [TestMethod]
        public void An_Included_Fluent_Function_Named_Like_A_System_Function_Is_Called()
        {
            var (included, library) = TranslateWithInclude("""
                define fluent function Overlaps(a Interval<Integer>, b Interval<Integer>): 'own'
                """, """
                define T: Interval[1, 2].Overlaps(Interval[2, 3])
                """);

            ShouldCallOwnFunction(Statement(library), "Overlaps", "Included", "Interval<Integer>", "Interval<Integer>");
            Warnings(included).Should().Equal(Warning("Overlaps", "the System operator"));
            Evaluate("T", included, library).Should().Be("own");
        }

        // A fluent function that takes a call in function syntax, also through a conversion, reports that the call needs
        // method syntax rather than leave it to the System function (#2290), unqualified or qualified by its library.
        [TestMethod]
        [DataRow("List<Decimal>")]
        [DataRow("List<Integer>")]
        public void An_Own_Fluent_Function_Called_In_Function_Syntax_Is_Reported(string operand)
        {
            var library = Translate($"""
                define fluent function First(L {operand}): 42
                define T: First({"{1}"})
                """,
                WarningPattern("First", "the System operator"),
                "Function First(List<Integer>) is a fluent function and can only be invoked with fluent syntax.");

            Statement(library).Should().BeOfType<FunctionRef>().Which.name.Should().Be("First");
        }

        // Function syntax reaches neither of the fluent functions that take the call equally well, so the call is not
        // ambiguous over them: it is reported as one that needs method syntax, and not left to the System function.
        [TestMethod]
        public void A_Call_In_Function_Syntax_That_Several_Own_Fluent_Functions_Take_Is_Reported() =>
            Translate("""
                define fluent function Truncate(x Long): 1
                define fluent function Truncate(x Decimal): 2
                define T: Truncate(1)
                """,
                WarningPattern("Truncate", "the System operator"),
                WarningPattern("Truncate", "the System operator"),
                "Function Truncate(Integer) is a fluent function and can only be invoked with fluent syntax.");

        [TestMethod]
        public void An_Included_Fluent_Function_Called_In_Function_Syntax_Is_Reported()
        {
            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary("""
                library Included version '1.0.0'
                define fluent function First(L List<Decimal>): 42
                """, WarningPattern("First", "the System operator"));
            toolkit.MakeLibrary($"""
                library {LibraryName} version '1.0.0'
                include Included version '1.0.0'
                define T: Included.First({"{1}"})
                """,
                "Function First(List<Integer>) is a fluent function and can only be invoked with fluent syntax.");
        }

        // The function that is not fluent takes a call in function syntax that it applies to, also where the fluent one
        // takes the arguments without a conversion; where only the System function applies, it takes the call.
        [TestMethod]
        [DataRow("First({1})", 1.0)]
        [DataRow("First({1.0})", 1.0)]
        [DataRow("First({'a'})", "a")]
        public void A_Function_That_Is_Not_Fluent_Comes_Before_A_Fluent_One_In_Function_Syntax(string call, object expected)
        {
            var library = Translate($"""
                define fluent function First(L List<Integer>): 42
                define function First(L List<Decimal>): 1.0
                define T: {call}
                """, WarningPattern("First", "the System operator"), WarningPattern("First", "the System operator"));

            Evaluate("T", library).Should().Be(expected is double d ? (decimal)d : expected);
        }

        // An own function with the operand types of a System overload, which takes optional operands, does not apply to a
        // call without them: the System function takes that call.
        [TestMethod]
        [DataRow("define function Round(x Decimal, p Integer): 42.0", "Round(1.4)", 1.0)]
        [DataRow("define function Combine(source List<String>, separator String): 'own'", "Combine({'a', 'b'})", "ab")]
        public void An_Own_Function_That_Does_Not_Apply_Leaves_The_System_Overload_With_Its_Operands(string function, string call, object expected)
        {
            var library = Translate($"""
                {function}
                define T: {call}
                """);

            Statement(library).Should().NotBeOfType<FunctionRef>();
            Evaluate("T", library).Should().Be(expected is double d ? (decimal)d : expected);
        }

        // In method syntax, a function that takes the arguments but is not fluent is the one the call is reported against.
        [TestMethod]
        public void A_Call_In_Method_Syntax_Is_Reported_Against_The_Function_That_Takes_It_But_Is_Not_Fluent() =>
            Translate("""
                define function Truncate(x Integer): x
                define T: 1.Truncate()
                """,
                WarningPattern("Truncate", "the System operator"),
                "Call to Truncate(Integer) uses fluent syntax, but the function Truncate(Integer) of this library is not marked as fluent.");

        // A call in method syntax that is ambiguous over the fluent functions of the library is reported as such, also where
        // a System function of the name takes the arguments.
        [TestMethod]
        public void A_Call_In_Method_Syntax_Ambiguous_Over_Own_Fluent_Functions_Is_Reported_As_Ambiguous() =>
            Translate("""
                define fluent function Truncate(x Long): 1
                define fluent function Truncate(x Decimal): 2
                define T: 1.Truncate()
                """,
                WarningPattern("Truncate", "the System operator"),
                WarningPattern("Truncate", "the System operator"),
                "Call to Truncate(Integer) is ambiguous with:*");

        // A qualified call goes to a fluent function of the named library only in method syntax: in function syntax,
        // a function of that library that is not fluent and takes the arguments is called.
        [TestMethod]
        public void A_Qualified_Call_Does_Not_Go_To_A_Fluent_Function()
        {
            var (included, library) = TranslateWithInclude("""
                define fluent function F(x Integer): 'fluent'
                define function F(x Decimal): 'not fluent'
                """, """
                define T: Included.F(1)
                """);

            ShouldCallOwnFunction(Statement(library), "F", "Included", "Decimal");
            Evaluate("T", included, library).Should().Be("not fluent");
        }

        // A call without a target in a sort is a call on $this only where a fluent function takes it: Round(2) here is the
        // constant 2, which leaves the order as it is.
        [TestMethod]
        public void A_Call_In_A_Sort_Is_On_This_Only_For_A_Fluent_Function()
        {
            var library = Translate("define T: ({2.5, 1.5}) X sort by Round(2)");

            library.GetErrors().Should().BeEmpty();
            EvaluateList("T", library).Should().Equal(2.5m, 1.5m);
        }

        #endregion

        #region A call that no function takes, or several do (#2291)

        // A call in a sort that is ambiguous over fluent functions on $this is reported, and not left to a function that
        // takes it without $this.
        [TestMethod]
        [DataRow("Long", "Decimal")]
        [DataRow("Decimal", "Long")]
        public void A_Call_In_A_Sort_Ambiguous_Over_Own_Fluent_Functions_Is_Reported(string first, string second)
        {
            var library = Translate($$"""
                define T: ({2, 1}) X sort by Rank()
                define fluent function Rank(x {{first}}): 1
                define fluent function Rank(x {{second}}): 2
                define function Rank(): 3
                """,
                "Call to Rank(Integer) is ambiguous with:*");

            Statement(library).Should().BeOfType<Query>().Which.sort.by.Should().ContainSingle()
                .Which.Should().BeOfType<ByExpression>().Which.expression.Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle();
        }

        // The control: with one fluent function that takes $this, that is the one called.
        [TestMethod]
        public void A_Call_In_A_Sort_Goes_To_The_Fluent_Function_On_This()
        {
            var library = Translate("""
                define T: ({2, 1}) X sort by Rank()
                define fluent function Rank(x Integer): x
                define function Rank(): 3
                """);

            library.GetErrors().Should().BeEmpty();
            EvaluateList("T", library).Should().Equal(1, 2);
        }

        // An own function that would tie with the System function on the cost of the conversions comes first all the same,
        // each kind in its own syntax; a fluent one does not take a call in function syntax.
        [TestMethod]
        [DataRow("define function Width(I Interval<Integer>): 42", "Width(Interval[1, 3])", null)]
        [DataRow("define fluent function Width(I Interval<Integer>): 42", "Interval[1, 3].Width()", null)]
        [DataRow("define fluent function Width(I Interval<Integer>): 42", "Width(Interval[1, 3])",
            "Function Width(Interval<Integer>) is a fluent function and can only be invoked with fluent syntax.")]
        public void An_Own_Function_That_Ties_With_The_System_Function_Comes_First(string function, string call, string? error)
        {
            var library = Translate($"""
                {function}
                define T: {call}
                """, error is null ? [] : [WarningPattern("Width", "the System operator"), error]);

            Statement(library).Should().BeOfType<FunctionRef>();
            if (error is null)
                Evaluate("T", library).Should().Be(42);
        }

        // Where no own function applies, the call is reported against the System function, over which it can be ambiguous, or
        // against none: never as ambiguous over functions that the syntax of the call does not reach.
        [TestMethod]
        [DataRow("fluent function", "Ln(x String)", "Ln('a', 1)", "Could not resolve call to Ln(String, Integer).")]
        [DataRow("function", "Ln(x String)", "Ln('a', 1)", "Could not resolve call to Ln(String, Integer).")]
        [DataRow("function", "Other(x String)", "Other(1, 2)", "Could not resolve call to Other(Integer, Integer).")]
        public void A_Call_In_Function_Syntax_That_No_Function_Takes_Is_Not_Resolved(string kind, string function, string call, string error) =>
            Translate($"""
                define {kind} {function}: 1
                define {kind} {function.Replace("String", "Boolean")}: 2
                define T: {call}
                """, error);

        // Method syntax reaches neither of the functions the call is ambiguous over, so the call is reported as one to a
        // function that is not fluent.
        [TestMethod]
        [DataRow("Long", "Decimal")]
        [DataRow("Decimal", "Long")]
        public void A_Call_In_Method_Syntax_Is_Not_Ambiguous_Over_Functions_That_Are_Not_Fluent(string first, string second)
        {
            var library = Translate($"""
                define T: 1.F()
                define function F(x {first}): 1
                define function F(x {second}): 2
                """,
                "Call to F(Integer) uses fluent syntax, but the function F of this library is not marked as fluent.");

            Statement(library).Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle();
        }

        // A call in method syntax that only a function that is not fluent takes names that function, which need not be the
        // author's own.
        [TestMethod]
        public void A_Call_In_Method_Syntax_To_A_Function_That_Is_Not_Fluent_Names_The_Function()
        {
            Translate("""
                define fluent function Truncate(x String): 99
                define T: 1.5.Truncate()
                """,
                "Call to Truncate(Decimal) uses fluent syntax, but the System operator Truncate(Decimal) is not marked as fluent.");

            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary("""
                library Included version '1.0.0'
                define function F(x Decimal): x
                """);
            toolkit.MakeLibrary($"""
                library {LibraryName} version '1.0.0'
                include Included version '1.0.0' called Alias
                define T: 1.F()
                """,
                "Call to F(Integer) uses fluent syntax, but the function F(Decimal) of library Included is not marked as fluent.");
        }

        // A call that the function does not take either is one that does not resolve, and not one that needs the other syntax.
        [TestMethod]
        [DataRow("'a'.Truncate()", "Could not resolve call to Truncate(String).")]
        [DataRow("1.5.Truncate(1)", "Could not resolve call to Truncate(Decimal, Integer).")]
        [DataRow("descendants(1, 2)", "Could not resolve call to descendants(Integer, Integer).")]
        // The birth date of the patient, which this library does not have, is not read for a call that is an error already.
        [DataRow("@2020.AgeInYearsAt()", "Call to AgeInYearsAt(Date) uses fluent syntax, but the System operator AgeInYearsAt(Date) is not marked as fluent.")]
        [DataRow("Now().AgeInHoursAt()", "Call to AgeInHoursAt(DateTime) uses fluent syntax, but the System operator AgeInHoursAt(DateTime) is not marked as fluent.")]
        public void A_Failing_Call_Gives_One_Error(string call, string error) =>
            Translate($"define T: {call}", error);

        // The System operator is named with the operands the call has arguments for, and not with those it could have as well.
        [TestMethod]
        [DataRow("1.5.Round()", "Round(Decimal)", "Round(Decimal)")]
        [DataRow("1.Round(1)", "Round(Integer, Integer)", "Round(Decimal, Integer)")]
        [DataRow("2020.Date(1)", "Date(Integer, Integer)", "Date(Integer, Integer)")]
        [DataRow("@2020.SameAs(@2021)", "SameAs(Date, Date)", "SameAs(Date, Date)")]
        public void The_Error_Of_A_Call_To_A_Function_That_Is_Not_Fluent_Lists_No_Optional_Operands(string call, string called, string named) =>
            Translate($"define T: {call}",
                $"Call to {called} uses fluent syntax, but the System operator {named} is not marked as fluent.");

        [TestMethod]
        public void The_Warning_Lists_No_Optional_Operands() =>
            Translate("define function Round(x Decimal): x",
                "Function Round(Decimal) hides the System operator Round(Decimal): *");

        // A System function that is ambiguous for the types of a choice says which, also beside an own function of its name
        // that does not apply.
        [TestMethod]
        [DataRow("")]
        [DataRow("define function Start(x String): 1")]
        [DataRow("define fluent function Start(x String): 1")]
        public void An_Ambiguity_Over_A_Choice_Is_Reported_Beside_An_Own_Function(string own) =>
            Translate($"""
                {own}
                define function N(x Choice<Interval<Integer>, Interval<Time>>): Start(x)
                """, TestHelpers.AmbiguousCall("Start(Choice<Interval<Integer>, Interval<Time>>)", "Start(Interval<Integer>)", "Start(Interval<Time>)"));

        // The operand of these operators is the date and time to count to; the birth date is not one the author gives.
        [TestMethod]
        [DataRow("AgeInHoursAt")]
        [DataRow("AgeInMinutesAt")]
        [DataRow("AgeInSecondsAt")]
        public void An_Own_Function_That_Does_Not_Apply_Leaves_The_Age_Operator(string name)
        {
            var library = Translate($"""
                using FHIR version '4.0.1'
                context Patient
                define function {name}(x String): 42
                define T: {name}(Now())
                """);

            library.GetErrors().Should().BeEmpty();
            Statement(library).Should().BeOfType<CalculateAgeAt>();
        }

        // The same for a call qualified by the library, beside a function that is not fluent and does not take the call.
        [TestMethod]
        [DataRow("Long", "Decimal")]
        [DataRow("Decimal", "Long")]
        public void A_Qualified_Call_Is_Not_Ambiguous_Over_Fluent_Functions(string first, string second)
        {
            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary($"""
                library Included version '1.0.0'
                define fluent function F(x {first}): 1
                define function F(x String): 2
                define fluent function F(x {second}): 3
                """);
            toolkit.MakeLibrary($"""
                library {LibraryName} version '1.0.0'
                include Included version '1.0.0'
                define T: Included.F(1)
                """,
                "Function F(Integer) is a fluent function and can only be invoked with fluent syntax.");
        }

        // The private functions of an included library are not candidates where a public one applies: the call is
        // to the public function, whether a private one takes it better or as well. Where only private functions
        // apply, the call is reported as one that a single private function takes is.
        [TestMethod]
        [DataRow("fluent function", "1.F()")]
        [DataRow("function", "1.F()")]
        [DataRow("function", "Included.F(1)")]
        [DataRow("fluent function", "Included.F(1)")]
        public void A_Call_Is_Not_Ambiguous_Over_Private_Functions_Of_An_Include(string kind, string call)
        {
            const string privateError = "Identifier F in library Included is marked private and cannot be referenced from another library.";
            // A function called in the other syntax than it is defined for is reported for that.
            string? syntaxError(string signature) => (kind, call) switch
            {
                ("fluent function", "1.F()") or ("function", "Included.F(1)") => null,
                ("fluent function", _) => "Function F(Integer) is a fluent function and can only be invoked with fluent syntax.",
                _ => $"Call to F(Integer) uses fluent syntax, but the function {signature} of library Included is not marked as fluent.",
            };
            (string[] Functions, string? Error)[] libraries =
            [
                ([$"define private {kind} F(x Long): 1"], privateError),
                ([$"define private {kind} F(x Long): 1", $"define private {kind} F(x Decimal): 2"], privateError),
                // The public function takes the call too, but not as well.
                ([$"define private {kind} F(x Long): 1", $"define private {kind} F(x Decimal): 2", $"define {kind} F(x Quantity): 3"], syntaxError("F(Quantity)")),
                ([$"define private {kind} F(x Long): 1", $"define {kind} F(x Decimal): 2"], syntaxError("F(Decimal)")),
                ([$"define {kind} F(x Long): 1", $"define private {kind} F(x Decimal): 2"], syntaxError("F(Long)")),
            ];
            foreach (var (functions, error) in libraries)
            {
                var toolkit = CreateCqlToolkit();
                toolkit.MakeLibrary($"""
                    library Included version '1.0.0'
                    {string.Join(Environment.NewLine, functions)}
                    """);
                toolkit.MakeLibrary($"""
                    library {LibraryName} version '1.0.0'
                    include Included version '1.0.0'
                    define T: {call}
                    """,
                    error is null ? [] : [error]);
            }
        }

        // With two public functions that take the call equally well it is ambiguous, over those two only: the author cannot
        // choose the private one. The order of the definitions makes no difference.
        [TestMethod]
        [DataRow("fluent function", "null.F()")]
        [DataRow("function", "Included.F(null)")]
        public void An_Ambiguity_Lists_No_Private_Function_Of_An_Include(string kind, string call)
        {
            string[] functions = [$"define {kind} F(x String): 1", $"define private {kind} F(x Decimal): 2", $"define {kind} F(x Long): 3"];
            foreach (var definitions in new[] { functions, functions.Reverse() })
            {
                var toolkit = CreateCqlToolkit();
                toolkit.MakeLibrary($"""
                    library Included version '1.0.0'
                    {string.Join(Environment.NewLine, definitions)}
                    """);
                toolkit.MakeLibrary($"""
                    library {LibraryName} version '1.0.0'
                    include Included version '1.0.0'
                    define T: {call}
                    """, TestHelpers.AmbiguousCall("F(Any)", "F(Long)", "F(String)"));
            }
        }

        // A call that several functions take equally well is ambiguous in every syntax that reaches them, also where
        // another function would take it.
        [TestMethod]
        [DataRow("define fluent function", "1.Truncate()")]
        [DataRow("define function", "Truncate(1)")]
        [DataRow("define function", "Included.Truncate(1)")]
        public void An_Ambiguous_Call_Is_Reported_In_Every_Syntax(string define, string call)
        {
            string[] functions = [$"{define} Truncate(x Long): 1", $"{define} Truncate(x Decimal): 2"];
            foreach (var definitions in new[] { functions, functions.Reverse() })
            {
                var body = string.Join(Environment.NewLine, definitions);
                var qualified = call.StartsWith("Included.");
                var toolkit = CreateCqlToolkit();
                var hiding = Enumerable.Repeat(WarningPattern("Truncate", "the System operator"), 2).ToArray();
                toolkit.MakeLibrary($"""
                    library Included version '1.0.0'
                    {(qualified ? body : "define fluent function Truncate(x Integer): 3")}
                    """, qualified ? hiding : hiding[..1]);
                toolkit.MakeLibrary($"""
                    library {LibraryName} version '1.0.0'
                    include Included version '1.0.0'
                    define T: {call}
                    {(qualified ? "" : body)}
                    """, [.. qualified ? [] : hiding, "Call to Truncate(Integer) is ambiguous with:*"]);
            }
        }

        #endregion

        #region The FHIRPath method descendants, in both spellings (#2291)

        // The spec spells the method descendants, and the ELM schema spells its node Descendents.
        [TestMethod]
        [DataRow("descendants")]
        [DataRow("descendents")]
        public void Descendants_Is_A_Method_In_Both_Spellings(string name)
        {
            var library = Translate($"define T: (null as Tuple {{ a Integer }}).{name}()");

            library.GetErrors().Should().BeEmpty();
            Statement(library).Should().BeOfType<Descendents>()
                .Which.resultTypeSpecifier.Should().Be(SystemTypes.AnyType.ToListType());
            Evaluate("T", library).Should().BeNull();
            Translate($"define T: {name}(1)", $"Function {name}(Integer) is a fluent function and can only be invoked with fluent syntax.");
        }

        // The result is a list, List<Any> as the spec declares it, so it is used as one, without a conversion.
        [TestMethod]
        [DataRow("descendants")]
        [DataRow("descendents")]
        public void Descendants_Is_Used_As_A_List(string name)
        {
            var library = Translate($$"""
                define Value: null as Tuple { a Integer }
                define T: Count(Value.{{name}}())
                define E: exists Value.{{name}}()
                define F: First(Value.{{name}}())
                define Q: (Value.{{name}}()) D where D is Integer return D as Integer
                """);

            library.GetErrors().Should().BeEmpty();
            Statement(library).Should().BeOfType<Count>().Which.source.Should().BeOfType<Descendents>();
            Statement(library, "E").Should().BeOfType<Exists>().Which.operand.Should().BeOfType<Descendents>();
            Statement(library, "F").resultTypeSpecifier.Should().Be(SystemTypes.AnyType);
            Evaluate("T", library).Should().Be(0);
            Evaluate("E", library).Should().Be(false);
            Evaluate("F", library).Should().BeNull();
            Evaluate("Q", library).Should().BeNull();
        }

        // Where a single value is expected, the list is converted to its one element; a cast does not convert.
        [TestMethod]
        [DataRow("descendants")]
        [DataRow("descendents")]
        public void Descendants_Is_Cast_To_A_Single_Value_Through_SingletonFrom(string name)
        {
            var library = Translate($$"""
                define Value: null as Tuple { a Integer }
                define T: (singleton from (Value.{{name}}())) as Integer
                define S: Upper(Value.{{name}}())
                """);

            library.GetErrors().Should().BeEmpty();
            Statement(library).Should().BeOfType<As>().Which.operand.Should().BeOfType<SingletonFrom>();
            Statement(library, "S").Should().BeOfType<Upper>().Which.operand.Should().BeOfType<SingletonFrom>();
            Evaluate("T", library).Should().BeNull();
            Evaluate("S", library).Should().BeNull();

            Translate($$"""
                define Value: null as Tuple { a Integer }
                define T: Value.{{name}}() as Integer
                """, "Expression of type 'List<Any>' cannot be cast as a value of type 'Integer'.");
        }

        [TestMethod]
        [DataRow("descendants")]
        [DataRow("descendents")]
        public void An_Own_Fluent_Descendants_Hides_The_Method_In_Its_Own_Spelling(string name)
        {
            var other = name == "descendants" ? "descendents" : "descendants";
            var library = Translate($"""
                define fluent function {name}(x Integer): 42
                define T: 1.{name}()
                define Other: 1.{other}()
                """);

            Warnings(library).Should().Equal(Warning(name, "the FHIRPath method"));
            ShouldCallOwnFunction(Statement(library), name, null, "Integer");
            Statement(library, "Other").Should().BeOfType<Descendents>();
            Evaluate("T", library).Should().Be(42);
        }

        // Function syntax does not reach the method, so a function that is not fluent hides nothing, and neither does one with
        // another number of operands.
        [TestMethod]
        [DataRow("descendants")]
        [DataRow("descendents")]
        public void An_Own_Function_That_Shares_No_Call_With_Descendants_Hides_Nothing(string name)
        {
            var library = Translate($"""
                define function {name}(x Integer): 42
                define fluent function {name}(x Integer, depth Integer): 43
                define T: 1.{name}()
                define F: {name}(1)
                """);

            library.GetErrors().Should().BeEmpty();
            Statement(library).Should().BeOfType<Descendents>();
            ShouldCallOwnFunction(Statement(library, "F"), name, null, "Integer");
            Evaluate("F", library).Should().Be(42);

            // A call that neither takes is not reported as one to the method, which function syntax does not reach.
            Translate($"""
                define function {name}(x String): 42
                define T: {name}(1)
                """, $"Could not resolve call to {name}(Integer).");
        }

        #endregion

        #region The warning

        // Every overload that hides is reported, and named: the one that is not fluent takes a call in function syntax, and
        // the fluent one does not. The order of the definitions makes no difference.
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void The_Warning_Is_Reported_Per_Overload_That_Hides(bool fluentFirst)
        {
            const string notFluent = "define function First(L List<Decimal>): 1";
            const string fluent = "define fluent function First(L List<String>): 2";
            const string hidesNothing = "define function First(L String, n Integer): 3";
            var library = Translate(string.Join(Environment.NewLine,
                fluentFirst ? [fluent, notFluent, hidesNothing] : new[] { notFluent, fluent, hidesNothing }));

            var warnings = library.GetErrors();
            warnings.Should().OnlyContain(warning => warning.errorSeverity == ErrorSeverity.warning && warning.errorType == ErrorType.semantic);
            const string notFluentWarning = "Function First(List<Decimal>) hides the System operator First(List<T>): a call to First goes to this function wherever this function applies, and to the System operator only where it does not.";
            const string fluentWarning = "Function First(List<String>) hides the System operator First(List<T>): a call to First in function syntax that this function applies to does not go to the System operator, and is an error unless a function that is not fluent applies.";
            warnings.Select(warning => $"{warning.startLine}:{warning.startChar} {warning.message}").Should().Equal(fluentFirst
                ? [$"2:1 {fluentWarning}", $"3:1 {notFluentWarning}"]
                : new[] { $"2:1 {notFluentWarning}", $"3:1 {fluentWarning}" });
        }

        [TestMethod]
        [DataRow("define fluent function union(a List<Integer>, b List<Integer>): a", "the FHIRPath method")]
        [DataRow("define function Count(L List<Decimal>): 42", "the System operator")]
        // A fluent function takes a call in function syntax to report that it needs method syntax.
        [DataRow("define fluent function Overlaps(a Interval<Integer>, b Interval<Integer>): true", "the System operator")]
        // Integer converts to Decimal, so Ln(1) goes to the own function, although Ln(1.0) does not.
        [DataRow("define function Ln(x Integer): 42.0", "the System operator")]
        [DataRow("define function Ceiling(x Long): 42", "the System operator")]
        // The set operators take any two lists.
        [DataRow("define function Union(a Any, b Any): a", "the System operator")]
        public void A_Function_That_Hides_Is_Reported(string function, string hidden)
        {
            var library = Translate(function);
            var name = function.Split("function ")[1].Split('(')[0];

            Warnings(library).Should().Equal(Warning(name, hidden));
        }

        // A function that is not fluent hides no FHIRPath method, a name that differs in case hides nothing, and a function
        // that shares no call with the System function or FHIRPath method of its name hides neither: Abs takes numbers
        // and quantities, and the FHIRPath method union takes two operands.
        [TestMethod]
        [DataRow("define function Abs(x String): x")]
        [DataRow("define fluent function union(a String): a")]
        [DataRow("define function where(a List<Integer>, b Boolean): a")]
        [DataRow("define function first(L List<Integer>): 42")]
        [DataRow("define fluent function First2(L List<Integer>): 42")]
        [DataRow("define function count(L List<Integer>): 42")]
        public void A_Function_That_Hides_Nothing_Is_Not_Reported(string function) =>
            Translate(function).GetErrors().Should().BeEmpty();

        #endregion

        private static void ShouldBeTheSameElm(Expression actual, Expression expected)
        {
            var actualJson = WithoutIdsAndLocators(actual);
            var expectedJson = WithoutIdsAndLocators(expected);
            System.Text.Json.Nodes.JsonNode.DeepEquals(actualJson, expectedJson).Should().BeTrue(
                $"{Environment.NewLine}actual: {actualJson}{Environment.NewLine}expected: {expectedJson}");
        }
    }
}
