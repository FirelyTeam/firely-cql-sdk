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
/// Two FHIR CodeableConcepts with one coding each compare by that coding. Any other two compare by all their
/// elements, so that comparing them, or elements that hold them, gives an answer.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class CodeableConceptComparisonTests
{
    private static ICqlOperators Operators { get; } = FhirCqlContext.ForBundle(new Bundle()).Operators;

    private static CodeableConcept Concept(string? text, params string[] codes) =>
        new()
        {
            Coding = [.. codes.Select(code => new Coding("http://example.org/system", code))],
            Text = text,
        };

    private static Claim.ItemComponent Item(int sequence, CodeableConcept productOrService) =>
        new() { Sequence = sequence, ProductOrService = productOrService };

    [TestMethod]
    public void Equal_TwoCodingsEach_SameCodings_IsTrue() =>
        Assert.AreEqual(true, Operators.Equal(Concept(null, "a", "b"), Concept(null, "a", "b")));

    [TestMethod]
    public void Equal_TwoCodingsEach_AnotherCoding_IsFalse() =>
        Assert.AreEqual(false, Operators.Equal(Concept(null, "a", "b"), Concept(null, "a", "c")));

    [TestMethod]
    public void Equal_TwoCodingsEach_AnotherOrder_IsFalse() =>
        Assert.AreEqual(false, Operators.Equal(Concept(null, "a", "b"), Concept(null, "b", "a")));

    [TestMethod]
    public void Equal_OneCodingAndTwoCodings_IsFalse()
    {
        Assert.AreEqual(false, Operators.Equal(Concept(null, "a"), Concept(null, "a", "b")));
        Assert.AreEqual(false, Operators.Equal(Concept(null, "a", "b"), Concept(null, "a")));
    }

    [TestMethod]
    public void Equal_NoCoding_ComparesTheText()
    {
        Assert.AreEqual(true, Operators.Equal(Concept("text"), Concept("text")));
        Assert.AreEqual(false, Operators.Equal(Concept("text"), Concept("other")));
    }

    [TestMethod]
    public void Equal_OneCodingEach_ComparesTheCoding()
    {
        Assert.AreEqual(true, Operators.Equal(Concept("text", "a"), Concept("other", "a")));
        Assert.AreEqual(false, Operators.Equal(Concept("text", "a"), Concept("text", "b")));
    }

    [TestMethod]
    public void Equivalent_TwoCodingsEach_GivesAnAnswer()
    {
        Assert.AreEqual(true, Operators.Equivalent(Concept(null, "a", "b"), Concept(null, "a", "b")));
        Assert.AreEqual(false, Operators.Equivalent(Concept(null, "a", "b"), Concept(null, "a", "c")));
    }

    [TestMethod]
    public void Equal_ConceptAndReferenceInAChoiceElement_IsFalse()
    {
        Claim.DiagnosisComponent withConcept = new() { Sequence = 1, Diagnosis = Concept(null, "a") };
        Claim.DiagnosisComponent withReference = new() { Sequence = 1, Diagnosis = new ResourceReference("Condition/a") };

        Assert.AreEqual(false, Operators.Equal(withConcept, withReference));
        Assert.AreEqual(false, Operators.Equal(withReference, withConcept));
        Assert.AreEqual(2, Operators.Distinct<Claim.DiagnosisComponent>([withConcept, withReference])!.Count());
    }

    [TestMethod]
    public void Distinct_ConceptsWithTwoCodings_RemovesTheEqualOne()
    {
        List<CodeableConcept> concepts = [Concept(null, "a", "b"), Concept(null, "a", "c"), Concept(null, "a", "b")];

        var result = Operators.Distinct(concepts)!.ToList();

        Assert.AreEqual(2, result.Count);
        Assert.AreSame(concepts[0], result[0]);
        Assert.AreSame(concepts[1], result[1]);
    }

    [TestMethod]
    public void Distinct_ConceptsWithOneAndTwoCodings_KeepsBoth()
    {
        List<CodeableConcept> concepts = [Concept(null, "a"), Concept(null, "a", "b"), Concept(null, "a")];

        var result = Operators.Distinct(concepts)!.ToList();

        Assert.AreEqual(2, result.Count);
    }

    [TestMethod]
    public void Distinct_ElementsHoldingAConceptWithTwoCodings_RemovesTheEqualOne()
    {
        List<Claim.ItemComponent> items =
        [
            Item(1, Concept(null, "a", "b")),
            Item(2, Concept(null, "a", "b")),
            Item(1, Concept(null, "a", "b")),
        ];

        var result = Operators.Distinct(items)!.ToList();

        Assert.AreEqual(2, result.Count);
        Assert.AreSame(items[0], result[0]);
        Assert.AreSame(items[1], result[1]);
    }

    [TestMethod]
    public void Distinct_ElementsHoldingAConceptWithoutCoding_RemovesTheEqualOne()
    {
        List<Claim.ItemComponent> items = [Item(1, Concept("text")), Item(1, Concept("text")), Item(1, Concept("other"))];

        var result = Operators.Distinct(items)!.ToList();

        Assert.AreEqual(2, result.Count);
    }
}
