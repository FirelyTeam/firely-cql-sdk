/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections.Concurrent;
using Hl7.Cql.Comparers;
using Hl7.Cql.Conversion;
using Hl7.Cql.Fhir;
using Hl7.Cql.Fhir.Comparers;
using Hl7.Cql.Fhir.Extensions;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;
using Hl7.Fhir.Introspection;
using Hl7.Fhir.Model;
using Hl7.Fhir.Specification;
using static Hl7.Cql.Fhir.FhirCqlContextOptions;
using IMetricService = Fhir.Metrics.IMetricService;

namespace CoreTests.Fhir;

[TestClass]
public class FhirCqlComparersTests
{
    #region Which options share comparers

    [TestMethod]
    public void GetShared_DefaultMetricServiceAndSameSettings_ReturnsTheSameInstanceForEveryOptionsObject()
    {
        var idComparer = new OwnStringComparer();

        var first = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = idComparer });
        var second = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = idComparer });
        var firstByAllElements = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = null });
        var secondByAllElements = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = null });

        second.Should().BeSameAs(first);
        secondByAllElements.Should().BeSameAs(firstByAllElements);
        firstByAllElements.Should().NotBeSameAs(first);
    }

    [TestMethod]
    public void GetShared_DefaultMetricServiceAndOtherResourceIdComparer_ReturnsAnotherInstance()
    {
        var byAllElements = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = null });
        var byDefaultComparer = FhirCqlComparers.GetShared(new FhirCqlContextOptions());
        var byFirstComparer = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = new OwnStringComparer() });
        var bySecondComparer = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = new OwnStringComparer() });

        new[] { byAllElements, byDefaultComparer, byFirstComparer, bySecondComparer }.Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void GetShared_DefaultMetricServiceAndOtherCodeSemantics_ReturnsAnotherInstance()
    {
        var idComparer = new OwnStringComparer();

        var equivalent = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = idComparer, CodeInOperatorType = CodeInOperatorSemantics.Equivalent });
        var equal = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = idComparer, CodeInOperatorType = CodeInOperatorSemantics.Equals });
        var equalAgain = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = idComparer, CodeInOperatorType = CodeInOperatorSemantics.Equals });

        equal.Should().NotBeSameAs(equivalent);
        equalAgain.Should().BeSameAs(equal);
    }

    [TestMethod]
    public void GetShared_OwnMetricService_ReturnsOneInstancePerOptionsObject()
    {
        var metricService = NewMetricService();
        var options = new FhirCqlContextOptions { MetricService = metricService };

        var first = FhirCqlComparers.GetShared(options);
        var second = FhirCqlComparers.GetShared(options);
        var ofOtherOptions = FhirCqlComparers.GetShared(new FhirCqlContextOptions { MetricService = metricService });
        var ofDefaultService = FhirCqlComparers.GetShared(new FhirCqlContextOptions());

        second.Should().BeSameAs(first);
        new[] { first, ofOtherOptions, ofDefaultService }.Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GetShared_EachSetting_DecidesTheComparison(bool ownMetricService)
    {
        // Each pair below compares differently under the two values of one setting, so comparers handed out for
        // the wrong key would show.
        var upperCaseId = new Patient { Id = "A" };
        var lowerCaseId = new Patient { Id = "a" };
        var firstDisplay = new CqlCode("c", "s", null, "one");
        var secondDisplay = new CqlCode("c", "s", null, "two");
        var metricService = ownMetricService ? NewMetricService() : null;

        var ignoreCase = FhirCqlComparers.GetShared(new FhirCqlContextOptions { MetricService = metricService });
        var ordinal = FhirCqlComparers.GetShared(new FhirCqlContextOptions { MetricService = metricService, ResourceIdComparer = StringComparer.Ordinal });
        var codeEquality = FhirCqlComparers.GetShared(new FhirCqlContextOptions { MetricService = metricService, CodeInOperatorType = CodeInOperatorSemantics.Equals });

        ignoreCase.Equals(upperCaseId, lowerCaseId, null).Should().BeTrue();
        ordinal.Equals(upperCaseId, lowerCaseId, null).Should().BeFalse();
        ignoreCase.Equals(firstDisplay, secondDisplay, null).Should().BeTrue();
        codeEquality.Equals(firstDisplay, secondDisplay, null).Should().BeFalse();
    }

    [TestMethod]
    public void GetShared_MetricService_ComparesQuantities()
    {
        // The default service makes a gram equal to 1000 milligram. A service that fails every call does not.
        var gram = new CqlQuantity(1m, "g");
        var milligrams = new CqlQuantity(1000m, "mg");

        var withDefaultService = FhirCqlComparers.GetShared(new FhirCqlContextOptions());
        var withFailingService = FhirCqlComparers.GetShared(new FhirCqlContextOptions { MetricService = NewMetricService(convertsUnits: false) });

        withDefaultService.Equals(gram, milligrams, null).Should().BeTrue();
        FluentActions.Invoking(() => withFailingService.Equals(gram, milligrams, null)).Should().Throw<NotSupportedException>();
    }

    #endregion

    #region Contexts

    [TestMethod]
    public void CreateContext_OptionsOmittedDefaultAndEqualSettings_ShareComparersOnly()
    {
        var omitted = OperatorsOf(FhirCqlContext.ForBundle(new Bundle()));
        var theDefault = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: FhirCqlContextOptions.Default));
        var firstNew = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions()));
        var secondNew = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions()));

        theDefault.Comparer.Should().BeSameAs(omitted.Comparer);
        firstNew.Comparer.Should().BeSameAs(omitted.Comparer);
        secondNew.Comparer.Should().BeSameAs(omitted.Comparer);

        new[] { omitted, theDefault, firstNew, secondNew }.Should().OnlyHaveUniqueItems();
        new[] { omitted.DataSource, theDefault.DataSource, firstNew.DataSource, secondNew.DataSource }.Should().OnlyHaveUniqueItems();
        new[] { omitted.ValueSets, theDefault.ValueSets, firstNew.ValueSets, secondNew.ValueSets }.Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void CreateContext_OptionsThatComparersDoNotRead_ShareComparersAndKeepTheirOwnSettings()
    {
        var typeConverter = FhirTypeConverter.Create(new ModelInspector(FhirRelease.R4));
        var plain = OperatorsOf(FhirCqlContext.ForBundle(new Bundle()));
        var ownConverter = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { OverrideTypeConverter = typeConverter }));
        var ownModel = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { OverrideModelInspector = new ModelInspector(FhirRelease.R4) }));
        var ownOffset = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { OverrideConverterTimezoneOffset = TimeSpan.FromHours(2) }));
        var ownCache = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { EvaluationCache = EvaluationCacheProfile.Concurrent }));

        ownConverter.Comparer.Should().BeSameAs(plain.Comparer);
        ownModel.Comparer.Should().BeSameAs(plain.Comparer);
        ownOffset.Comparer.Should().BeSameAs(plain.Comparer);
        ownCache.Comparer.Should().BeSameAs(plain.Comparer);

        ownConverter.TypeConverter.Should().BeSameAs(typeConverter);
        new[] { plain.TypeConverter, ownConverter.TypeConverter, ownModel.TypeConverter, ownOffset.TypeConverter }.Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void CreateContext_OptionsThatComparersRead_GetOtherComparers()
    {
        var plain = OperatorsOf(FhirCqlContext.ForBundle(new Bundle()));
        var ownMetricService = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { MetricService = NewMetricService() }));
        var ownIdComparer = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { ResourceIdComparer = StringComparer.Ordinal }));
        var byAllElements = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { ResourceIdComparer = null }));
        var codeEquality = OperatorsOf(FhirCqlContext.ForBundle(new Bundle(), options: new FhirCqlContextOptions { CodeInOperatorType = CodeInOperatorSemantics.Equals }));

        new[] { plain.Comparer, ownMetricService.Comparer, ownIdComparer.Comparer, byAllElements.Comparer, codeEquality.Comparer }
            .Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void CreateContext_SharedComparers_AreClosedForRegistration()
    {
        var comparers = (CqlComparers)FhirCqlContext.ForBundle(new Bundle()).Operators.Comparer;

        var registerComparer = () => comparers.Register(typeof(Marker), new MarkerComparer());
        var registerFactory = () => comparers.Register(typeof(List<>), (_, _) => new MarkerComparer());
        var configure = () => comparers.ConfigureTypeSwapPredicates(predicates => predicates.Clear());

        registerComparer.Should().Throw<InvalidOperationException>();
        registerFactory.Should().Throw<InvalidOperationException>();
        configure.Should().Throw<InvalidOperationException>();
    }

    [TestMethod]
    public void CreateContext_WithConfigureComparers_GetsComparersOfItsOwn()
    {
        var shared = (CqlComparers)FhirCqlContext.CreateContext().Operators.Comparer;

        var first = (CqlComparers)FhirCqlContext.CreateContext(
            configureComparers: comparers => comparers.Register(typeof(Marker), new MarkerComparer())).Operators.Comparer;
        var second = (CqlComparers)FhirCqlContext.CreateContext(configureComparers: _ => { }).Operators.Comparer;

        new[] { shared, first, second }.Should().OnlyHaveUniqueItems();

        // Only the context that registered the comparer can compare the type.
        first.Equals(new Marker(), new Marker(), null).Should().BeTrue();
        FluentActions.Invoking(() => second.Equals(new Marker(), new Marker(), null)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => shared.Equals(new Marker(), new Marker(), null)).Should().Throw<ArgumentException>();

        // The comparers of the context are configured as the shared ones are, apart from that registration.
        first.Equals(new Patient { Id = "A" }, new Patient { Id = "a" }, null).Should().BeTrue();
        first.Equals(new CqlInterval<int?>(1, 5, true, false), new CqlInterval<int?>(1, 4, true, true), null).Should().BeTrue();
    }

    #endregion

    #region Same results as comparers that belong to one context

    private static IEnumerable<object?[]> Settings() =>
    [
        [false, true, CodeInOperatorSemantics.Equivalent],
        [false, true, CodeInOperatorSemantics.Equals],
        [false, false, CodeInOperatorSemantics.Equivalent],
        [false, false, CodeInOperatorSemantics.Equals],
        // A value outside the enumeration is treated as every value other than Equivalent.
        [false, true, (CodeInOperatorSemantics)99],
        [true, true, CodeInOperatorSemantics.Equivalent],
        [true, false, CodeInOperatorSemantics.Equals],
    ];

    [TestMethod]
    [DynamicData(nameof(Settings), DynamicDataSourceType.Method)]
    public void GetShared_EveryPairOfValues_ComparesAsComparersOfOneContext(bool ownMetricService, bool resourcesById, CodeInOperatorSemantics codeInOperatorType)
    {
        var metricService = ownMetricService ? NewMetricService() : null;
        var idComparer = resourcesById ? StringComparer.OrdinalIgnoreCase : null;
        var options = new FhirCqlContextOptions { MetricService = metricService, ResourceIdComparer = idComparer, CodeInOperatorType = codeInOperatorType };
        var shared = FhirCqlComparers.GetShared(options);
        var ofOneContext = ComparersOfOneContext(metricService, idComparer, codeInOperatorType);
        string?[] precisions = [null, "year", "day", "millisecond"];
        var values = Values();
        var mismatches = new List<string>();
        var outcomeCount = 0;
        var exceptionCount = 0;

        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] is { } value)
                check($"GetHashCode [{i}]", c => c.GetHashCode(value));

            for (var j = 0; j < values.Length; j++)
            {
                foreach (var precision in precisions)
                {
                    check($"Compare [{i}] [{j}] {precision}", c => c.Compare(values[i], values[j], precision));
                    check($"Equals [{i}] [{j}] {precision}", c => c.Equals(values[i], values[j], precision));
                    check($"Equivalent [{i}] [{j}] {precision}", c => c.Equivalent(values[i], values[j], precision));
                }
            }
        }

        mismatches.Should().BeEmpty();

        // The table has to exercise the comparers, not only make them refuse.
        exceptionCount.Should().BeLessThan(outcomeCount / 2);

        void check(string what, Func<CqlComparers, object?> compare)
        {
            var expected = outcomeOf(() => compare(ofOneContext));
            var actual = outcomeOf(() => compare(shared));
            outcomeCount++;
            if (expected is Type)
                exceptionCount++;
            if (!Equals(expected, actual))
                mismatches.Add($"{what}: expected {expected}, actual {actual}");
        }

        // An exception counts as an outcome: the shared comparers have to refuse what the others refuse.
        static object outcomeOf(Func<object?> compare)
        {
            try
            {
                return compare() ?? "null";
            }
            catch (Exception e)
            {
                return e.GetType();
            }
        }
    }

    /// <summary>
    /// Builds comparers of which the interval comparers call the operators object of one context, over the data
    /// source of that context.
    /// </summary>
    private static CqlComparers ComparersOfOneContext(IMetricService? metricService, StringComparer? idComparer, CodeInOperatorSemantics codeInOperatorType)
    {
        var comparers = new CqlComparers(metricService);
        var bundle = new Bundle();
        bundle.AddResourceEntry(new Patient { Id = "in-bundle" }, "urn:in-bundle");
        var operators = CqlOperators.Create(
            FhirTypeResolver.Default,
            FhirTypeConverter.Default,
            FhirCqlContext.DataSourceForBundle(bundle),
            comparers,
            null,
            metricService is not null ? new UnitConverter(metricService) : UnitConverter.Default,
            null,
            FhirEnumComparer.Default,
            metricService);

        comparers
            .AddIntervalComparisons(operators)
            .AddFhirComparers();

        if (idComparer is not null)
            comparers.CompareResourcesById(idComparer);

        if (codeInOperatorType == CodeInOperatorSemantics.Equivalent)
            comparers.Register(typeof(CqlCode), new CqlCodeCqlEquivalentComparer(StringComparer.OrdinalIgnoreCase));

        return comparers;
    }

    private static object?[] Values() =>
    [
        null,
        1, 2, int.MaxValue, 1L, long.MinValue, 1.0m, 1.00000001m, decimal.MaxValue, true, false,
        "a", "A", "a b", "a\tb", "",
        new CqlDate(2026, 1, 31), new CqlDate(2026, 1, null), new CqlDate(2026, null, null), new CqlDate(2025, 12, 31),
        new CqlDateTime(2026, 1, 31, 12, 0, 0, 0, 0, 0), new CqlDateTime(2026, 1, 31, 13, 0, 0, 0, 1, 0),
        new CqlDateTime(2026, 1, 31, null, null, null, null, null, null), new CqlDateTime(2026, 1, 31, 12, 0, 0, 1, 0, 0),
        new CqlTime(12, 0, 0, 0, null, null), new CqlTime(12, null, null, null, null, null), new CqlTime(12, 0, 0, 1, null, null),
        new CqlQuantity(1m, "g"), new CqlQuantity(1000m, "mg"), new CqlQuantity(1m, "m"), new CqlQuantity(1m, null), new CqlQuantity(null, "g"),
        new CqlRatio(new CqlQuantity(1m, "g"), new CqlQuantity(1m, "L")), new CqlRatio(new CqlQuantity(1000m, "mg"), new CqlQuantity(1m, "L")),
        new CqlCode("c", "s", null, "one"), new CqlCode("c", "s", null, "two"), new CqlCode("C", "s", null, "one"),
        new CqlCode("c", "s", "v1", "one"), new CqlCode("c", null, null, null), new CqlCode(null, "s", null, null),
        new CqlConcept([new CqlCode("c", "s", null, "one")], "text"), new CqlConcept([new CqlCode("c", "s", null, "two"), new CqlCode("d", "s", null, null)], null),
        new CqlInterval<int?>(1, 5, true, false), new CqlInterval<int?>(1, 4, true, true), new CqlInterval<int?>(null, 4, true, true),
        new CqlInterval<int?>(null, 4, false, true), new CqlInterval<int?>(int.MinValue, 4, true, true), new CqlInterval<int?>(1, int.MaxValue, true, false),
        new CqlInterval<int?>(1, null, true, true), new CqlInterval<int?>(1, int.MaxValue, true, true),
        new CqlInterval<long?>(1L, 5L, true, false), new CqlInterval<long?>(1L, 4L, true, true),
        new CqlInterval<decimal?>(1m, 2m, true, false), new CqlInterval<decimal?>(1m, 1.99999999m, true, true), new CqlInterval<decimal?>(null, 2m, true, true),
        new CqlInterval<CqlQuantity>(new CqlQuantity(1m, "g"), new CqlQuantity(2m, "g"), true, false),
        new CqlInterval<CqlQuantity>(new CqlQuantity(1m, "g"), new CqlQuantity(1.99999999m, "g"), true, true),
        new CqlInterval<CqlQuantity>(new CqlQuantity(1m, "g"), null, true, true),
        new CqlInterval<CqlDate>(new CqlDate(2026, 1, 1), new CqlDate(2026, 2, 1), true, false),
        new CqlInterval<CqlDate>(new CqlDate(2026, 1, 1), new CqlDate(2026, 1, 31), true, true),
        new CqlInterval<CqlDate>(null, new CqlDate(2026, 1, 31), true, true),
        new CqlInterval<CqlDate>(new CqlDate(2026, 1, 1), null, true, true),
        new CqlInterval<CqlDate>(new CqlDate(2026, 1, 1), null, true, false),
        new CqlInterval<CqlDate>(new CqlDate(2026, 1, null), new CqlDate(2026, 1, 31), true, true),
        new CqlInterval<CqlDateTime>(new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, 0, 0), new CqlDateTime(2026, 2, 1, 0, 0, 0, 0, 0, 0), true, false),
        new CqlInterval<CqlDateTime>(new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, 0, 0), new CqlDateTime(2026, 1, 31, 23, 59, 59, 999, 0, 0), true, true),
        new CqlInterval<CqlDateTime>(null, new CqlDateTime(2026, 1, 31, 23, 59, 59, 999, 0, 0), true, true),
        new CqlInterval<CqlTime>(new CqlTime(8, 0, 0, 0, null, null), new CqlTime(9, 0, 0, 0, null, null), true, false),
        new CqlInterval<CqlTime>(new CqlTime(8, 0, 0, 0, null, null), new CqlTime(8, 59, 59, 999, null, null), true, true),
        new CqlInterval<object>(null, null, true, true), new CqlInterval<object>(null, null, false, false),
        new List<int?> { 1, 2 }, new List<int?> { 1, null }, new int?[] { 1, 2 }, new List<object?> { "a", new CqlDate(2026, 1, 31) },
        new List<CqlInterval<CqlDate>> { new(new CqlDate(2026, 1, 1), new CqlDate(2026, 2, 1), true, false) },
        new List<CqlInterval<CqlDate>> { new(new CqlDate(2026, 1, 1), new CqlDate(2026, 1, 31), true, true) },
        (1, "a"), (1, "A"), (1, (string?)null), (new CqlDate(2026, 1, 31), new CqlQuantity(1m, "g")), (new CqlDate(2026, 1, 31), new CqlQuantity(1000m, "mg")),
        new KeyValuePair<string, object>("k", 1), new KeyValuePair<string, object>("k", 2),
        new PositiveInt(1), new PositiveInt(2), new Integer(1), new UnsignedInt(1), new FhirDecimal(1.0m), new FhirBoolean(true),
        new FhirString("a"), new FhirString("A"), new Code("c"), new Id("a"), new FhirUri("urn:a"), new Canonical("urn:a"), new Markdown("a"),
        new Date("2026-01-31"), new FhirDateTime("2026-01-31T12:00:00Z"), new Instant(new DateTimeOffset(2026, 1, 31, 12, 0, 0, TimeSpan.Zero)), new Time("12:00:00"),
        new Code<AdministrativeGender>(AdministrativeGender.Female), new Code<AdministrativeGender>(AdministrativeGender.Male),
        new Code<Encounter.EncounterStatus>(Encounter.EncounterStatus.Finished),
        new CodeableConcept("s", "c", "one"), new CodeableConcept("s", "d"), new CodeableConcept(),
        new Coding("s", "c", "one"), new Coding("s", "c", "two"),
        new Identifier("s", "v"), new Identifier("s", "V"), new Identifier(null, "v"),
        new Period(new FhirDateTime("2026-01-01"), new FhirDateTime("2026-01-31")), new Period(new FhirDateTime("2026-01-01"), null),
        new Quantity(1m, "g"), new Quantity(1000m, "mg"),
        new Patient { Id = "a" }, new Patient { Id = "A" }, new Patient { Id = "a", Active = true }, new Patient(), new Encounter { Id = "a" },
        new Observation { Id = "o", Value = new Quantity(1m, "g") }, new Observation { Id = "o", Value = new FhirString("a") },
    ];

    #endregion

    #region Lifetime

    [TestMethod]
    public void GetShared_AfterAContextComparedItsData_KeepsNoneOfThatData()
    {
        var shared = FhirCqlComparers.GetShared(FhirCqlContextOptions.Default);

        var weakReferences = CompareTheDataOfAContext();

        CollectUntil(() => weakReferences.All(weak => !weak.IsAlive))
            .Should().BeTrue("the shared comparers keep no value that they compared, and no part of the context that used them");
        GC.KeepAlive(shared);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] CompareTheDataOfAContext()
    {
        var first = new Patient { Id = "p1", Identifier = [new Identifier("s", "v")] };
        var second = new Patient { Id = "p2", Identifier = [new Identifier("s", "v")] };
        var bundle = new Bundle();
        bundle.AddResourceEntry(first, "urn:p1");
        bundle.AddResourceEntry(second, "urn:p2");
        var context = FhirCqlContext.ForBundle(bundle);
        var operators = OperatorsOf(context);
        var period = new CqlInterval<CqlDate>(new CqlDate(2026, 1, 1), new CqlDate(2026, 2, 1), true, false);
        var patients = operators.Retrieve<Patient>(new RetrieveParameters(null, null, null, null)).ToList();

        patients.Should().HaveCount(2);
        operators.Equal((object)first, second).Should().BeFalse();
        operators.Equivalent((object)first.Identifier[0], second.Identifier[0]).Should().BeTrue();
        operators.Equal((object)patients, new List<Patient> { first, second }).Should().BeTrue();
        operators.Equal((object)(first, period), (first, period)).Should().BeTrue();
        operators.Distinct<object>([first, second, first, period])!.Should().HaveCount(3);
        operators.In(new CqlDate(2026, 1, 31), period, null).Should().BeTrue();

        return [new(bundle), new(first), new(second), new(context), new(operators), new(operators.DataSource), new(operators.ValueSets), new(period), new(patients)];
    }

    [TestMethod]
    public void GetShared_OptionsWithOwnMetricServiceReleased_ReleasesTheirComparers()
    {
        var (weakOptions, weakMetricService, weakComparers) = comparersOfNewOptions();

        CollectUntil(() => !weakOptions.IsAlive && !weakMetricService.IsAlive && !weakComparers.IsAlive)
            .Should().BeTrue("the comparers of an options object live as long as that object");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (WeakReference, WeakReference, WeakReference) comparersOfNewOptions()
        {
            var options = new FhirCqlContextOptions { MetricService = NewMetricService() };
            var comparers = FhirCqlComparers.GetShared(options);
            comparers.Equals(new CqlQuantity(1m, "g"), new CqlQuantity(1000m, "mg"), null).Should().BeTrue();
            return (new(options), new(options.MetricService), new(comparers));
        }
    }

    [TestMethod]
    public void GetShared_ResourceIdComparerReleased_ReleasesItsComparers()
    {
        var (weakIdComparer, weakComparers) = comparersOfANewIdComparer();

        CollectUntil(() => !weakIdComparer.IsAlive && !weakComparers.IsAlive)
            .Should().BeTrue("the comparers of a resource id comparer live as long as that comparer");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (WeakReference, WeakReference) comparersOfANewIdComparer()
        {
            var idComparer = new OwnStringComparer();
            var comparers = FhirCqlComparers.GetShared(new FhirCqlContextOptions { ResourceIdComparer = idComparer });
            comparers.Equals(new Patient { Id = "A" }, new Patient { Id = "a" }, null).Should().BeTrue();
            return (new(idComparer), new(comparers));
        }
    }

    #endregion

    #region Concurrency

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GetShared_FirstUseFromManyThreads_GivesEveryThreadTheSameInstance(bool ownMetricService)
    {
        const int threadCount = 12;

        for (var round = 0; round < 25; round++)
        {
            // A resource id comparer of its own, or an options object with a metric service, makes every round
            // the first use of its key.
            var options = new FhirCqlContextOptions
            {
                MetricService = ownMetricService ? NewMetricService() : null,
                ResourceIdComparer = new OwnStringComparer(),
            };
            var comparers = new CqlComparers[threadCount];
            using var barrier = new Barrier(threadCount);

            RunOnThreads(threadCount, thread =>
            {
                barrier.SignalAndWait();
                comparers[thread] = FhirCqlComparers.GetShared(options);
            });

            comparers.Should().AllSatisfy(c => c.Should().BeSameAs(comparers[0]));
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CreateContext_ContextsCreatedAndUsedFromManyThreads_CompareAsComparersOfOneContext(bool ownMetricService)
    {
        const int threadCount = 12;
        var values = Values();
        var expected = outcomesOf(ComparersOfOneContext(null, StringComparer.OrdinalIgnoreCase, CodeInOperatorSemantics.Equivalent));

        for (var round = 0; round < 5; round++)
        {
            // The settings of a round make its first comparisons the first use of new shared comparers, so the
            // threads also race to resolve the comparer of each type. Each thread has an options object of its own
            // where the settings alone decide which comparers it gets.
            var metricService = ownMetricService ? NewMetricService() : null;
            var idComparer = new OwnStringComparer();
            var sharedOptions = new FhirCqlContextOptions { MetricService = metricService, ResourceIdComparer = idComparer };
            var actual = new string[threadCount][];
            using var barrier = new Barrier(threadCount);

            RunOnThreads(threadCount, thread =>
            {
                barrier.SignalAndWait();
                var options = ownMetricService ? sharedOptions : new FhirCqlContextOptions { ResourceIdComparer = idComparer };
                var context = FhirCqlContext.ForBundle(new Bundle(), options: options);
                actual[thread] = outcomesOf((CqlComparers)context.Operators.Comparer);
            });

            actual.Should().AllSatisfy(outcomes => outcomes.Should().Equal(expected));
        }

        string[] outcomesOf(CqlComparers comparers)
        {
            var outcomes = new List<string>();
            for (var i = 1; i < values.Length; i++)
            {
                var value = values[i]!;
                outcomes.Add(outcomeOf(() => comparers.GetHashCode(value)));
                outcomes.Add(outcomeOf(() => comparers.Compare(value, values[i - 1], null)));
                outcomes.Add(outcomeOf(() => comparers.Equals(value, value, null)));
                outcomes.Add(outcomeOf(() => comparers.Equivalent(value, values[i - 1], null)));
            }

            return [.. outcomes];
        }

        static string outcomeOf(Func<object?> compare)
        {
            try
            {
                return compare()?.ToString() ?? "null";
            }
            catch (Exception e)
            {
                return e.GetType().Name;
            }
        }
    }

    private static void RunOnThreads(int threadCount, Action<int> action)
    {
        var failures = new ConcurrentQueue<Exception>();
        var threads = Enumerable.Range(0, threadCount)
            .Select(thread => new Thread(() =>
            {
                try
                {
                    action(thread);
                }
                catch (Exception e)
                {
                    failures.Enqueue(e);
                }
            }))
            .ToList();

        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());

        failures.Should().BeEmpty();
    }

    #endregion

    #region Helpers

    private static CqlOperators OperatorsOf(CqlContext context) => context.Operators.Should().BeOfType<CqlOperators>().Subject;

    private static bool CollectUntil(Func<bool> condition, int maxRounds = 20)
    {
        for (var round = 0; round < maxRounds; round++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            if (condition())
                return true;
        }

        return false;
    }

    /// <summary>
    /// Creates a metric service instance of its own, which gets shared comparers of its own.
    /// </summary>
    /// <param name="convertsUnits">Whether the instance forwards to the default service, or fails every call.</param>
    private static IMetricService NewMetricService(bool convertsUnits = true)
    {
        var metricService = DispatchProxy.Create<IMetricService, ForwardingMetricService>();
        ((ForwardingMetricService)(object)metricService).ConvertsUnits = convertsUnits;
        return metricService;
    }

    public class ForwardingMetricService : DispatchProxy
    {
        public bool ConvertsUnits { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (!ConvertsUnits)
                throw new NotSupportedException();

            try
            {
                return targetMethod!.Invoke(UcumConversionExtensions.Default, args);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }
    }

    /// <summary>
    /// A string comparer instance of its own, which compares as <see cref="StringComparer.OrdinalIgnoreCase"/>.
    /// </summary>
    private sealed class OwnStringComparer : StringComparer
    {
        public override int Compare(string? x, string? y) => OrdinalIgnoreCase.Compare(x, y);

        public override bool Equals(string? x, string? y) => OrdinalIgnoreCase.Equals(x, y);

        public override int GetHashCode(string obj) => OrdinalIgnoreCase.GetHashCode(obj);
    }

    private sealed class Marker;

    private sealed class MarkerComparer : CqlComparer<object>
    {
        protected override int? CompareValues(object x, object y, string? precision) => 0;

        protected override int GetHashCodeValue(object value) => 0;
    }

    #endregion
}
