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

using IntervalTuple = (CqlTupleMetadata, int?, string, CqlDate, CqlInterval<CqlDate>);
using PlainTuple = (CqlTupleMetadata, int?, string, CqlDate);
using UncertainTuple = (CqlTupleMetadata, int?, string, CqlDate, CqlUncertain<int>?);

/// <summary>
/// Measures the equality of a tuple with an identical one and of a list with itself, and the removal of duplicate tuples.
/// An element that is not known to equal itself, such as an interval with an unknown end, decides the outcome.
/// </summary>
[MemoryDiagnoser]
public class SelfEqualityBenchmarks
{
    private const int Elements = 1000;

    private static readonly CqlTupleMetadata PlainMetadata = new(
        [typeof(int?), typeof(string), typeof(CqlDate)], ["id", "name", "date"]);

    private static readonly CqlTupleMetadata IntervalMetadata = new(
        [typeof(int?), typeof(string), typeof(CqlDate), typeof(CqlInterval<CqlDate>)], ["id", "name", "date", "period"]);

    private static readonly CqlTupleMetadata UncertainMetadata = new(
        [typeof(int?), typeof(string), typeof(CqlDate), typeof(CqlUncertain<int>?)], ["id", "name", "date", "days"]);

    private readonly ICqlOperators _operators = FhirCqlContext.WithDataSource().Operators;

    private readonly object _plainTuple = PlainTupleOf(1);
    private readonly object _identicalPlainTuple = PlainTupleOf(1);
    private readonly object _closedTuple = TupleOf(1, Closed());
    private readonly object _identicalClosedTuple = TupleOf(1, Closed());
    private readonly object _halfOpenTuple = TupleOf(1, HalfOpen());
    private readonly object _identicalHalfOpenTuple = TupleOf(1, HalfOpen());
    private readonly object _unknownEndTuple = TupleOf(1, UnknownEnd());
    private readonly object _identicalUnknownEndTuple = TupleOf(1, UnknownEnd());

    private readonly object _certainTuple = UncertainTupleOf(1, 16, 16);
    private readonly object _identicalCertainTuple = UncertainTupleOf(1, 16, 16);
    private readonly object _rangeTuple = UncertainTupleOf(1, 16, 44);
    private readonly object _identicalRangeTuple = UncertainTupleOf(1, 16, 44);

    private readonly object _integers = Enumerable.Range(0, Elements).Select(i => (int?)i).ToArray();
    private readonly object _tuples = Enumerable.Range(0, Elements).Select(i => TupleOf(i, Closed())).ToArray();
    private readonly object _closedIntervals = Enumerable.Range(0, Elements).Select(_ => Closed()).ToArray();
    private readonly object _halfOpenIntervals = Enumerable.Range(0, Elements).Select(_ => HalfOpen()).ToArray();

    private readonly PlainTuple[] _plainDuplicates = [.. Enumerable.Range(0, Elements).Select(i => PlainTupleOf(i / 2))];
    private readonly IntervalTuple[] _closedDuplicates = [.. Enumerable.Range(0, Elements).Select(i => TupleOf(i / 2, Closed()))];
    private readonly IntervalTuple[] _halfOpenDuplicates = [.. Enumerable.Range(0, Elements).Select(i => TupleOf(i / 2, HalfOpen()))];
    private readonly IntervalTuple[] _unknownEndDuplicates = [.. Enumerable.Range(0, Elements).Select(i => TupleOf(i / 2, UnknownEnd()))];
    private readonly IntervalTuple[] _unknownEndIdentical = [.. Enumerable.Range(0, Elements).Select(_ => TupleOf(1, UnknownEnd()))];

    private readonly UncertainTuple[] _certainDuplicates = [.. Enumerable.Range(0, Elements).Select(i => UncertainTupleOf(i / 2, 16, 16))];
    private readonly UncertainTuple[] _rangeDuplicates = [.. Enumerable.Range(0, Elements).Select(i => UncertainTupleOf(i / 2, 16, 44))];
    private readonly UncertainTuple[] _rangeIdentical = [.. Enumerable.Range(0, Elements).Select(_ => UncertainTupleOf(1, 16, 44))];

    private static UncertainTuple UncertainTupleOf(int i, int low, int high) => (UncertainMetadata, i, "name", new CqlDate(2024, 1, 1), new CqlUncertain<int>(low, high));

    private static PlainTuple PlainTupleOf(int i) => (PlainMetadata, i, "name", new CqlDate(2024, 1, 1));

    private static IntervalTuple TupleOf(int i, CqlInterval<CqlDate> period) => (IntervalMetadata, i, "name", new CqlDate(2024, 1, 1), period);

    private static CqlInterval<CqlDate> Closed() => new(new CqlDate(2024, 1, 1), new CqlDate(2024, 2, 1), true, true);

    private static CqlInterval<CqlDate> HalfOpen() => new(new CqlDate(2024, 1, 1), new CqlDate(2024, 2, 1), true, false);

    private static CqlInterval<CqlDate> UnknownEnd() => new(new CqlDate(2024, 1, 1), null, true, false);

    [Benchmark(Description = "Equal, identical tuples without an interval")]
    public bool? PlainTuples() => _operators.Equal(_plainTuple, _identicalPlainTuple);

    [Benchmark(Description = "Equal, identical tuples with a closed interval")]
    public bool? ClosedTuples() => _operators.Equal(_closedTuple, _identicalClosedTuple);

    [Benchmark(Description = "Equal, identical tuples with a half-open interval")]
    public bool? HalfOpenTuples() => _operators.Equal(_halfOpenTuple, _identicalHalfOpenTuple);

    [Benchmark(Description = "Equal, identical tuples with an unknown end")]
    public bool? UnknownEndTuples() => _operators.Equal(_unknownEndTuple, _identicalUnknownEndTuple);

    [Benchmark(Description = "Equal, identical tuples with an uncertainty of one value")]
    public bool? CertainTuples() => _operators.Equal(_certainTuple, _identicalCertainTuple);

    [Benchmark(Description = "Equal, identical tuples with a range")]
    public bool? RangeTuples() => _operators.Equal(_rangeTuple, _identicalRangeTuple);

    [Benchmark(Description = "Equal, a list of Integers with itself")]
    public bool? IntegersWithItself() => _operators.Equal(_integers, _integers);

    [Benchmark(Description = "Equal, a list of tuples with a closed interval with itself")]
    public bool? TuplesWithItself() => _operators.Equal(_tuples, _tuples);

    [Benchmark(Description = "Equal, a list of closed intervals with itself")]
    public bool? ClosedIntervalsWithItself() => _operators.Equal(_closedIntervals, _closedIntervals);

    [Benchmark(Description = "Equal, a list of half-open intervals with itself")]
    public bool? HalfOpenIntervalsWithItself() => _operators.Equal(_halfOpenIntervals, _halfOpenIntervals);

    [Benchmark(Description = "Distinct, pairs of tuples without an interval")]
    public int DistinctPlainTuples() => _operators.Distinct(_plainDuplicates)!.Count();

    [Benchmark(Description = "Distinct, pairs of tuples with a closed interval")]
    public int DistinctClosedTuples() => _operators.Distinct(_closedDuplicates)!.Count();

    [Benchmark(Description = "Distinct, pairs of tuples with a half-open interval")]
    public int DistinctHalfOpenTuples() => _operators.Distinct(_halfOpenDuplicates)!.Count();

    [Benchmark(Description = "Distinct, pairs of tuples with an unknown end")]
    public int DistinctUnknownEndTuples() => _operators.Distinct(_unknownEndDuplicates)!.Count();

    [Benchmark(Description = "Distinct, pairs of tuples with an uncertainty of one value")]
    public int DistinctCertainTuples() => _operators.Distinct(_certainDuplicates)!.Count();

    [Benchmark(Description = "Distinct, pairs of tuples with a range")]
    public int DistinctRangeTuples() => _operators.Distinct(_rangeDuplicates)!.Count();

    [Benchmark(Description = "Distinct, all tuples identical with a range")]
    public int DistinctIdenticalRangeTuples() => _operators.Distinct(_rangeIdentical)!.Count();

    [Benchmark(Description = "Distinct, all tuples identical with an unknown end")]
    public int DistinctIdenticalUnknownEndTuples() => _operators.Distinct(_unknownEndIdentical)!.Count();
}
