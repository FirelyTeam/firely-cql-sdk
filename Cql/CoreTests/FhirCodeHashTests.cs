/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Fhir.Model;

namespace CoreTests;

/// <summary>
/// Operators that remove duplicates look elements up by hash code, so two FHIR codes that are equal need the same
/// hash code, and so does every element that holds one.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class FhirCodeHashTests
{
    private static ICqlOperators Operators { get; } = FhirCqlContext.ForBundle(new Bundle()).Operators;

    private static Code<AdministrativeGender> Gender(AdministrativeGender gender) => new(gender);

    private static Money Usd(decimal value) => new() { Value = value, Currency = Money.Currencies.USD };

    [TestMethod]
    public void Distinct_EqualCodes_KeepsOne()
    {
        List<Code<AdministrativeGender>> codes =
        [
            Gender(AdministrativeGender.Female),
            Gender(AdministrativeGender.Male),
            Gender(AdministrativeGender.Female),
        ];

        var result = Operators.Distinct(codes)!.ToList();

        Assert.AreEqual(2, result.Count);
        Assert.AreSame(codes[0], result[0]);
        Assert.AreSame(codes[1], result[1]);
    }

    [TestMethod]
    public void Distinct_EqualElementsHoldingACode_KeepsOne()
    {
        List<Money> amounts = [Usd(1m), Usd(2m), Usd(1m)];

        var result = Operators.Distinct(amounts)!.ToList();

        Assert.AreEqual(2, result.Count);
        Assert.AreSame(amounts[0], result[0]);
        Assert.AreSame(amounts[1], result[1]);
    }

    [TestMethod]
    public void Union_EqualElementsHoldingACode_KeepsOne()
    {
        var result = Operators.Union<Money>([Usd(1m)], [Usd(1m)])!.ToList();

        Assert.AreEqual(1, result.Count);
    }

    [TestMethod]
    public void Except_EqualElementsHoldingACode_RemovesThem()
    {
        var result = Operators.Except<Money>([Usd(1m), Usd(2m)], [Usd(1m)])!.ToList();

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual(2m, result[0].Value);
    }

    [TestMethod]
    public void Distinct_CodeWithoutValue_DoesNotFail()
    {
        List<Code<AdministrativeGender>> codes = [new(), Gender(AdministrativeGender.Male)];

        var result = Operators.Distinct(codes)!.ToList();

        Assert.AreEqual(2, result.Count);
    }
}
