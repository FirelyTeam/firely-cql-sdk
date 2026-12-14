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
/// Measures one call of a comparison, equality or equivalence operator on two values of the same type,
/// with the comparers that <see cref="FhirCqlContext"/> registers.
/// </summary>
/// <remarks>
/// The operands are boxed once in <see cref="Setup"/>, so a measurement holds the operator call only.
/// </remarks>
[ShortRunJob]
[MemoryDiagnoser]
public class ComparisonOperatorBenchmarks
{
    private ICqlOperators _operators = null!;
    private object _int1 = null!;
    private object _int2 = null!;
    private object _string1 = null!;
    private object _string2 = null!;
    private object _date1 = null!;
    private object _date2 = null!;
    private object _dateTime1 = null!;
    private object _dateTime2 = null!;
    private object _code1 = null!;
    private object _code2 = null!;
    private object _decimal1 = null!;
    private object _decimal2 = null!;

    [GlobalSetup]
    public void Setup()
    {
        _operators = FhirCqlContext.ForBundle().Operators;
        _int1 = 18;
        _int2 = 65;
        _string1 = "finished";
        _string2 = "in-progress";
        _date1 = new CqlDate(2024, 1, 1);
        _date2 = new CqlDate(2024, 12, 31);
        _dateTime1 = new CqlDateTime(2024, 1, 1, 0, 0, 0, 0, 0, 0);
        _dateTime2 = new CqlDateTime(2024, 12, 31, 23, 59, 59, 999, 0, 0);
        _code1 = new CqlCode("8480-6", "http://loinc.org");
        _code2 = new CqlCode("8462-4", "http://loinc.org");
        _decimal1 = 1.5m;
        _decimal2 = 2.5m;
    }

    [Benchmark(Description = "Greater, Integer")]
    public bool? GreaterInteger() => _operators.Greater(_int1, _int2);

    [Benchmark(Description = "Equal, Integer")]
    public bool? EqualInteger() => _operators.Equal(_int1, _int2);

    [Benchmark(Description = "Greater, String")]
    public bool? GreaterString() => _operators.Greater(_string1, _string2);

    [Benchmark(Description = "Equivalent, String")]
    public bool? EquivalentString() => _operators.Equivalent(_string1, _string2);

    [Benchmark(Description = "Greater, Date")]
    public bool? GreaterDate() => _operators.Greater(_date1, _date2);

    [Benchmark(Description = "Equal, Date")]
    public bool? EqualDate() => _operators.Equal(_date1, _date2);

    [Benchmark(Description = "Greater, DateTime")]
    public bool? GreaterDateTime() => _operators.Greater(_dateTime1, _dateTime2);

    [Benchmark(Description = "Equal, Code")]
    public bool? EqualCode() => _operators.Equal(_code1, _code2);

    [Benchmark(Description = "Equivalent, Code")]
    public bool? EquivalentCode() => _operators.Equivalent(_code1, _code2);

    [Benchmark(Description = "Greater, Decimal")]
    public bool? GreaterDecimal() => _operators.Greater(_decimal1, _decimal2);
}
