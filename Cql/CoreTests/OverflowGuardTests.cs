/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// "Operations that cause arithmetic overflow or underflow, or otherwise cannot be performed (such as division by 0)
/// will result in null, rather than a run-time error" (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section
/// "Arithmetic Operators").
/// <para>
/// The guard returns null only for a result that cannot be represented. A zero that is the correct result (a zero
/// operand, a truncated quotient below one) is asserted as zero here, so the guard is shown not to mistake it for an
/// underflow. Conditions the specification defines as errors rather than overflow (invalid date, time or offset
/// components; an Integer or Long expand by a fractional per) are not the guard's business and keep throwing the
/// repo's <c>CqlException</c> types; their tests live beside the operators they belong to.
/// </para>
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class OverflowGuardTests
{
    [TestMethod]
    public void Multiply_DecimalProductTooSmallToRepresent_ReturnsNull()
    {
        Assert.IsNull(OverflowGuard.Multiply(1e-28m, 0.1m));
        Assert.IsNull(OverflowGuard.Multiply(-1e-28m, 0.1m));
    }

    [TestMethod]
    public void Divide_DecimalQuotientTooSmallToRepresent_ReturnsNull()
    {
        Assert.IsNull(OverflowGuard.Divide(1e-28m, 10m));
        Assert.IsNull(OverflowGuard.Divide(-1e-28m, 10m));
    }

    [TestMethod]
    public void Multiply_DecimalZeroOperand_ReturnsZero()
    {
        Assert.AreEqual(0m, OverflowGuard.Multiply(0m, 1e-28m));
        Assert.AreEqual(0m, OverflowGuard.Multiply(1e-28m, 0m));
        Assert.AreEqual(0m, OverflowGuard.Multiply(0m, decimal.MaxValue));
    }

    [TestMethod]
    public void Divide_DecimalZeroDividend_ReturnsZero()
    {
        Assert.AreEqual(0m, OverflowGuard.Divide(0m, 10m));
        Assert.AreEqual(0m, OverflowGuard.Divide(0m, 1e-28m));
    }

    [TestMethod]
    public void MultiplyAndDivide_DecimalSmallestRepresentableResult_ReturnsResult()
    {
        Assert.AreEqual(1e-28m, OverflowGuard.Multiply(1e-27m, 0.1m));
        Assert.AreEqual(1e-28m, OverflowGuard.Divide(1e-27m, 10m));
    }

    [TestMethod]
    public void Multiply_IntegerZeroOperand_ReturnsZero()
    {
        Assert.AreEqual(0, OverflowGuard.Multiply(0, 5));
        Assert.AreEqual(0L, OverflowGuard.Multiply(5L, 0L));
    }

    [TestMethod]
    public void TruncatedDivide_IntegerQuotientBelowOne_ReturnsZero()
    {
        Assert.AreEqual(0, OverflowGuard.TruncatedDivide(1, 10));
        Assert.AreEqual(0L, OverflowGuard.TruncatedDivide(-1L, 10L));
    }

    [TestMethod]
    public void TruncatedDivide_IntegerQuotientOutsideRange_ReturnsNull()
    {
        Assert.IsNull(OverflowGuard.TruncatedDivide(int.MinValue, -1));
        Assert.IsNull(OverflowGuard.TruncatedDivide(long.MinValue, -1L));
    }

    [TestMethod]
    public void ToDecimal_NonzeroDoubleTooSmallToRepresent_ReturnsNull()
    {
        Assert.IsNull(OverflowGuard.ToDecimal(1e-30));
        Assert.IsNull(OverflowGuard.ToDecimal(-1e-30));
        Assert.IsNull(OverflowGuard.ToDecimal(double.Epsilon));
    }

    [TestMethod]
    public void ToDecimal_Zero_ReturnsZero()
    {
        Assert.AreEqual(0m, OverflowGuard.ToDecimal(0.0));
        Assert.AreEqual(0m, OverflowGuard.ToDecimal(-0.0));
    }

    [TestMethod]
    public void ToDecimal_SmallestRepresentableMagnitude_ReturnsIt()
    {
        var result = OverflowGuard.ToDecimal(1e-28);

        Assert.IsNotNull(result);
        Assert.IsTrue(result > 0m);
    }

    /// <summary>
    /// The operators computed in <see cref="double"/> answer null with a warning for a nonzero result too small to
    /// represent as a Decimal.
    /// </summary>
    [TestMethod]
    public void Operators_DoubleResultTooSmallToRepresent_ReturnNullWithWarning()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) =>
        {
            if (e.Severity == "Warning")
                warnings.Add(e.Code);
        };

        Assert.IsNull(operators.Exp(-100m));
        Assert.IsNull(operators.Power(2m, -100m));
        Assert.IsNull(operators.Power(2, -100));
        CollectionAssert.AreEqual(
            new[] { "CqlOperators.ArithmeticOperators.Exp", "CqlOperators.ArithmeticOperators.Power", "CqlOperators.ArithmeticOperators.Power" },
            warnings);
    }

    /// <summary>
    /// <see cref="Math.Pow"/> and <see cref="Math.Exp"/> give exactly zero for a result below the smallest double.
    /// That zero is an underflow, and the result is null.
    /// </summary>
    [TestMethod]
    public void Operators_PowerAndExpUnderflowToExactZero_ReturnNullWithAWarning()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) =>
        {
            if (e.Severity == "Warning")
                warnings.Add(e.Code);
        };

        Assert.AreEqual(0d, Math.Pow(2d, -1100d));
        Assert.AreEqual(0d, Math.Exp(-1000d));

        Assert.IsNull(operators.Power(2m, -1100m));
        Assert.IsNull(operators.Power(-2m, -1101m));
        Assert.IsNull(operators.Power(2m, int.MinValue));
        Assert.IsNull(operators.Power(0.5m, 1100.5m));
        Assert.IsNull(operators.Exp(-1000m));
        Assert.AreEqual(5, warnings.Count);
    }

    [TestMethod]
    public void Operators_PowerOfZero_IsZero()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(0m, operators.Power(0m, 2m));
        Assert.AreEqual(0m, operators.Power(0m, 2.5m));
        Assert.AreEqual(0, operators.Power(0, 3));
        Assert.AreEqual(0L, operators.Power(0L, 3L));
    }

    [TestMethod]
    public void Operators_DecimalMultiplyAndDivideUnderflow_ReturnNull()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.IsNull(operators.Multiply(1e-28m, 0.1m));
        Assert.IsNull(operators.Divide(1e-28m, 10m));
        Assert.IsNull(operators.Multiply(new CqlQuantity(1e-28m, "mg"), new CqlQuantity(0.1m, "1")));
        Assert.IsNull(operators.Divide(new CqlQuantity(1e-28m, "mg"), new CqlQuantity(10m, "1")));
        Assert.IsNull(operators.Multiply(1e-20m, 1e-20m));
        Assert.IsNull(operators.Divide(1e-20m, 1e10m));
        Assert.AreEqual(0m, operators.Multiply(0m, 0.1m));
        Assert.AreEqual(0m, operators.Multiply(1e-20m, 0m));
        Assert.AreEqual(0m, operators.Divide(0m, 10m));
    }

    /// <summary>
    /// A logarithm is zero only for an argument of 1. An argument that is closer to 1 than a double can tell is
    /// computed as zero, which is an underflow.
    /// </summary>
    [TestMethod]
    public void Operators_LnAndLogUnderflowToExactZero_ReturnNull()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        const decimal nextToOne = 1.0000000000000000000000000001m;

        Assert.AreEqual(1d, (double)nextToOne);

        Assert.IsNull(operators.Ln(nextToOne));
        Assert.IsNull(operators.Log(nextToOne, 10m));
        Assert.AreEqual(0m, operators.Ln(1m));
        Assert.AreEqual(0m, operators.Log(1m, 10m));
    }

    /// <summary>
    /// A Decimal result that is not zero but closer to zero than the step size of 10^-8 underflows: comparison uses
    /// 8 digits after the decimal point, so the result would compare as zero where the specification asks for null.
    /// </summary>
    [TestMethod]
    public void Operators_DecimalResultBelowTheStepSize_ReturnsNullWithAWarning()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) =>
        {
            if (e.Severity == "Warning")
                warnings.Add(e.Code);
        };

        Assert.IsNull(operators.Multiply(0.0001m, 0.00001m));
        Assert.IsNull(operators.Multiply(-0.0001m, 0.00001m));
        Assert.IsNull(operators.Divide(1.0m, 1000000000.0m));
        Assert.IsNull(operators.Power(0.001m, 3.0m));
        Assert.IsNull(operators.Power(10, -9));
        Assert.IsNull(operators.Power(10L, -9L));
        Assert.IsNull(operators.Exp(-20m));
        Assert.IsNull(operators.Log(1.00000001m, 10.0m));
        Assert.IsNull(operators.Multiply(new CqlQuantity(0.0001m, "mg"), new CqlQuantity(0.00001m, "1")));
        Assert.IsNull(operators.Divide(new CqlQuantity(1.0m, "mg"), new CqlQuantity(1000000000.0m, "mg")));
        CollectionAssert.AreEqual(
            new[]
            {
                "CqlOperators.ArithmeticOperators.Multiply", "CqlOperators.ArithmeticOperators.Multiply",
                "CqlOperators.ArithmeticOperators.Divide", "CqlOperators.ArithmeticOperators.Power",
                "CqlOperators.ArithmeticOperators.Power", "CqlOperators.ArithmeticOperators.Power",
                "CqlOperators.ArithmeticOperators.Exp", "CqlOperators.ArithmeticOperators.Log",
                "CqlOperators.ArithmeticOperators.Multiply", "CqlOperators.ArithmeticOperators.Divide",
            },
            warnings);
    }

    [TestMethod]
    public void Operators_DecimalResultAtTheStepSizeOrZero_IsReturned()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(0.00000001m, operators.Multiply(0.0001m, 0.0001m));
        Assert.AreEqual(-0.00000001m, operators.Multiply(-0.0001m, 0.0001m));
        Assert.AreEqual(0.00000001m, operators.Divide(1.0m, 100000000.0m));
        Assert.AreEqual(0.00000001m, operators.Power(10m, -8m));
        Assert.AreEqual(0m, operators.Multiply(0m, 0.00001m));
        Assert.AreEqual(0m, operators.Divide(0m, 1000000000.0m));
        Assert.AreEqual(0m, operators.Power(0m, 3m));
        Assert.AreEqual(0m, operators.Log(1m, 10m));
        Assert.AreEqual(0m, operators.Ln(1m));
        // An operand finer than the step size is kept where the result is not.
        Assert.AreEqual(0.1m, operators.Multiply(0.000000001m, 100000000m));
    }

    [TestMethod]
    public void Operators_TruncatedDivideWithQuotientBelowOne_ReturnsZero()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(0m, operators.TruncatedDivide(1e-28m, 10m));
        Assert.AreEqual(0m, operators.TruncatedDivide(-1e-28m, 10m));
        Assert.AreEqual(0m, operators.TruncatedDivide(1m, 10m));
        Assert.AreEqual(0, operators.TruncatedDivide(1, 10));
        Assert.AreEqual(0L, operators.TruncatedDivide(-1L, 10L));
        Assert.AreEqual(3m, operators.TruncatedDivide(10m, 3m));
    }

    [TestMethod]
    public void Operators_IntegerPowerOutsideTheIntegerRange_ReturnsNull()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) =>
        {
            if (e.Severity == "Warning")
                warnings.Add(e.Code);
        };

        Assert.IsNull(operators.Power(2, 31));
        Assert.IsNull(operators.Power(-2, 32));
        Assert.IsNull(operators.Power(10, 10));
        Assert.IsNull(operators.Power(int.MinValue, 2));
        CollectionAssert.AreEqual(Enumerable.Repeat("CqlOperators.ArithmeticOperators.Power", 4).ToArray(), warnings);
    }

    [TestMethod]
    public void Operators_LongPowerOutsideTheLongRange_ReturnsNull()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.IsNull(operators.Power(2L, 63L));
        Assert.IsNull(operators.Power(-2L, 64L));
        Assert.IsNull(operators.Power(2L, 4294967297L));
        Assert.IsNull(operators.Power(long.MinValue, 2L));
    }

    [TestMethod]
    public void Operators_IntegerAndLongPowerWithinTheRange_IsExact()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(2147483647, operators.Power(2147483647, 1));
        Assert.AreEqual(1073741824, operators.Power(2, 30));
        Assert.AreEqual(-2147483648, operators.Power(-2, 31));
        Assert.AreEqual(4611686018427387904L, operators.Power(2L, 62L));
        Assert.AreEqual(-9223372036854775808L, operators.Power(-2L, 63L));
        Assert.AreEqual(4052555153018976267L, operators.Power(3L, 39L));
        Assert.AreEqual(1, operators.Power(0, 0));
        Assert.AreEqual(0, operators.Power(0, 5));
        Assert.AreEqual(1, operators.Power(1, 2000000000));
        Assert.AreEqual(-1L, operators.Power(-1L, long.MaxValue));
        Assert.AreEqual(1, operators.Power(int.MinValue, 0));
    }

    /// <summary>
    /// An Integer or Long result cannot hold a fraction, so a negative exponent gives null with a warning, except
    /// for 1 and -1, whose powers are whole numbers.
    /// </summary>
    [TestMethod]
    public void Operators_IntegerAndLongPowerWithNegativeExponent_IsNullUnlessTheResultIsAWholeNumber()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;
        var warnings = new List<string?>();
        operators.MessageReceived += (_, e) =>
        {
            if (e.Severity == "Warning")
                warnings.Add(e.Code);
        };

        Assert.AreEqual(1, operators.Power(1, -5));
        Assert.AreEqual(1, operators.Power(-1, int.MinValue));
        Assert.AreEqual(-1, operators.Power(-1, -3));
        Assert.AreEqual(-1L, operators.Power(-1L, -4294967297L));
        Assert.AreEqual(0, warnings.Count);

        Assert.IsNull(operators.Power(2, -2));
        Assert.IsNull(operators.Power(2L, -2L));
        Assert.IsNull(operators.Power(0, -1));
        Assert.IsNull(operators.Power(0L, -4294967297L));
        CollectionAssert.AreEqual(Enumerable.Repeat("CqlOperators.ArithmeticOperators.Power", 4).ToArray(), warnings);
    }

    /// <summary>
    /// A Decimal power of whole numbers is multiplied out, so it keeps the digits that a computation in
    /// <see cref="double"/> rounds away.
    /// </summary>
    [TestMethod]
    public void Operators_DecimalPowerOfWholeNumbers_IsExact()
    {
        var operators = FhirCqlContext.WithDataSource().Operators;

        Assert.AreEqual(4052555153018976267m, operators.Power(3m, 39m));
        Assert.AreEqual(2147483648m, operators.Power(2m, 31m));
        Assert.AreEqual(18446744073709551616m, operators.Power(2.0m, 64.0m));
        Assert.AreEqual(1m, operators.Power(0m, 0m));
        Assert.AreEqual(1m, operators.Power(-1m, 79228162514264337593543950334m));
        Assert.AreEqual(0.25m, operators.Power(2m, -2m));
        Assert.AreEqual(6.25m, operators.Power(2.5m, 2m));
        Assert.IsNull(operators.Power(2m, 1000m));
        Assert.IsNull(operators.Power(0m, -1m));
    }
}
