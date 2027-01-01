/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// The value, its scale and the unit of quantity results.
/// </summary>
[TestClass]
public class QuantityUnitTests
{
    private const string OverflowCode = "CqlOperators.ArithmeticOperators.";

    private static readonly ICqlOperators Operators = FhirCqlContext.WithDataSource().Operators;

    [TestMethod]
    // Multiply and Divide answer in the units of the operands.
    [DataRow("1.0 'cm'", "*", "2.0 'cm'", "2.00 'cm2'")]
    [DataRow("100 'mL/h'", "*", "30 'min'", "50 'mL'")]
    [DataRow("70 'kg'", "*", "2 'mg/kg'", "140 'mg'")]
    [DataRow("2 'mmol/L'", "*", "3 'L'", "6 'mmol'")]
    [DataRow("5.0 'mg'", "*", "2.0", "10.00 'mg'")]
    [DataRow("12.0 'cm2'", "/", "3 'cm'", "4.0 'cm'")]
    [DataRow("90 'mg/dL'", "/", "5 'mmol/L'", "180 'mg/mmol'")]
    [DataRow("350 'mg'", "/", "70 'kg'", "5 'mg/kg'")]
    [DataRow("6 'm'", "/", "2 'm'", "3 '1'")]
    [DataRow("1", "/", "2 'mg'", "0.5 '/mg'")]
    [DataRow("37 'Cel'", "/", "2 'h'", "18.5 'Cel/h'")]
    // TruncatedDivide counts how often the right operand fits when the units are commensurable.
    [DataRow("250 'cm'", "div", "1 'm'", "2 '1'")]
    [DataRow("7 'cm2'", "div", "2 'cm'", "3 'cm'")]
    [DataRow("7 'mg'", "div", "2", "3 'mg'")]
    // Modulo, Add and Subtract answer in the smaller unit.
    [DataRow("1.0 'm'", "mod", "30.0 'cm'", "10.0 'cm'")]
    [DataRow("10 'g'", "mod", "3", "1 'g'")]
    [DataRow("1 'm'", "+", "1 'cm'", "101 'cm'")]
    [DataRow("1 'cm'", "-", "1 'm'", "-99 'cm'")]
    [DataRow("60 '/min'", "-", "1 'Hz'", "0 '/min'")]
    [DataRow("0.5", "+", "50 '%'", "100.0 '%'")]
    // An arbitrary unit is commensurable only with itself.
    [DataRow("1 '[IU]'", "+", "1 '[arb'U]'", null)]
    [DataRow("1 '[IU]'", "+", "1", null)]
    [DataRow("1 '[IU]/mL'", "+", "1 '[IU]/L'", "1001 '[IU]/L'")]
    // A unit that is not valid UCUM gives null, also next to the same unit.
    [DataRow("1 'foo'", "+", "1 'foo'", null)]
    [DataRow("1 'foo'", "*", "2", null)]
    [DataRow("1 'foo'", "/", "1 'foo'", null)]
    [DataRow("1 'foo'", "div", "1 'foo'", null)]
    [DataRow("1 'foo'", "mod", "1 'foo'", null)]
    [DataRow("6 'mg'", "/", "0 'mg'", null)]
    // A calendar duration calculates with the same duration and with a plain number.
    [DataRow("2 'years'", "*", "3", "6 'years'")]
    [DataRow("3", "*", "2 'day'", "6 'day'")]
    [DataRow("10 'days'", "/", "4", "2.5 'days'")]
    [DataRow("10 'days'", "/", "2 'day'", "5 '1'")]
    [DataRow("10 'days'", "mod", "3 'day'", "1 'days'")]
    [DataRow("10 'days'", "+", "3 'day'", "13 'days'")]
    [DataRow("2 'days'", "*", "3 'days'", null)]
    [DataRow("6", "/", "3 'days'", null)]
    [DataRow("1 'year'", "+", "1 'a'", null)]
    [DataRow("6 'mg'", "/", "3 'days'", null)]
    public void Arithmetic_ResultText(string left, string operation, string right, string? expected)
    {
        var (x, y) = (Quantity(left), Quantity(right));
        var result = operation switch
        {
            "+"   => Operators.Add(x, y),
            "-"   => Operators.Subtract(x, y),
            "*"   => Operators.Multiply(x, y),
            "/"   => Operators.Divide(x, y),
            "div" => Operators.TruncatedDivide(x, y),
            _     => Operators.Modulo(x, y),
        };

        result?.ToString().Should().Be(expected);
        if (expected is null)
            result.Should().BeNull();
    }

    /// <summary>
    /// CQL 1.5.3, Appendix B, Add: "When a quantity has no units specified, it is treated as a quantity with the default
    /// unit ('1')."
    /// </summary>
    [TestMethod]
    public void Arithmetic_QuantityWithoutAUnit_HasTheDefaultUnit()
    {
        var noUnit = new CqlQuantity(6m, null);

        Operators.Add(noUnit, noUnit)!.ToString().Should().Be("12 '1'");
        Operators.Multiply(noUnit, Quantity("2 'mg'"))!.ToString().Should().Be("12 'mg'");
        Operators.Divide(Quantity("12 'mg'"), noUnit)!.ToString().Should().Be("2 'mg'");
        Operators.Modulo(Quantity("8 'mg'"), noUnit)!.ToString().Should().Be("2 'mg'");
    }

    /// <summary>
    /// A result that cannot be represented is null with a warning; units that do not go together are null without one.
    /// </summary>
    [TestMethod]
    [DataRow("79228162514264337593543950335 'kg'", "+", "1 'mg'", OverflowCode + "Add")]
    [DataRow("79228162514264337593543950335 'mg'", "*", "2 'mg'", OverflowCode + "Multiply")]
    [DataRow("0.0000000000000000000000000001 'm'", "/", "10 's'", OverflowCode + "Divide")]
    [DataRow("1 'm'", "+", "1 'g'", null)]
    [DataRow("1 'm'", "/", "0 'g'", null)]
    [DataRow("1 'foo'", "*", "1 'g'", null)]
    [DataRow("2 'days'", "*", "3 'days'", null)]
    public void Arithmetic_WithoutAResult_WarnsOnlyWhenTheResultCannotBeRepresented(string left, string operation, string right, string? expectedWarning)
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) => warnings.Add(e.Code);
        var (x, y) = (Quantity(left), Quantity(right));

        var result = operation switch
        {
            "+" => operators.Add(x, y),
            "*" => operators.Multiply(x, y),
            _   => operators.Divide(x, y),
        };

        result.Should().BeNull();
        warnings.Should().Equal(expectedWarning is null ? [] : [expectedWarning]);
    }

    /// <summary>
    /// CQL 1.5.3, Appendix B, Equal: "Attempting to operate on quantities with invalid units will result in a null."
    /// Equivalence is never null, and two quantities with the same value and the same unit text are the same value.
    /// </summary>
    [TestMethod]
    public void Comparison_InvalidUnit()
    {
        var quantity = Quantity("1 'foo'");

        Operators.Equal(quantity, Quantity("1 'foo'")).Should().BeNull();
        Operators.Equal(quantity, quantity).Should().BeNull();
        Operators.Less(quantity, Quantity("2 'foo'")).Should().BeNull();
        Operators.Equivalent(quantity, Quantity("1 'foo'")).Should().BeTrue();
        Operators.Equivalent(quantity, Quantity("2 'foo'")).Should().BeFalse();
    }

    /// <summary>
    /// Quantities in different units are compared by their exact amounts, and quantities in one unit as Decimals.
    /// </summary>
    [TestMethod]
    [DataRow("1 'a'", "12 'mo'", 0)]
    [DataRow("1 'a'", "365.25 'd'", 0)]
    [DataRow("60 '/min'", "1 'Hz'", 0)]
    [DataRow("0.000001 'kg'", "1 'mg'", 0)]
    [DataRow("0.00000001 'mg'", "0.00000002 'mg'", -1)]
    [DataRow("1.000000001 'm'", "100 'cm'", 1)]
    [DataRow("79228162514264337593543950335 'kg'", "1 'mg'", 1)]
    public void Comparison_IsExact(string left, string right, int expected)
    {
        var comparer = ((CqlOperators)Operators).Comparer;
        var (x, y) = (Quantity(left), Quantity(right));

        comparer.Compare(x, y, null).Should().Be(expected);
        comparer.Compare(y, x, null).Should().Be(-expected);
        if (expected == 0)
        {
            comparer.GetHashCode(x).Should().Be(comparer.GetHashCode(y));
            Operators.Equivalent(x, y).Should().BeTrue();
        }
    }

    private static CqlQuantity Quantity(string text)
    {
        var parts = text.Split(' ', 2);
        return new CqlQuantity(decimal.Parse(parts[0], CultureInfo.InvariantCulture), parts.Length == 1 ? "1" : parts[1][1..^1]);
    }
}
