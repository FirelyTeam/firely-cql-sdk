/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Globalization;
using BenchmarkDotNet.Attributes;
using Fhir.Metrics;
using Hl7.Cql.Fhir;
using Hl7.Cql.Runtime;
using Hl7.Fhir.Model;

namespace Benchmarks;

/// <summary>
/// Measures the cost of one <see cref="FhirCqlContext.ForBundle"/> call over a bundle of four resources,
/// for each way that the <see cref="FhirCqlContextOptions"/> of consecutive contexts can relate to each other.
/// </summary>
/// <remarks>
/// The comparers of a context depend on <see cref="FhirCqlContextOptions.MetricService"/>,
/// <see cref="FhirCqlContextOptions.ResourceIdComparer"/> and <see cref="FhirCqlContextOptions.CodeInOperatorType"/>.
/// Each case varies one of them, or the options object that carries them.
/// </remarks>
[SimpleJob(warmupCount: 5, iterationCount: 15)]
[MemoryDiagnoser]
public class FhirCqlContextCreationBenchmarks
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private Bundle _bundle = null!; // GlobalSetup assigns it before the first benchmark call.
    private FhirCqlContextOptions _defaultOptions = null!; // GlobalSetup assigns it before the first benchmark call.
    private FhirCqlContextOptions _optionsWithOwnMetricService = null!; // GlobalSetup assigns it before the first benchmark call.
    private IMetricService _metricService = null!; // GlobalSetup assigns it before the first benchmark call.

    [GlobalSetup]
    public void Setup()
    {
        _bundle = new Bundle();
        _bundle.AddResourceEntry(new Patient { Id = "p1", BirthDate = "1980-01-01" }, "urn:p1");
        _bundle.AddResourceEntry(new Encounter { Id = "e1", Status = Encounter.EncounterStatus.Finished }, "urn:e1");
        _bundle.AddResourceEntry(new Condition { Id = "c1" }, "urn:c1");
        _bundle.AddResourceEntry(new Observation { Id = "o1", Status = ObservationStatus.Final }, "urn:o1");

        _defaultOptions = new FhirCqlContextOptions();
        _metricService = new FhirMetricService();
        _optionsWithOwnMetricService = new FhirCqlContextOptions { MetricService = _metricService };
    }

    [Benchmark(Baseline = true, Description = "Options omitted")]
    public CqlContext OptionsOmitted() =>
        FhirCqlContext.ForBundle(_bundle, now: Now);

    [Benchmark(Description = "Default options, one options object for all contexts")]
    public CqlContext DefaultOptions_OneOptionsObject() =>
        FhirCqlContext.ForBundle(_bundle, now: Now, options: _defaultOptions);

    [Benchmark(Description = "Default options, new options object per context")]
    public CqlContext DefaultOptions_NewOptionsObjectPerContext() =>
        FhirCqlContext.ForBundle(_bundle, now: Now, options: new FhirCqlContextOptions());

    [Benchmark(Description = "Own metric service, one options object for all contexts")]
    public CqlContext OwnMetricService_OneOptionsObject() =>
        FhirCqlContext.ForBundle(_bundle, now: Now, options: _optionsWithOwnMetricService);

    [Benchmark(Description = "Own metric service, new options object per context")]
    public CqlContext OwnMetricService_NewOptionsObjectPerContext() =>
        FhirCqlContext.ForBundle(_bundle, now: Now, options: new FhirCqlContextOptions { MetricService = _metricService });

    [Benchmark(Description = "New resource id comparer instance per context")]
    public CqlContext NewResourceIdComparerPerContext() =>
        FhirCqlContext.ForBundle(
            _bundle,
            now: Now,
            options: new FhirCqlContextOptions { ResourceIdComparer = StringComparer.Create(CultureInfo.InvariantCulture, ignoreCase: true) });
}
