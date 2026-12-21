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
        error.Difference.Should().Be(OverloadDifference.Body);
        error.GetMessage().Should().Contain("different body")
             .And.Contain(error.First.locator!).And.Contain(error.Second.locator!);
    }

    [TestMethod]
    public void DifferentLocalIdsAndAnnotations_StillCollapse()
    {
        // The Java translator gives every element its own localId and, with annotations on, the CQL text it came
        // from; that text names the profile, so it differs between the two functions.
        var library = Fixture();
        var nextLocalId = 1000;
        foreach (var function in Functions(library, "isCommunity"))
        {
            var profile = nextLocalId == 1000 ? "MedicationRequest" : "MedicationNotRequested";
            WalkElements(function, element =>
            {
                element.localId = (nextLocalId++).ToString();
                element.annotation = [new Annotation { s = new Narrative { Text = [$"isCommunity(medicationRequest {profile})"] } }];
            });
        }

        Fix(library);

        Functions(library, "isCommunity").Should().ContainSingle();
    }

    [TestMethod]
    public void DifferentOperandNames_StillCollapse()
    {
        var library = Fixture();
        var second = Functions(library, "isCommunity")[1];
        WalkElements(second.expression, element =>
        {
            if (element is OperandRef operandRef && operandRef.name == second.operand[0].name)
                operandRef.name = "notRequested";
        });
        second.operand[0].name = "notRequested";

        Fix(library);

        Functions(library, "isCommunity").Should().ContainSingle();
    }

    [TestMethod]
    public void OperandTypedByNameInsteadOfSpecifier_StillCollapses()
    {
        var library = Fixture();
        var operand = Functions(library, "isCommunity")[1].operand[0];
        operand.operandType = ((NamedTypeSpecifier)operand.operandTypeSpecifier).name;
        operand.operandTypeSpecifier = null!;

        Fix(library);

        Functions(library, "isCommunity").Should().ContainSingle();
    }

    [TestMethod]
    [DataRow(nameof(OverloadDifference.AccessLevel), "access level")]
    [DataRow(nameof(OverloadDifference.Context), "context")]
    [DataRow(nameof(OverloadDifference.Fluent), "fluentness")]
    [DataRow(nameof(OverloadDifference.External), "external flag")]
    [DataRow(nameof(OverloadDifference.ResultType), "result type")]
    public void SameBodyButOtherDifference_IsAnErrorNamingIt(string differenceName, string text)
    {
        var difference = Enum.Parse<OverloadDifference>(differenceName);
        var library = Fixture();
        var second = Functions(library, "isCommunity")[1];
        switch (difference)
        {
            case OverloadDifference.AccessLevel: second.accessLevel = AccessModifier.Private; break;
            case OverloadDifference.Context: second.context = "Unfiltered"; break;
            case OverloadDifference.Fluent: second.fluent = false; break;
            case OverloadDifference.External: second.external = true; break;
            case OverloadDifference.ResultType:
                second.resultTypeSpecifier = SystemTypes.IntegerType;
                second.resultTypeName = SystemTypes.IntegerType.name;
                break;
        }

        var fix = () => Fix(library);

        var error = fix.Should().Throw<CqlException<LibraryHasConflictingOverloads>>().Which.Error;
        error.Difference.Should().Be(difference);
        error.GetMessage().Should().Contain($"different {text}");
    }

    [TestMethod]
    public void ConflictAfterACollapsedPair_IsAnErrorNamingTheFirstAndTheConflictingFunction()
    {
        var library = Fixture();
        var first = Functions(library, "isCommunity")[0];
        var third = Functions(Fixture(), "isCommunity")[1];
        third.expression = Functions(Fixture(), "isDischarge")[0].expression;
        library.statements = [.. library.statements, third];

        var fix = () => Fix(library);

        var error = fix.Should().Throw<CqlException<LibraryHasConflictingOverloads>>().Which.Error;
        error.First.Should().BeSameAs(first);
        error.Second.Should().BeSameAs(third);
    }

    [TestMethod]
    public void DifferentTags_CollapseKeepingTheFirstFunctionsTags()
    {
        var library = Fixture();
        var functions = Functions(library, "isCommunity");
        functions[0].annotation = [new Annotation { t = [new Tag { name = "description", value = "first" }] }];
        functions[1].annotation = [new Annotation { t = [new Tag { name = "description", value = "second" }] }];

        Fix(library);

        Functions(library, "isCommunity").Should().ContainSingle().Which.Should().BeSameAs(functions[0]);
    }

    [TestMethod]
    public void SecondRun_ChangesNothing()
    {
        var library = Fixture();
        Fix(library);
        var statements = library.statements;

        Fix(library);

        library.statements.Should().BeSameAs(statements);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Included library first")]
    [DataRow(true, DisplayName = "Including library first")]
    public void CallFromAnIncludingLibrary_Compiles(bool includingLibraryFirst)
    {
        var fixture = Fixture();
        var including = IncludingLibrary(fixture);
        var fhirHelpers = Library.LoadFromJson(FhirHelpersFile);
        Library[] libraries = includingLibraryFirst ? [including, fhirHelpers, fixture] : [fhirHelpers, fixture, including];

        var toolkit = new ElmToolkit().AddElmLibraries(libraries).CompileToAssemblies();

        toolkit.GetElmToAssemblyResults()
               .Should().Contain(result => result.libraryIdentifier.ToString() == "CallsProfileErasedOverloads-1.0.0");
        toolkit.GetElmToCSharpResults()
               .Single(result => result.libraryIdentifier.ToString() == "CallsProfileErasedOverloads-1.0.0")
               .cSharp.Should().Contain("isCommunity(");
    }

    private static Library IncludingLibrary(Library included)
    {
        var medicationRequest = (NamedTypeSpecifier)Functions(included, "isCommunity")[0].operand[0].operandTypeSpecifier;
        return new Library
        {
            identifier = new VersionedIdentifier { id = "CallsProfileErasedOverloads", version = "1.0.0" },
            schemaIdentifier = included.schemaIdentifier,
            usings = included.usings,
            includes =
            [
                new IncludeDef { localIdentifier = "Common", path = included.identifier.id, version = included.identifier.version }
            ],
            statements =
            [
                new ExpressionDef
                {
                    name = "CommunityOfNothing",
                    context = "Patient",
                    resultTypeSpecifier = SystemTypes.BooleanType,
                    resultTypeName = SystemTypes.BooleanType.name,
                    expression = new FunctionRef
                    {
                        libraryName = "Common",
                        name = "isCommunity",
                        signature = [medicationRequest],
                        resultTypeSpecifier = SystemTypes.BooleanType,
                        resultTypeName = SystemTypes.BooleanType.name,
                        operand =
                        [
                            new As
                            {
                                operand = new Null(),
                                asTypeSpecifier = medicationRequest,
                                resultTypeSpecifier = medicationRequest,
                                resultTypeName = medicationRequest.name
                            }
                        ]
                    }
                }
            ]
        };
    }

    private static void WalkElements(object root, Action<Element> action) =>
        new ElmTreeWalker(node =>
        {
            if (node is Element element)
                action(element);
            return false;
        }).Start(root);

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
