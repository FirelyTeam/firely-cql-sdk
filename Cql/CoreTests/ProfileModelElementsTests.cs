/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Extensions;
using Hl7.Cql.Compiler;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;
using Hl7.Fhir.Model;
using ElmLibrary = Hl7.Cql.Elm.Library;

namespace CoreTests;

/// <summary>
/// A profile model (QICore, USCore) declares some elements otherwise than the FHIR model, whose .NET
/// classes hold the data: a repeating element constrained to one occurrence is declared single, an
/// element may have a type of its own that only the profile model knows, and a type name may mean
/// something else than it does in the FHIR model. A library that reads such an element compiles, and
/// the read gives what the profile model declares.
/// </summary>
[TestClass]
public class ProfileModelElementsTests
{
    private static readonly FileInfo ProfileModelFixture = new(Path.Combine("Input", "ELM", "Test", "ProfileModelElementsTest-1.0.0.json"));
    private static readonly FileInfo ProfileAndFhirModelFixture = new(Path.Combine("Input", "ELM", "Test", "ProfileAndFhirModelElementsTest-1.0.0.json"));
    private static readonly FileInfo FhirHelpersFile = new(Path.Combine(LibrarySetsDirs.DqmQiCore2025.ElmDir.FullName, "FHIRHelpers.json"));

    private const string VitalSignsProfile = "http://hl7.org/fhir/us/core/StructureDefinition/us-core-vital-signs";

    private static readonly List<LibrarySetInvoker> LibrarySetInvokers = [];

    [ClassCleanup]
    public static void Cleanup() => LibrarySetInvokers.ForEach(librarySetInvoker => librarySetInvoker.Dispose());

    [TestMethod]
    public void ElementConstrainedToOneOccurrence_ReadsTheOccurrence()
    {
        var bundle = BundleOf(CoverageWithPayors("coverage", "Organization/payor"));

        var payors = Invoke<IEnumerable<ResourceReference?>>("Coverage Payors", bundle);

        payors.Should().ContainSingle().Which!.Reference.Should().Be("Organization/payor");
    }

    [TestMethod]
    public void ElementConstrainedToOneOccurrence_InATuple_ReadsTheOccurrence()
    {
        var bundle = BundleOf(CoverageWithPayors("coverage", "Organization/payor"));

        var tuple = TuplesOf("Coverage Tuples", bundle).Should().ContainSingle().Subject;

        ElementOf<ResourceReference>(tuple, "payor")!.Reference.Should().Be("Organization/payor");
    }

    [TestMethod]
    public void ElementConstrainedToOneOccurrence_WithoutOccurrence_IsNull()
    {
        var bundle = BundleOf(CoverageWithPayors("coverage"));

        Invoke<IEnumerable<ResourceReference?>>("Coverage Payors", bundle).Should().ContainSingle().Which.Should().BeNull();
    }

    /// <summary>
    /// The instance does not conform to the profile. Which of the occurrences the profile's one
    /// element would be is undefined, so the read fails as a singleton from a longer list does.
    /// </summary>
    [TestMethod]
    public void ElementConstrainedToOneOccurrence_WithMoreOccurrences_IsAnError()
    {
        var bundle = BundleOf(CoverageWithPayors("coverage", "Organization/first", "Organization/second"));

        var read = () => Invoke<IEnumerable<ResourceReference?>>("Coverage Payors", bundle).ToList();

        read.Should().Throw<Exception>()
            .Which.GetBaseException().Should().BeOfType<CqlException<CqlSingletonFromMultipleElementsError>>();
    }

    /// <summary>
    /// The source is one of several resource types, and the element is read off the one that has it.
    /// </summary>
    [TestMethod]
    public void ElementConstrainedToOneOccurrence_OfOneOfTheSourceTypes_ReadsTheOccurrence()
    {
        var bundle = BundleOf(CoverageWithPayors("coverage", "Organization/payor"), new Patient { Id = "patient" });

        var payors = Invoke<IEnumerable<ResourceReference?>>("Coverage Or Patient Payors", bundle).ToList();

        payors.Should().HaveCount(2);
        payors.Should().ContainSingle(payor => payor != null).Which!.Reference.Should().Be("Organization/payor");
    }

    [TestMethod]
    public void ElementWithATypeOfTheProfileModel_ReadsTheDataType()
    {
        var patient = new Patient
        {
            Id = "patient",
            Telecom = [new ContactPoint(ContactPoint.ContactPointSystem.Phone, ContactPoint.ContactPointUse.Home, "555-0100")],
            Address = [new Address { City = "Amsterdam" }],
        };

        var tuple = TuplesOf("Patient Tuples", BundleOf(patient)).Should().ContainSingle().Subject;

        ElementOf<IEnumerable<ContactPoint>>(tuple, "telecom").Should().ContainSingle().Which.Value.Should().Be("555-0100");
        ElementOf<IEnumerable<Address>>(tuple, "address").Should().ContainSingle().Which.City.Should().Be("Amsterdam");
    }

    [TestMethod]
    public void StatusOfAVitalSignsProfile_InATuple_IsItsCode()
    {
        var bundle = BundleOf(VitalSigns("final", ObservationStatus.Final));

        var tuple = TuplesOf("Vital Signs Tuples", bundle).Should().ContainSingle().Subject;

        ElementOf<string>(tuple, "status").Should().Be("final");
    }

    [TestMethod]
    public void StatusOfAVitalSignsProfile_ComparesWithItsCode()
    {
        var bundle = BundleOf(
            VitalSigns("final", ObservationStatus.Final),
            VitalSigns("preliminary", ObservationStatus.Preliminary));

        var final = Invoke<IEnumerable<Observation>>("Final Vital Signs", bundle);

        final.Should().ContainSingle().Which.Id.Should().Be("final");
    }

    [TestMethod]
    public void StatusOfAVitalSignsProfile_IsItsCode()
    {
        var bundle = BundleOf(VitalSigns("final", ObservationStatus.Final));

        Invoke<IEnumerable<string>>("Vital Signs Statuses", bundle).Should().Equal("final");
    }

    [TestMethod]
    public void StatusOfAVitalSignsProfile_CastToItsType_IsItsCode()
    {
        var bundle = BundleOf(VitalSigns("final", ObservationStatus.Final));

        Invoke<IEnumerable<string>>("Vital Signs Cast Statuses", bundle).Should().Equal("final");
    }

    /// <summary>
    /// ELM may name the type of a cast with a type name where the fixture has a type specifier.
    /// </summary>
    [TestMethod]
    public void StatusOfAVitalSignsProfile_CastToItsTypeByName_IsItsCode()
    {
        var bundle = BundleOf(VitalSigns("final", ObservationStatus.Final));

        var statuses = Invoke<IEnumerable<string>>(ProfileModelFixture, "Vital Signs Cast Statuses", bundle, castByTypeName);

        statuses.Should().Equal("final");

        static void castByTypeName(Hl7.Cql.Elm.ExpressionDef definition)
        {
            var cast = (Hl7.Cql.Elm.As)((Hl7.Cql.Elm.Query)definition.expression).@return.expression;
            cast.asType = new(((Hl7.Cql.Elm.NamedTypeSpecifier)cast.asTypeSpecifier).name.Name);
            cast.asTypeSpecifier = null;
            cast.asType.Name.Should().Be("{http://hl7.org/fhir}Status");
        }
    }

    /// <summary>
    /// ELM does not say which model a type name is from. In a library that uses the FHIR model beside
    /// a profile model, <c>Status</c> is the FHIR model's.
    /// </summary>
    [TestMethod]
    public void StatusOfTheFhirModel_InALibraryThatAlsoUsesAProfileModel_IsTheFhirCode()
    {
        var bundle = BundleOf(new VerificationResult { Id = "verification", Status = VerificationResult.StatusCode.Validated });

        var statuses = Invoke<IEnumerable<Code<VerificationResult.StatusCode>>>(ProfileAndFhirModelFixture, "Verification Statuses", bundle);

        statuses.Should().ContainSingle().Which.Value.Should().Be(VerificationResult.StatusCode.Validated);
        Invoke<IEnumerable<string>>(ProfileAndFhirModelFixture, "Verification Status Codes", bundle).Should().Equal("validated");
    }

    /// <summary>
    /// The data extraction libraries of the QICore content return nearly every element of the resources
    /// they retrieve, the elements above among them.
    /// </summary>
    [TestMethod]
    [DataRow("NHSNAcuteCareHospitalMonthlyInitialPopulation1")]
    [DataRow("NHSNGlycemicControlHypoglycemiaInitialPopulation")]
    public void DataExtractionLibrary_CompilesToAnAssembly(string libraryName)
    {
        LibrarySet librarySet = new();
        librarySet.LoadLibraryAndDependencies(LibrarySetsDirs.DqmQiCore2025.ElmDir, libraryName);

        var assemblies = new ElmToolkit()
                         .AddElmLibraries(librarySet)
                         .CompileToAssemblies()
                         .GetElmToAssemblyResults()
                         .ToDictionary(result => result.Item1.ToString()!, result => result.Item4);

        assemblies.Keys.Should().Contain(libraryIdentifier => libraryIdentifier.StartsWith(libraryName + "-"));
        assemblies.Values.Should().NotContainNulls();
    }

    private static T Invoke<T>(string define, Bundle bundle) where T : class =>
        Invoke<T>(ProfileModelFixture, define, bundle);

    /// <summary>
    /// The result of <paramref name="define"/>, compiled on its own: of the fixture's definitions the
    /// library holds this one only, so that a definition that does not compile fails its own tests.
    /// </summary>
    private static T Invoke<T>(FileInfo fixture, string define, Bundle bundle, Action<Hl7.Cql.Elm.ExpressionDef>? rewrite = null) where T : class
    {
        var library = ElmLibrary.LoadFromJson(fixture);
        library.statements = [.. library.statements.Where(statement => statement.name == define || statement.name == "Patient")];
        library.statements.Should().Contain(statement => statement.name == define);
        rewrite?.Invoke(library.statements.Single(statement => statement.name == define));

        var librarySetInvoker = new ElmToolkit()
                                .AddElmLibraries(new LibrarySet("", ElmLibrary.LoadFromJson(FhirHelpersFile), library))
                                .CreateLibrarySetInvoker();
        LibrarySetInvokers.Add(librarySetInvoker);

        var context = FhirCqlContext.ForBundle(bundle: bundle);
        return librarySetInvoker.LibraryInvokers[library.VersionedLibraryIdentifier]!.Invoke<T>(define, context)
               ?? throw new AssertFailedException($"'{define}' returned null.");
    }

    /// <summary>
    /// The tuples a definition returns. A list of value tuples is not a list of objects, so it is read
    /// through the non-generic interface.
    /// </summary>
    private static List<object> TuplesOf(string define, Bundle bundle) =>
        [.. Invoke<System.Collections.IEnumerable>(define, bundle).Cast<object>()];

    /// <summary>
    /// The value of <paramref name="element"/> of a CQL tuple, which the generator writes as a value
    /// tuple whose first item names the elements of the others.
    /// </summary>
    private static T? ElementOf<T>(object tuple, string element)
    {
        var items = (System.Runtime.CompilerServices.ITuple)tuple;
        var metadata = (CqlTupleMetadata)items[0]!;
        var index = Array.IndexOf(metadata.ItemNames.ToArray(), element);
        index.Should().BeGreaterThanOrEqualTo(0, $"the tuple has an element {element}");
        return (T?)items[index + 1];
    }

    private static Bundle BundleOf(params Resource[] resources)
    {
        var bundle = new Bundle();
        foreach (var resource in resources)
            bundle.Entry.Add(new Bundle.EntryComponent { Resource = resource });
        return bundle;
    }

    private static Coverage CoverageWithPayors(string id, params string[] payors) =>
        new()
        {
            Id = id,
            Status = FinancialResourceStatusCodes.Active,
            Payor = [.. payors.Select(payor => new ResourceReference(payor))],
        };

    private static Observation VitalSigns(string id, ObservationStatus status) =>
        new()
        {
            Id = id,
            Meta = new Meta { Profile = [VitalSignsProfile] },
            Status = status,
            Category = [new CodeableConcept("http://terminology.hl7.org/CodeSystem/observation-category", "vital-signs")],
            Code = new CodeableConcept("http://loinc.org", "8867-4"),
        };
}
