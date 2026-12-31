/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.IO;
using BenchmarkDotNet.Attributes;
using Hl7.Cql.CqlToElm;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Runtime;
using Hl7.Cql.Runtime.Hosting;
using Hl7.Fhir.Model;

namespace Benchmarks;

/// <summary>
/// Measures definitions that calculate the patient's age for each of 200 encounters, compiled from CQL. Each operation
/// evaluates a definition in a new context over the same bundle.
/// </summary>
[MemoryDiagnoser]
public class AgeDefinitionBenchmarks
{
    private const int Encounters = 200;

    private const string Cql =
        """
        library AgeDefinitions version '1.0.0'
        using FHIR version '4.0.1'
        include FHIRHelpers version '4.0.1' called FHIRHelpers
        context Patient

        define "By Date":
          [Encounter] E
            where AgeInYearsAt(date from start of FHIRHelpers.ToInterval(E.period)) >= 18
              and AgeInYearsAt(date from start of FHIRHelpers.ToInterval(E.period)) <= 75

        define "In Interval":
          [Encounter] E
            where AgeInYearsAt(date from start of FHIRHelpers.ToInterval(E.period)) in Interval[18, 75]

        define "By DateTime":
          [Encounter] E
            where AgeInYearsAt(start of FHIRHelpers.ToInterval(E.period)) >= 18
              and AgeInYearsAt(start of FHIRHelpers.ToInterval(E.period)) <= 75

        define "Without Age":
          [Encounter] E
            where (date from start of FHIRHelpers.ToInterval(E.period)) >= @2024-01-01
              and (date from start of FHIRHelpers.ToInterval(E.period)) <= @2024-12-31
        """;

    private readonly Bundle _bundle = new() { Type = Bundle.BundleType.Collection };
    private LibrarySetInvoker _invoker = null!;
    private DefinitionInvoker _definition = null!;

    [Params("By Date", "In Interval", "By DateTime", "Without Age")]
    public string Definition { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _bundle.Entry.Add(new() { Resource = new Patient { Id = "patient", BirthDate = "1980-05-17" } });
        for (var i = 0; i < Encounters; i++)
        {
            var start = $"2024-{i % 12 + 1:00}-{i % 28 + 1:00}T09:{i % 60:00}:00+00:00";
            _bundle.Entry.Add(new() { Resource = new Encounter { Id = $"encounter-{i}", Period = new Period { Start = start, End = start } } });
        }

        _invoker = new CqlToolkit()
            .AddCqlLibraries(
                CqlLibraryString.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Cql", "FHIRHelpers-4.0.1.cql"))),
                CqlLibraryString.Parse(Cql))
            .CreateLibrarySetInvoker();
        _definition = _invoker.LibraryInvokers
            .Single(library => library.Key.Identifier == "AgeDefinitions").Value
            .Definitions[new DefinitionSignature(Definition)];
    }

    [GlobalCleanup]
    public void Cleanup() => _invoker.Dispose();

    [Benchmark]
    public int Evaluate() => ((IEnumerable<Encounter>)_definition.Invoke(FhirCqlContext.ForBundle(_bundle))!).Count();
}
