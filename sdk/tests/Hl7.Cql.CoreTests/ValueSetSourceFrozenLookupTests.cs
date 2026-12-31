/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;
using Hl7.Cql.ValueSets;
using Hl7.Cql.ValueSets.Errors;
using Hl7.Fhir.Model;

namespace CoreTests;

/// <summary>
/// A <see cref="ValueSetSource"/> searches a read-only copy of its value sets first. The dictionary that
/// <see cref="ValueSetExtensions.ToValueSetDictionary"/> makes has the copy at once, and any other source makes it after
/// a number of look-ups. A source with the copy must answer as one without it, and a value set that is added
/// afterwards must be found and must reach the next copy.
/// </summary>
[TestClass]
public class ValueSetSourceFrozenLookupTests
{
    private const string CodeSystem = "http://example.org/system";
    private const string OtherCodeSystem = "http://example.org/other-system";
    private const string FirstValueSet = "http://example.org/ValueSet/first";
    private const string SecondValueSet = "http://example.org/ValueSet/second";
    private const string SeveralSystemsValueSet = "http://example.org/ValueSet/several-systems";
    private const string AddedValueSet = "http://example.org/ValueSet/added";
    private const string UnknownValueSet = "http://example.org/ValueSet/unknown";

    private static readonly string[] QueryValueSets =
    [
        FirstValueSet, "HTTP://EXAMPLE.ORG/VALUESET/FIRST", SecondValueSet, SeveralSystemsValueSet, UnknownValueSet,
    ];

    private static readonly string[] QueryCodes = ["a", "A", "b", "c", "x"];

    private static readonly string?[] QuerySystems = [null, CodeSystem, "HTTP://EXAMPLE.ORG/SYSTEM", OtherCodeSystem];

    private static ValueSet ValueSetOf(string url, params (string Code, string System)[] codes) =>
        new()
        {
            Url = url,
            Expansion = new ValueSet.ExpansionComponent
            {
                Contains = codes.Select(code => new ValueSet.ContainsComponent { System = code.System, Code = code.Code }).ToList(),
            },
        };

    private static ValueSet[] ValueSets() =>
    [
        ValueSetOf(FirstValueSet, ("a", CodeSystem), ("b", CodeSystem)),
        ValueSetOf(SecondValueSet, ("c", CodeSystem)),
        ValueSetOf(SeveralSystemsValueSet, ("a", CodeSystem), ("a", OtherCodeSystem)),
    ];

    private static ValueSetSource CreateDictionary() => (ValueSetSource)ValueSets().ToValueSetDictionary();

    private static async Task<ValueSetSource> CreateSourceWithoutCopy()
    {
        var source = new ValueSetSource();
        await source.Add(ValueSets());
        return source;
    }

    private static string Outcome(Func<bool> test)
    {
        try
        {
            return test().ToString();
        }
        catch (CqlException<CqlUnresolvedValueSetError>)
        {
            return nameof(CqlUnresolvedValueSetError);
        }
        catch (CqlException<CqlAmbiguousStringInValueSetError>)
        {
            return nameof(CqlAmbiguousStringInValueSetError);
        }
    }

    [TestMethod]
    public async System.Threading.Tasks.Task IsCodeInValueSet_DictionaryFromValueSets_AnswersAsASourceTheValueSetsWereAddedTo()
    {
        var dictionary = CreateDictionary();
        var source = await CreateSourceWithoutCopy();

        foreach (var valueSet in QueryValueSets)
            foreach (var code in QueryCodes)
            {
                Assert.AreEqual(
                    Outcome(() => source.IsCodeInValueSet(valueSet, code)),
                    Outcome(() => dictionary.IsCodeInValueSet(valueSet, code)),
                    $"value set '{valueSet}', code '{code}'");

                foreach (var system in QuerySystems)
                {
                    Assert.AreEqual(
                        Outcome(() => source.IsCodeInValueSet(valueSet, code, system)),
                        Outcome(() => dictionary.IsCodeInValueSet(valueSet, code, system)),
                        $"value set '{valueSet}', code '{code}', system '{system ?? "null"}'");
                    Assert.AreEqual(
                        Outcome(() => source.IsCodeInValueSet(valueSet, new CqlCode(code, system))),
                        Outcome(() => dictionary.IsCodeInValueSet(valueSet, new CqlCode(code, system))),
                        $"value set '{valueSet}', CqlCode '{code}', system '{system ?? "null"}'");
                }
            }
    }

    [TestMethod]
    public void ToValueSetDictionary_ValueSets_CopiesThemToTheReadOnlyTable()
    {
        var dictionary = CreateDictionary();

        var frozen = dictionary.FrozenValueSets;

        Assert.IsNotNull(frozen);
        CollectionAssert.AreEquivalent(new[] { FirstValueSet, SecondValueSet, SeveralSystemsValueSet }, frozen.Keys.ToArray());
        foreach (var canonical in frozen.Keys)
        {
            Assert.IsTrue(dictionary.TryGetCodesInValueSet(canonical, out var held));
            Assert.AreSame(held, frozen[canonical]);
            Assert.IsTrue(frozen.TryGetValue(canonical.ToUpperInvariant(), out var foundInUpperCase));
            Assert.AreSame(held, foundInUpperCase);
        }

        Assert.IsFalse(frozen.ContainsKey(UnknownValueSet));
    }

    [TestMethod]
    public async System.Threading.Tasks.Task FrozenValueSets_SourceBeforeAnyMembershipTest_IsEmpty()
    {
        var source = await CreateSourceWithoutCopy();

        Assert.AreEqual(0, source.FrozenValueSets.Count);
    }

    private const int Minimum = ValueSetSource.MinimumLookupsBeforeFreeze;
    private const int PerValueSet = ValueSetSource.LookupsPerValueSetBeforeFreeze;

    private static void LookUp(ValueSetSource source, string canonical, string code, int times)
    {
        for (var i = 0; i < times; i++)
            Assert.IsTrue(source.IsCodeInValueSet(canonical, code, CodeSystem));
    }

    [TestMethod]
    public async System.Threading.Tasks.Task IsCodeInValueSet_RepeatedOnASourceThatValueSetsWereAddedTo_CopiesThemToTheReadOnlyTable()
    {
        var source = await CreateSourceWithoutCopy();

        LookUp(source, FirstValueSet, "a", Minimum - 1);
        Assert.AreEqual(0, source.FrozenValueSets.Count, "the copy is made at the last look-up of the minimum");

        LookUp(source, FirstValueSet, "a", 1);

        CollectionAssert.AreEquivalent(new[] { FirstValueSet, SecondValueSet, SeveralSystemsValueSet }, source.FrozenValueSets.Keys.ToArray());
        Assert.IsTrue(source.TryGetCodesInValueSet(SecondValueSet, out var held));
        Assert.AreSame(held, source.FrozenValueSets[SecondValueSet]);
    }

    [TestMethod]
    public void IsCodeInValueSet_RepeatedOnAValueSetAddedAfterTheCopy_CopiesItToTheReadOnlyTable()
    {
        var dictionary = CreateDictionary();
        dictionary.Add(AddedValueSet, [new CqlCode("z", CodeSystem)]);
        Assert.IsFalse(dictionary.FrozenValueSets.ContainsKey(AddedValueSet));

        for (var i = 0; i < Minimum; i++)
        {
            Assert.IsFalse(dictionary.FrozenValueSets.ContainsKey(AddedValueSet));
            LookUp(dictionary, FirstValueSet, "a", 1);
            LookUp(dictionary, AddedValueSet, "z", 1);
        }

        Assert.IsTrue(dictionary.FrozenValueSets.ContainsKey(AddedValueSet));
        Assert.AreEqual(4, dictionary.FrozenValueSets.Count);
    }

    [TestMethod]
    public async System.Threading.Tasks.Task IsCodeInValueSet_AfterACopyThatTheSourceMade_CountsTheLookUpsAnew()
    {
        var source = await CreateSourceWithoutCopy();
        LookUp(source, FirstValueSet, "a", Minimum);
        Assert.AreEqual(3, source.FrozenValueSets.Count);
        source.Add(AddedValueSet, [new CqlCode("z", CodeSystem)]);

        LookUp(source, AddedValueSet, "z", Minimum - 1);
        Assert.IsFalse(source.FrozenValueSets.ContainsKey(AddedValueSet));

        LookUp(source, AddedValueSet, "z", 1);
        Assert.IsTrue(source.FrozenValueSets.ContainsKey(AddedValueSet));
    }

    [TestMethod]
    public void IsCodeInValueSet_SourceWithManyValueSets_CopiesAfterTheLookUpsPerValueSet()
    {
        const int valueSetCount = 40;
        Assert.IsTrue(PerValueSet * valueSetCount > Minimum);
        var source = new ValueSetSource();
        for (var i = 0; i < valueSetCount; i++)
        {
            source.Add($"http://example.org/ValueSet/{i}", [new CqlCode("a", CodeSystem)]);
            source.Add($"http://example.org/ValueSet/{i}", [new CqlCode("a", CodeSystem)]);
        }

        LookUp(source, "http://example.org/ValueSet/0", "a", PerValueSet * valueSetCount - 1);
        Assert.AreEqual(0, source.FrozenValueSets.Count, "a canonical that is added twice counts once");

        LookUp(source, "http://example.org/ValueSet/0", "a", 1);

        Assert.AreEqual(valueSetCount, source.FrozenValueSets.Count);
    }

    [TestMethod]
    public async System.Threading.Tasks.Task Load_RepeatedOnASourceThatResolvedTheValueSet_CopiesItToTheReadOnlyTable()
    {
        var source = new ValueSetSource(new Hl7.Fhir.Specification.Source.InMemoryResourceResolver(ValueSets()));
        var loaded = await source.Load(FirstValueSet);
        Assert.IsNotNull(loaded);

        for (var i = 0; i < Minimum; i++)
            Assert.AreSame(loaded, await source.Load(FirstValueSet));

        Assert.AreSame(loaded, source.FrozenValueSets[FirstValueSet]);
        Assert.AreSame(loaded, await source.Load(FirstValueSet));
    }

    [TestMethod]
    public async System.Threading.Tasks.Task TryGetCodesInValueSet_SameCodeInAnotherCaseInTwoValueSets_GivesEachValueSetItsOwnCode()
    {
        var source = new ValueSetSource();
        await source.Add(ValueSetOf(FirstValueSet, ("a", CodeSystem)));
        await source.Add(ValueSetOf(SecondValueSet, ("A", CodeSystem)));

        Assert.IsTrue(source.TryGetCodesInValueSet(SecondValueSet, out var codes));

        Assert.AreEqual("A", codes?.Single().code);
    }

    [TestMethod]
    public void IsCodeInValueSet_DictionaryFromValueSets_FindsTheValueSetIgnoringCaseOfItsCanonical()
    {
        var dictionary = CreateDictionary();

        Assert.IsTrue(dictionary.IsCodeInValueSet("HTTP://EXAMPLE.ORG/VALUESET/FIRST", "a", CodeSystem));
        Assert.IsTrue(dictionary.IsCodeInValueSet("HTTP://EXAMPLE.ORG/VALUESET/FIRST", "a"));
        Assert.IsTrue(dictionary.IsCodeInValueSet("HTTP://EXAMPLE.ORG/VALUESET/FIRST", new CqlCode("a", CodeSystem)));
        Assert.IsFalse(dictionary.IsCodeInValueSet("HTTP://EXAMPLE.ORG/VALUESET/FIRST", "c", CodeSystem));
    }

    [TestMethod]
    public void IsCodeInValueSet_CodesAddedAfterTheDictionaryWasMade_FindsTheAddedValueSet()
    {
        var dictionary = CreateDictionary();
        Assert.ThrowsExactly<CqlException<CqlUnresolvedValueSetError>>(() => dictionary.IsCodeInValueSet(AddedValueSet, "z", CodeSystem));

        dictionary.Add(AddedValueSet, [new CqlCode("z", CodeSystem)]);

        Assert.IsTrue(dictionary.IsCodeInValueSet(AddedValueSet, "z", CodeSystem));
        Assert.IsTrue(dictionary.IsCodeInValueSet(AddedValueSet, "z"));
        Assert.IsTrue(dictionary.IsCodeInValueSet(AddedValueSet, new CqlCode("z", CodeSystem)));
        Assert.IsFalse(dictionary.IsCodeInValueSet(AddedValueSet, "a", CodeSystem));
        Assert.IsTrue(dictionary.IsCodeInValueSet(FirstValueSet, "a", CodeSystem));
    }

    [TestMethod]
    public async System.Threading.Tasks.Task IsCodeInValueSet_ValueSetAddedAfterTheDictionaryWasMade_FindsTheAddedValueSet()
    {
        var dictionary = CreateDictionary();

        await dictionary.Add(ValueSetOf(AddedValueSet, ("z", CodeSystem)));

        Assert.IsTrue(dictionary.IsCodeInValueSet(AddedValueSet, "z", CodeSystem));
        Assert.IsTrue(dictionary.TryGetCodesInValueSet(AddedValueSet, out var codes));
        Assert.AreEqual("z", codes?.Single().code);
    }

    [TestMethod]
    public void Add_CanonicalThatTheDictionaryHolds_KeepsTheCodesItHolds()
    {
        var dictionary = CreateDictionary();

        dictionary.Add(FirstValueSet, [new CqlCode("z", CodeSystem)]);

        Assert.IsTrue(dictionary.IsCodeInValueSet(FirstValueSet, "a", CodeSystem));
        Assert.IsFalse(dictionary.IsCodeInValueSet(FirstValueSet, "z", CodeSystem));
    }

    [TestMethod]
    public void IsCodeInValueSet_ValueSetsAddedWhileOtherThreadsTest_AnswersEveryTest()
    {
        const int readerCount = 8;
        const int addedCount = 200;

        var dictionary = CreateDictionary();
        using var barrier = new Barrier(readerCount + 1);
        var failures = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var done = false;

        var readers = Enumerable.Range(0, readerCount)
            .Select(_ => new Thread(() =>
            {
                barrier.SignalAndWait();
                while (!Volatile.Read(ref done))
                {
                    if (!dictionary.IsCodeInValueSet(FirstValueSet, "a", CodeSystem))
                        failures.Enqueue("A code of a value set that the dictionary was made from was not found.");
                    if (dictionary.IsCodeInValueSet(SecondValueSet, "a", CodeSystem))
                        failures.Enqueue("A code was found in a value set that does not hold it.");
                }
            }))
            .ToList();
        readers.ForEach(reader => reader.Start());

        barrier.SignalAndWait();
        for (var added = 0; added < addedCount; added++)
        {
            var canonical = $"{AddedValueSet}-{added}";
            dictionary.Add(canonical, [new CqlCode($"z{added}", CodeSystem)]);
            for (var lookUp = 0; lookUp < 2 * PerValueSet; lookUp++)
            {
                if (!dictionary.IsCodeInValueSet(canonical, $"z{added}", CodeSystem))
                    failures.Enqueue($"The code of added value set {added} was not found.");
            }
        }

        Volatile.Write(ref done, true);
        readers.ForEach(reader => reader.Join());

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Distinct()));
        Assert.IsTrue(dictionary.FrozenValueSets.Count > addedCount / 2, "the source copied value sets while the threads tested");
    }
}
