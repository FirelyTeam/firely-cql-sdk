/*
 * Copyright (c) 2026, Firely, NCQA and contributors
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
/// The reference translator declares every <c>Power</c> of Integers as Integer and of Longs as Long, whatever the
/// exponent is. The fixture is its ELM. Such a power stays an Integer or Long one, and is null when the result is
/// outside the range of that type or is a fraction (Appendix B, Arithmetic Operators, Power: "If the result of the
/// operation cannot be represented, the result is null."). Only a power with a negative constant exponent becomes
/// a Decimal one.
/// </summary>
[TestClass]
public class PowerReferenceElmTests
{
    private static readonly FileInfo FixtureFile = new(Path.Combine("Input", "ELM", "Test", "PowerReferenceTest-1.0.0.json"));

    private static LibrarySetInvoker _librarySetInvoker = null!;
    private static LibraryInvoker _library = null!;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _librarySetInvoker = new ElmToolkit()
                             .AddElmFiles(new[] { FixtureFile })
                             .CreateLibrarySetInvoker();

        _library = _librarySetInvoker.LibraryInvokers[(CqlVersionedLibraryIdentifier)"PowerReferenceTest-1.0.0"]!;
    }

    [ClassCleanup]
    public static void Cleanup() => _librarySetInvoker?.Dispose();

    [DataTestMethod]
    [DataRow("Constant", 8)]
    [DataRow("Variable", 8)]
    [DataRow("MinusOneVariableNegative", -1)]
    [DataRow("IntegerOverflow", null)]
    [DataRow("VariableNegative", null)]
    public void PowerOfIntegers_IsAnIntegerOrNull(string define, int? expected) =>
        Invoke(define).Should().Be(expected);

    [DataTestMethod]
    [DataRow("LongConstant", 4611686018427387904L)]
    [DataRow("LongOverflow", null)]
    public void PowerOfLongs_IsALongOrNull(string define, long? expected) =>
        Invoke(define).Should().Be(expected);

    [DataTestMethod]
    [DataRow("NegativeConstant", "0.25")]
    [DataRow("Decimals", "8")]
    public void PowerWithNegativeConstantExponentOrOfDecimals_IsADecimal(string define, string expected) =>
        Invoke(define).Should().BeOfType<decimal>().Which.Should().Be(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));

    private static object? Invoke(string define) =>
        _library.Invoke<object>(define, FhirCqlContext.ForBundle());
}
