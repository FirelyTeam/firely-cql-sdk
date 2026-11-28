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
using Hl7.Cql.Primitives;
using Hl7.Cql.ValueSets;
using Hl7.Fhir.Model;

namespace Benchmarks;

/// <summary>
/// Measures one test of whether a code is in a value set: on an <see cref="InMemoryValueSet"/> alone, through a
/// <see cref="ValueSetSource"/> that value sets were added to, and through the dictionary that
/// <see cref="ValueSetExtensions.ToValueSetDictionary"/> makes.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class ValueSetMembershipBenchmarks
{
    private const int ValueSetCount = 200;
    private const int CodesPerValueSet = 500;
    private const string CodeSystem = "http://example.org/fhir/CodeSystem/benchmark";
    private const string HeldCode = "C000250";
    private const string AbsentCode = "X000250";

    private static readonly string ValueSetUri = UriOf(ValueSetCount / 2);

    private InMemoryValueSet _valueSet = null!;
    private ValueSetSource _source = null!;
    private IValueSetDictionary _dictionary = null!;

    private static string UriOf(int valueSet) => $"http://example.org/fhir/ValueSet/benchmark-{valueSet:D4}";

    private static IEnumerable<CqlCode> Codes() =>
        Enumerable.Range(0, CodesPerValueSet).Select(code => new CqlCode($"C{code:D6}", CodeSystem));

    [GlobalSetup]
    public void Setup()
    {
        _valueSet = new InMemoryValueSet(Codes().ToList());

        _source = new ValueSetSource();
        for (var valueSet = 0; valueSet < ValueSetCount; valueSet++)
            _source.Add(UriOf(valueSet), Codes().ToList());

        _dictionary = Enumerable.Range(0, ValueSetCount)
            .Select(valueSet => new ValueSet
            {
                Url = UriOf(valueSet),
                Expansion = new ValueSet.ExpansionComponent
                {
                    Contains = Codes().Select(code => new ValueSet.ContainsComponent { System = code.system, Code = code.code }).ToList(),
                },
            })
            .ToValueSetDictionary();
    }

    [Benchmark]
    public bool ValueSet_CodeAndSystem_Held() => _valueSet.IsCodeInValueSet(HeldCode, CodeSystem);

    [Benchmark]
    public bool ValueSet_CodeAndSystem_Absent() => _valueSet.IsCodeInValueSet(AbsentCode, CodeSystem);

    [Benchmark]
    public bool ValueSet_CodeOnly_Held() => _valueSet.IsCodeInValueSet(HeldCode);

    [Benchmark]
    public bool Source_CodeAndSystem_Held() => _source.IsCodeInValueSet(ValueSetUri, HeldCode, CodeSystem);

    [Benchmark]
    public bool Dictionary_CodeAndSystem_Held() => _dictionary.IsCodeInValueSet(ValueSetUri, HeldCode, CodeSystem);

    [Benchmark]
    public bool Dictionary_CodeAndSystem_Absent() => _dictionary.IsCodeInValueSet(ValueSetUri, AbsentCode, CodeSystem);

    [Benchmark]
    public bool Dictionary_CodeOnly_Held() => _dictionary.IsCodeInValueSet(ValueSetUri, HeldCode);
}
