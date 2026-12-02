/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections;
using Hl7.Cql.Comparers;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Primitives;
using Hl7.Cql.ValueSets;
using Hl7.Cql.ValueSets.Errors;

namespace CoreTests;

/// <summary>
/// An <see cref="InMemoryValueSet"/> with the default comparer answers a membership test that takes the code as a
/// string from an index by code system and code. With another comparer it answers from a set of
/// <see cref="CqlCode"/> values that the comparer compares. Both must give the same answers. The reference value set
/// of these tests takes a comparer that compares as the default one and is another instance, so it has no index.
/// </summary>
[TestClass]
public class InMemoryValueSetIndexTests
{
    private const string System1 = "http://example.org/system-1";
    private const string System2 = "http://example.org/system-2";
    private const string System3 = "http://example.org/system-3";

    private static readonly CqlCode[] MixedContents =
    [
        new("a", System1),
        new("B", System1),
        new("c", "HTTP://EXAMPLE.ORG/SYSTEM-2"),
        new("d", null),
        new("e", ""),
        new("f", "\0"),
        new("g", System1),
        new("G", System1),
        new("", System1),

        // The same code in several code systems.
        new("a", System3),
        new("h", System1),
        new("h", System2),
        new("h", null),

        // The same code and code system with different versions and displays.
        new("v", System1, "1", "first"),
        new("v", System1, "2", "second"),
        new("v", System1),

        // Entries without a code.
        new(null, System1),
        new(null, null),
    ];

    private static readonly CqlCode[] OneSystemContents = [new("a", System1), new("B", System1), new("v", System1, "1", "first"), new("v", System1, "2")];

    private static readonly CqlCode[] OneSystemAndEntryWithoutCodeContents = [new("a", System1), new(null, System2)];

    private static readonly CqlCode[] EntryWithoutCodeAndSystemContents = [new("a", System1), new(null, null)];

    private static readonly CqlCode[] CodesWithoutSystemContents = [new("a", null), new("b", null)];

    // A code in more code systems than the index keeps in an array, one in exactly that number, and one in fewer.
    private static readonly CqlCode[] ManySystemsContents =
    [
        .. Enumerable.Range(0, 20).Select(system => new CqlCode("a", $"http://example.org/system-{system}")),
        new("a", null),
        new("a", ""),
        new("A", "HTTP://EXAMPLE.ORG/SYSTEM-1"),
        .. Enumerable.Range(0, 8).Select(system => new CqlCode("b", $"http://example.org/system-{system}")),
        .. Enumerable.Range(0, 7).Select(system => new CqlCode("c", $"http://example.org/system-{system}")),
        new("c", null),
        new("C", null),
        .. Enumerable.Range(0, 20).Select(system => new CqlCode(null, $"http://example.org/system-{system}")),
    ];

    private static readonly CqlCode[][] ContentsTable =
    [
        MixedContents,
        ManySystemsContents,
        OneSystemContents,
        OneSystemAndEntryWithoutCodeContents,
        EntryWithoutCodeAndSystemContents,
        CodesWithoutSystemContents,
        [],
    ];

    private static readonly string?[] QueryCodes = [null, "", "a", "A", "b", "B", "c", "d", "D", "e", "f", "g", "h", "H", "v", "V", "x", " a"];

    private static readonly string?[] QuerySystems =
    [
        null, "", " ", "\0", System1, "HTTP://EXAMPLE.ORG/SYSTEM-1", System2, System3, "http://example.org/system-4", "http://example.org/system",
        "http://example.org/system-7", "http://example.org/system-8", "http://example.org/system-19", "HTTP://EXAMPLE.ORG/SYSTEM-19", "http://example.org/system-20",
    ];

    private static InMemoryValueSet Indexed(IEnumerable<CqlCode> contents) => new(contents);

    private static InMemoryValueSet Reference(IEnumerable<CqlCode> contents) => new(contents, new CqlCodeCqlComparer(StringComparer.OrdinalIgnoreCase));

    // The parameter of the membership tests does not allow null. A caller without nullable annotations can pass it.
    private static bool IsCodeInValueSet(InMemoryValueSet valueSet, string? code, string? system) => valueSet.IsCodeInValueSet(code!, system);

    private static string Describe(string? value) => value is null ? "null" : $"'{value.Replace("\0", "\\0")}'";

    private static string StringTestOutcome(InMemoryValueSet valueSet, string? code)
    {
        try
        {
            return valueSet.IsCodeInValueSet(code!).ToString();
        }
        catch (CqlException<CqlAmbiguousStringInValueSetError>)
        {
            return nameof(CqlAmbiguousStringInValueSetError);
        }
    }

    // A string with the characters of <paramref name="value"/> that is another instance than any entry of a value set.
    private static string Copy(string value) => new(value.ToCharArray());

    [TestMethod]
    public void IsCodeInValueSet_DefaultComparer_AllocatesNothing()
    {
        const int manySystems = 40;
        List<CqlCode> contents = [new("one", System1), new("few", System1), new("few", System2), new("few", null)];
        for (var system = 0; system < manySystems; system++)
            contents.Add(new CqlCode("many", $"http://example.org/many-{system}"));

        var valueSet = Indexed(contents);

        // A test of a code without a code system needs a value set with codes from one code system.
        var oneSystemValueSet = Indexed(OneSystemContents);

        // (code, code system, expected answer): a code in one code system, in a few (an array) and in many (a set),
        // each asked for a code system that holds it and one that does not, an absent code system and an absent code.
        (string Code, string? System, bool Expected)[] codeAndSystemTests =
        [
            (Copy("one"), Copy(System1), true),
            (Copy("ONE"), Copy(System1.ToUpperInvariant()), true),
            (Copy("one"), Copy(System2), false),
            (Copy("one"), null, false),
            (Copy("few"), Copy(System2), true),
            (Copy("few"), null, true),
            (Copy("few"), Copy(System3), false),
            (Copy("many"), Copy("http://example.org/many-39"), true),
            (Copy("many"), Copy(System1), false),
            (Copy("many"), null, false),
            (Copy("absent"), Copy(System1), false),
            (Copy("absent"), null, false),
        ];
        (string Code, bool Expected)[] codeTests = [(Copy("a"), true), (Copy("b"), true), (Copy("v"), true), (Copy("absent"), false)];

        const int rounds = 2000;
        var wrongAnswers = 0;

        void Ask()
        {
            foreach (var (code, system, expected) in codeAndSystemTests)
            {
                if (valueSet.IsCodeInValueSet(code, system) != expected)
                    wrongAnswers++;
            }

            foreach (var (code, expected) in codeTests)
            {
                if (oneSystemValueSet.IsCodeInValueSet(code) != expected)
                    wrongAnswers++;
            }
        }

        // The first tests build the index and let the runtime compile the code under test.
        for (var round = 0; round < rounds; round++)
            Ask();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < rounds; round++)
            Ask();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual(0, wrongAnswers);
        Assert.AreEqual(0L, allocated, $"{rounds} rounds of {codeAndSystemTests.Length + codeTests.Length} tests allocated {allocated} B.");
    }

    [TestMethod]
    public void IsCodeInValueSet_CodeAndSystem_AnswersAsTheSetOfCodes()
    {
        for (var table = 0; table < ContentsTable.Length; table++)
        {
            var indexed = Indexed(ContentsTable[table]);
            var reference = Reference(ContentsTable[table]);

            foreach (var code in QueryCodes)
                foreach (var system in QuerySystems)
                    Assert.AreEqual(
                        IsCodeInValueSet(reference, code, system),
                        IsCodeInValueSet(indexed, code, system),
                        $"contents {table}, code {Describe(code)}, system {Describe(system)}");
        }
    }

    [TestMethod]
    public void IsCodeInValueSet_CodeOnly_AnswersAsTheSetOfCodes()
    {
        for (var table = 0; table < ContentsTable.Length; table++)
        {
            var indexed = Indexed(ContentsTable[table]);
            var reference = Reference(ContentsTable[table]);

            foreach (var code in QueryCodes)
                Assert.AreEqual(StringTestOutcome(reference, code), StringTestOutcome(indexed, code), $"contents {table}, code {Describe(code)}");
        }
    }

    [TestMethod]
    public void IsCodeInValueSet_CopyOfAValueSet_AnswersAsTheOriginal()
    {
        var original = Indexed(MixedContents);
        var copy = new InMemoryValueSet(original);

        foreach (var code in QueryCodes)
            foreach (var system in QuerySystems)
                Assert.AreEqual(
                    IsCodeInValueSet(original, code, system),
                    IsCodeInValueSet(copy, code, system),
                    $"code {Describe(code)}, system {Describe(system)}");
    }

    [TestMethod]
    [DataRow("a", System1, true, DisplayName = "A code of the value set in its code system")]
    [DataRow("A", System1, true, DisplayName = "The code in another case")]
    [DataRow("b", System1, true, DisplayName = "The code in lower case of an entry in upper case")]
    [DataRow("a", "HTTP://EXAMPLE.ORG/SYSTEM-1", true, DisplayName = "The code system in another case")]
    [DataRow("c", System2, true, DisplayName = "The code system in lower case of an entry in upper case")]
    [DataRow("a", System3, true, DisplayName = "The code in the second of its code systems")]
    [DataRow("a", System2, false, DisplayName = "The code in a code system that the value set has other codes of")]
    [DataRow("a", "http://example.org/system-4", false, DisplayName = "The code in a code system that the value set has no codes of")]
    [DataRow("a", null, false, DisplayName = "No code system for an entry with one")]
    [DataRow("a", "", false, DisplayName = "An empty code system for an entry with one")]
    [DataRow("d", null, true, DisplayName = "No code system for an entry without one")]
    [DataRow("d", "", false, DisplayName = "An empty code system for an entry without one")]
    [DataRow("d", System1, false, DisplayName = "A code system for an entry without one")]
    [DataRow("e", "", true, DisplayName = "An empty code system for an entry with an empty one")]
    [DataRow("e", null, false, DisplayName = "No code system for an entry with an empty one")]
    [DataRow("h", null, true, DisplayName = "No code system for a code with and without a code system")]
    [DataRow("h", System2, true, DisplayName = "A code system for a code with and without a code system")]
    [DataRow("h", System3, false, DisplayName = "Another code system for a code with and without a code system")]
    [DataRow("v", System1, true, DisplayName = "A code that the value set holds in several versions")]
    [DataRow("", System1, true, DisplayName = "An empty code that the value set holds")]
    [DataRow("", System2, false, DisplayName = "An empty code in another code system")]
    [DataRow("x", System1, false, DisplayName = "A code that the value set does not hold")]
    [DataRow(" a", System1, false, DisplayName = "A code with a leading space")]
    [DataRow(null, System1, true, DisplayName = "No code, in the code system of an entry without a code")]
    [DataRow(null, "HTTP://EXAMPLE.ORG/SYSTEM-1", true, DisplayName = "No code, in that code system in another case")]
    [DataRow(null, null, true, DisplayName = "No code and no code system, for an entry without both")]
    [DataRow(null, "", true, DisplayName = "No code and an empty code system, for an entry without both")]
    [DataRow(null, System2, false, DisplayName = "No code, in a code system that has no entry without a code")]
    public void IsCodeInValueSet_CodeAndSystem_ComparesCodeAndSystemIgnoringCase(string? code, string? system, bool expected)
    {
        var valueSet = Indexed(MixedContents);

        Assert.AreEqual(expected, IsCodeInValueSet(valueSet, code, system));
    }

    [TestMethod]
    [DataRow("a", true)]
    [DataRow("A", true)]
    [DataRow("b", true)]
    [DataRow("v", true)]
    [DataRow("x", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void IsCodeInValueSet_CodeOnlyInValueSetOfOneSystem_ComparesCodeIgnoringCase(string? code, bool expected)
    {
        var valueSet = Indexed(OneSystemContents);

        Assert.AreEqual(expected, valueSet.IsCodeInValueSet(code!));
    }

    [TestMethod]
    public void IsCodeInValueSet_ComparerThatTellsCaseApart_TellsCaseOfCodeApart()
    {
        var valueSet = new InMemoryValueSet(OneSystemContents, new CqlCodeCqlComparer(StringComparer.Ordinal));

        Assert.IsTrue(valueSet.IsCodeInValueSet("a", System1));
        Assert.IsFalse(valueSet.IsCodeInValueSet("A", System1));
        Assert.IsTrue(valueSet.IsCodeInValueSet("B"));
        Assert.IsFalse(valueSet.IsCodeInValueSet("b"));
    }

    [TestMethod]
    public void IsCodeInValueSet_CopyOfAValueSetWithAnotherComparer_ComparesAsTheOriginal()
    {
        var original = new InMemoryValueSet(OneSystemContents, new CqlCodeCqlComparer(StringComparer.Ordinal));
        var copy = new InMemoryValueSet(original);

        Assert.IsTrue(copy.IsCodeInValueSet("a", System1));
        Assert.IsFalse(copy.IsCodeInValueSet("A", System1));
    }

    [TestMethod]
    public void Constructor_DefaultComparer_DoesNotReadTheContents()
    {
        var contents = new CountingCodes(MixedContents);

        _ = new InMemoryValueSet(contents);

        Assert.AreEqual(0, contents.Enumerations);
    }

    [TestMethod]
    public void IsCodeInValueSet_CodeAndSystemTestedRepeatedly_ReadsTheContentsOnce()
    {
        var contents = new CountingCodes(MixedContents);
        var valueSet = new InMemoryValueSet(contents);

        foreach (var code in QueryCodes)
            foreach (var system in QuerySystems)
                _ = IsCodeInValueSet(valueSet, code, system);

        Assert.AreEqual(1, contents.Enumerations);
    }

    [TestMethod]
    public void IsCodeInValueSet_FirstTestsOnManyThreads_ReadsTheContentsOnceAndAnswersEveryTest()
    {
        const int threadCount = 16;
        const int rounds = 50;

        var reference = Reference(MixedContents);
        var expected = QueryCodes.SelectMany(code => QuerySystems.Select(system => IsCodeInValueSet(reference, code, system))).ToArray();

        for (var round = 0; round < rounds; round++)
        {
            var contents = new CountingCodes(MixedContents);
            var valueSet = new InMemoryValueSet(contents);
            var answers = new bool[threadCount][];
            using var barrier = new Barrier(threadCount);

            var threads = Enumerable.Range(0, threadCount)
                .Select(thread => new Thread(() =>
                {
                    barrier.SignalAndWait();
                    answers[thread] = QueryCodes.SelectMany(code => QuerySystems.Select(system => IsCodeInValueSet(valueSet, code, system))).ToArray();
                }))
                .ToList();
            threads.ForEach(thread => thread.Start());
            threads.ForEach(thread => thread.Join());

            Assert.AreEqual(1, contents.Enumerations, $"round {round}");
            foreach (var answer in answers)
                CollectionAssert.AreEqual(expected, answer, $"round {round}");
        }
    }

    [TestMethod]
    [DataRow("1", DisplayName = "One code in many code systems")]
    [DataRow(null, DisplayName = "Entries without a code in many code systems")]
    public void IsCodeInValueSet_ManyCodeSystemsForOneCode_BuildsTheIndexInTimeProportionalToTheContents(string? code)
    {
        // An index that searches the code systems of a code one by one takes minutes to build for this many of them.
        const int systemCount = 100_000;
        var contents = Enumerable.Range(0, systemCount).Select(system => new CqlCode(code, $"http://example.org/system-{system}")).ToList();
        var valueSet = new InMemoryValueSet(contents);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var first = IsCodeInValueSet(valueSet, code, "HTTP://EXAMPLE.ORG/SYSTEM-0");
        stopwatch.Stop();

        Assert.IsTrue(first);
        Assert.IsTrue(IsCodeInValueSet(valueSet, code, $"http://example.org/system-{systemCount - 1}"));
        Assert.IsFalse(IsCodeInValueSet(valueSet, code, $"http://example.org/system-{systemCount}"));
        Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(20), $"The first test took {stopwatch.Elapsed}.");
    }

    private sealed class CountingCodes(IReadOnlyCollection<CqlCode> codes) : IEnumerable<CqlCode>
    {
        private int _enumerations;

        public int Enumerations => Volatile.Read(ref _enumerations);

        public IEnumerator<CqlCode> GetEnumerator()
        {
            Interlocked.Increment(ref _enumerations);
            return codes.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
