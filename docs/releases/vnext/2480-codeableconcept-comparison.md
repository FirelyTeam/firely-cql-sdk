## Fixes

- **Runtime (`Hl7.Cql.Fhir`)** — Comparing two FHIR `CodeableConcept` values of which one has no
  coding or more than one now gives an answer: the two are compared by all their elements, as any
  other FHIR element is. Before, `=`, `~`, `Distinct`, `Union`, `Except` and `Intersect` failed
  with `CouldNotConvertInstanceToTargetType` on such a concept and on every element that held
  one. A `CodeableConcept` and a value of another type in the same choice element are now
  unequal instead of failing. Two concepts with one coding each compare by that coding, as
  before.
  ([#2480](https://github.com/FirelyTeam/firely-cql-sdk/pull/2480), for
  [#2475](https://github.com/FirelyTeam/firely-cql-sdk/issues/2475))
