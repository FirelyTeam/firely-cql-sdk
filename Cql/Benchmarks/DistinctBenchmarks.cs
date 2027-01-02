/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using BenchmarkDotNet.Attributes;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Fhir.Model;

namespace Benchmarks;

/// <summary>
/// Measures <c>Distinct</c> over the lists a query ends in: the items of one claim and of several claims,
/// resources and integers, with and without a duplicate among them.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class DistinctBenchmarks
{
    private ICqlOperators _operators = null!;
    private List<int?> _integers = null!;
    private List<Claim.ItemComponent> _claimItems = null!;
    private List<Encounter> _encounters = null!;
    private List<Claim.ItemComponent> _itemsOfSeveralClaims = null!;
    private List<Claim.ItemComponent> _claimItemsWithDuplicate = null!;

    /// <summary>How many elements the list has.</summary>
    [Params(1, 4, 12, 40)]
    public int Elements { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _operators = FhirCqlContext.WithDataSource().Operators;
        _integers = [.. Enumerable.Range(0, Elements).Select(i => (int?)i)];
        _claimItems = [.. Enumerable.Range(0, Elements).Select(index => ClaimItem(index + 1, index))];
        _itemsOfSeveralClaims = [.. Enumerable.Range(0, Elements).Select(index => ClaimItem(1, index))];
        _encounters = [.. Enumerable.Range(0, Elements).Select(i => new Encounter { Id = $"encounter-{i}" })];
        _claimItemsWithDuplicate = [.. _claimItems];
        if (Elements > 1)
            _claimItemsWithDuplicate[^1] = ClaimItem(1, 0);
    }

    private static Claim.ItemComponent ClaimItem(int sequence, int index) =>
        new()
        {
            Sequence = sequence,
            DiagnosisSequence = [1],
            ProductOrService = new CodeableConcept("http://www.ama-assn.org/go/cpt", "99213"),
            Serviced = new Date(2026, 1 + (index / 28), 1 + (index % 28)),
            Quantity = new Quantity(1m, "1"),
            Net = new Money { Value = 125m, Currency = Money.Currencies.USD },
        };

    [Benchmark]
    public int Integers() => _operators.Distinct<int?>(_integers)!.Count();

    [Benchmark]
    public int ClaimItems() => _operators.Distinct(_claimItems)!.Count();

    /// <summary>Every claim has one item with sequence 1, so the items differ only in the day of service.</summary>
    [Benchmark]
    public int ItemsOfSeveralClaims() => _operators.Distinct(_itemsOfSeveralClaims)!.Count();

    [Benchmark]
    public int ClaimItemsWithDuplicate() => _operators.Distinct(_claimItemsWithDuplicate)!.Count();

    [Benchmark]
    public int Resources() => _operators.Distinct(_encounters)!.Count();

    [Benchmark]
    public int SelectedIntegers() => _operators.SelectDistinct<Claim.ItemComponent, int?>(_claimItems, item => item!.Sequence)!.Count();
}
