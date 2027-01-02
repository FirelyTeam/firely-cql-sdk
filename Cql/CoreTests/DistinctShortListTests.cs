/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Fhir.Model;

namespace CoreTests;

/// <summary>
/// <c>Distinct</c> finds the duplicates of a short list or array without a hash set and returns the list itself
/// when it holds none. These tests compare that path with the hash set path, which a longer list and any other
/// sequence take.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class DistinctShortListTests
{
    private const int LongestShortList = 16;

    private static ICqlOperators Operators { get; } = FhirCqlContext.ForBundle(new Bundle()).Operators;

    /// <summary>The same elements as a sequence that is neither a list nor an array.</summary>
    private static IEnumerable<T> AsSequence<T>(IEnumerable<T> source)
    {
        foreach (var item in source)
            yield return item;
    }

    private static Claim.ItemComponent Item(int sequence, string code = "a") =>
        new() { Sequence = sequence, ProductOrService = new CodeableConcept("http://example.org/system", code) };

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(LongestShortList)]
    public void Distinct_ListWithoutDuplicates_IsTheList(int count)
    {
        List<int?> list = [.. Enumerable.Range(0, count).Select(i => (int?)i)];

        Assert.AreSame(list, Operators.Distinct<int?>(list));
    }

    [TestMethod]
    public void Distinct_ArrayWithoutDuplicates_IsTheArray()
    {
        string[] array = ["a", "b", "c"];

        Assert.AreSame(array, Operators.Distinct<string>(array));
    }

    [TestMethod]
    public void Distinct_ListWithOneNull_IsTheList()
    {
        List<int?> list = [1, null, 2];

        Assert.AreSame(list, Operators.Distinct<int?>(list));
    }

    [TestMethod]
    public void Distinct_LongListWithoutDuplicates_HasTheSameElements()
    {
        List<int?> list = [.. Enumerable.Range(0, LongestShortList + 1).Select(i => (int?)i)];

        CollectionAssert.AreEqual(list, Operators.Distinct<int?>(list)!.ToList());
    }

    [TestMethod]
    public void Distinct_ListWithDuplicates_KeepsTheFirstOfEach()
    {
        List<int?> list = [3, 1, 3, null, 2, 1, null, 3];

        var result = Operators.Distinct<int?>(list)!.ToList();

        CollectionAssert.AreEqual(new List<int?> { 3, 1, null, 2 }, result);
        CollectionAssert.AreEqual(new List<int?> { 3, 1, 3, null, 2, 1, null, 3 }, list, "The source list is unchanged.");
    }

    [TestMethod]
    public void Distinct_OnlyNulls_KeepsOne()
    {
        List<int?> list = [null, null, null];

        CollectionAssert.AreEqual(new List<int?> { null }, Operators.Distinct<int?>(list)!.ToList());
    }

    [TestMethod]
    public void Distinct_AllElementsEqual_KeepsOne()
    {
        List<string> list = [.. Enumerable.Repeat("a", LongestShortList)];

        CollectionAssert.AreEqual(new List<string> { "a" }, Operators.Distinct<string>(list)!.ToList());
    }

    [TestMethod]
    public void Distinct_ShortList_MatchesTheHashSetPath()
    {
        var random = new Random(20270102);
        for (var round = 0; round < 500; round++)
        {
            List<int?> list =
            [
                .. Enumerable.Range(0, random.Next(0, LongestShortList + 1))
                    .Select(_ => random.Next(0, 8) is var value && value == 7 ? (int?)null : value),
            ];

            var expected = Operators.Distinct(AsSequence(list))!.ToList();
            var actual = Operators.Distinct<int?>(list)!.ToList();
            var actualOfArray = Operators.Distinct<int?>(list.ToArray())!.ToList();

            CollectionAssert.AreEqual(expected, actual, $"List [{string.Join(", ", list)}]");
            CollectionAssert.AreEqual(expected, actualOfArray, $"Array [{string.Join(", ", list)}]");
        }
    }

    [TestMethod]
    public void Distinct_FhirElementsWithoutDuplicates_IsTheList()
    {
        List<Claim.ItemComponent> items = [Item(1), Item(2), Item(3)];

        Assert.AreSame(items, Operators.Distinct(items));
    }

    [TestMethod]
    public void Distinct_FhirElementsWithTheSameFirstChild_ComparesTheRest()
    {
        List<Claim.ItemComponent> items = [Item(1, "a"), Item(1, "b"), Item(1, "a")];

        var result = Operators.Distinct(items)!.ToList();

        Assert.AreEqual(2, result.Count);
        Assert.AreSame(items[0], result[0]);
        Assert.AreSame(items[1], result[1]);
    }

    [TestMethod]
    public void Distinct_FhirElements_MatchesTheHashSetPath()
    {
        List<Claim.ItemComponent> items = [Item(1), Item(2, "b"), Item(1), Item(2, "c"), Item(2, "b")];

        var expected = Operators.Distinct(AsSequence(items))!.ToList();
        var actual = Operators.Distinct(items)!.ToList();

        Assert.AreEqual(3, actual.Count);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Distinct_ElementsWithoutChildren_AreEqual()
    {
        List<Claim.ItemComponent> items = [new(), new()];

        Assert.AreEqual(1, Operators.Distinct(items)!.Count());
    }

    [TestMethod]
    public void Distinct_FhirElementsThatDifferInAComplexChildOnly_KeepsAll()
    {
        List<Claim.ItemComponent> items = [Item(1, "a"), Item(1, "b"), Item(1, "c")];

        Assert.AreSame(items, Operators.Distinct(items));
    }

    [TestMethod]
    public void Distinct_FhirElementsWithAChoiceOfAnotherType_KeepsBoth()
    {
        Claim.ItemComponent onADay = Item(1);
        onADay.Serviced = new Date(2026, 3, 1);
        Claim.ItemComponent onAnotherDay = Item(1);
        onAnotherDay.Serviced = new Date(2026, 3, 2);
        List<Claim.ItemComponent> items = [onADay, onAnotherDay, Item(1)];

        Assert.AreSame(items, Operators.Distinct(items));
    }

    [TestMethod]
    public void Distinct_PrimitivesWithAnExtensionOnly_AreComparedAsTheHashSetPathDoes()
    {
        Claim.ItemComponent WithExtension() =>
            new() { SequenceElement = new PositiveInt { Extension = [new Extension("http://example.org/e", new FhirString("x"))] } };
        List<Claim.ItemComponent> items = [WithExtension(), Item(1), WithExtension()];

        var expected = Operators.Distinct(AsSequence(items))!.ToList();
        var actual = Operators.Distinct(items)!.ToList();

        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Distinct_ListsOfFhirElements_RemovesTheEqualList()
    {
        List<IEnumerable<Claim.ItemComponent>> lists =
        [
            new List<Claim.ItemComponent> { Item(1), Item(2) },
            new List<Claim.ItemComponent> { Item(1), Item(3) },
            new List<Claim.ItemComponent> { Item(1), Item(2) },
            new List<Claim.ItemComponent>(),
            new List<Claim.ItemComponent> { Item(2), Item(1) },
        ];

        var expected = Operators.Distinct(AsSequence(lists))!.ToList();
        var actual = Operators.Distinct(lists)!.ToList();

        Assert.AreEqual(4, actual.Count);
        CollectionAssert.AreEqual(expected, actual);
        Assert.AreSame(lists[0], actual[0]);
    }

    [TestMethod]
    public void Distinct_ListsOfIntegersWithNulls_MatchesTheHashSetPath()
    {
        List<IEnumerable<int?>> lists =
        [
            new List<int?> { 1, null },
            new List<int?> { null, 1 },
            new List<int?> { 1, null },
            new int?[] { 1, null },
            new List<int?> { 1 },
        ];

        var expected = Operators.Distinct(AsSequence(lists))!.ToList();
        var actual = Operators.Distinct(lists)!.ToList();

        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Distinct_ElementsOfATypeTheModelDoesNotDescribe_RemovesTheEqualOne()
    {
        DynamicDataType Dynamic(string value)
        {
            DynamicDataType element = new();
            element.SetValue("text", new FhirString(value));
            return element;
        }
        List<DynamicDataType> elements = [Dynamic("a"), Dynamic("b"), Dynamic("a")];

        var expected = Operators.Distinct(AsSequence(elements))!.ToList();
        var actual = Operators.Distinct(elements)!.ToList();

        Assert.AreEqual(2, actual.Count);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void SelectDistinct_ShortList_MatchesDistinctOfSelect()
    {
        List<Claim.ItemComponent> items = [Item(1), Item(2), Item(1), Item(3)];

        var expected = Operators.Distinct(Operators.Select(items, item => item!.Sequence)!)!.ToList();
        var actual = Operators.SelectDistinct(items, item => item!.Sequence)!.ToList();

        CollectionAssert.AreEqual(new List<int?> { 1, 2, 3 }, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void SelectDistinct_Sequence_MatchesDistinctOfSelect()
    {
        List<Claim.ItemComponent> items = [Item(1), Item(2), Item(1), Item(3)];

        var actual = Operators.SelectDistinct(AsSequence(items), item => item!.Sequence)!.ToList();

        CollectionAssert.AreEqual(new List<int?> { 1, 2, 3 }, actual);
    }
}
