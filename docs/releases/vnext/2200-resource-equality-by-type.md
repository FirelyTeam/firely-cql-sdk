## Fixes

- **Runtime (`Hl7.Cql.Fhir`)** — with `FhirCqlContextOptions.ResourceIdComparer` set, which is the default, two FHIR
  resources of different types are no longer equal or equivalent when their ids are the same, and have no order. They
  used to be compared by id alone, whatever their type, so an Encounter and an Observation with the same id were the
  same value: `union` and `distinct` dropped one of them, `intersect` and `in` found it in the other list, and `except`
  removed it. Resources of one type are still compared by id alone, with the configured `StringComparer`.

  This changes CQL evaluation results for data in which resources of different types share an id, wherever such
  resources meet in one comparison, for example the union of two retrieves of different types
  ([#2197](https://github.com/FirelyTeam/firely-cql-sdk/issues/2197)).
