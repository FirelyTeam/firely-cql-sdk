## Potentially Breaking

- **Runtime (`Hl7.Cql.Fhir`)** — Retrieves declared against a US Core 6.1.0 or US Quality Core 0.5.0 profile are
  now filtered by the profile's discriminating elements, as QICore 6 profiles already were. For example,
  `[USCore.BloodPressureProfile]` returns only Observations coded 85354-9 with the `vital-signs` category instead of
  every Observation, and `[USQualityCore.ConditionEncounterDiagnosis]` returns only Conditions with the
  `encounter-diagnosis` category. The new `USCoreRetrieveProfileFilter` and `USQualityCoreRetrieveProfileFilter` hold
  the tables, and `CompositeRetrieveProfileFilter.Default` (QICore, US Core and US Quality Core) replaces
  `QICoreRetrieveProfileFilter.Default` as the default filter of `BundleDataSource`.

  This changes CQL evaluation results for every library that retrieves one of these profiles. That includes QICore
  measures, which retrieve US Core profiles such as the vital signs and smoking status directly. Data that lacks a
  required discriminator is no longer returned:
  - a vital-sign Observation without the `vital-signs` category, or with only one of the two codes
    `us-core-pulse-oximetry` requires (59408-5 and 2708-6);
  - a smoking status Observation without the `social-history` category, or a screening assessment Observation without
    the `survey` category;
  - a Condition retrieved as `condition-problems-health-concerns` whose category is neither `problem-list-item` of
    `http://terminology.hl7.org/CodeSystem/condition-category` nor `health-concern` of
    `http://hl7.org/fhir/us/core/CodeSystem/condition-category`.

  The profiles are matched on their canonical url without a version, so the US Core 6.1.0 constraints also apply to
  content written against another US Core version that uses the same url. Set
  `FhirCqlContextOptions.OverrideRetrieveProfileFilter` to `QICoreRetrieveProfileFilter.Default` to keep the previous
  behavior. (#2016)

- **Runtime (`Hl7.Cql.Fhir`)** — An `IRetrieveProfileFilter` must give the same answer for a template id every time
  it is asked, and its predicate must accept the same instances every time. `BundleDataSource` now asks the filter
  about a template id once and keeps the answer, and keeps the result of a retrieve that is filtered by a profile only
  (no code or value set). A custom filter whose answer depends on state that changes, or a resource that is changed
  after it was first retrieved, no longer affects later retrieves of the same source. A source obtained from
  `FhirCqlContext.DataSourceForBundle` shares these results between the contexts that use it with the same filter
  instance. The results are kept per filter instance and released when the filter is no longer referenced, so a host
  that creates a filter per evaluation gets no benefit from them; reuse one filter instance instead. (#2016)

## New Public API

- **Runtime (`Hl7.Cql.Fhir`)** — New interface `IRetrieveProfileCodeFilter`, an `IRetrieveProfileFilter` that can
  state separately the part of a profile's constraint that tests the instance's primary code (the codings
  `ICoded.ToCodings()` returns) through `TryGetPrimaryCodeFilter`. `USCoreRetrieveProfileFilter` implements it for the
  US Core profiles that fix `Observation.code` (the vital signs, occupation, pregnancy status and intent, and sexual
  orientation profiles), and `CompositeRetrieveProfileFilter` passes on the split of the filter that knows the
  profile. A filter that only implements `IRetrieveProfileFilter` works as before. (#2016)

## Performance

- **Runtime (`Hl7.Cql.Fhir`)** — `BundleDataSource` keeps the profile filter's answer for a template id instead of
  asking on every retrieve. A retrieve declared against a profile, without a code or value set, filters the bundle on
  its first use and returns the same read-only result on later retrieves of the same type and profile. When the
  profile fixes the primary code, the profile is tested on the primary codings the source already keeps for code and
  value set retrieves, and a retrieve that also has codes or a value set tests both on those codings in one pass.
  (#2016)
