/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// Which function a fluent call resolves to when the calling library and its includes define fluent functions of the
/// same name. The functions of the calling library are searched first, then the system operators, then the includes in
/// the order they are declared, and the first with an applicable overload wins, even when a later one has an overload
/// that matches better. Only a function defined as fluent applies to a call in method syntax, so a system operator,
/// which is not, never hides a fluent function of an include.
/// </summary>
[TestClass]
public class FluentFunctionResolutionTest
{
    private static CqlToolkit Toolkit(params string[] includedLibraries)
    {
        var toolkit = new CqlToolkit(config: CqlToolkitConfig.Default);
        foreach (var cql in includedLibraries)
            toolkit.MakeLibrary(cql);
        return toolkit;
    }

    private static string Library(string name, string operandType) => $$"""
        library {{name}} version '1.0.0'

        define fluent function Conflict(x {{operandType}}): '{{name}}'
        """;

    private static FunctionRef CallsConflict(Library library) =>
        library.statements.Single(d => d.name == "callsConflict").expression.Should().BeOfType<FunctionRef>().Subject;

    [DataTestMethod]
    [DataRow("Foo", "Bar", "Foo")]
    [DataRow("Bar", "Foo", "Bar")]
    public void Identical_Overloads_In_Two_Includes_Resolve_To_The_First_Include(string first, string second, string expected)
    {
        var library = Toolkit(Library("Foo", "Integer"), Library("Bar", "Integer")).MakeLibrary($$"""
            library Caller version '1.0.0'

            include {{first}} version '1.0.0'
            include {{second}} version '1.0.0'

            define callsConflict: 1.Conflict()
            """);

        var call = CallsConflict(library);
        call.libraryName.Should().Be(expected);
        call.operand.Should().ContainSingle().Which.Should().BeOfType<Literal>();
    }

    [TestMethod]
    public void An_Applicable_Overload_In_An_Earlier_Include_Wins_Over_An_Exact_One_In_A_Later_Include()
    {
        var library = Toolkit(Library("D", "Decimal"), Library("I", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include D version '1.0.0'
            include I version '1.0.0'

            define callsConflict: 1.Conflict()
            """);

        var call = CallsConflict(library);
        call.libraryName.Should().Be("D");
        call.operand.Should().ContainSingle().Which.Should().BeOfType<ToDecimal>();
    }

    [TestMethod]
    public void An_Include_Without_An_Applicable_Overload_Is_Skipped()
    {
        var library = Toolkit(Library("S", "String"), Library("I", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include S version '1.0.0'
            include I version '1.0.0'

            define callsConflict: 1.Conflict()
            """);

        CallsConflict(library).libraryName.Should().Be("I");
    }

    [TestMethod]
    public void An_Applicable_Overload_In_The_Calling_Library_Wins_Over_An_Exact_One_In_An_Include()
    {
        var library = Toolkit(Library("I", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include I version '1.0.0'

            define fluent function Conflict(x Decimal): 'local'

            define callsConflict: 1.Conflict()
            """);

        var call = CallsConflict(library);
        call.libraryName.Should().BeNull();
        call.operand.Should().ContainSingle().Which.Should().BeOfType<ToDecimal>();
    }

    [TestMethod]
    public void An_Overload_In_The_Calling_Library_With_The_Same_Signature_As_An_Include_Wins()
    {
        var library = Toolkit(Library("I", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include I version '1.0.0'

            define fluent function Conflict(x Integer): 'local'

            define callsConflict: 1.Conflict()
            """);

        CallsConflict(library).libraryName.Should().BeNull();
    }

    [TestMethod]
    public void A_Call_To_An_Included_Function_Names_The_Include_By_Its_Local_Identifier()
    {
        var library = Toolkit(Library("Foo", "Integer"), Library("Bar", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include Foo version '1.0.0' called F
            include Bar version '1.0.0' called B

            define callsConflict: 1.Conflict()
            """);

        CallsConflict(library).libraryName.Should().Be("F");
    }

    [TestMethod]
    public void A_Call_On_The_Sorted_Element_Resolves_To_The_First_Include()
    {
        var library = Toolkit(Library("Foo", "Integer"), Library("Bar", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include Foo version '1.0.0' called F
            include Bar version '1.0.0' called B

            define callsConflict: ({1, 2}) X sort by Conflict()
            """);

        var sortBy = library.statements.Single(d => d.name == "callsConflict").expression.Should().BeOfType<Query>().Subject
                            .sort.by.Should().ContainSingle().Which.Should().BeOfType<ByExpression>().Subject;
        var call = sortBy.expression.Should().BeOfType<FunctionRef>().Subject;
        call.libraryName.Should().Be("F");
        call.operand.Should().ContainSingle().Which.Should().BeOfType<IdentifierRef>();
    }

    [TestMethod]
    public void A_Call_Qualified_By_A_Library_In_A_Sort_Is_Not_A_Call_On_The_Sorted_Element()
    {
        var library = Toolkit(Library("Foo", "Integer"), Library("Bar", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include Foo version '1.0.0'
            include Bar version '1.0.0'

            define callsConflict: ({1, 2}) X sort by Bar.Conflict()
            """,
            "Could not resolve call to Conflict().");

        var sortBy = library.statements.Single(d => d.name == "callsConflict").expression.Should().BeOfType<Query>().Subject
                            .sort.by.Should().ContainSingle().Which.Should().BeOfType<ByExpression>().Subject;
        sortBy.expression.Should().BeOfType<FunctionRef>().Which.libraryName.Should().NotBe("Foo");
    }

    [TestMethod]
    public void A_Fluent_Call_In_A_Sort_Is_Not_A_Call_On_The_Sorted_Element()
    {
        // F(x, y) would apply to the sorted element and the target; the fluent call has its own target, so it is F(5).
        var library = Toolkit("""
            library Two version '1.0.0'

            define fluent function F(x Integer): 'one'
            define fluent function F(x Integer, y Integer): 'two'
            """).MakeLibrary("""
            library Caller version '1.0.0'

            include Two version '1.0.0'

            define callsConflict: ({1, 2}) X sort by 5.F()
            """);

        var sortBy = library.statements.Single(d => d.name == "callsConflict").expression.Should().BeOfType<Query>().Subject
                            .sort.by.Should().ContainSingle().Which.Should().BeOfType<ByExpression>().Subject;
        var call = sortBy.expression.Should().BeOfType<FunctionRef>().Subject;
        call.libraryName.Should().Be("Two");
        call.operand.Should().ContainSingle().Which.Should().BeOfType<Literal>();
    }

    [TestMethod]
    public void An_Applicable_Function_Of_The_Calling_Library_Wins_Over_An_Exact_System_Operator()
    {
        var library = new CqlToolkit(config: CqlToolkitConfig.Default).MakeLibrary("""
            library Caller version '1.0.0'

            define fluent function Abs(x Decimal): 'local'

            define callsConflict: 1.Abs()
            """);

        var call = CallsConflict(library);
        call.libraryName.Should().BeNull();
        call.operand.Should().ContainSingle().Which.Should().BeOfType<ToDecimal>();
    }

    [TestMethod]
    public void Fluent_Calls_In_A_Function_Body_And_A_Query_Search_The_Includes_Of_The_Library()
    {
        var library = Toolkit(Library("Foo", "Integer"), Library("Bar", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include Foo version '1.0.0'
            include Bar version '1.0.0'

            define function G(): 1.Conflict()
            define callsConflict: ({1, 2}) X return X.Conflict()
            """);

        library.statements.OfType<FunctionDef>().Single().expression.Should().BeOfType<FunctionRef>()
               .Which.libraryName.Should().Be("Foo");
        library.statements.Single(d => d.name == "callsConflict").expression.Should().BeOfType<Query>()
               .Which.@return.expression.Should().BeOfType<FunctionRef>().Which.libraryName.Should().Be("Foo");
    }

    // Two equally good overloads for null both apply, so the search ends there, as it does in function syntax: the include
    // that takes the call without an ambiguity is not called in their place.
    [DataTestMethod]
    [DataRow("Integer", "String")]
    [DataRow("String", "Integer")]
    public void An_Ambiguity_In_The_Calling_Library_Is_Reported_And_Not_Left_To_An_Include(string first, string second)
    {
        var library = Toolkit(Library("D", "Decimal")).MakeLibrary($"""
            library Caller version '1.0.0'

            include D version '1.0.0'

            define callsConflict: null.Conflict()

            define fluent function Conflict(x {first}): '{first}'
            define fluent function Conflict(x {second}): '{second}'
            """,
            "Call to Conflict(Any) is ambiguous with:*");

        CallsConflict(library).libraryName.Should().BeNull();
    }

    [DataTestMethod]
    [DataRow("Long", "Decimal")]
    [DataRow("Decimal", "Long")]
    public void An_Ambiguity_In_An_Include_Is_Reported_And_Not_Left_To_A_Later_Include(string first, string second)
    {
        var ambiguous = $"""
            library Two version '1.0.0'

            define fluent function Conflict(x {first}): '{first}'
            define fluent function Conflict(x {second}): '{second}'
            """;
        var library = Toolkit(ambiguous, Library("I", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include Two version '1.0.0'
            include I version '1.0.0'

            define callsConflict: 1.Conflict()
            """,
            "Call to Conflict(Integer) is ambiguous with:*");

        CallsConflict(library).libraryName.Should().Be("Two");
    }

    [TestMethod]
    public void A_System_Operator_That_Takes_The_Arguments_Does_Not_Hide_An_Included_Fluent_Function()
    {
        // The system Truncate(Decimal) takes an Integer, but it is not fluent, so it does not apply to a call in method
        // syntax, and the included fluent function is called.
        var library = Toolkit("""
            library I version '1.0.0'

            define fluent function Truncate(x Integer): 'I'
            """).MakeLibrary("""
            library Caller version '1.0.0'

            include I version '1.0.0'

            define callsConflict: 1.Truncate()
            """);

        CallsConflict(library).libraryName.Should().Be("I");
    }

    [TestMethod]
    public void A_System_Operator_Overloaded_By_The_Calling_Library_Does_Not_Hide_An_Included_Fluent_Function()
    {
        // The local Round(Decimal, Integer) does not take the arguments, and the system Round(Decimal) is not fluent,
        // so the included fluent function is called.
        var library = Toolkit("""
            library R version '1.0.0'

            define fluent function Round(x Decimal): 'R'
            """).MakeLibrary("""
            library Caller version '1.0.0'

            include R version '1.0.0'

            define fluent function Round(x Decimal, precision Integer): 'local'

            define callsConflict: 1.0.Round()
            """);

        CallsConflict(library).libraryName.Should().Be("R");
    }

    [TestMethod]
    public void A_System_Operator_Called_In_Method_Syntax_Without_A_Fluent_Function_Is_Reported()
    {
        // With no fluent function of the name, the call is reported against the System operator, which is not fluent.
        var library = Toolkit().MakeLibrary("""
            library Caller version '1.0.0'

            define callsConflict: 1.Truncate()
            """,
            "Call to Truncate(Integer) uses fluent syntax, but the System operator Truncate(Decimal) is not marked as fluent.");

        library.statements.Single(d => d.name == "callsConflict").expression.Should().BeOfType<Truncate>();
    }

    [TestMethod]
    public void A_Fluent_Call_Without_An_Applicable_Overload_Is_Reported()
    {
        var library = Toolkit(Library("S", "String"), Library("D", "Date")).MakeLibrary("""
            library Caller version '1.0.0'

            include S version '1.0.0'
            include D version '1.0.0'

            define callsConflict: 1.Conflict()
            """,
            "Could not resolve call to Conflict(Integer).");

        CallsConflict(library).libraryName.Should().BeNull();
    }

    [TestMethod]
    public void A_Fluent_Function_Called_Without_Fluent_Syntax_Through_Its_Library_Is_Reported()
    {
        var library = Toolkit(Library("Bar", "Integer")).MakeLibrary("""
            library Caller version '1.0.0'

            include Bar version '1.0.0'

            define callsConflict: Bar.Conflict(1)
            """,
            "Function Conflict(Integer) is a fluent function and can only be invoked with fluent syntax.");

        CallsConflict(library).libraryName.Should().Be("Bar");
    }

    [TestMethod]
    public void A_Fluent_Function_Called_Without_Fluent_Syntax_In_Its_Own_Library_Is_Reported()
    {
        var library = Toolkit().MakeLibrary("""
            library Bar version '1.0.0'

            define fluent function Conflict(x Integer): 'Bar'

            define callsConflict: Conflict(1)
            """,
            "Function Conflict(Integer) is a fluent function and can only be invoked with fluent syntax.");

        CallsConflict(library).libraryName.Should().BeNull();
    }

    [TestMethod]
    public void An_Overloaded_Fluent_Function_Called_Without_Fluent_Syntax_Is_Reported()
    {
        var library = Toolkit().MakeLibrary("""
            library Bar version '1.0.0'

            define fluent function Conflict(x Integer): 'Integer'
            define fluent function Conflict(x String): 'String'

            define callsConflict: Conflict('a')
            """,
            "Function Conflict(String) is a fluent function and can only be invoked with fluent syntax.");

        CallsConflict(library).operand.Should().ContainSingle().Which.Should().BeOfType<Literal>();
    }

    [DataTestMethod]
    [DataRow("Mixed(1)", "Function Mixed(Integer) is a fluent function and can only be invoked with fluent syntax.")]
    [DataRow("Mixed('a')", null)]
    public void Only_The_Fluent_Overload_Of_A_Function_Requires_Fluent_Syntax(string call, string? expectedError)
    {
        var library = Toolkit().MakeLibrary($$"""
            library Bar version '1.0.0'

            define fluent function Mixed(x Integer): 'fluent'
            define function Mixed(x String): 'not fluent'

            define callsConflict: {{call}}
            """,
            expectedError is null ? [] : [expectedError]);

        CallsConflict(library).name.Should().Be("Mixed");
    }

    [TestMethod]
    public void A_Fluent_Function_Called_Before_Its_Definition_Without_Fluent_Syntax_Is_Reported()
    {
        Toolkit().MakeLibrary("""
            library Bar version '1.0.0'

            define callsConflict: Conflict(1)

            define fluent function Conflict(x Integer): 'Bar'
            """,
            "Function Conflict(Integer) is a fluent function and can only be invoked with fluent syntax.");
    }

    [DataTestMethod]
    [DataRow("Conflict('a')", false, "Could not resolve call to Conflict(String).")]
    [DataRow("Conflict('a')", true, "Could not resolve call to Conflict(String).")]
    [DataRow("Bar.Conflict()", false, "Could not resolve call to Conflict().")]
    public void A_Call_To_A_Fluent_Function_Without_An_Applicable_Signature_Is_Only_Reported_As_Unresolved(string call, bool callFirst, string expectedError)
    {
        var definition = "define fluent function Conflict(x Integer): 'local'";
        var caller = $"define callsConflict: {call}";
        Toolkit(Library("Bar", "Integer")).MakeLibrary($$"""
            library Caller version '1.0.0'

            include Bar version '1.0.0'

            {{(callFirst ? caller : definition)}}

            {{(callFirst ? definition : caller)}}
            """,
            expectedError).statements.Single(d => d.name == "callsConflict").expression.GetErrors().Should().HaveCount(1);
    }

    [TestMethod]
    public void A_Call_With_Its_Own_Arguments_In_A_Sort_Is_Not_A_Call_On_The_Sorted_Element_And_Is_Reported()
    {
        // Conflict(1) does not apply to the sorted element and the argument together, so it is an ordinary call.
        Toolkit().MakeLibrary("""
            library Bar version '1.0.0'

            define fluent function Conflict(x Integer): 'Bar'

            define callsConflict: ({1, 2}) X sort by Conflict(1)
            """,
            "Function Conflict(Integer) is a fluent function and can only be invoked with fluent syntax.");
    }

    [TestMethod]
    public void A_Fluent_Function_On_The_Sorted_Element_In_Its_Own_Library_Is_Accepted()
    {
        var library = Toolkit().MakeLibrary("""
            library Bar version '1.0.0'

            define fluent function Conflict(x Integer): 'Bar'

            define callsConflict: ({1, 2}) X sort by Conflict()
            """);

        var sortBy = library.statements.Single(d => d.name == "callsConflict").expression.Should().BeOfType<Query>().Subject
                            .sort.by.Should().ContainSingle().Which.Should().BeOfType<ByExpression>().Subject;
        sortBy.expression.Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle().Which.Should().BeOfType<IdentifierRef>();
    }

    [TestMethod]
    public void A_Function_That_Is_Not_Fluent_Called_Without_Fluent_Syntax_Is_Accepted()
    {
        var library = Toolkit("""
            library Bar version '1.0.0'

            define function NotFluent(x Integer): 'Bar'
            """).MakeLibrary("""
            library Caller version '1.0.0'

            include Bar version '1.0.0'

            define function LocalNotFluent(x Integer): 'local'

            define callsConflict: Bar.NotFluent(1)
            define callsLocal: LocalNotFluent(1)
            """);

        CallsConflict(library).libraryName.Should().Be("Bar");
    }
}
