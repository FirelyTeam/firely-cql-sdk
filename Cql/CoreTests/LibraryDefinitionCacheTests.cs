/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Xml;
using Hl7.Cql.Compiler;
using Hl7.Cql.Elm;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Packaging;

namespace CoreTests;

/// <summary>
/// The definition cache over libraries that were not preprocessed, whose ELM can declare two functions with the same
/// name and operand types, as QICore-based CQL does when two overloads differ only by a profile of the same resource.
/// </summary>
[TestClass]
public class LibraryDefinitionCacheTests
{
    private static readonly FileInfo FhirHelpersFile = new(Path.Combine("Input", "ELM", "HL7", "FHIRHelpers-4.0.1.json"));
    private static readonly FileInfo FixtureFile = new(Path.Combine("Input", "ELM", "Test", "ProfileErasedOverloadsTest-1.0.0.json"));

    private static Library Fixture() => Library.LoadFromJson(FixtureFile);

    private static LibraryDefinitionCache Definitions(Library library) =>
        new LibrarySetWithDefinitions(new LibrarySet(Library.LoadFromJson(FhirHelpersFile), library)).Definitions;

    private static IFunctionElement Resolve(Library library, string name)
    {
        Definitions(library).TryResolveDefinition<IFunctionElement>(library, name, null, out var function).Should().BeTrue();
        return function!;
    }

    private static FunctionDef[] Functions(Library library, string name) =>
        library.statements.OfType<FunctionDef>().Where(f => f.name == name).ToArray();

    [TestMethod]
    public void SameSignatureAndBody_ResolvesToTheFirstFunctionAndLeavesTheLibraryAsItIs()
    {
        var library = Fixture();
        var statements = library.statements.ToArray();
        var firstCommunity = Functions(library, "isCommunity")[0];
        var firstDischarge = Functions(library, "isDischarge")[0];

        Resolve(library, "isCommunity").Should().BeSameAs(firstCommunity);
        Resolve(library, "isDischarge").Should().BeSameAs(firstDischarge);
        library.statements.Should().Equal(statements);
    }

    [TestMethod]
    public void SameSignatureAndBody_AmongOtherOverloads_KeepsTheOtherOverloads()
    {
        var library = Fixture();
        var otherOverload = Functions(Fixture(), "isCommunity")[0];
        var observation = new NamedTypeSpecifier { name = new XmlQualifiedName("{http://hl7.org/fhir}Observation") };
        otherOverload.operand[0].operandTypeSpecifier = observation;
        otherOverload.operand[0].resultTypeSpecifier = observation;
        otherOverload.operand[0].resultTypeName = observation.name;
        library.statements = [otherOverload, .. library.statements];

        var group = Resolve(library, "isCommunity").Should().BeOfType<OverloadedFunctionDef>().Subject;

        group.Functions.Should().Equal(otherOverload, Functions(library, "isCommunity")[1]);
    }

    [TestMethod]
    public void SameSignatureAndBody_InALibraryWithARetrieveByValueSet_GivesItsDataRequirements()
    {
        var library = Fixture();
        library.valueSets = [new ValueSetDef { name = "Medications", id = "http://example.org/ValueSet/medications" }];
        var retrieve = new Retrieve
        {
            dataType = new XmlQualifiedName("{http://hl7.org/fhir}MedicationRequest"),
            codeProperty = "medication",
            codes = new ValueSetRef { name = "Medications" },
        };
        library.statements = [.. library.statements, new ExpressionDef { name = "Medication Requests", context = "Patient", expression = retrieve }];
        var librarySet = new LibrarySet(Library.LoadFromJson(FhirHelpersFile), library);

        var requirements = new DataRequirementsAnalyzer(librarySet, library).Analyze();

        requirements.Should().ContainSingle(requirement => requirement.Type == Hl7.Fhir.Model.FHIRAllTypes.MedicationRequest)
            .Which.CodeFilter.Should().ContainSingle()
            .Which.ValueSet.Should().Be("http://example.org/ValueSet/medications");
    }

    [TestMethod]
    public void SameSignatureAndDifferentBody_IsAnErrorNamingBothFunctions()
    {
        var library = Fixture();
        var secondCommunity = Functions(library, "isCommunity")[1];
        secondCommunity.expression = Functions(Fixture(), "isDischarge")[0].expression;

        var resolve = () => Resolve(library, "isCommunity");

        var error = resolve.Should().Throw<CqlException<LibraryHasConflictingOverloads>>().Which.Error;
        error.First.Should().BeSameAs(Functions(library, "isCommunity")[0]);
        error.Second.Should().BeSameAs(secondCommunity);
        error.Difference.Should().Be(OverloadDifference.Body);
    }
}
