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
/// The reference translator writes the minimum Integer and the minimum Long as a Negate over a
/// literal that holds the digits alone, one above the maximum of the type. The fixture is its ELM
/// for both, alone and as an interval boundary; each gives the minimum of its type (Appendix B,
/// Types, Integer and Long: the ranges start at -2^31 and -2^63).
/// </summary>
[TestClass]
public class MinimumLiteralReferenceElmTests
{
    private static readonly FileInfo FixtureFile = new(Path.Combine("Input", "ELM", "Test", "MinimumLiteralReferenceTest-1.0.0.json"));

    private static LibrarySetInvoker _librarySetInvoker = null!;
    private static LibraryInvoker _library = null!;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _librarySetInvoker = new ElmToolkit()
                             .AddElmFiles(new[] { FixtureFile })
                             .CreateLibrarySetInvoker();

        _library = _librarySetInvoker.LibraryInvokers[(CqlVersionedLibraryIdentifier)"MinimumLiteralReferenceTest-1.0.0"]!;
    }

    [ClassCleanup]
    public static void Cleanup() => _librarySetInvoker?.Dispose();

    [TestMethod]
    public void NegatedLiteralAboveTheIntegerMaximum_IsTheMinimumInteger() =>
        _library.Invoke<object>("IntegerMinimum", FhirCqlContext.ForBundle()).Should().Be(int.MinValue);

    [TestMethod]
    public void NegatedLiteralAboveTheLongMaximum_IsTheMinimumLong() =>
        _library.Invoke<object>("LongMinimum", FhirCqlContext.ForBundle()).Should().Be(long.MinValue);

    [TestMethod]
    public void IntervalBoundary_IsTheMinimumInteger() =>
        _library.Invoke<CqlInterval<int?>>("IntegerMinimumBoundary", FhirCqlContext.ForBundle())!.low.Should().Be(int.MinValue);

    [TestMethod]
    public void IntervalBoundary_IsTheMinimumLong() =>
        _library.Invoke<CqlInterval<long?>>("LongMinimumBoundary", FhirCqlContext.ForBundle())!.low.Should().Be(long.MinValue);

    [TestMethod]
    public void NegatedLiteralsInRange_AreNegated()
    {
        _library.Invoke<object>("IntegerAboveMinimum", FhirCqlContext.ForBundle()).Should().Be(-int.MaxValue);
        _library.Invoke<object>("LongAboveMinimum", FhirCqlContext.ForBundle()).Should().Be(-long.MaxValue);
    }
}
