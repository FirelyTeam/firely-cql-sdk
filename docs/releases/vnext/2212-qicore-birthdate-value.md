## Fixes

- **CQL to ELM translation** — with a model that maps onto FHIR, such as QICore or US Core, an element whose model info
  gives it the `target` `%value.value` is read as the reference translator reads it: as the `value` of the FHIR
  primitive that holds it, a `Property value` on top of the element's `Property`, and for a list of primitives a query
  that returns the `value` of each; through a choice of profiles only where every alternative has that target and the
  element is one primitive in each or a list of the same type in each. `Patient.birthDate`, `Encounter.status` and the birth date that `AgeInYears()`,
  `AgeInYearsAt(…)` and the other `AgeIn…` operators read are examples. Before, the translator wrote the element's
  property alone, typed as the model declares the element. Other `target` forms, such as a `FHIRHelpers` conversion or an
  extension, are still not interpreted ([#407](https://github.com/FirelyTeam/firely-cql-sdk/issues/407)).
  ([#2212](https://github.com/FirelyTeam/firely-cql-sdk/issues/2212))
