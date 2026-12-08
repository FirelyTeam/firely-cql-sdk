## Potentially Breaking

- **Runtime (`Hl7.Cql.Fhir`)** — Retrieves declared against a US Core 6.1.0 or US Quality Core 0.5.0 profile are
  now filtered by the profile's discriminating elements, as QICore 6 profiles already were. For example,
  `[USCore.BloodPressureProfile]` returns only Observations coded 85354-9 instead of every Observation, and
  `[USQualityCore.ConditionEncounterDiagnosis]` returns only Conditions with the `encounter-diagnosis` category.
  The new `USCoreRetrieveProfileFilter` and `USQualityCoreRetrieveProfileFilter` hold the tables, and
  `CompositeRetrieveProfileFilter.Default` (QICore, US Core and US Quality Core) replaces
  `QICoreRetrieveProfileFilter.Default` as the default filter of `BundleDataSource`. This changes CQL evaluation
  results for measures written against these profiles: data that lacks a required discriminator, such as a
  screening assessment Observation without the `survey` category, is no longer returned. Set
  `FhirCqlContextOptions.OverrideRetrieveProfileFilter` to `QICoreRetrieveProfileFilter.Default` to keep the
  previous behavior. (#2015)

## New Public API

- **Runtime (`Hl7.Cql.Fhir`)** — New interface `IRetrieveProfileCodeFilter`, an `IRetrieveProfileFilter` that can
  state separately the part of a profile's constraint that tests the instance's primary code (the codings
  `ICoded.ToCodings()` returns) through `TryGetPrimaryCodeFilter`. `USCoreRetrieveProfileFilter` implements it for the
  US Core profiles that fix `Observation.code` (the vital signs, occupation, pregnancy status and intent, and sexual
  orientation profiles), and `CompositeRetrieveProfileFilter` passes on the split of the filter that knows the
  profile. A filter that only implements `IRetrieveProfileFilter` works as before. (#2015)

## Performance

- **Runtime (`Hl7.Cql.Fhir`)** — `BundleDataSource` asks the profile filter about a template id once per source
  instead of on every retrieve. A retrieve declared against a profile, without a code or value set, filters the
  bundle once and returns the same read-only result on later retrieves of the same type and profile. When the profile
  fixes the primary code, the profile is tested on the primary codings the source already keeps for code and value set
  retrieves, and a retrieve that also has codes or a value set tests both on those codings in one pass. The results
  are the same. A custom `IRetrieveProfileFilter` must therefore return the same answer for a template id every time
  it is asked. (#2015)
