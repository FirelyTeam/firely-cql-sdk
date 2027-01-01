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
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// The reference translator types a <c>collapse</c> over intervals that have no point type, such as
/// <c>collapse { Interval(null, null) }</c>, as a Collapse over a list of intervals of Any. The fixture
/// is its ELM for such expressions.
/// </summary>
[TestClass]
public class CollapseIntervalsOfAnyReferenceElmTests
{
    private static readonly FileInfo FixtureFile = new(Path.Combine("Input", "ELM", "Test", "CollapseIntervalsOfAnyReferenceTest-1.0.0.json"));

    private static LibrarySetInvoker _librarySetInvoker = null!;
    private static LibraryInvoker _library = null!;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _librarySetInvoker = new ElmToolkit()
                             .AddElmFiles(new[] { FixtureFile })
                             .CreateLibrarySetInvoker();

        _library = _librarySetInvoker.LibraryInvokers[(CqlVersionedLibraryIdentifier)"CollapseIntervalsOfAnyReferenceTest-1.0.0"]!;
    }

    [ClassCleanup]
    public static void Cleanup() => _librarySetInvoker?.Dispose();

    // Appendix B, Interval Operators, Collapse: "If the list of intervals contains a single interval, the
    // result is a list with that interval. If the list of intervals contains nulls, they will be excluded
    // from the resulting list."
    [DataTestMethod]
    [DataRow("UnknownInterval", "()")]
    [DataRow("UnknownIntervalPerDay", "()")]
    [DataRow("UnknownIntervalTwice", "() ()")]
    [DataRow("WholeDomainTwice", "[]")]
    [DataRow("WholeDomainAndUnknownInterval", "[]")]
    [DataRow("UnknownIntervalAndNull", "()")]
    public void CollapseOfIntervalsOfAny_MergesOnlyWhatIsKnownToOverlap(string define, string expected)
    {
        var result = _library.Invoke<IEnumerable<CqlInterval<object>>>(define, FhirCqlContext.ForBundle());

        result.Should().NotBeNull();
        result!.Should().OnlyContain(interval => interval != null && interval.low == null && interval.high == null);
        string.Join(" ", result!.Select(interval => (interval.lowClosed == true ? "[" : "(") + (interval.highClosed == true ? "]" : ")")))
              .Should().Be(expected);
    }

    [TestMethod]
    public void CollapseOfATypedNullList_IsNull()
    {
        var result = _library.Invoke<object>("TypedNullList", FhirCqlContext.ForBundle());

        result.Should().BeNull();
    }
}
