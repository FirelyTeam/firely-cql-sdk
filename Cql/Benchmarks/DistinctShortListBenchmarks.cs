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

namespace Benchmarks;

/// <summary>
/// Measures <c>Distinct</c> over the short lists a query without a return clause ends in:
/// most hold no element or one, some a handful.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class DistinctShortListBenchmarks
{
    private ICqlOperators _operators = null!;
    private List<int?> _values = null!;

    /// <summary>How many elements the list has.</summary>
    [Params(0, 1, 4)]
    public int Values { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _operators = FhirCqlContext.WithDataSource().Operators;
        _values = Enumerable.Range(0, Values).Select(i => (int?)i).ToList();
    }

    [Benchmark]
    public int Distinct() => _operators.Distinct<int?>(_values)!.Count();
}
