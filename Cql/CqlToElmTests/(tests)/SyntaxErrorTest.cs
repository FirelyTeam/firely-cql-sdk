/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// CQL with a syntax error translates to a library that reports the error at the input the parser could not read, and
/// holds no definitions. The translator does not throw.
/// </summary>
[TestClass]
public class SyntaxErrorTest
{
    private static Library Translate(CqlLibraryString cql)
    {
        var toolkit = new CqlToolkit(config: CqlToolkitConfig.Default);
        Library? library = null;
        var translate = () => library = toolkit.AddCqlLibraries([cql]).TranslateToElm().ArtifactsById[cql].ResultElmLibrary;
        translate.Should().NotThrow();
        return library!;
    }

    private static Library Translate(string cql) => Translate(CqlLibraryString.Parse(cql));

    private static string WithDefinition(string definition) => $"""
        library SyntaxError version '1.0.0'

        {definition}
        """;

    [DataTestMethod]
    [DataRow("define T: Tuple()", 16, "Syntax error: mismatched input '(' expecting '{'")]
    [DataRow("define T: Interval(1, 2, true, true)", 24, "Syntax error: no viable alternative at input '2,'")]
    [DataRow("define T: List(1)", 15, "Syntax error: mismatched input '(' expecting {'{', '<'}")]
    public void A_Selector_Called_As_A_Function_Is_A_Located_Syntax_Error(string definition, int startChar, string message)
    {
        var library = Translate(WithDefinition(definition));

        var error = library.GetErrors().First();
        error.message.Should().Be(message);
        error.errorType.Should().Be(ErrorType.syntax);
        error.errorSeverity.Should().Be(ErrorSeverity.error);
        (error.startLine, error.startChar).Should().Be((3, startChar));
        error.endLineSpecified.Should().BeTrue();
        library.statements.Should().BeEmpty();
        library.identifier.id.Should().Be("SyntaxError");
    }

    /// <summary>
    /// Malformed CQL of every shape gives syntax errors, each with a position, and no exception.
    /// </summary>
    [DataTestMethod]
    [DataRow("define T: (1")]
    [DataRow("define T: 1)")]
    [DataRow("define T: ((1 + 2)")]
    [DataRow("define T: Interval[1")]
    [DataRow("define T: {1, 2")]
    [DataRow("define T: List<Integer>(1)")]
    [DataRow("define T: Tuple { a: }")]
    [DataRow("define T: Tuple[a: 1]")]
    [DataRow("define T: Interval{1, 2}")]
    [DataRow("define T: List[1, 2]")]
    [DataRow("define T: Code '1' from")]
    [DataRow("define T: 1 +")]
    [DataRow("define T: if true then 1")]
    [DataRow("define T: from")]
    [DataRow("define T:")]
    [DataRow("define T")]
    [DataRow("define")]
    [DataRow("define function F(x Integer):")]
    [DataRow("define function F(x Integer")]
    [DataRow("define T: 'unterminated")]
    [DataRow("define T: 1 # 2")]
    [DataRow("define T: 1\ndefine U: ) \ndefine V: 2")]
    [DataRow("using")]
    [DataRow("include")]
    [DataRow("parameter P Integer default")]
    [DataRow("context")]
    [DataRow("foo bar baz")]
    public void Malformed_Cql_Gives_Located_Syntax_Errors(string definition)
    {
        var library = Translate(WithDefinition(definition));

        var errors = library.GetErrors();
        errors.Should().NotBeEmpty();
        errors.Should().OnlyContain(e => e.errorType == ErrorType.syntax && e.startLineSpecified && e.startCharSpecified);
        library.statements.Should().BeEmpty();
    }

    [TestMethod]
    public void Every_Syntax_Error_Is_Reported()
    {
        var library = Translate(WithDefinition("define T: (1\ndefine U: 2)"));

        library.GetErrors().Select(e => e.startLine).Should().HaveCountGreaterThan(1).And.Contain(4);
    }

    [TestMethod]
    public void A_Character_The_Lexer_Cannot_Read_Is_Located_At_That_Character()
    {
        var library = Translate(WithDefinition("define T: 1 # 2"));

        var error = library.GetErrors().First();
        error.message.Should().StartWith("Syntax error: token recognition error");
        (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((3, 13, 3, 13));
    }

    [TestMethod]
    public void A_Syntax_Error_At_The_End_Of_The_Input_Is_Located_There()
    {
        var library = Translate(WithDefinition("define T: 1 +"));

        var error = library.GetErrors().Single();
        error.message.Should().StartWith("Syntax error: mismatched input '<EOF>'");
        (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((3, 14, 3, 14));
    }

    [TestMethod]
    public void A_Library_With_A_Broken_Declaration_Is_Named_As_It_Was_Added()
    {
        var identifier = CqlVersionedLibraryIdentifier.ParseFromIdentifierAndVersion("Broken", "1.0.0");
        var library = Translate(CqlLibraryString.FromIdentifierAndString(identifier, "library Broken version\n\ndefine T: 1"));

        library.GetErrors().Should().NotBeEmpty().And.OnlyContain(e => e.errorType == ErrorType.syntax);
        (library.identifier.id, library.identifier.version).Should().Be(("Broken", "1.0.0"));
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("define T: 1")]
    public void A_Library_Without_A_Declaration_Is_Named_As_It_Was_Added(string cql)
    {
        var identifier = CqlVersionedLibraryIdentifier.ParseFromIdentifierAndVersion("Anonymous", "1.0.0");
        var library = Translate(CqlLibraryString.FromIdentifierAndString(identifier, cql));

        library.ShouldSucceed();
        (library.identifier.id, library.identifier.version).Should().Be(("Anonymous", "1.0.0"));
    }

    [TestMethod]
    public void A_Library_That_Includes_A_Library_With_A_Syntax_Error_Translates()
    {
        var toolkit = new CqlToolkit(config: CqlToolkitConfig.Default);
        var included = CqlLibraryString.Parse("library Included version '1.0.0'\n\ndefine T: Tuple()");
        var including = CqlLibraryString.Parse("library Including version '1.0.0'\n\ninclude Included version '1.0.0'\n\ndefine U: Included.T");

        var translate = () => toolkit.AddCqlLibraries([included, including]).TranslateToElm();

        translate.Should().NotThrow();
        toolkit.ArtifactsById[included].ResultElmLibrary!.GetErrors().Should().ContainSingle(e => e.errorType == ErrorType.syntax);
        var errors = toolkit.ArtifactsById[including].ResultElmLibrary!.GetErrors();
        errors.Should().NotBeEmpty().And.OnlyContain(e => e.startLineSpecified);
    }

    [TestMethod]
    public void The_Converter_Reports_A_Syntax_Error()
    {
        var toolkit = new CqlToolkit(config: CqlToolkitConfig.Default);

        var library = toolkit.GetCqlToElmConverter().ConvertLibrary(WithDefinition("define T: List(1)"));

        library.GetErrors().Should().NotBeEmpty().And.OnlyContain(e => e.errorType == ErrorType.syntax && e.startLineSpecified);
    }
}
