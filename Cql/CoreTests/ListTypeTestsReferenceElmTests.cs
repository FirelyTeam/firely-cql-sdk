/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Extensions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// <c>is</c> and <c>as</c> for list types, compiled from the ELM of the reference translator, which writes every
/// <c>is</c> as an Is and does not fold one to a null test.
/// </summary>
[TestClass]
public class ListTypeTestsReferenceElmTests
{
    private static readonly FileInfo FixtureFile = new(Path.Combine("Input", "ELM", "Test", "ListTypeTestsReferenceTest-1.0.0.json"));

    private static LibrarySetInvoker _librarySetInvoker = null!;
    private static LibraryInvoker _library = null!;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _librarySetInvoker = new ElmToolkit()
                             .AddElmFiles(new[] { FixtureFile })
                             .CreateLibrarySetInvoker();

        _library = _librarySetInvoker.LibraryInvokers[(CqlVersionedLibraryIdentifier)"ListTypeTestsReferenceTest-1.0.0"]!;
    }

    [ClassCleanup]
    public static void Cleanup() => _librarySetInvoker?.Dispose();

    // A list is of a list type when every element that is not null is of the element type. A list with no
    // elements, or with only null elements, is a List<Any> and of no more specific list type.
    [DataTestMethod]
    [DataRow("ListOfChoiceIsListOfInteger", true)]
    [DataRow("ListOfChoiceIsListOfString", false)]
    [DataRow("MixedListIsListOfInteger", false)]
    [DataRow("ListWithNullIsListOfInteger", true)]
    [DataRow("ListWithNullIsListOfString", false)]
    [DataRow("EmptyListIsListOfAny", true)]
    [DataRow("EmptyListIsListOfInteger", false)]
    [DataRow("ListOfNullIsListOfAny", true)]
    [DataRow("ListOfNullIsListOfInteger", false)]
    [DataRow("ListOfAnyIsListOfInteger", true)]
    public void Is_TestsAListByItsElements(string define, bool expected)
    {
        var result = _library.Invoke<bool?>(define, FhirCqlContext.ForBundle());

        result.Should().Be(expected);
    }

    // A list with no elements, or with only null elements, can be cast to any list type, as null can be cast to
    // any type. Any other list can be cast to a list type it is of.
    [DataTestMethod]
    [DataRow("AsListWithNull", new[] { "1", "null" })]
    [DataRow("AsEmptyList", new string[0])]
    [DataRow("CastAsEmptyList", new string[0])]
    [DataRow("AsListOfNull", new[] { "null" })]
    [DataRow("AsListOfAny", new[] { "1", "2" })]
    public void As_GivesTheListWithItsElements(string define, string[] expected)
    {
        var result = _library.Invoke<IEnumerable<int?>>(define, FhirCqlContext.ForBundle());

        result.Should().NotBeNull();
        result!.Select(element => element?.ToString(CultureInfo.InvariantCulture) ?? "null").Should().Equal(expected);
    }

    [TestMethod]
    public void As_OfAListWithAnElementOfAnotherType_IsNull()
    {
        var result = _library.Invoke<IEnumerable<int?>>("AsMixedList", FhirCqlContext.ForBundle());

        result.Should().BeNull();
    }

    [TestMethod]
    public void Cast_OfAListWithAnElementOfAnotherType_Fails()
    {
        var act = () => _library.Invoke<IEnumerable<int?>>("CastMixedList", FhirCqlContext.ForBundle());

        act.Should().Throw<Exception>().Where(e => e is InvalidCastException || e.InnerException is InvalidCastException);
    }
}
