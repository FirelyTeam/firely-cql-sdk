/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using Hl7.Fhir.Model;

namespace CoreTests
{
    [TestClass]
    public class RetrieveProfileFilterTests
    {
        private const string QICore = "http://hl7.org/fhir/us/qicore/StructureDefinition/";

        private static Bundle ServiceRequestBundle() => new()
        {
            Entry =
            {
                new Bundle.EntryComponent
                {
                    Resource = new ServiceRequest { Id = "positive", DoNotPerform = false }
                },
                new Bundle.EntryComponent
                {
                    Resource = new ServiceRequest { Id = "negated", DoNotPerform = true }
                },
                new Bundle.EntryComponent
                {
                    Resource = new ServiceRequest { Id = "unspecified" }
                },
            }
        };

        private static IEnumerable<T> Retrieve<T>(Bundle bundle, string? templateId, FhirCqlContextOptions? options = null)
            where T : class
        {
            var ctx = FhirCqlContext.ForBundle(bundle, options: options);
            return ctx.Operators.Retrieve<T>(new RetrieveParameters(null, null, null, templateId))!;
        }

        [TestMethod]
        public void NegationProfileRetrieve_OnlyReturnsNegatedInstances()
        {
            var results = Retrieve<ServiceRequest>(ServiceRequestBundle(), QICore + "qicore-servicenotrequested").ToList();

            Assert.AreEqual(1, results.Count);
            Assert.AreEqual("negated", results[0].Id);
        }

        [TestMethod]
        public void PositiveProfileRetrieve_ExcludesNegatedInstances()
        {
            var results = Retrieve<ServiceRequest>(ServiceRequestBundle(), QICore + "qicore-servicerequest").ToList();

            CollectionAssert.AreEquivalent(new[] { "positive", "unspecified" }, results.Select(r => r.Id).ToList());
        }

        [TestMethod]
        public void UnknownProfileRetrieve_ReturnsEverything()
        {
            var results = Retrieve<ServiceRequest>(ServiceRequestBundle(), QICore + "qicore-some-unknown-profile").ToList();

            Assert.AreEqual(3, results.Count);
        }

        [TestMethod]
        public void RetrieveWithoutTemplateId_ReturnsEverything()
        {
            var results = Retrieve<ServiceRequest>(ServiceRequestBundle(), null).ToList();

            Assert.AreEqual(3, results.Count);
        }

        [TestMethod]
        public void ObservationCancelledRetrieve_FiltersByStatus()
        {
            var bundle = new Bundle
            {
                Entry =
                {
                    new Bundle.EntryComponent { Resource = new Observation { Id = "final", Status = ObservationStatus.Final } },
                    new Bundle.EntryComponent { Resource = new Observation { Id = "cancelled", Status = ObservationStatus.Cancelled } },
                }
            };

            var cancelled = Retrieve<Observation>(bundle, QICore + "qicore-observationcancelled").ToList();
            var positive = Retrieve<Observation>(bundle, QICore + "qicore-observation-screening-assessment").ToList();

            Assert.AreEqual("cancelled", cancelled.Single().Id);
            Assert.AreEqual("final", positive.Single().Id);
        }

        [TestMethod]
        public void OverriddenFilter_DisablesFiltering()
        {
            var options = new FhirCqlContextOptions { OverrideRetrieveProfileFilter = new NoProfileFilter() };

            var results = Retrieve<ServiceRequest>(ServiceRequestBundle(), QICore + "qicore-servicenotrequested", options).ToList();

            Assert.AreEqual(3, results.Count);
        }

        private class NoProfileFilter : IRetrieveProfileFilter
        {
            public Predicate<Resource>? GetFilter(string templateId) => null;
        }

        private const string USCore = "http://hl7.org/fhir/us/core/StructureDefinition/";
        private const string USQualityCore = "http://fhir.org/guides/onc/us-quality-core/StructureDefinition/";
        private const string Loinc = "http://loinc.org";
        private const string ObservationCategory = "http://terminology.hl7.org/CodeSystem/observation-category";
        private const string ConditionCategory = "http://terminology.hl7.org/CodeSystem/condition-category";

        private static Bundle BundleOf(params Resource[] resources)
        {
            var bundle = new Bundle();
            foreach (var resource in resources)
                bundle.Entry.Add(new Bundle.EntryComponent { Resource = resource });
            return bundle;
        }

        private static Observation Obs(string id, string loincCode, string? category = null, ObservationStatus status = ObservationStatus.Final)
        {
            var observation = new Observation { Id = id, Status = status, Code = new CodeableConcept(Loinc, loincCode) };
            if (category is not null)
                observation.Category.Add(new CodeableConcept(ObservationCategory, category));
            return observation;
        }

        private static Condition Cond(string id, string category) =>
            new() { Id = id, Category = { new CodeableConcept(ConditionCategory, category) } };

        private static List<string?> Ids<T>(IEnumerable<T> resources) where T : Resource =>
            resources.Select(r => r.Id).ToList();

        [TestMethod]
        public void USCoreBloodPressureRetrieve_OnlyReturnsBloodPressurePanels()
        {
            var bundle = BundleOf(
                Obs("bp", "85354-9", "vital-signs"),
                Obs("heart-rate", "8867-4", "vital-signs"),
                Obs("hba1c", "4548-4", "laboratory"));

            var results = Retrieve<Observation>(bundle, USCore + "us-core-blood-pressure");

            CollectionAssert.AreEqual(new[] { "bp" }, Ids(results));
        }

        [TestMethod]
        public void USCoreRetrieve_IgnoresDeclaredProfile()
        {
            var declaresBloodPressure = Obs("declares-bp", "4548-4", "laboratory");
            declaresBloodPressure.Meta = new Meta { Profile = [USCore + "us-core-blood-pressure"] };

            var results = Retrieve<Observation>(BundleOf(declaresBloodPressure), USCore + "us-core-blood-pressure");

            Assert.AreEqual(0, results.Count());
        }

        [TestMethod]
        public void USCoreVitalSignsRetrieve_FiltersByCategory()
        {
            var bundle = BundleOf(
                Obs("bp", "85354-9", "vital-signs"),
                Obs("hba1c", "4548-4", "laboratory"));

            var results = Retrieve<Observation>(bundle, USCore + "us-core-vital-signs");

            CollectionAssert.AreEqual(new[] { "bp" }, Ids(results));
        }

        [TestMethod]
        public void USCorePulseOximetryRetrieve_AcceptsEitherCode()
        {
            var bundle = BundleOf(
                Obs("pulse-ox", "59408-5", "vital-signs"),
                Obs("o2-sat", "2708-6", "vital-signs"),
                Obs("bp", "85354-9", "vital-signs"));

            var results = Retrieve<Observation>(bundle, USCore + "us-core-pulse-oximetry");

            CollectionAssert.AreEquivalent(new[] { "pulse-ox", "o2-sat" }, Ids(results));
        }

        [TestMethod]
        public void USCoreLabRetrieve_KeepsCancelledLabs()
        {
            var bundle = BundleOf(
                Obs("final", "4548-4", "laboratory"),
                Obs("cancelled", "4548-4", "laboratory", ObservationStatus.Cancelled),
                Obs("survey", "71802-3", "survey"));

            var results = Retrieve<Observation>(bundle, USCore + "us-core-observation-lab");

            CollectionAssert.AreEquivalent(new[] { "final", "cancelled" }, Ids(results));
        }

        [DataTestMethod]
        [DataRow(USCore + "us-core-condition-encounter-diagnosis", new[] { "encounter-dx" })]
        [DataRow(USCore + "us-core-condition-problems-health-concerns", new[] { "problem", "concern" })]
        [DataRow(USQualityCore + "us-quality-core-condition-encounter-diagnosis", new[] { "encounter-dx" })]
        [DataRow(USQualityCore + "us-quality-core-condition-problems-health-concerns", new[] { "problem", "concern" })]
        public void ConditionRetrieve_FiltersByCategory(string profile, string[] expected)
        {
            var bundle = BundleOf(
                Cond("encounter-dx", "encounter-diagnosis"),
                Cond("problem", "problem-list-item"),
                Cond("concern", "health-concern"));

            var results = Retrieve<Condition>(bundle, profile);

            CollectionAssert.AreEquivalent(expected, Ids(results));
        }

        [TestMethod]
        public void USQualityCoreLabRetrieve_RequiresLaboratoryCategoryAndExcludesCancelled()
        {
            var bundle = BundleOf(
                Obs("final", "4548-4", "laboratory"),
                Obs("cancelled", "4548-4", "laboratory", ObservationStatus.Cancelled),
                Obs("no-category", "4548-4"),
                Obs("survey", "71802-3", "survey"));

            var lab = Retrieve<Observation>(bundle, USQualityCore + "us-quality-core-observation-lab");
            var cancelled = Retrieve<Observation>(bundle, USQualityCore + "us-quality-core-observationcancelled");
            var screening = Retrieve<Observation>(bundle, USQualityCore + "us-quality-core-observation-screening-assessment");

            CollectionAssert.AreEqual(new[] { "final" }, Ids(lab));
            CollectionAssert.AreEqual(new[] { "cancelled" }, Ids(cancelled));
            CollectionAssert.AreEqual(new[] { "survey" }, Ids(screening));
        }

        [TestMethod]
        public void USQualityCoreDeviceRequestRetrieve_UsesDoNotPerformModifierExtension()
        {
            const string doNotPerform = "http://hl7.org/fhir/5.0/StructureDefinition/extension-DeviceRequest.doNotPerform";
            var bundle = BundleOf(
                new DeviceRequest { Id = "negated", ModifierExtension = { new Extension(doNotPerform, new FhirBoolean(true)) } },
                new DeviceRequest { Id = "positive", ModifierExtension = { new Extension(doNotPerform, new FhirBoolean(false)) } },
                new DeviceRequest { Id = "unspecified" });

            var notRequested = Retrieve<DeviceRequest>(bundle, USQualityCore + "us-quality-core-devicenotrequested");
            var requested = Retrieve<DeviceRequest>(bundle, USQualityCore + "us-quality-core-devicerequest");

            CollectionAssert.AreEqual(new[] { "negated" }, Ids(notRequested));
            CollectionAssert.AreEquivalent(new[] { "positive", "unspecified" }, Ids(requested));
        }

        [TestMethod]
        public void USQualityCoreNegationRetrieve_OnlyReturnsNegatedInstances()
        {
            var bundle = BundleOf(
                new Procedure { Id = "done", Status = EventStatus.Completed },
                new Procedure { Id = "not-done", Status = EventStatus.NotDone });

            var notDone = Retrieve<Procedure>(bundle, USQualityCore + "us-quality-core-procedurenotdone");
            var performed = Retrieve<Procedure>(bundle, USQualityCore + "us-quality-core-procedure");

            CollectionAssert.AreEqual(new[] { "not-done" }, Ids(notDone));
            CollectionAssert.AreEqual(new[] { "done" }, Ids(performed));
        }

        [TestMethod]
        public void USCoreProfileWithoutDiscriminator_ReturnsEverything()
        {
            var bundle = BundleOf(Obs("a", "4548-4", "laboratory"), Obs("b", "71802-3"));

            var results = Retrieve<Observation>(bundle, USCore + "us-core-simple-observation");

            Assert.AreEqual(2, results.Count());
        }

        [TestMethod]
        public void CompositeFilter_UsesFirstFilterThatKnowsTheProfile()
        {
            Predicate<Resource> first = _ => true;
            Predicate<Resource> second = _ => false;
            var composite = new CompositeRetrieveProfileFilter(
                new SingleProfileFilter("a", first),
                new SingleProfileFilter("a", second),
                new SingleProfileFilter("b", second));

            Assert.AreSame(first, composite.GetFilter("a"));
            Assert.AreSame(second, composite.GetFilter("b"));
            Assert.IsNull(composite.GetFilter("c"));
        }

        [TestMethod]
        public void DefaultFilter_CoversQICoreUSCoreAndUSQualityCore()
        {
            var filter = CompositeRetrieveProfileFilter.Default;

            Assert.IsNotNull(filter.GetFilter(QICore + "qicore-servicenotrequested"));
            Assert.IsNotNull(filter.GetFilter(USCore + "us-core-blood-pressure"));
            Assert.IsNotNull(filter.GetFilter(USQualityCore + "us-quality-core-condition-encounter-diagnosis"));
            Assert.IsNull(filter.GetFilter("http://hl7.org/fhir/StructureDefinition/Observation"));
        }

        private class SingleProfileFilter(string profile, Predicate<Resource> filter) : IRetrieveProfileFilter
        {
            public Predicate<Resource>? GetFilter(string templateId) => templateId == profile ? filter : null;
        }

        private static IEnumerable<T> RetrieveWithCodes<T>(Bundle bundle, string templateId, PropertyInfo? codeProperty, params string[] loincCodes)
            where T : class
        {
            var ctx = FhirCqlContext.ForBundle(bundle);
            var codes = loincCodes.Select(code => new CqlCode(code, Loinc)).ToArray();
            return ctx.Operators.Retrieve<T>(new RetrieveParameters(codeProperty, null, codes, templateId))!;
        }

        [TestMethod]
        public void USCoreFixedCodeProfiles_SplitOutThePrimaryCode()
        {
            var usCore = USCoreRetrieveProfileFilter.Default;

            Assert.IsTrue(usCore.TryGetPrimaryCodeFilter(USCore + "us-core-blood-pressure", out var primaryCode, out var remainder));
            Assert.IsNull(remainder);
            Assert.IsTrue(primaryCode(new Coding(Loinc, "85354-9")));
            Assert.IsFalse(primaryCode(new Coding(Loinc, "8867-4")));
            Assert.IsFalse(primaryCode(new Coding("http://snomed.info/sct", "85354-9")));

            Assert.IsFalse(usCore.TryGetPrimaryCodeFilter(USCore + "us-core-vital-signs", out _, out _));
            Assert.IsFalse(usCore.TryGetPrimaryCodeFilter(USCore + "us-core-observation-lab", out _, out _));
            Assert.IsFalse(usCore.TryGetPrimaryCodeFilter("http://example.org/unknown", out _, out _));
        }

        [TestMethod]
        public void CompositeFilter_TakesThePrimaryCodeSplitFromTheFilterThatKnowsTheProfile()
        {
            Assert.IsTrue(CompositeRetrieveProfileFilter.Default.TryGetPrimaryCodeFilter(USCore + "us-core-blood-pressure", out _, out _));
            Assert.IsFalse(CompositeRetrieveProfileFilter.Default.TryGetPrimaryCodeFilter(QICore + "qicore-servicenotrequested", out _, out _));
            Assert.IsFalse(CompositeRetrieveProfileFilter.Default.TryGetPrimaryCodeFilter(USQualityCore + "us-quality-core-observation-lab", out _, out _));

            // An earlier filter that knows the profile but offers no split wins over a later one that does.
            var shadowed = new CompositeRetrieveProfileFilter(
                new SingleProfileFilter(USCore + "us-core-blood-pressure", _ => true),
                USCoreRetrieveProfileFilter.Default);
            Assert.IsFalse(shadowed.TryGetPrimaryCodeFilter(USCore + "us-core-blood-pressure", out _, out _));
        }

        [TestMethod]
        public void USCoreFixedCodeFilter_MatchesThePrimaryCode()
        {
            var filter = USCoreRetrieveProfileFilter.Default.GetFilter(USCore + "us-core-blood-pressure")!;

            Assert.IsTrue(filter(Obs("bp", "85354-9")));
            Assert.IsFalse(filter(Obs("heart-rate", "8867-4")));
            Assert.IsFalse(filter(new Condition { Code = new CodeableConcept("http://snomed.info/sct", "38341003") }));
        }

        [DataTestMethod]
        [DataRow(false, DisplayName = "primary code path")]
        [DataRow(true, DisplayName = "explicit code property")]
        public void FixedCodeProfileRetrieve_WithCodes_TestsBothCodesAndProfile(bool explicitCodeProperty)
        {
            var bundle = BundleOf(
                Obs("bp", "85354-9", "vital-signs"),
                Obs("heart-rate", "8867-4", "vital-signs"),
                Obs("hba1c", "4548-4", "laboratory"));
            var codeProperty = explicitCodeProperty ? typeof(Observation).GetProperty(nameof(Observation.Code)) : null;
            var bloodPressure = USCore + "us-core-blood-pressure";

            var both = RetrieveWithCodes<Observation>(bundle, bloodPressure, codeProperty, "85354-9", "8867-4");
            var otherCodeOnly = RetrieveWithCodes<Observation>(bundle, bloodPressure, codeProperty, "8867-4", "4548-4");

            CollectionAssert.AreEqual(new[] { "bp" }, Ids(both));
            Assert.AreEqual(0, otherCodeOnly.Count());
        }

        [TestMethod]
        public void FixedCodeProfileRetrieve_WithCodes_AppliesTheRemainder()
        {
            var bundle = BundleOf(
                Obs("final", "85354-9", "vital-signs"),
                Obs("cancelled", "85354-9", "vital-signs", ObservationStatus.Cancelled),
                Obs("heart-rate", "8867-4", "vital-signs"));
            var notCancelled = new PrimaryCodeFilter(
                "bp",
                c => c.System == Loinc && c.Code == "85354-9",
                r => r is not Observation { Status: ObservationStatus.Cancelled });
            var options = new FhirCqlContextOptions { OverrideRetrieveProfileFilter = notCancelled };
            var ctx = FhirCqlContext.ForBundle(bundle, options: options);

            var withCodes = ctx.Operators.Retrieve<Observation>(
                new RetrieveParameters(null, null, [new CqlCode("85354-9", Loinc), new CqlCode("8867-4", Loinc)], "bp"))!;
            var profileOnly = ctx.Operators.Retrieve<Observation>(new RetrieveParameters(null, null, null, "bp"))!;

            CollectionAssert.AreEqual(new[] { "final" }, Ids(withCodes));
            CollectionAssert.AreEqual(new[] { "final" }, Ids(profileOnly));

            // Both retrieves test the cached primary codings and the remainder, never the whole-resource filter.
            Assert.AreEqual(0, notCancelled.WholeFilterCalls);
        }

        [TestMethod]
        public void ProfileOnlyRetrieve_IsFilteredOnceAndCached()
        {
            var bundle = BundleOf(
                new Procedure { Id = "done", Status = EventStatus.Completed },
                new Procedure { Id = "not-done", Status = EventStatus.NotDone });
            var counting = new CountingFilter("not-done-profile", r => r is Procedure { Status: EventStatus.NotDone });
            var options = new FhirCqlContextOptions { OverrideRetrieveProfileFilter = counting };
            var ctx = FhirCqlContext.ForBundle(bundle, options: options);
            var parameters = new RetrieveParameters(null, null, null, "not-done-profile");

            var first = ctx.Operators.Retrieve<Procedure>(parameters)!;
            var second = ctx.Operators.Retrieve<Procedure>(parameters)!;

            CollectionAssert.AreEqual(new[] { "not-done" }, Ids(first));
            Assert.AreSame(first, second);
            Assert.AreEqual(1, counting.GetFilterCalls);
            Assert.AreEqual(2, counting.PredicateCalls);
        }

        [TestMethod]
        public void ProfileOnlyRetrieve_CachedResultCannotBeModified()
        {
            var bundle = BundleOf(Obs("bp", "85354-9", "vital-signs"), Obs("heart-rate", "8867-4", "vital-signs"));

            var results = Retrieve<Observation>(bundle, USCore + "us-core-blood-pressure");

            Assert.IsInstanceOfType<System.Collections.ObjectModel.ReadOnlyCollection<Observation>>(results);
        }

        private sealed class PrimaryCodeFilter(string profile, Predicate<Coding> primaryCode, Predicate<Resource>? remainder) : IRetrieveProfileCodeFilter
        {
            public int WholeFilterCalls { get; private set; }

            public Predicate<Resource>? GetFilter(string templateId) =>
                templateId == profile
                    ? r =>
                    {
                        WholeFilterCalls++;
                        return r is ICoded coded && coded.ToCodings().Any(c => primaryCode(c)) && (remainder is null || remainder(r));
                    }
                    : null;

            public bool TryGetPrimaryCodeFilter(
                string templateId,
                [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Predicate<Coding>? code,
                out Predicate<Resource>? rest)
            {
                var known = templateId == profile;
                code = known ? primaryCode : null;
                rest = known ? remainder : null;
                return known;
            }
        }

        private sealed class CountingFilter(string profile, Predicate<Resource> filter) : IRetrieveProfileFilter
        {
            public int GetFilterCalls { get; private set; }

            public int PredicateCalls { get; private set; }

            public Predicate<Resource>? GetFilter(string templateId)
            {
                GetFilterCalls++;
                return templateId == profile
                    ? r =>
                    {
                        PredicateCalls++;
                        return filter(r);
                    }
                    : null;
            }
        }
    }
}
