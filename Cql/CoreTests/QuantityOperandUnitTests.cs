/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using System.Globalization;
using Fhir.Metrics;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// Multiplying and dividing quantities answers in the units of the operands.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class QuantityOperandUnitTests
{
    private const string UcumSystem = "http://unitsofmeasure.org";

    private static ICqlOperators GetOperators() => FhirCqlContext.WithDataSource().Operators;

    [TestMethod]
    // CQL Reference, Multiply
    [DataRow("12", "cm", "3", "cm", "36", "cm2")]
    [DataRow("3", "cm", "12", "cm2", "36", "cm3")]
    // cql-tests Multiply1CMBy2CM
    [DataRow("1.0", "cm", "2.0", "cm", "2.00", "cm2")]
    // Operands whose complete units are commensurable move to the most granular unit, in either operand order
    // (FHIRPath, quantity multiplication and division).
    [DataRow("2", "m", "3", "cm", "600", "cm2")]
    [DataRow("3", "cm", "2", "m", "600", "cm2")]
    [DataRow("2", "[in_i]", "2", "cm", "10.16", "cm2")]
    [DataRow("1", "/m", "1", "/cm", "100", "/m2")]
    [DataRow("1", "/cm", "1", "/m", "100", "/m2")]
    [DataRow("1", "km/g", "1", "m/mg", "1", "km2/g2")]
    [DataRow("1", "m/mg", "1", "km/g", "1", "m2/mg2")]
    // Single terms of units that are not commensurable as a whole are not converted.
    [DataRow("2", "m/s", "1", "h", "2", "m.h/s")]
    [DataRow("10", "m/s", "10", "s", "100", "m")]
    // Units that cancel leave no unit.
    [DataRow("2", "/min", "2", "min", "4", "1")]
    [DataRow("2", "mg/d", "3", "d", "6", "mg")]
    [DataRow("3", "m.s-1", "2", "s", "6", "m")]
    // Units of different dimensions are kept side by side.
    [DataRow("2", "kg", "2", "m/s2", "4", "kg.m/s2")]
    [DataRow("2", "mm[Hg]", "3", "mm[Hg]", "6", "mm[Hg]2")]
    [DataRow("2", "s-1", "3", "s-1", "6", "/s2")]
    // Units without a dimension are not converted into each other.
    [DataRow("2", "%", "3", "cm", "6", "%.cm")]
    [DataRow("2", "%", "3", "[ppm]", "6", "%.[ppm]")]
    [DataRow("2", "[IU]", "3", "mL", "6", "[IU].mL")]
    [DataRow("5", "{cells}/uL", "2", "uL", "10", "{cells}")]
    [DataRow("5", "10*3/uL", "2", "uL", "10", "10*3")]
    [DataRow("2", "{cells}", "3", "{cells}", "6", "{cells}.{cells}")]
    [DataRow("2", "mg{total}", "3", "mg{total}", "6", "mg2{total}")]
    public void Multiply_AnswersInOperandUnits(
        string leftValue, string leftUnit, string rightValue, string rightUnit, string expectedValue, string expectedUnit)
    {
        var left = Quantity(leftValue, leftUnit);
        var right = Quantity(rightValue, rightUnit);

        var result = GetOperators().Multiply(left, right);

        AssertQuantity(expectedValue, expectedUnit, result);
        Assert.IsTrue(FhirMetricService.Instance.Value.TryMultiply(
            (leftValue, leftUnit, UcumSystem), (rightValue, rightUnit, UcumSystem), out var canonical));
        AssertSameAmount(canonical!.Value, result!);
    }

    [TestMethod]
    // CQL Reference, Divide
    [DataRow("12", "cm2", "3", "cm", "4", "cm")]
    [DataRow("5", "mg", "1", "d", "5", "mg/d")]
    [DataRow("3", "mg", "2", "mL", "1.5", "mg/mL")]
    [DataRow("6", "kg", "2", "s", "3", "kg/s")]
    [DataRow("1", "1", "2", "min", "0.5", "/min")]
    [DataRow("6", "mg/dL", "2", "mg", "3", "/dL")]
    [DataRow("6", "mg", "2", "L.d", "3", "mg/L/d")]
    [DataRow("6", "m", "2", "s2", "3", "m/s2")]
    [DataRow("120", "m", "60", "s", "2", "m/s")]
    // Operands whose complete units are commensurable move to the most granular unit, in either operand order
    // (FHIRPath, quantity multiplication and division).
    [DataRow("4", "m", "2", "cm", "200", "1")]
    [DataRow("10", "cm", "4", "m", "0.025", "1")]
    [DataRow("2", "kg", "1", "g", "2000", "1")]
    [DataRow("6", "mg", "2", "kg", "0.000003", "1")]
    [DataRow("1", "/m", "1", "/cm", "0.01", "1")]
    [DataRow("1", "/cm", "1", "/m", "100", "1")]
    [DataRow("1", "km/g", "1", "m/mg", "1", "1")]
    [DataRow("1", "m/mg", "1", "km/g", "1", "1")]
    // Single terms of units that are not commensurable as a whole are not converted.
    [DataRow("6", "m2", "2", "cm", "3", "m2/cm")]
    [DataRow("6", "g/d", "2", "mg", "3", "g/d/mg")]
    [DataRow("6", "mg", "2", "kg.d", "3", "mg/kg/d")]
    // Units without a dimension are not converted into each other.
    [DataRow("6", "%", "2", "[ppm]", "3", "%/[ppm]")]
    [DataRow("6", "{cells}", "2", "uL", "3", "{cells}/uL")]
    [DataRow("6", "mL", "2", "{dose}", "3", "mL/{dose}")]
    public void Divide_AnswersInOperandUnits(
        string leftValue, string leftUnit, string rightValue, string rightUnit, string expectedValue, string expectedUnit)
    {
        var left = Quantity(leftValue, leftUnit);
        var right = Quantity(rightValue, rightUnit);

        var result = GetOperators().Divide(left, right);

        AssertQuantity(expectedValue, expectedUnit, result);
        Assert.IsTrue(FhirMetricService.Instance.Value.TryDivide(
            (leftValue, leftUnit, UcumSystem), (rightValue, rightUnit, UcumSystem), out var canonical));
        AssertSameAmount(canonical!.Value, result!);
    }

    [TestMethod]
    [DataRow("7", "m", "2", "s", "3", "m/s")]
    [DataRow("7", "cm2", "2", "cm", "3", "cm")]
    [DataRow("1", "m", "30", "cm", "3", "1")]
    public void TruncatedDivide_AnswersInOperandUnits(
        string leftValue, string leftUnit, string rightValue, string rightUnit, string expectedValue, string expectedUnit)
    {
        var result = GetOperators().TruncatedDivide(Quantity(leftValue, leftUnit), Quantity(rightValue, rightUnit));

        AssertQuantity(expectedValue, expectedUnit, result);
    }

    /// <summary>
    /// Parentheses group the terms they hold, and a whole number is a factor of the unit.
    /// </summary>
    [TestMethod]
    [DataRow("2", "mL/(kg.h)", "70", "kg", "140", "mL/h")]
    [DataRow("2", "mL/(kg.h)", "3", "h", "6", "mL/kg")]
    [DataRow("2", "mg/(kg.d)", "3", "kg.d", "6", "mg")]
    [DataRow("2", "kg", "3", "mL/(kg.h)", "6", "mL/h")]
    [DataRow("2", "/(m.s)", "3", "(m)", "6", "/s")]
    // Operands whose complete units are commensurable move to the most granular unit.
    [DataRow("2", "mL/(kg.h)", "3", "mL/kg/h", "6", "mL2/kg2/h2")]
    [DataRow("2", "L/(kg.h)", "3", "mL/(kg.h)", "6000", "mL2/kg2/h2")]
    [DataRow("3", "mL/(kg.h)", "2", "L/(kg.h)", "6000", "mL2/kg2/h2")]
    // A number factor stays in the unit.
    [DataRow("2", "10.L/min", "3", "min", "6", "10.L")]
    [DataRow("2", "mg/(8.h)", "3", "h", "6", "mg/8")]
    [DataRow("2", "10.L", "3", "10.m", "6", "10.10.L.m")]
    [DataRow("2", "2.5.m", "3", "s", "6", "2.5.m.s")]
    // A number factor counts towards the size of a unit.
    [DataRow("2", "10.L/min", "3", "L/min", "60", "L2/min2")]
    [DataRow("3", "L/min", "2", "10.L/min", "60", "L2/min2")]
    [DataRow("2", "10.L/min", "3", "100.L/min", "60", "10.10.L2/min2")]
    [DataRow("2", "mg/(8.h)", "8", "mg/h", "128", "mg2/8/8/h2")]
    public void Multiply_UnitWithParenthesesOrNumberFactor_AnswersInOperandUnits(
        string leftValue, string leftUnit, string rightValue, string rightUnit, string expectedValue, string expectedUnit)
    {
        var result = GetOperators().Multiply(Quantity(leftValue, leftUnit), Quantity(rightValue, rightUnit));

        AssertQuantity(expectedValue, expectedUnit, result);
    }

    [TestMethod]
    [DataRow("6", "mL/(kg.h)", "2", "mL", "3", "/kg/h")]
    [DataRow("6", "mL", "2", "kg.h", "3", "mL/kg/h")]
    [DataRow("6", "mL/h", "2", "(kg)", "3", "mL/h/kg")]
    [DataRow("6", "mL", "2", "mL/(kg.h)", "3", "kg.h")]
    // Operands whose complete units are commensurable move to the most granular unit.
    [DataRow("6", "mL/(kg.h)", "2", "mL/kg/h", "3", "1")]
    [DataRow("6", "L/(kg.h)", "2", "mL/(kg.h)", "3000", "1")]
    [DataRow("6", "mL/(kg.h)", "2", "L/(kg.h)", "0.003", "1")]
    // A number factor stays in the unit.
    [DataRow("6", "10.L/min", "2", "L", "3", "10/min")]
    [DataRow("6", "mg", "2", "8.h", "3", "mg/8/h")]
    [DataRow("6", "10.L", "2", "10.m", "3", "L/m")]
    [DataRow("6", "10.L", "2", "m", "3", "10.L/m")]
    // A number factor counts towards the size of a unit.
    [DataRow("6", "10.L", "2", "L", "30", "1")]
    [DataRow("6", "10.L/min", "2", "L/min", "30", "1")]
    [DataRow("6", "L/min", "2", "10.L/min", "0.3", "1")]
    [DataRow("6", "10.L/min", "2", "10.L/min", "3", "1")]
    [DataRow("48", "mg/(24.h)", "1", "mg/h", "2", "1")]
    public void Divide_UnitWithParenthesesOrNumberFactor_AnswersInOperandUnits(
        string leftValue, string leftUnit, string rightValue, string rightUnit, string expectedValue, string expectedUnit)
    {
        var result = GetOperators().Divide(Quantity(leftValue, leftUnit), Quantity(rightValue, rightUnit));

        AssertQuantity(expectedValue, expectedUnit, result);
    }

    [TestMethod]
    [DataRow("kg", "not-a-unit")]
    [DataRow("not-a-unit", "kg")]
    [DataRow("kg", "m[H2O")]
    [DataRow("kg", "m{open")]
    [DataRow("kg", "(m")]
    [DataRow("kg", "m)")]
    [DataRow("kg", "()")]
    [DataRow("kg", "0.m")]
    [DataRow("kg", "10+3/uL")]
    [DataRow("kg", "10-3.L")]
    [DataRow("kg", "g/12h")]
    public void MultiplyAndDivide_InvalidUnit_ReturnNull(string leftUnit, string rightUnit)
    {
        var ops = GetOperators();
        var left = new CqlQuantity(3m, leftUnit);
        var right = new CqlQuantity(2m, rightUnit);

        Assert.IsNull(ops.Multiply(left, right));
        Assert.IsNull(ops.Divide(left, right));
        Assert.IsNull(ops.TruncatedDivide(left, right));
    }

    [TestMethod]
    public void Multiply_ValueOutOfRange_ReturnsNull()
    {
        var result = GetOperators().Multiply(new CqlQuantity(decimal.MaxValue, "m"), new CqlQuantity(2m, "cm"));

        Assert.IsNull(result);
    }

    private static CqlQuantity Quantity(string value, string unit) =>
        new(decimal.Parse(value, CultureInfo.InvariantCulture), unit);

    private static void AssertQuantity(string expectedValue, string expectedUnit, CqlQuantity? actual)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual(expectedUnit, actual.unit);
        Assert.AreEqual(decimal.Parse(expectedValue, CultureInfo.InvariantCulture), actual.value);
    }

    /// <summary>
    /// The result is a valid UCUM quantity for the same amount as the metric service's canonical answer.
    /// </summary>
    private static void AssertSameAmount((string value, string unit, string? codesystem) canonical, CqlQuantity actual)
    {
        string actualValue = actual.value!.Value.ToString(CultureInfo.InvariantCulture);
        Assert.IsTrue(
            FhirMetricService.Instance.Value.TryCanonicalize((actualValue, actual.unit!, UcumSystem), out var actualCanonical),
            $"'{actual.unit}' is not a valid UCUM unit.");

        Assert.AreEqual(WithoutUnity(canonical.unit), WithoutUnity(actualCanonical!.Value.unit));

        decimal expected = decimal.Parse(canonical.value, NumberStyles.Float, CultureInfo.InvariantCulture);
        decimal actualAmount = decimal.Parse(actualCanonical.Value.value, NumberStyles.Float, CultureInfo.InvariantCulture);
        Assert.IsTrue(
            Math.Abs(expected - actualAmount) <= Math.Abs(expected) * 0.000000000001m,
            $"Expected {expected} {canonical.unit}, but got {actualAmount} {actualCanonical.Value.unit}.");

        // A canonical unit without a dimension is written as nothing, as the unity or as a product of unities.
        static string WithoutUnity(string unit) =>
            string.Join('.', unit.Split('.').Where(axis => axis.Any(c => !char.IsAsciiDigit(c) && c != '-')));
    }
}
