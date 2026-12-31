/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using BenchmarkDotNet.Attributes;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace Benchmarks;

/// <summary>
/// Compares the operators over an uncertainty with those over a point value. Measure logic compares a duration with a
/// number once per element of a query, and most durations are certain.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class UncertainOperatorBenchmarks
{
    private readonly ICqlOperators _operators = FhirCqlContext.WithDataSource().Operators;
    private readonly int? _point = 30;
    private readonly int? _other = 18;
    private readonly decimal? _decimalPoint = 30.5m;
    private readonly decimal? _decimalOther = 18.25m;
    private readonly CqlUncertain<int>? _certain = 30;
    private readonly CqlUncertain<int>? _wide = new CqlUncertain<int>(17, 44);
    private readonly CqlUncertain<int>? _certainOther = 18;
    private readonly int? _high = 44;
    private readonly CqlDate _date = new(2024, 5, 17);
    private readonly CqlDate _month = new(2024, 5, null);
    private readonly CqlInterval<int?> _interval = new(18, 85, true, true);
    private readonly int?[] _list = [.. Enumerable.Range(0, 100).Select(i => (int?)(i * 37 % 100))];

    [Benchmark(Description = "Greater, int")]
    public bool? GreaterInt() => _operators.Greater(_point, _other);

    [Benchmark(Description = "Greater, certain uncertainty of int")]
    public bool? GreaterCertain() => _operators.Greater(_certain, _certainOther);

    [Benchmark(Description = "Greater, range of int")]
    public bool? GreaterWide() => _operators.Greater(_wide, _certainOther);

    [Benchmark(Description = "Greater, range of int that touches")]
    public bool? GreaterTouching() => _operators.Greater(_wide, _high);

    [Benchmark(Description = "Greater, decimal")]
    public bool? GreaterDecimal() => _operators.Greater(_decimalPoint, _decimalOther);

    [Benchmark(Description = "Greater, dates of unknown order")]
    public bool? GreaterUnknownDates() => _operators.Greater(_date, _month);

    [Benchmark(Description = "Add, int")]
    public int? AddInt() => _operators.Add(_point, _other);

    [Benchmark(Description = "Add, certain uncertainty of int")]
    public CqlUncertain<int>? AddCertain() => _operators.Add(_certain, _certainOther);

    [Benchmark(Description = "Add, range of int")]
    public CqlUncertain<int>? AddWide() => _operators.Add(_wide, _certainOther);

    [Benchmark(Description = "In, int")]
    public bool? InInt() => _operators.In(_point, _interval, null);

    [Benchmark(Description = "In, certain uncertainty of int")]
    public bool? InCertain() => _operators.In(_certain, _interval, null);

    [Benchmark(Description = "In, range of int")]
    public bool? InWide() => _operators.In(_wide, _interval, null);

    [Benchmark(Description = "Max, 100 ints")]
    public int? MaxInt() => _operators.Max(_list);
}
