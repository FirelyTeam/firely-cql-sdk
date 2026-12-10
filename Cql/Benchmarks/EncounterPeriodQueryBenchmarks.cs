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
using Hl7.Cql.Runtime;
using Hl7.Fhir.Model;

namespace Benchmarks;

/// <summary>
/// Measures one evaluation over a bundle in which several definitions read the period of the same encounters:
/// <c>[Encounter] E where E.status = 'finished' and E.period during "Measurement Period"</c>, written the way the
/// code generator emits it. Each operation builds a new bundle and a new context, as a host does per subject,
/// so the first conversion of every element is part of what is measured.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class EncounterPeriodQueryBenchmarks
{
    private const int Encounters = 200;

    private static readonly CqlInterval<CqlDateTime?> MeasurementPeriod = new(
        new CqlDateTime(2024, 1, 1, 0, 0, 0, 0, 0, 0),
        new CqlDateTime(2024, 12, 31, 23, 59, 59, 999, 0, 0),
        lowClosed: true,
        highClosed: true);

    private (string Start, string End)[] _periods = null!;

    /// <summary>
    /// How many definitions read the period of every encounter during one evaluation.
    /// </summary>
    [Params(1, 5, 20)]
    public int Definitions { get; set; }

    /// <summary>
    /// Whether a date or time element holds the CQL value converted from it.
    /// </summary>
    [Params(false, true)]
    public bool HoldConvertedDateTimeValues { get; set; }

    private FhirCqlContextOptions _options = null!;

    [GlobalSetup]
    public void Setup()
    {
        _options = new FhirCqlContextOptions { HoldConvertedDateTimeValues = HoldConvertedDateTimeValues };
        _periods = Enumerable
            .Range(0, Encounters)
            .Select(i => (
                $"{2023 + (i % 3)}-{(i % 12) + 1:00}-{(i % 28) + 1:00}T09:00:00+00:00",
                $"{2023 + (i % 3)}-{(i % 12) + 1:00}-{(i % 28) + 1:00}T09:{i % 60:00}:00+00:00"))
            .ToArray();
    }

    /// <summary>
    /// The part of <see cref="Evaluate"/> that converts nothing: the bundle and the context.
    /// </summary>
    [Benchmark(Description = "New bundle and context, nothing evaluated")]
    public int NewBundleAndContext()
    {
        var bundle = NewBundle();
        var context = FhirCqlContext.ForBundle(bundle, options: _options);
        return context is null ? 0 : bundle.Entry.Count;
    }

    [Benchmark(Description = "New bundle and context, definitions evaluated")]
    public int Evaluate()
    {
        var context = FhirCqlContext.ForBundle(NewBundle(), options: _options);
        var count = 0;
        for (var definition = 0; definition < Definitions; definition++)
        {
            foreach (var encounter in EncountersDuringMeasurementPeriod(context))
            {
                if (encounter is not null)
                    count++;
            }
        }

        return count;
    }

    private Bundle NewBundle()
    {
        var bundle = new Bundle();
        foreach (var (start, end) in _periods)
        {
            bundle.Entry.Add(new Bundle.EntryComponent
            {
                Resource = new Encounter
                {
                    Status = Encounter.EncounterStatus.Finished,
                    Period = new Period(new FhirDateTime(start), new FhirDateTime(end))
                }
            });
        }

        return bundle;
    }

    private static IEnumerable<Encounter?> EncountersDuringMeasurementPeriod(CqlContext context)
    {
        IEnumerable<Encounter> a_ = context.Operators.Retrieve<Encounter>(new RetrieveParameters(default, default, default, "http://hl7.org/fhir/StructureDefinition/Encounter"));

        bool? b_(Encounter E)
        {
            Code<Encounter.EncounterStatus>? d_ = E?.StatusElement;
            string? e_ = context.Operators.Convert<string>(d_);
            bool? f_ = context.Operators.Equal(e_, "finished");
            Period? g_ = E?.Period;
            CqlInterval<CqlDateTime?>? h_ = ToInterval(context, g_);
            bool? i_ = context.Operators.IntervalIncludesInterval<CqlDateTime?>(MeasurementPeriod, h_, default);
            bool? j_ = context.Operators.And(f_, i_);
            return j_;
        }

        IEnumerable<Encounter?>? c_ = context.Operators.Where<Encounter>(a_, b_);
        return c_ ?? [];
    }

    // FHIRHelpers.ToInterval(Period) for a period that has a start.
    private static CqlInterval<CqlDateTime?>? ToInterval(CqlContext context, Period? period)
    {
        if (period is null)
            return null;

        FhirDateTime? a_ = period.StartElement;
        CqlDateTime? b_ = context.Operators.Convert<CqlDateTime>(a_);
        FhirDateTime? c_ = period.EndElement;
        CqlDateTime? d_ = context.Operators.Convert<CqlDateTime>(c_);
        CqlInterval<CqlDateTime?>? e_ = context.Operators.Interval(b_, d_, true, true);
        return e_;
    }
}
