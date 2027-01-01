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
/// A definition marked private can only be referenced from the library that defines it. A reference to it from
/// another library, qualified by the include or, for a function, called fluently, is reported. A private function
/// is not a candidate for a call from another library that a public function applies to.
/// </summary>
[TestClass]
public class PrivateAccessTest
{
    private const string LibraryA = """
        library A version '1.0.0'

        codesystem "Public CS": 'http://example.org/public'
        private codesystem "Private CS": 'http://example.org/private'
        valueset "Public VS": 'http://example.org/vs/public'
        private valueset "Private VS": 'http://example.org/vs/private'
        code "Public Code": '1' from "Public CS"
        private code "Private Code": '2' from "Private CS"
        concept "Public Concept": { "Public Code" }
        private concept "Private Concept": { "Private Code" }
        parameter "Public Parameter" Integer default 1
        private parameter "Private Parameter" Integer default 2

        define "Public Expression": 1
        define private "Private Expression": 2
        define function "Public Function"(x Integer): x
        define private function "Private Function"(x Integer): x
        define fluent function "Public Fluent"(x Integer): x
        define private fluent function "Private Fluent"(x Integer): x

        define "Uses Private": "Private Expression" + "Private Parameter" + "Private Function"(1) + 1."Private Fluent"()
        define "Uses Private Terminology": Tuple { cs: "Private CS", vs: "Private VS", code: "Private Code", concept: "Private Concept" }
        """;

    private static string PrivateError(string identifier, string library = "A") =>
        $"Identifier {identifier} in library {library} is marked private and cannot be referenced from another library.";

    private static CqlToolkit Toolkit(params string[] includedLibraries)
    {
        var toolkit = new CqlToolkit(config: CqlToolkitConfig.Default);
        foreach (var cql in includedLibraries)
            toolkit.MakeLibrary(cql);
        return toolkit;
    }

    private static string Caller(string definition, string include = "include A version '1.0.0'") => $"""
        library Caller version '1.0.0'

        {include}

        {definition}
        """;

    private static Expression Expression(Library library) =>
        library.statements.Single(d => d.name == "ref").expression;

    [DataTestMethod]
    [DataRow("A.\"Private Expression\"", "Private Expression", typeof(ExpressionRef))]
    [DataRow("A.\"Private Parameter\"", "Private Parameter", typeof(ParameterRef))]
    [DataRow("A.\"Private CS\"", "Private CS", typeof(CodeSystemRef))]
    [DataRow("A.\"Private VS\"", "Private VS", typeof(ValueSetRef))]
    [DataRow("A.\"Private Code\"", "Private Code", typeof(CodeRef))]
    [DataRow("A.\"Private Concept\"", "Private Concept", typeof(ConceptRef))]
    [DataRow("A.\"Private Function\"(1)", "Private Function", typeof(FunctionRef))]
    [DataRow("1.\"Private Fluent\"()", "Private Fluent", typeof(FunctionRef))]
    public void A_Private_Definition_Of_An_Include_Is_Reported(string reference, string identifier, Type refType)
    {
        var library = Toolkit(LibraryA).MakeLibrary(Caller($"define ref: {reference}"), PrivateError(identifier));

        Expression(library).Should().BeOfType(refType);
    }

    [DataTestMethod]
    [DataRow("A.\"Public Expression\"")]
    [DataRow("A.\"Public Parameter\"")]
    [DataRow("A.\"Public CS\"")]
    [DataRow("A.\"Public VS\"")]
    [DataRow("A.\"Public Code\"")]
    [DataRow("A.\"Public Concept\"")]
    [DataRow("A.\"Public Function\"(1)")]
    [DataRow("1.\"Public Fluent\"()")]
    [DataRow("A.\"Uses Private\"")]
    [DataRow("A.\"Uses Private Terminology\"")]
    public void A_Public_Definition_Of_An_Include_Is_Accepted_Even_When_It_Uses_Private_Ones(string reference)
    {
        Toolkit(LibraryA).MakeLibrary(Caller($"define ref: {reference}"));
    }

    [TestMethod]
    public void Private_Definitions_Are_Accepted_In_The_Library_That_Defines_Them()
    {
        var library = Toolkit().MakeLibrary(LibraryA);

        library.statements.Should().Contain(d => d.name == "Uses Private");
    }

    [TestMethod]
    public void A_Private_Fluent_Function_In_An_Earlier_Include_Is_Skipped_For_A_Public_One_In_A_Later_Include()
    {
        var library = Toolkit(
                "library B version '1.0.0'\n\ndefine private fluent function g(x Integer): 'B'",
                "library C version '1.0.0'\n\ndefine fluent function g(x Integer): 'C'")
            .MakeLibrary("""
                library Caller version '1.0.0'

                include B version '1.0.0'
                include C version '1.0.0'

                define ref: 1.g()
                """);

        Expression(library).Should().BeOfType<FunctionRef>().Which.libraryName.Should().Be("C");
    }

    [TestMethod]
    public void A_Private_Fluent_Function_Is_Reported_When_No_Include_Has_A_Public_One_That_Applies()
    {
        var library = Toolkit(
                "library B version '1.0.0'\n\ndefine private fluent function g(x Integer): 'B'",
                "library C version '1.0.0'\n\ndefine fluent function g(x String): 'C'")
            .MakeLibrary("""
                library Caller version '1.0.0'

                include B version '1.0.0'
                include C version '1.0.0'

                define ref: 1.g()
                """,
                PrivateError("g", "B"));

        Expression(library).Should().BeOfType<FunctionRef>().Which.libraryName.Should().Be("B");
    }

    [DataTestMethod]
    [DataRow("A.\"Mixed\"(1)", null)]
    [DataRow("A.\"Mixed\"('a')", "Mixed")]
    [DataRow("1.\"Mixed\"()", null)]
    [DataRow("'a'.\"Mixed\"()", "Mixed")]
    public void Only_The_Private_Overload_Of_A_Function_Is_Reported(string call, string? privateIdentifier)
    {
        var toolkit = Toolkit("""
                library A version '1.0.0'

                define fluent function "Mixed"(x Integer): 'public'
                define private fluent function "Mixed"(x String): 'private'
                """);

        // A qualified call to a fluent function is reported for that too, unless the function is private.
        string[] expected = (privateIdentifier, call.StartsWith("A.")) switch
        {
            ({ } identifier, _) => [PrivateError(identifier)],
            (null, true) => ["Function Mixed(Integer) is a fluent function and can only be invoked with fluent syntax."],
            (null, false) => [],
        };
        toolkit.MakeLibrary(Caller($"define ref: {call}"), expected);
    }

    [TestMethod]
    public void A_Private_Fluent_Function_Called_Without_Fluent_Syntax_Is_Only_Reported_As_Private()
    {
        Toolkit(LibraryA).MakeLibrary(Caller("define ref: A.\"Private Fluent\"(1)"), PrivateError("Private Fluent"));
    }

    [DataTestMethod]
    [DataRow("A.F(1)", "Function F(Integer) is a fluent function and can only be invoked with fluent syntax.")]
    [DataRow("1.F()", null)]
    public void A_Private_Overload_That_Matches_Better_Is_Passed_Over_For_A_Public_One(string call, string? error)
    {
        // Only the public functions of an include are candidates: the public function that applies through a
        // conversion is called, not the private exact match.
        var library = Toolkit("""
                library A version '1.0.0'

                define fluent function F(x Decimal): 'public'
                define private fluent function F(x Integer): 'private'
                """)
            .MakeLibrary(Caller($"define ref: {call}"), error is null ? [] : [error]);

        Expression(library).Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle().Which.Should().BeOfType<ToDecimal>();
    }

    [TestMethod]
    public void A_Private_Fluent_Function_Of_An_Include_On_The_Sorted_Element_Is_Reported()
    {
        Toolkit(LibraryA).MakeLibrary(Caller("define ref: ({1, 2}) X sort by \"Private Fluent\"()"), PrivateError("Private Fluent"));
    }

    [DataTestMethod]
    [DataRow("define function ref(X Integer): X.\"Private Fluent\"()", typeof(OperandRef))]
    [DataRow("define ref: ({1}) X return X.\"Private Fluent\"()", typeof(AliasRef))]
    [DataRow("define ref: ({1}) Q let X: 1 return X.\"Private Fluent\"()", typeof(QueryLetRef))]
    public void The_Error_Names_The_Library_Of_A_Fluent_Function_When_Its_Alias_Is_Hidden(string definition, Type targetType)
    {
        var library = Toolkit(LibraryA).MakeLibrary(Caller(definition, "include A version '1.0.0' called X"),
            PrivateError("Private Fluent"));

        // X is the operand, alias or let, so the call is a fluent call on it into the include.
        var expression = library.statements.Single(d => d.name == "ref").expression;
        var functionRef = expression is Query query ? query.@return.expression : expression;
        functionRef.Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle().Which.Should().BeOfType(targetType);
    }

    [DataTestMethod]
    [DataRow("define ref: Alias.\"Private Expression\"", "Private Expression")]
    [DataRow("define ref: Alias.\"Private Parameter\"", "Private Parameter")]
    [DataRow("define ref: Alias.\"Private CS\"", "Private CS")]
    [DataRow("define ref: Alias.\"Private Function\"(1)", "Private Function")]
    [DataRow("define ref: 1.\"Private Fluent\"()", "Private Fluent")]
    [DataRow("define ref: ({1, 2}) X sort by \"Private Fluent\"()", "Private Fluent")]
    [DataRow("code \"Local Code\": '1' from Alias.\"Private CS\"", "Private CS")]
    [DataRow("valueset \"Local VS\": 'http://example.org/vs/local' codesystems { Alias.\"Private CS\" }", "Private CS")]
    [DataRow("concept \"Local Concept\": { Alias.\"Private Code\" }", "Private Code")]
    public void The_Error_Names_The_Library_And_Not_Its_Alias(string definition, string identifier)
    {
        // A call in method syntax writes no alias, so the name of the library is the one that every error can give. The
        // reference translator names the alias for a definition that is not a function.
        Toolkit(LibraryA).MakeLibrary(Caller(definition, "include A version '1.0.0' called Alias"), PrivateError(identifier));
    }

    // In a sort, a call on the sorted element that a private function of an include takes as well as a public one calls the
    // public one, and one that two public functions take as well is ambiguous over those two.
    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_Tie_With_A_Private_Fluent_Function_On_The_Sorted_Element_Calls_The_Public_One(bool reversed)
    {
        string[] functions =
        [
            "define private fluent function F(x Decimal): 1",
            "define fluent function F(x Long): 2",
            "define fluent function F(x String): 3",
        ];
        var included = $"library A version '1.0.0'\n\n{string.Join('\n', reversed ? functions.Reverse() : functions)}";

        Toolkit(included).MakeLibrary(Caller("define ref: ({1, 2}) X sort by F()"));

        Toolkit(included).MakeLibrary(Caller("define ref: ({null, null}) X sort by F()"),
            TestHelpers.AmbiguousCall("F(Any)", "F(Long)", "F(String)"));
    }

    [TestMethod]
    public void A_Private_Value_Set_In_A_Retrieve_Is_Reported()
    {
        Toolkit(LibraryA).MakeLibrary("""
            library Caller version '1.0.0'

            using FHIR version '4.0.1'

            include A version '1.0.0'

            context Patient

            define ref: [Condition: A."Private VS"]
            """,
            PrivateError("Private VS"));
    }

    [DataTestMethod]
    [DataRow("code \"Local Code\": '1' from A.\"Private CS\"", "Private CS")]
    [DataRow("valueset \"Local VS\": 'http://example.org/vs/local' codesystems { A.\"Private CS\" }", "Private CS")]
    [DataRow("concept \"Local Concept\": { A.\"Private Code\" }", "Private Code")]
    [DataRow("code \"Local Code\": '1' from A.\"Public CS\"", null)]
    [DataRow("concept \"Local Concept\": { A.\"Public Code\" }", null)]
    public void A_Private_Code_System_Or_Code_In_A_Terminology_Definition_Is_Reported(string definition, string? identifier)
    {
        Toolkit(LibraryA).MakeLibrary(Caller(definition), identifier is null ? [] : [PrivateError(identifier)]);
    }

    [DataTestMethod]
    [DataRow("A.\"Private Expression\"", "Private Expression")]
    [DataRow("A.\"Private Parameter\"", "Private Parameter")]
    [DataRow("A.\"Private CS\"", "Private CS")]
    [DataRow("A.\"Private VS\"", "Private VS")]
    [DataRow("A.\"Private Code\"", "Private Code")]
    [DataRow("A.\"Private Concept\"", "Private Concept")]
    [DataRow("A.\"Private Function\"(1)", "Private Function")]
    [DataRow("1.\"Private Fluent\"()", "Private Fluent")]
    [DataRow("A.\"Public Expression\"", null)]
    [DataRow("1.\"Public Fluent\"()", null)]
    public void A_Private_Definition_Of_An_Include_Available_Only_As_Elm_Is_Reported(string reference, string? identifier)
    {
        // The ELM is read back from its JSON, so the access levels are those the ELM declares.
        var elm = Toolkit().MakeLibrary(LibraryA).SerializeToJson();

        new CqlToolkit(config: CqlToolkitConfig.Default)
            .AddReferenceLibraries([Library.ParseFromJson(elm)])
            .MakeLibrary(Caller($"define ref: {reference}"), identifier is null ? [] : [PrivateError(identifier)]);
    }
}
