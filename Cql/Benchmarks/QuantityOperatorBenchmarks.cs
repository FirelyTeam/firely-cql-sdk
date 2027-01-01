/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using BenchmarkDotNet.Attributes;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace Benchmarks;

/// <summary>
/// Measures one call of a comparison or arithmetic operator on two quantities, in the same unit and in two
/// units of one dimension, with the metric service that <see cref="FhirCqlContext"/> registers.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class QuantityOperatorBenchmarks
{
    private ICqlOperators _operators = null!;
    private CqlQuantity _milligrams1 = null!;
    private CqlQuantity _milligrams2 = null!;
    private CqlQuantity _grams = null!;
    private CqlQuantity _concentration1 = null!;
    private CqlQuantity _concentration2 = null!;

    [GlobalSetup]
    public void Setup()
    {
        _operators = FhirCqlContext.ForBundle().Operators;
        _milligrams1 = new CqlQuantity(250m, "mg");
        _milligrams2 = new CqlQuantity(500m, "mg");
        _grams = new CqlQuantity(0.5m, "g");
        _concentration1 = new CqlQuantity(7.5m, "mmol/L");
        _concentration2 = new CqlQuantity(9.0m, "mmol/L");
    }

    [Benchmark(Description = "Greater, 'mg' and 'mg'")]
    public bool? GreaterSameUnit() => _operators.Greater(_milligrams1, _milligrams2);

    [Benchmark(Description = "Greater, 'mmol/L' and 'mmol/L'")]
    public bool? GreaterSameCompoundUnit() => _operators.Greater(_concentration1, _concentration2);

    [Benchmark(Description = "Greater, 'mg' and 'g'")]
    public bool? GreaterMixedUnits() => _operators.Greater(_milligrams1, _grams);

    [Benchmark(Description = "Equal, 'mg' and 'mg'")]
    public bool? EqualSameUnit() => _operators.Equal(_milligrams1, _milligrams2);

    [Benchmark(Description = "Equal, 'mg' and 'g'")]
    public bool? EqualMixedUnits() => _operators.Equal(_milligrams2, _grams);

    [Benchmark(Description = "Add, 'mg' and 'mg'")]
    public CqlQuantity? AddSameUnit() => _operators.Add(_milligrams1, _milligrams2);

    [Benchmark(Description = "Add, 'mg' and 'g'")]
    public CqlQuantity? AddMixedUnits() => _operators.Add(_milligrams1, _grams);

    [Benchmark(Description = "Multiply, 'mg' and 'mg'")]
    public CqlQuantity? MultiplySameUnit() => _operators.Multiply(_milligrams1, _milligrams2);

    [Benchmark(Description = "Multiply, 'mg' and 'g'")]
    public CqlQuantity? MultiplyMixedUnits() => _operators.Multiply(_milligrams1, _grams);

    [Benchmark(Description = "Divide, 'mg' and 'mg'")]
    public CqlQuantity? DivideSameUnit() => _operators.Divide(_milligrams1, _milligrams2);

    [Benchmark(Description = "Divide, 'mg' and 'g'")]
    public CqlQuantity? DivideMixedUnits() => _operators.Divide(_milligrams1, _grams);
}
