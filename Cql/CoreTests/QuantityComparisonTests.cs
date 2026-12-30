/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using System.Globalization;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// Equality, ordering and duplicates of quantities, in one unit and across units.
/// </summary>
[TestClass]
public class QuantityComparisonTests
{
    private static readonly ICqlOperators Operators = FhirCqlContext.WithDataSource().Operators;

    private static CqlQuantity Quantity(string value, string unit) =>
        new(decimal.Parse(value, CultureInfo.InvariantCulture), unit);

    [TestMethod]
    // In one unit the values compare as Decimals do, on eight digits after the decimal point.
    [DataRow("3.3333333333333333333333333333", "m", "3.33333333", "m", 0)]
    [DataRow("1.000000001", "cm", "1", "cm", 0)]
    [DataRow("1.00000001", "cm", "1", "cm", 1)]
    [DataRow("0.25", "mg/d", "0.125", "mg/d", 1)]
    [DataRow("0.25", "mg/d", "6", "mg/d", -1)]
    [DataRow("0.25", "mg/d", "0.250", "mg/d", 0)]
    // Across units the amounts compare exactly, also below the scale of a Decimal in base units.
    [DataRow("0.25", "mg/d", "125", "ug/d", 1)]
    [DataRow("0.25", "mg/d", "0.125", "mg.d-1", 1)]
    [DataRow("0.0000000028935185185185185185", "g.s-1", "0.125", "mg/d", 1)]
    [DataRow("5", "uL", "0.002", "mL", 1)]
    [DataRow("5", "ng", "0.002", "ug", 1)]
    [DataRow("2000", "pg", "1", "ng", 1)]
    [DataRow("2", "mL/h", "40", "mL/d", 1)]
    [DataRow("90", "mg/kg/d", "2", "mg/kg/h", 1)]
    [DataRow("1001", "g", "1", "kg", 1)]
    [DataRow("-5", "ng", "-1", "ug", 1)]
    [DataRow("1", "g", "1000.000001", "mg", -1)]
    [DataRow("0.25", "mg/d", "250", "ug/d", 0)]
    [DataRow("24", "ug/h", "0.576", "mg/d", 0)]
    [DataRow("90", "mg/kg/d", "3.75", "mg/kg/h", 0)]
    [DataRow("1", "L/min", "60", "L/h", 0)]
    [DataRow("0.000005", "L", "5", "uL", 0)]
    [DataRow("60", "/min", "1", "Hz", 0)]
    [DataRow("1", "mmol/mmol", "100", "%", 0)]
    [DataRow("1", "umol/mol", "1", "[ppm]", 0)]
    [DataRow("1", "a", "12", "mo", 0)]
    public void Compare_OrdersQuantities(string leftValue, string leftUnit, string rightValue, string rightUnit, int expected)
    {
        var left = Quantity(leftValue, leftUnit);
        var right = Quantity(rightValue, rightUnit);

        Assert.AreEqual(expected == 0, Operators.Equal(left, right));
        Assert.AreEqual(expected > 0, Operators.Greater(left, right));
        Assert.AreEqual(expected < 0, Operators.Less(left, right));
        Assert.AreEqual(expected == 0, Operators.Equal(right, left));
        Assert.AreEqual(expected < 0, Operators.Greater(right, left));
    }

    [TestMethod]
    [DataRow("3.3333333333333333333333333333", "m", "3.33333333", "m")]
    [DataRow("1.000000001", "cm", "1", "cm")]
    [DataRow("1", "cm", "0.01", "m")]
    [DataRow("0.25", "mg/d", "250", "ug/d")]
    [DataRow("24", "ug/h", "0.576", "mg/d")]
    [DataRow("1", "a", "12", "mo")]
    [DataRow("1.0", "mg", "1.00", "mg")]
    public void Distinct_TakesEqualQuantitiesAsOne(string leftValue, string leftUnit, string rightValue, string rightUnit)
    {
        var left = Quantity(leftValue, leftUnit);
        var right = Quantity(rightValue, rightUnit);

        Assert.AreEqual(true, Operators.Equal(left, right));
        Assert.AreEqual(1, Operators.Distinct<CqlQuantity>([left, right])!.Count());
        Assert.AreEqual(1, Operators.Union<CqlQuantity>([left], [right])!.Count());
    }

    [TestMethod]
    [DataRow("mmHg")]
    [DataRow("foo")]
    public void Compare_InvalidUnitOnBothSides_IsNull(string unit)
    {
        var left = Quantity("1", unit);
        var right = Quantity("1", unit);

        Assert.IsNull(Operators.Equal(left, right));
        Assert.IsNull(Operators.Less(left, right));
        Assert.IsNull(Operators.Add(left, right));
    }

    [TestMethod]
    [DataRow("mmHg")]
    [DataRow("foo")]
    public void Aggregates_InvalidUnitOnAllItems_AreNullAsTheOperatorsAre(string unit)
    {
        CqlQuantity[] items = [Quantity("1", unit), Quantity("3", unit)];

        Assert.IsNull(Operators.Add(items[0], items[1]));
        Assert.IsNull(Operators.Sum(items));
        Assert.IsNull(Operators.Avg(items));
        Assert.IsNull(Operators.Median(items));
        Assert.IsNull(Operators.Multiply(items[0], items[1]));
        Assert.IsNull(Operators.Product(items));
        Assert.IsNull(Operators.StdDev(items));
        Assert.IsNull(Operators.Variance(items));
        Assert.IsNull(Operators.PopulationStdDev(items));
        Assert.IsNull(Operators.PopulationVariance(items));
    }

    [TestMethod]
    public void Compare_QuotientOfADoseAndDays_ComparesWithADailyDose()
    {
        var dailyDose = Operators.Divide(Quantity("1.25", "mg"), Quantity("5", "d"))!;

        Assert.AreEqual(true, Operators.Greater(dailyDose, Quantity("0.125", "mg/d")));
        Assert.AreEqual(false, Operators.Equal(dailyDose, Quantity("0.125", "mg/d")));
        Assert.AreEqual(true, Operators.Less(dailyDose, Quantity("6", "mg/d")));
        Assert.AreEqual(true, Operators.Equal(dailyDose, Quantity("0.25", "mg/d")));
    }
}
