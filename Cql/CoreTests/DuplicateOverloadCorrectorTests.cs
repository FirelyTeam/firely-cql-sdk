/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.RegularExpressions;
using System.Xml;
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Extensions;
using Hl7.Cql.Compiler;
using Hl7.Cql.Compiler.Preprocessing;
using Hl7.Cql.Elm;
using Hl7.Cql.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoreTests;

/// <summary>
/// Two functions of a library with the same name and operand types, as the ELM of QICore-based CQL has when two
/// overloads differ only by a profile of the same resource.
/// </summary>
[TestClass]
public class DuplicateOverloadCorrectorTests
{
    private const string LibraryIdentifier = "ProfileErasedOverloadsTest-1.0.0";

    private static readonly FileInfo FhirHelpersFile = new(Path.Combine("Input", "ELM", "HL7", "FHIRHelpers-4.0.1.json"));
    private static readonly FileInfo FixtureFile = new(Path.Combine("Input", "ELM", "Test", $"{LibraryIdentifier}.json"));

    private static Library Fixture() => Library.LoadFromJson(FixtureFile);

    private static void Fix(Library library) =>
        new DuplicateOverloadCorrector(NullLogger<DuplicateOverloadCorrector>.Instance).Fix(library);

    private static void TypeOperandAsObservation(FunctionDef function)
    {
        var observation = new NamedTypeSpecifier { name = new XmlQualifiedName("Observation", "http://hl7.org/fhir") };
        var operand = function.operand[0];
        operand.operandTypeSpecifier = observation;
        operand.resultTypeSpecifier = observation;
        operand.resultTypeName = observation.name;
    }

    private static FunctionDef[] Functions(Library library, string name) =>
        library.statements.OfType<FunctionDef>().Where(f => f.name == name).ToArray();

    [TestMethod]
    public void ProfileErasedOverloads_CompileToOneFunctionPerName()
    {
        var toolkit = new ElmToolkit()
                      .AddElmFiles([FhirHelpersFile, FixtureFile])
                      .CompileToAssemblies();

        var cSharp = toolkit.GetElmToCSharpResults()
                            .Single(result => result.libraryIdentifier.ToString() == LibraryIdentifier)
                            .cSharp;
        toolkit.GetElmToAssemblyResults()
               .Should().Contain(result => result.libraryIdentifier.ToString() == LibraryIdentifier);

        Regex.Matches(cSharp, @"\bisCommunity\(").Count.Should().Be(1, cSharp);
        Regex.Matches(cSharp, @"\bisDischarge\(").Count.Should().Be(1, cSharp);
    }

    [TestMethod]
    public void SameSignatureAndBody_KeepsTheFirstInItsPlace()
    {
        var library = Fixture();
        var firstCommunity = Functions(library, "isCommunity")[0];
        var firstDischarge = Functions(library, "isDischarge")[0];

        Fix(library);

        library.statements.Select(s => s.name).Should().Equal("Patient", "isCommunity", "isDischarge");
        Functions(library, "isCommunity").Should().ContainSingle().Which.Should().BeSameAs(firstCommunity);
        Functions(library, "isDischarge").Should().ContainSingle().Which.Should().BeSameAs(firstDischarge);
    }

    [TestMethod]
    public void SameSignatureAndBody_AmongOtherOverloads_KeepsTheOtherOverloads()
    {
        var library = Fixture();
        var otherOverload = Functions(Fixture(), "isCommunity")[0];
        TypeOperandAsObservation(otherOverload);
        library.statements = [otherOverload, .. library.statements];

        Fix(library);

        Functions(library, "isCommunity").Should().HaveCount(2)
                                        .And.Subject.First().Should().BeSameAs(otherOverload);
    }

    [TestMethod]
    public void SameSignatureAndDifferentBody_IsAnErrorNamingBothFunctions()
    {
        var library = Fixture();
        var dischargeBody = Functions(Fixture(), "isDischarge")[0].expression;
        var secondCommunity = Functions(library, "isCommunity")[1];
        secondCommunity.expression = dischargeBody;

        var fix = () => Fix(library);

        var error = fix.Should().Throw<CqlException<LibraryHasConflictingOverloads>>().Which.Error;
        error.First.Should().BeSameAs(Functions(library, "isCommunity")[0]);
        error.Second.Should().BeSameAs(secondCommunity);
        error.GetMessage().Should().Contain(error.First.locator!).And.Contain(error.Second.locator!);
    }

    [TestMethod]
    public void DifferentSignatures_ChangeNothing()
    {
        var library = Fixture();
        TypeOperandAsObservation(Functions(library, "isCommunity")[1]);
        TypeOperandAsObservation(Functions(library, "isDischarge")[1]);
        var statements = library.statements;

        Fix(library);

        library.statements.Should().BeSameAs(statements);
    }
}
