/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Abstractions;
using Hl7.Cql.Conversion;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

[TestClass]
[TestCategory("UnitTest")]
public class CqlQuantityTests
{
    private static ICqlOperators GetOperators() => FhirCqlContext.WithDataSource().Operators;
    [TestMethod]
    public void Negate_PositiveValue_ReturnsNegativeValue()
    {
        var quantity = new CqlQuantity(5.5m, "mg");
        var negated = CqlQuantity.Negate(quantity);

        Assert.IsNotNull(negated);
        Assert.AreEqual(-5.5m, negated.value);
        Assert.AreEqual("mg", negated.unit);
    }

    [TestMethod]
    public void Negate_NullValue_ReturnsNullValueWithUnit()
    {
        var quantity = new CqlQuantity(null, "mg");
        var negated = CqlQuantity.Negate(quantity);

        Assert.IsNotNull(negated);
        Assert.IsNull(negated.value);
        Assert.AreEqual("mg", negated.unit);
    }

    [TestMethod]
    public void Negate_NullQuantity_ReturnsNull()
    {
        CqlQuantity? quantity = null;
        var negated = CqlQuantity.Negate(quantity);

        Assert.IsNull(negated);
    }

    [TestMethod]
    public void OperatorNegate_PositiveValue_ReturnsNegativeValue()
    {
        var quantity = new CqlQuantity(10m, "g");
        var negated = -quantity;

        Assert.IsNotNull(negated);
        Assert.AreEqual(-10m, negated.value);
        Assert.AreEqual("g", negated.unit);
    }

    [TestMethod]
    public void OperatorNegate_NullValue_ReturnsNullValueWithUnit()
    {
        var quantity = new CqlQuantity(null, "g");
        var negated = -quantity;

        Assert.IsNotNull(negated);
        Assert.IsNull(negated.value);
        Assert.AreEqual("g", negated.unit);
    }

    [TestMethod]
    public void OperatorNegate_NullQuantity_ReturnsNull()
    {
        CqlQuantity? quantity = null;
        var negated = -quantity;

        Assert.IsNull(negated);
    }

    #region Add

    [TestMethod]
    public void Add_SameUnit_ReturnsSumWithSameUnit()
    {
        var ops = GetOperators();
        var result = ops.Add(new CqlQuantity(1m, "mg"), new CqlQuantity(2m, "mg"));
        Assert.IsNotNull(result);
        Assert.AreEqual(3m, result.value);
        Assert.AreEqual("mg", result.unit);
    }

    /// <summary>
    /// CQL treats singular/plural calendar duration units as equivalent (e.g. "year" == "years").
    /// The result keeps the left operand's unit.
    /// </summary>
    [TestMethod]
    public void Add_CqlCalendarAlias_PluralPlusSingular_ReturnsSumWithLeftUnit()
    {
        var ops = GetOperators();
        var result = ops.Add(new CqlQuantity(3m, "years"), new CqlQuantity(2m, "year"));
        Assert.IsNotNull(result);
        Assert.AreEqual(5m, result.value);
        Assert.AreEqual("years", result.unit);
    }

    /// <summary>
    /// Adding commensurable UCUM quantities (kg + g) delegates to IMetricService.TryAdd.
    /// The result is re-expressed to the most granular unit of the inputs.
    /// </summary>
    [TestMethod]
    public void Add_CommensurableUcumUnits_ReturnsSumInMostGranularUnit()
    {
        var ops = GetOperators();
        var result = ops.Add(new CqlQuantity(1m, "kg"), new CqlQuantity(500m, "g"));
        Assert.IsNotNull(result);
        // FhirMetricService canonicalises kg and g to g; 1 kg = 1000 g + 500 g = 1500 g
        Assert.AreEqual(1500m, result!.value);
        Assert.AreEqual("g", result.unit);
    }

    [TestMethod]
    public void Add_CommensurableUcumUnits_PrefersMostGranularUnitInBothOrders()
    {
        var ops = GetOperators();

        var mgPlusG = ops.Add(new CqlQuantity(1m, "mg"), new CqlQuantity(2m, "g"));
        Assert.IsNotNull(mgPlusG);
        Assert.AreEqual(2001m, mgPlusG!.value);
        Assert.AreEqual("mg", mgPlusG.unit);

        var gPlusMg = ops.Add(new CqlQuantity(2m, "g"), new CqlQuantity(1m, "mg"));
        Assert.IsNotNull(gPlusMg);
        Assert.AreEqual(2001m, gPlusMg!.value);
        Assert.AreEqual("mg", gPlusMg.unit);
    }

    [TestMethod]
    public void Add_IncompatibleUnits_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Add(new CqlQuantity(1m, "kg"), new CqlQuantity(1m, "s")));
    }

    /// <summary>
    /// Spec §9.B, Add: "the dimensions of each quantity must be the same, but not necessarily the unit. For example,
    /// units of 'cm' and 'm' can be added, but units of 'cm2' and 'cm' cannot. [...] Attempting to operate on
    /// quantities with invalid units will result in a null."
    /// </summary>
    [TestMethod]
    [DataRow("cm", "cm2")]
    [DataRow("cm2", "cm")]
    [DataRow("m", "m3")]
    public void Add_SameBaseUnitDifferentDimension_ReturnsNull(string leftUnit, string rightUnit)
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Add(new CqlQuantity(5.5m, leftUnit), new CqlQuantity(2m, rightUnit)));
    }

    [TestMethod]
    public void Add_NullLeft_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Add((CqlQuantity?)null, new CqlQuantity(1m, "mg")));
    }

    [TestMethod]
    public void Add_NullRight_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Add(new CqlQuantity(1m, "mg"), (CqlQuantity?)null));
    }

    #endregion

    #region Subtract

    [TestMethod]
    public void Subtract_SameUnit_ReturnsCorrectDifference()
    {
        var ops = GetOperators();
        var result = ops.Subtract(new CqlQuantity(5m, "mg"), new CqlQuantity(3m, "mg"));
        Assert.IsNotNull(result);
        Assert.AreEqual(2m, result.value);
        Assert.AreEqual("mg", result.unit);
    }

    /// <summary>
    /// Regression test: previously called Add instead of Subtract in the mixed-unit branch,
    /// so "5 days - 3 day" would return 8 instead of 2.
    /// </summary>
    [TestMethod]
    public void Subtract_CqlCalendarAlias_PluralMinusSingular_ReturnsCorrectDifference()
    {
        var ops = GetOperators();
        var result = ops.Subtract(new CqlQuantity(5m, "days"), new CqlQuantity(3m, "day"));
        Assert.IsNotNull(result);
        Assert.AreEqual(2m, result.value);
        Assert.AreEqual("days", result.unit);
    }

    [TestMethod]
    public void Subtract_NullLeft_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Subtract((CqlQuantity?)null, new CqlQuantity(3m, "mg")));
    }

    [TestMethod]
    public void Subtract_NullRight_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Subtract(new CqlQuantity(5m, "mg"), null));
    }

    /// <summary>
    /// Subtracting commensurable UCUM quantities (kg - g) delegates to IMetricService.TrySubtract.
    /// The result is re-expressed to the most granular unit of the inputs.
    /// </summary>
    [TestMethod]
    public void Subtract_CommensurableUcumUnits_ReturnsDifferenceInMostGranularUnit()
    {
        var ops = GetOperators();
        var result = ops.Subtract(new CqlQuantity(2m, "kg"), new CqlQuantity(500m, "g"));
        Assert.IsNotNull(result);
        // FhirMetricService canonicalises kg and g to g; 2 kg = 2000 g - 500 g = 1500 g
        Assert.AreEqual(1500m, result!.value);
        Assert.AreEqual("g", result.unit);
    }

    [TestMethod]
    public void Subtract_CommensurableUcumUnits_PrefersMostGranularUnitInBothOrders()
    {
        var ops = GetOperators();

        var mgMinusG = ops.Subtract(new CqlQuantity(1m, "mg"), new CqlQuantity(2m, "g"));
        Assert.IsNotNull(mgMinusG);
        Assert.AreEqual(-1999m, mgMinusG!.value);
        Assert.AreEqual("mg", mgMinusG.unit);

        var gMinusMg = ops.Subtract(new CqlQuantity(2m, "g"), new CqlQuantity(1m, "mg"));
        Assert.IsNotNull(gMinusMg);
        Assert.AreEqual(1999m, gMinusMg!.value);
        Assert.AreEqual("mg", gMinusMg.unit);
    }

    [TestMethod]
    public void Subtract_IncompatibleUnits_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Subtract(new CqlQuantity(1m, "kg"), new CqlQuantity(1m, "s")));
    }

    /// <summary>
    /// Spec §9.B, Subtract: "the dimensions of each quantity must be the same, but not necessarily the unit. For
    /// example, units of 'cm' and 'm' can be subtracted, but units of 'cm2' and 'cm' cannot. [...] Attempting to
    /// operate on quantities with invalid units will result in a null."
    /// </summary>
    [TestMethod]
    [DataRow("cm", "cm2")]
    [DataRow("cm2", "cm")]
    [DataRow("m", "m3")]
    public void Subtract_SameBaseUnitDifferentDimension_ReturnsNull(string leftUnit, string rightUnit)
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Subtract(new CqlQuantity(3.14m, leftUnit), new CqlQuantity(3.12m, rightUnit)));
    }

    #endregion

    #region Modulo

    [TestMethod]
    public void Modulo_SameUnit_ReturnsCorrectRemainder()
    {
        var ops = GetOperators();
        var result = ops.Modulo(new CqlQuantity(7m, UCUMUnits.Day), new CqlQuantity(3m, UCUMUnits.Day));
        Assert.IsNotNull(result);
        Assert.AreEqual(1m, result.value);
        Assert.AreEqual(UCUMUnits.Day, result.unit);
    }

    /// <summary>
    /// Regression test: previously called Add instead of Modulo in the mixed-unit branch,
    /// so "7 days % 3 day" would return 10 instead of 1.
    /// </summary>
    [TestMethod]
    public void Modulo_CqlCalendarAlias_PluralModuloSingular_ReturnsCorrectRemainder()
    {
        var ops = GetOperators();
        var result = ops.Modulo(new CqlQuantity(7m, "days"), new CqlQuantity(3m, "day"));
        Assert.IsNotNull(result);
        Assert.AreEqual(1m, result.value);
        Assert.AreEqual("days", result.unit);
    }

    [TestMethod]
    public void Modulo_CommensurableUcumUnits_ReturnsRemainderWithLeftUnit()
    {
        var ops = GetOperators();
        var result = ops.Modulo(new CqlQuantity(7000m, "g"), new CqlQuantity(3m, "kg"));
        Assert.IsNotNull(result);
        Assert.AreEqual(1000m, result!.value);
        Assert.AreEqual("g", result.unit);
    }

    [TestMethod]
    public void Modulo_CommensurableUcumUnits_ReturnsRemainderInMostGranularUnitInBothOrders()
    {
        var ops = GetOperators();

        var metreModCentimetre = ops.Modulo(new CqlQuantity(1.0m, "m"), new CqlQuantity(30.0m, "cm"));
        Assert.IsNotNull(metreModCentimetre);
        Assert.AreEqual(10m, metreModCentimetre!.value);
        Assert.AreEqual("cm", metreModCentimetre.unit);

        var centimetreModMetre = ops.Modulo(new CqlQuantity(250.0m, "cm"), new CqlQuantity(1.0m, "m"));
        Assert.IsNotNull(centimetreModMetre);
        Assert.AreEqual(50m, centimetreModMetre!.value);
        Assert.AreEqual("cm", centimetreModMetre.unit);

        var kilogramModGram = ops.Modulo(new CqlQuantity(1.0m, "kg"), new CqlQuantity(300.0m, "g"));
        Assert.IsNotNull(kilogramModGram);
        Assert.AreEqual(100m, kilogramModGram!.value);
        Assert.AreEqual("g", kilogramModGram.unit);
    }

    [TestMethod]
    public void Modulo_RightOperandWithoutUnit_ReturnsRemainderWithLeftUnit()
    {
        var ops = GetOperators();
        var result = ops.Modulo(new CqlQuantity(10.0m, "g"), new CqlQuantity(3m, UCUMUnits.Default));
        Assert.IsNotNull(result);
        Assert.AreEqual(1m, result!.value);
        Assert.AreEqual("g", result.unit);
    }

    [TestMethod]
    public void Modulo_LeftOperandWithoutUnit_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Modulo(new CqlQuantity(10m, UCUMUnits.Default), new CqlQuantity(3m, "g")));
    }

    [TestMethod]
    public void Modulo_IncompatibleUnits_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Modulo(new CqlQuantity(7m, "kg"), new CqlQuantity(3m, "s")));
    }

    [TestMethod]
    public void Modulo_NullLeft_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Modulo(null!, new CqlQuantity(3m, "mg")));
    }

    #endregion

    #region Between

    [TestMethod]
    public void Between_CqlQuantity_SameUnit_WithinRange_ReturnsTrue()
    {
        var ops = GetOperators();
        Assert.IsTrue(ops.Between(new CqlQuantity(5m, "mg"), new CqlQuantity(1m, "mg"), new CqlQuantity(10m, "mg")));
    }

    [TestMethod]
    public void Between_CqlQuantity_SameUnit_OnLowBoundary_ReturnsTrue()
    {
        var ops = GetOperators();
        Assert.IsTrue(ops.Between(new CqlQuantity(1m, "mg"), new CqlQuantity(1m, "mg"), new CqlQuantity(10m, "mg")));
    }

    [TestMethod]
    public void Between_CqlQuantity_SameUnit_OnHighBoundary_ReturnsTrue()
    {
        var ops = GetOperators();
        Assert.IsTrue(ops.Between(new CqlQuantity(10m, "mg"), new CqlQuantity(1m, "mg"), new CqlQuantity(10m, "mg")));
    }

    [TestMethod]
    public void Between_CqlQuantity_SameUnit_BelowRange_ReturnsFalse()
    {
        var ops = GetOperators();
        Assert.IsFalse(ops.Between(new CqlQuantity(0m, "mg"), new CqlQuantity(1m, "mg"), new CqlQuantity(10m, "mg")));
    }

    [TestMethod]
    public void Between_CqlQuantity_SameUnit_AboveRange_ReturnsFalse()
    {
        var ops = GetOperators();
        Assert.IsFalse(ops.Between(new CqlQuantity(11m, "mg"), new CqlQuantity(1m, "mg"), new CqlQuantity(10m, "mg")));
    }

    /// <summary>
    /// Verifies cross-unit Between works by canonicalizing via IMetricService.
    /// 500 g is between 400 g (= 0.4 kg) and 1000 g (= 1 kg).
    /// </summary>
    [TestMethod]
    public void Between_CqlQuantity_CrossUnit_UsesCanonicalisation()
    {
        var ops = GetOperators();
        Assert.IsTrue(ops.Between(new CqlQuantity(500m, "g"), new CqlQuantity(0.4m, "kg"), new CqlQuantity(1m, "kg")));
    }

    [TestMethod]
    public void Between_CqlQuantity_IncompatibleDimensions_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Between(new CqlQuantity(5m, "kg"), new CqlQuantity(1m, "s"), new CqlQuantity(10m, "kg")));
    }

    [TestMethod]
    public void Between_CqlQuantity_NullArgument_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Between((CqlQuantity?)null, new CqlQuantity(1m, "mg"), new CqlQuantity(10m, "mg")));
    }

    [TestMethod]
    public void Between_CqlQuantity_NullLow_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Between(new CqlQuantity(5m, "mg"), null, new CqlQuantity(10m, "mg")));
    }

    #endregion

    #region Divide

    [TestMethod]
    public void Divide_SameUnit_ReturnsQuotientWithUnitOne()
    {
        var ops = GetOperators();
        var result = ops.Divide(new CqlQuantity(6m, "mg"), new CqlQuantity(2m, "mg"));
        Assert.IsNotNull(result);
        Assert.AreEqual(3m, result.value);
        Assert.AreEqual(UCUMUnits.Default, result.unit);
    }

    [TestMethod]
    public void Divide_ByScalar_ReturnsQuotientWithLeftUnit()
    {
        var ops = GetOperators();
        var result = ops.Divide(new CqlQuantity(6m, "mg"), new CqlQuantity(2m, UCUMUnits.Default));
        Assert.IsNotNull(result);
        Assert.AreEqual(3m, result.value);
        Assert.AreEqual("mg", result.unit);
    }

    [TestMethod]
    public void Divide_ByZero_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Divide(new CqlQuantity(6m, "mg"), new CqlQuantity(0m, "mg")));
    }

    /// <summary>
    /// Dividing commensurable UCUM quantities (kg / g) delegates to IMetricService.TryDivide.
    /// TryDivide canonicalises both operands first: 2 kg → 2000 g, then 2000 g / 1 g = 2000 (dimensionless).
    /// </summary>
    [TestMethod]
    public void Divide_CommensurableUcumUnits_ReturnsDimensionlessQuotient()
    {
        var ops = GetOperators();
        var result = ops.Divide(new CqlQuantity(2m, "kg"), new CqlQuantity(1m, "g"));
        Assert.IsNotNull(result);
        Assert.AreEqual(2000m, result!.value);
        // FhirMetricService returns "" (empty) for the dimensionless unit when units cancel
        Assert.AreEqual(string.Empty, result.unit);
    }

    /// <summary>
    /// FhirMetricService.TryDivide canonicalises operands before dividing:
    /// 6 kg → 6000 g, so 6 kg / 2 s = 3000 (g/s as compound unit).
    /// </summary>
    [TestMethod]
    public void Divide_DifferentValidUcumUnits_ReturnsCompoundUnitResult()
    {
        var ops = GetOperators();
        var result = ops.Divide(new CqlQuantity(6m, "kg"), new CqlQuantity(2m, "s"));
        Assert.IsNotNull(result);
        Assert.AreEqual(3000m, result!.value);
    }

    [TestMethod]
    public void Divide_IncompatibleUnits_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Divide(new CqlQuantity(6m, "kg"), new CqlQuantity(2m, "not-a-unit")));
    }

    [TestMethod]
    public void Divide_NullLeft_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Divide((CqlQuantity?)null, new CqlQuantity(2m, "mg")));
    }

    #endregion

    #region Multiply

    [TestMethod]
    public void Multiply_ByScalar_ReturnsScalarProduct()
    {
        var ops = GetOperators();
        var unitedQuantity = new CqlQuantity(3m, "mg");
        var scalarQuantity = new CqlQuantity(4m, UCUMUnits.Default);

        var result1 = ops.Multiply(unitedQuantity, scalarQuantity);
        Assert.IsNotNull(result1);
        Assert.AreEqual(12m, result1.value);
        Assert.AreEqual("mg", result1.unit);

        var result2 = ops.Multiply(scalarQuantity, unitedQuantity);
        Assert.IsNotNull(result2);
        Assert.AreEqual(12m, result2.value);
        Assert.AreEqual("mg", result2.unit);
    }

    [TestMethod]
    public void Multiply_TwoScalars_ReturnsScalarProduct()
    {
        var ops = GetOperators();
        var left = new CqlQuantity(3m, UCUMUnits.Default);
        var right = new CqlQuantity(4m, UCUMUnits.Default);

        var result = ops.Multiply(left, right);
        Assert.IsNotNull(result);
        Assert.AreEqual(12m, result.value);
        Assert.AreEqual(UCUMUnits.Default, result.unit);
    }

    [TestMethod]
    public void Multiply_UcumUnits_ReturnsProductWithCombinedUnit()
    {
        var ops = GetOperators();
        var result = ops.Multiply(new CqlQuantity(3m, "m"), new CqlQuantity(2m, "m"));
        Assert.IsNotNull(result);
        Assert.AreEqual(6m, result.value);
        Assert.AreEqual("m2", result.unit);
    }

    [TestMethod]
    public void Multiply_IncompatibleUnits_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Multiply(new CqlQuantity(3m, "kg"), new CqlQuantity(2m, "not-a-unit")));
    }

    [TestMethod]
    public void Multiply_NullLeft_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.Multiply((CqlQuantity?)null, new CqlQuantity(4m, UCUMUnits.Default)));
    }

    #endregion

    #region CanConvertQuantity

    [TestMethod]
    public void CanConvertQuantity_NullArgument_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.CanConvertQuantity(null, "kg"));
    }

    [TestMethod]
    public void CanConvertQuantity_NullUnit_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.CanConvertQuantity(new CqlQuantity(1m, "kg"), null));
    }

    [TestMethod]
    public void CanConvertQuantity_NullQuantityValue_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.CanConvertQuantity(new CqlQuantity(null, "kg"), "g"));
    }

    [TestMethod]
    public void CanConvertQuantity_SameUnit_ReturnsTrue()
    {
        var ops = GetOperators();
        Assert.IsTrue(ops.CanConvertQuantity(new CqlQuantity(1m, "kg"), "kg"));
    }

    /// <summary>
    /// Inches to feet is a pre-configured conversion in UnitConverter, so this must return true.
    /// </summary>
    [TestMethod]
    public void CanConvertQuantity_PreConfiguredLengthConversion_ReturnsTrue()
    {
        var ops = GetOperators();
        Assert.IsTrue(ops.CanConvertQuantity(new CqlQuantity(12m, UCUMUnits.Inch), UCUMUnits.Foot));
    }

    /// <summary>
    /// Days to months is a pre-configured calendar conversion in UnitConverter, so this must return true.
    /// </summary>
    [TestMethod]
    public void CanConvertQuantity_PreConfiguredCalendarConversion_ReturnsTrue()
    {
        var ops = GetOperators();
        Assert.IsTrue(ops.CanConvertQuantity(new CqlQuantity(30m, UCUMUnits.Day), UCUMUnits.Month));
    }

    [TestMethod]
    public void CanConvertQuantity_IncompatibleUnits_ReturnsFalse()
    {
        var ops = GetOperators();
        Assert.IsFalse(ops.CanConvertQuantity(new CqlQuantity(1m, "kg"), "s"));
    }

    #endregion

    #region ConvertQuantity

    [TestMethod]
    public void ConvertQuantity_CompatibleUnits_ReturnsEquivalentQuantity()
    {
        var ops = GetOperators();
        var result = ops.ConvertQuantity(new CqlQuantity(5m, "mg"), "g");
        Assert.IsNotNull(result);
        Assert.AreEqual(0.005m, result.value);
        Assert.AreEqual("g", result.unit);
    }

    /// <summary>
    /// "If the unit of the input quantity can be converted to the target unit, the result is an equivalent Quantity
    /// with the target unit. Otherwise, the result is null." (CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section
    /// "Type Operators", "ConvertQuantity").
    /// </summary>
    [TestMethod]
    [DataRow("kg", "s")]
    [DataRow("mg", "mL")]
    [DataRow("a", "L")]
    public void ConvertQuantity_IncompatibleUnits_ReturnsNullWithWarning(string fromUnit, string toUnit)
    {
        var ops = GetOperators();
        var warnings = new List<string?>();
        ops.MessageReceived += (_, e) =>
        {
            if (e.Severity == "Warning")
                warnings.Add(e.Code);
        };

        Assert.IsNull(ops.ConvertQuantity(new CqlQuantity(1m, fromUnit), toUnit));
        Assert.IsFalse(ops.CanConvertQuantity(new CqlQuantity(1m, fromUnit), toUnit));
        CollectionAssert.AreEqual(new[] { "CqlOperators.TypeOperators.ConvertQuantity" }, warnings);
    }

    #endregion

    #region TruncatedDivide

    [TestMethod]
    public void TruncatedDivide_SameUnit_ReturnsTruncatedQuotientWithUnitOne()
    {
        var ops = GetOperators();
        var result = ops.TruncatedDivide(new CqlQuantity(5m, "mg"), new CqlQuantity(2m, "mg"));
        Assert.IsNotNull(result);
        Assert.AreEqual(2m, result!.value);
        Assert.AreEqual(UCUMUnits.Default, result.unit);
    }

    [TestMethod]
    public void TruncatedDivide_ByScalar_ReturnsTruncatedQuotientWithLeftUnit()
    {
        var ops = GetOperators();
        var result = ops.TruncatedDivide(new CqlQuantity(5m, "mg"), new CqlQuantity(2m, UCUMUnits.Default));
        Assert.IsNotNull(result);
        Assert.AreEqual(2m, result!.value);
        Assert.AreEqual("mg", result.unit);
    }

    [TestMethod]
    public void TruncatedDivide_CommensurableUcumUnits_ReturnsTruncatedQuotient()
    {
        var ops = GetOperators();
        var result = ops.TruncatedDivide(new CqlQuantity(5m, "g"), new CqlQuantity(2m, "kg"));
        Assert.IsNotNull(result);
        Assert.AreEqual(0m, result!.value);
        Assert.AreEqual(string.Empty, result.unit);
    }

    [TestMethod]
    public void TruncatedDivide_IncompatibleUnits_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.TruncatedDivide(new CqlQuantity(6m, "kg"), new CqlQuantity(2m, "not-a-unit")));
    }

    [TestMethod]
    public void TruncatedDivide_NullArgument_ReturnsNull()
    {
        var ops = GetOperators();
        Assert.IsNull(ops.TruncatedDivide(null, new CqlQuantity(2m, "mg")));
    }

    #endregion

    [TestMethod]
    [DataRow(1, "a", "mo", 12)]
    [DataRow(12, "mo", "a", 1)]
    public void ConvertQuantity_YearsAndMonths_ConvertsCorrectly(int value, string fromUnit, string toUnit, int expected)
    {
        var operators = GetOperators();
        var source = new CqlQuantity(value, fromUnit);

        Assert.AreEqual(true, operators.CanConvertQuantity(source, toUnit));
        var converted = operators.ConvertQuantity(source, toUnit);

        Assert.IsNotNull(converted);
        Assert.AreEqual((decimal)expected, converted.value);
        Assert.AreEqual(toUnit, converted.unit);

        Assert.IsTrue(source.TryConvert(toUnit, UcumConversionExtensions.Default, out var ucum));
        Assert.AreEqual(ucum!.value!.Value, converted.value!.Value, 0.000000001m);
    }

    /// <summary>
    /// CQL 1.5.3, Appendix B, ConvertQuantity: "If the unit of the input quantity can be converted to the
    /// target unit, the result is an equivalent Quantity with the target unit. Otherwise, the result is
    /// null." The default unit <c>'1'</c> is dimensionless, so it has no conversion to or from a unit
    /// of another dimension. A power of ten too small for Decimal has no conversion either.
    /// </summary>
    [TestMethod]
    [DataRow("1", "mm[Hg]")]
    [DataRow("mm[Hg]", "1")]
    [DataRow(null, "mm[Hg]")]
    [DataRow("1", "mg")]
    [DataRow("cm", "1")]
    [DataRow("1", "d")]
    [DataRow("1", "10*-29")]
    [DataRow("%", "10*-29")]
    [DataRow("10*-29", "1")]
    [DataRow("10*-29", "%")]
    [DataRow("[IU]", "1")]
    [DataRow("1", "[IU]")]
    [DataRow(null, "[IU]")]
    [DataRow("[IU]", "%")]
    [DataRow("%", "[IU]")]
    [DataRow("[arb'U]", "1")]
    [DataRow("1", "[arb'U]")]
    [DataRow(null, "[arb'U]")]
    [DataRow("[arb'U]", "%")]
    [DataRow("[IU]", "[arb'U]")]
    [DataRow("{count}", "%")]
    public void ConvertQuantity_DefaultUnitAndAnotherDimension_ReturnsNull(string? fromUnit, string toUnit)
    {
        var ops = FhirCqlContext.WithDataSource().Operators;
        var quantity = new CqlQuantity(128m, fromUnit);

        Assert.IsNull(ops.ConvertQuantity(quantity, toUnit));
        Assert.AreEqual(false, ops.CanConvertQuantity(quantity, toUnit));
    }

    /// <summary>
    /// A conversion between the default unit and another dimensionless unit converts the value.
    /// </summary>
    [TestMethod]
    [DataRow("0.5", "1", "%", "50")]
    [DataRow("50", "%", "1", "0.5")]
    [DataRow("0.5", null, "%", "50")]
    [DataRow("0.000003", "1", "[ppm]", "3")]
    [DataRow("3", "1", "1", "3")]
    [DataRow("3", null, "1", "3")]
    [DataRow("3", "1", "/{hpf}", "3")]
    [DataRow("3", "/{hpf}", "1", "3")]
    [DataRow("3", null, "/{hpf}", "3")]
    [DataRow("0.5", "/{hpf}", "%", "50")]
    [DataRow("3", "1", "mol/mol", "3")]
    [DataRow("3", "mol/mol", "1", "3")]
    [DataRow("3", "1", "{count}", "3")]
    [DataRow("3", "mmol/mol", "1", "0.003")]
    [DataRow("3", "1", "mmol/mol", "3000")]
    [DataRow("5", "[IU]", "[iU]", "5")]
    [DataRow("1", "[IU]/mL", "[IU]/L", "1000")]
    public void ConvertQuantity_DefaultUnitAndDimensionlessUnit_ConvertsTheValue(string value, string? fromUnit, string toUnit, string expected)
    {
        var ops = FhirCqlContext.WithDataSource().Operators;
        var quantity = new CqlQuantity(decimal.Parse(value, CultureInfo.InvariantCulture), fromUnit);

        var converted = ops.ConvertQuantity(quantity, toUnit);

        Assert.IsNotNull(converted);
        Assert.AreEqual(toUnit, converted.unit);
        Assert.AreEqual(decimal.Parse(expected, CultureInfo.InvariantCulture), converted.value);
        Assert.AreEqual(true, ops.CanConvertQuantity(quantity, toUnit));
    }

    /// <summary>
    /// A converted quantity equals the one it came from. To and from the default unit a quantity converts
    /// exactly when the comparer of quantities can compare it with a quantity of that unit. A calendar year or
    /// month converts as equivalence decides: to and from every duration, and the result is equivalent.
    /// </summary>
    [TestMethod]
    public void ConvertQuantity_AgreesWithQuantityComparison()
    {
        var ops = FhirCqlContext.WithDataSource().Operators;
        string?[] units =
        [
            "1", null, "%", "[ppm]", "{count}", "mol/mol", "/{hpf}", "[IU]", "mg", "mm[Hg]",
            "year", "years", "a", "month", "months", "mo", "week", "wk", "day", "d", "hour", "h",
        ];
        foreach (var fromUnit in units)
            foreach (var toUnit in units)
            {
                if (toUnit is null)
                    continue;
                var source = new CqlQuantity(3m, fromUnit);
                var pair = $"{fromUnit ?? "(no unit)"} to {toUnit}";

                var converted = ops.ConvertQuantity(source, toUnit);
                var comparable = ops.Equal(source, new CqlQuantity(3m, toUnit)) is not null;

                Assert.AreEqual(converted is not null, ops.CanConvertQuantity(source, toUnit), pair);
                if (IsCalendarYearOrMonth(fromUnit) || IsCalendarYearOrMonth(toUnit))
                    Assert.AreEqual(IsDuration(fromUnit) && IsDuration(toUnit), converted is not null, pair);
                else if (fromUnit is null or "1" or "/{hpf}" || toUnit is "1" or "/{hpf}")
                    Assert.AreEqual(comparable, converted is not null, pair);
                else if (converted is not null)
                    Assert.IsTrue(comparable, pair);
                if (converted is not null)
                {
                    Assert.AreEqual(toUnit, converted.unit, pair);
                    if (expectedValue(fromUnit, toUnit) is { } expected)
                        Assert.AreEqual(expected, converted.value, pair);
                    // A converted duration is checked by equivalence, as ConvertQuantity gives "an equivalent
                    // Quantity".
                    // Between two UCUM durations the converter's own table rounds its factors;
                    // UnitConverter_BuiltInTable_EveryEntryRoundTripsAndAgreesWithUcum covers those.
                    if (IsUcumDuration(fromUnit) && IsUcumDuration(toUnit))
                        continue;
                    if (IsDuration(fromUnit) || IsDuration(toUnit))
                        Assert.AreEqual(true, ops.Equivalent(converted, source), pair);
                    else
                        Assert.AreEqual(true, ops.Equal(converted, source), pair);
                }
            }

        // The value 3 in the target unit, for the pairs whose factor is exact.
        static decimal? expectedValue(string? fromUnit, string toUnit) =>
            (fromUnit, toUnit) switch
            {
                _ when fromUnit == toUnit => 3m,
                ("year" or "years", "year" or "years") or ("month" or "months", "month" or "months") => 3m,
                ("year" or "years", "month" or "months") => 36m,
                ("month" or "months", "year" or "years") => 0.25m,
                ("year" or "years", "a") or ("a", "year" or "years") => 3m,
                ("month" or "months", "mo") or ("mo", "month" or "months") => 3m,
                ("year" or "years", "day" or "d") => 1095m,
                ("month" or "months", "day" or "d") => 90m,
                ("week", "wk") or ("day", "d") or ("hour", "h") => 3m,
                ("d", "h") => 72m,
                _ => null,
            };
    }

    private static bool IsCalendarYearOrMonth(string? unit) => unit is "year" or "years" or "month" or "months";

    private static bool IsUcumDuration(string? unit) => unit is "a" or "mo" or "wk" or "d" or "h";

    private static bool IsDuration(string? unit) =>
        IsUcumDuration(unit) || IsCalendarYearOrMonth(unit) || unit is "week" or "day" or "hour";

    /// <summary>
    /// A calendar year or month converts to no unit that is not a duration, and no such unit converts to it.
    /// </summary>
    [DataTestMethod]
    [DataRow("year", "kg")]
    [DataRow("months", "1")]
    [DataRow("mg", "years")]
    [DataRow("1", "month")]
    [DataRow("year", "%")]
    public void ConvertQuantity_CalendarYearOrMonthAndAnotherUnit_ReturnsNull(string fromUnit, string toUnit)
    {
        var ops = FhirCqlContext.WithDataSource().Operators;
        var quantity = new CqlQuantity(3m, fromUnit);

        Assert.IsNull(ops.ConvertQuantity(quantity, toUnit));
        Assert.AreEqual(false, ops.CanConvertQuantity(quantity, toUnit));
    }

    /// <summary>
    /// Spec §9.B, ConvertQuantity gives "an equivalent Quantity", and Equivalent: "1 year ~ 365 days",
    /// "1 month ~ 30 days", "1 year ~ 1 'a'". The converted value carries no scale of its own.
    /// </summary>
    [DataTestMethod]
    [DataRow("3", "year", "day", "1095")]
    [DataRow("3", "year", "days", "1095")]
    [DataRow("3", "year", "d", "1095")]
    [DataRow("3", "year", "millisecond", "94608000000")]
    [DataRow("1", "year", "h", "8760")]
    [DataRow("2", "months", "d", "60")]
    [DataRow("7.0", "months", "weeks", "30")]
    [DataRow("730", "days", "years", "2")]
    [DataRow("3", "days", "years", "0.0082191780821917808219178082")]
    [DataRow("60", "d", "month", "2")]
    [DataRow("1", "year", "a", "1")]
    [DataRow("1", "years", "a", "1")]
    [DataRow("1", "month", "mo", "1")]
    [DataRow("1", "year", "mo", "12")]
    [DataRow("3", "a", "year", "3")]
    [DataRow("24", "mo", "years", "2")]
    public void ConvertQuantity_CalendarYearOrMonthAndADurationOfWeeksOrBelow_ConvertsAsEquivalence(string value, string fromUnit, string toUnit, string expected)
    {
        var ops = FhirCqlContext.WithDataSource().Operators;
        var quantity = new CqlQuantity(decimal.Parse(value, CultureInfo.InvariantCulture), fromUnit);

        var converted = ops.ConvertQuantity(quantity, toUnit);

        Assert.IsNotNull(converted);
        Assert.AreEqual(toUnit, converted.unit);
        Assert.AreEqual(expected, converted.value!.Value.ToString(CultureInfo.InvariantCulture));
        Assert.AreEqual(true, ops.Equivalent(converted, quantity));
        Assert.AreEqual(true, ops.CanConvertQuantity(quantity, toUnit));
    }

    /// <summary>
    /// Spec §9.B, Equal: "1 year = 12 months". The converted value carries no scale of its own.
    /// </summary>
    [DataTestMethod]
    [DataRow("2", "years", "months", "24")]
    [DataRow("2.0", "year", "months", "24")]
    [DataRow("6", "months", "year", "0.5")]
    [DataRow("5", "year", "years", "5")]
    [DataRow("1.5", "months", "month", "1.5")]
    public void ConvertQuantity_CalendarYearsAndMonths_ConvertWithTwelveMonthsToTheYear(string value, string fromUnit, string toUnit, string expected)
    {
        var ops = FhirCqlContext.WithDataSource().Operators;
        var quantity = new CqlQuantity(decimal.Parse(value, CultureInfo.InvariantCulture), fromUnit);

        var converted = ops.ConvertQuantity(quantity, toUnit);

        Assert.IsNotNull(converted);
        Assert.AreEqual(toUnit, converted.unit);
        Assert.AreEqual(expected, converted.value!.Value.ToString(CultureInfo.InvariantCulture));
        Assert.AreEqual(true, ops.Equal(converted, quantity));
    }

    [TestMethod]
    public void UnitConverter_BuiltInTable_EveryEntryRoundTripsAndAgreesWithUcum()
    {
        var converter = new UnitConverter();
        string[] units = ["a", "mo", "wk", "d", "[in_i]", "[ft_i]", "[yd_i]", "cm", "m"];
        var checkedPairs = 0;
        foreach (var from in units)
            foreach (var to in units)
            {
                if (from == to) continue;
                var forward = converter.ConversionFunctionFor(from, to);
                var inverse = converter.ConversionFunctionFor(to, from);
                if (forward is null || inverse is null) continue;
                var roundTripped = inverse(forward(10m));
                Assert.AreEqual(10m, roundTripped, 0.000001m, $"{from} -> {to} -> {from} did not round-trip.");

                // A swapped pair still round-trips, so also pin each entry to the UCUM service.
                Assert.IsTrue(new CqlQuantity(10m, from).TryConvert(to, UcumConversionExtensions.Default, out var ucum));
                Assert.AreEqual(ucum!.value!.Value, forward(10m), 0.000001m, $"{from} -> {to} disagrees with UCUM.");
                checkedPairs++;
            }
        Assert.AreEqual(22, checkedPairs, "Conversion-table coverage changed; update this count deliberately.");
    }
}
