/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using Hl7.Fhir.Model;

namespace Benchmarks;

/// <summary>
/// Measures the age operators over a single-patient bundle. Measure logic evaluates these per element of a query -
/// <c>AgeInYearsAt(start of Encounter.period)</c> inside a <c>where</c> clause, say - rather than once per patient,
/// so <see cref="Calls"/> stands for the elements of such a query.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class AgeOperatorBenchmarks
{
    private readonly Consumer _consumer = new();
    private ICqlOperators _operators = null!;
    private CqlDate _asOf = null!;
    private (CqlDate BirthDate, CqlDate AsOf) _dates;
    private (CqlDate BirthDate, CqlDate AsOf) _birthYear;
    private (CqlDateTime BirthDate, CqlDateTime AsOf) _dateTimes;
    private (CqlDateTime BirthDate, CqlDateTime AsOf) _birthDateAsDateTime;

    /// <summary>
    /// How many times the operator is evaluated, i.e. how many elements the surrounding query has.
    /// </summary>
    [Params(1, 10, 200)]
    public int Calls { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _operators = CreateOperators();
        _asOf = new CqlDate(2024, 6, 1);

        var asOfDateTime = new CqlDateTime(2024, 6, 1, 9, 30, 0, null, 0, 0);
        _dates = (new CqlDate(1980, 5, 17), _asOf);
        _birthYear = (new CqlDate(1980, null, null), _asOf);
        _dateTimes = (new CqlDateTime(1980, 5, 17, 6, 0, 0, null, 0, 0), asOfDateTime);
        _birthDateAsDateTime = (_operators.ConvertDateToDateTime(_dates.BirthDate)!, asOfDateTime);
    }

    [Benchmark(Description = "AgeAt, once per element of a query")]
    public void AgeAt()
    {
        for (var i = 0; i < Calls; i++)
            _consumer.Consume(_operators.AgeAt(_asOf, "year"));
    }

    [Benchmark(Description = "Age, once per element of a query")]
    public void Age()
    {
        for (var i = 0; i < Calls; i++)
            _consumer.Consume(_operators.Age("year"));
    }

    [Benchmark(Description = "AgeAt, context setup + query elements")]
    public void AgeAtWithContextSetup()
    {
        var operators = CreateOperators();
        for (var i = 0; i < Calls; i++)
            _consumer.Consume(operators.AgeAt(_asOf, "year"));
    }

    [Benchmark(Description = "CalculateAgeAt, Dates")]
    public void CalculateAgeAtOfDates()
    {
        for (var i = 0; i < Calls; i++)
            _consumer.Consume(_operators.CalculateAgeAt(_dates.BirthDate, _dates.AsOf, "year"));
    }

    [Benchmark(Description = "CalculateAgeAt, a birth year and a Date")]
    public void CalculateAgeAtOfBirthYear()
    {
        for (var i = 0; i < Calls; i++)
            _consumer.Consume(_operators.CalculateAgeAt(_birthYear.BirthDate, _birthYear.AsOf, "year"));
    }

    [Benchmark(Description = "CalculateAgeAt, DateTimes to the second")]
    public void CalculateAgeAtOfDateTimes()
    {
        for (var i = 0; i < Calls; i++)
            _consumer.Consume(_operators.CalculateAgeAt(_dateTimes.BirthDate, _dateTimes.AsOf, "year"));
    }

    [Benchmark(Description = "CalculateAgeAt, ToDateTime(Date) and a DateTime")]
    public void CalculateAgeAtOfBirthDateAsDateTime()
    {
        for (var i = 0; i < Calls; i++)
            _consumer.Consume(_operators.CalculateAgeAt(_birthDateAsDateTime.BirthDate, _birthDateAsDateTime.AsOf, "year"));
    }

    private static ICqlOperators CreateOperators()
    {
        var bundle = new Bundle { Type = Bundle.BundleType.Collection };
        bundle.Entry.Add(new Bundle.EntryComponent
        {
            Resource = new Patient { Id = "patient", BirthDate = "1980-05-17" }
        });

        return FhirCqlContext.ForBundle(bundle).Operators;
    }
}
