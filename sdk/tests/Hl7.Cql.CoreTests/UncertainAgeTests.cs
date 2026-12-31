/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Extensions;
using Hl7.Cql.CqlToElm;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;
using Hl7.Cql.Runtime.Hosting;
using Hl7.Fhir.Model;
using Library = Hl7.Cql.Elm.Library;

namespace CoreTests;

/// <summary>
/// The age of a patient, compiled from the ELM of each translator, and how a host gets an age that is uncertain. The
/// evaluation is on the 18th birthday of a patient born on 2009-03-01.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class UncertainAgeTests
{
    private static readonly string Fixtures = Path.Combine("Input", "ELM", "Test");
    private static readonly string HelperFixtures = Path.Combine("Input", "ELM", "HL7");

    private static readonly Lazy<LibrarySetInvoker> Sdk = new(
        () => new CqlToolkit()
            .AddCqlLibraries(
                CqlLibraryString.Parse(File.ReadAllText(Path.Combine(HelperFixtures, "FHIRHelpers-4.0.1.cql"))),
                CqlLibraryString.Parse(File.ReadAllText(Path.Combine(Fixtures, "UncertainAgeTest-1.0.0.cql"))))
            .CreateLibrarySetInvoker());

    private static readonly Lazy<LibrarySetInvoker> Reference = new(
        () => new ElmToolkit()
            .AddElmLibraries(
                Library.LoadFromJson(new FileInfo(Path.Combine(HelperFixtures, "FHIRHelpers-4.0.1.json")))!,
                Library.LoadFromJson(new FileInfo(Path.Combine(Fixtures, "UncertainAgeTest-1.0.0.json")))!)
            .CreateLibrarySetInvoker());

    [ClassCleanup]
    public static void Cleanup()
    {
        Sdk.Value.Dispose();
        Reference.Value.Dispose();
    }

    private static DefinitionInvoker Definition(LibrarySetInvoker invoker, string name) =>
        invoker.LibraryInvokers.Single(library => library.Key.Identifier == "UncertainAgeTest").Value.Definitions[new DefinitionSignature(name)];

    private static object? Evaluate(LibrarySetInvoker invoker, string name, string birthDate)
    {
        var bundle = new Bundle { Entry = [new() { Resource = new Patient { Id = "p", BirthDate = birthDate } }] };
        return Definition(invoker, name).Invoke(FhirCqlContext.ForBundle(bundle, now: new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero)));
    }

    /// <summary>The age is known, so the host gets it as an Integer.</summary>
    [TestMethod]
    [DataRow("Age", "2009-03-01", 18)]
    [DataRow("Age", "2009-03-02", 17)]
    [DataRow("Age In Months", "2009-03-01", 216)]
    [DataRow("Age At Date", "2009-03-01", 18)]
    [DataRow("Age At Date Of DateTime", "2009-03-01", 18)]
    [DataRow("Age At DateTime Next Day", "2009-03-01", 18)]
    [DataRow("Age In Days At", "2009-03-01", 10)]
    public void KnownAge_IsAnInteger(string definition, string birthDate, int expected)
    {
        Assert.AreEqual(expected, Evaluate(Sdk.Value, definition, birthDate));
        Assert.AreEqual(expected, Evaluate(Reference.Value, definition, birthDate));
    }

    /// <summary>
    /// The time of birth is not known, so on the birthday itself the age at a DateTime is uncertain, and so is the age
    /// from a birth date that is not fully specified.
    /// </summary>
    [TestMethod]
    [DataRow("Age At DateTime", "2009-03-01", 17, 18)]
    [DataRow("Age At DateTime", "2009", 17, 18)]
    [DataRow("Age", "2009", 17, 18)]
    [DataRow("Age In Months", "2009-01", 217, 218)]
    [DataRow("Age In Days At", "2009-03", -20, 10)]
    public void UncertainAge_IsTheRangeOfItsValues(string definition, string birthDate, int low, int high)
    {
        Assert.AreEqual(new CqlUncertain<int>(low, high), Evaluate(Sdk.Value, definition, birthDate));
        Assert.AreEqual(new CqlUncertain<int>(low, high), Evaluate(Reference.Value, definition, birthDate));
    }

    [TestMethod]
    [DataRow("Is Adult At Date", "2009-03-01", true)]
    [DataRow("Is Adult At DateTime", "2009-03-01", null)]
    [DataRow("Is Adult At DateTime", "2009-02-28", true)]
    [DataRow("Is Adult At DateTime", "2009-03-02", false)]
    [DataRow("Is Teenager At DateTime", "2009-03-01", true)]
    public void ConditionOnAnAge_IsUnknownOnlyWhenItsValuesDisagree(string definition, string birthDate, bool? expected)
    {
        Assert.AreEqual(expected, Evaluate(Sdk.Value, definition, birthDate));
        Assert.AreEqual(expected, Evaluate(Reference.Value, definition, birthDate));
    }

    [TestMethod]
    public void WithoutABirthDate_TheAgeIsNull() => Assert.IsNull(Evaluate(Sdk.Value, "Age At DateTime", null!));

    /// <summary>The type of the definition does not depend on the data, and the Integers within a list or a tuple keep it.</summary>
    [TestMethod]
    public void ReturnType_IsThatOfAnUncertainty()
    {
        Assert.AreEqual(typeof(CqlUncertain<int>?), Definition(Sdk.Value, "Age").ReturnType);
        Assert.AreEqual(typeof(IEnumerable<CqlUncertain<int>?>), Definition(Sdk.Value, "Ages").ReturnType);

        var ages = (IEnumerable<CqlUncertain<int>?>)Evaluate(Sdk.Value, "Ages", "2009-03-01")!;
        CollectionAssert.AreEqual(new int?[] { 18, null, 3 }, ages.Select(age => age?.CertainValue).ToArray());

        var tuple = (((CqlTupleMetadata, CqlUncertain<int>? Exact, CqlUncertain<int>? Uncertain)?)Evaluate(Sdk.Value, "Ages Tuple", "2009-03-01"))!.Value;
        Assert.AreEqual(18, tuple.Exact!.Value.CertainValue);
        Assert.AreEqual(new CqlUncertain<int>(17, 18), tuple.Uncertain);
    }
}
