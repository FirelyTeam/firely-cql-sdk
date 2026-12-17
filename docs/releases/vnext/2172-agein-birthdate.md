## Potentially Breaking

- **CQL to ELM translation** — `AgeInYears()`, `AgeInYearsAt(…)` and the other `AgeIn…` operators are now a
  translation error where no `Patient` definition is in scope, such as in a library without `context Patient`, and
  where the model of the type of `Patient` declares no birth date element. Before, the ELM referred to a `Patient`
  definition that did not exist, which the ELM-to-C# compiler could not resolve.
  ([#2154](https://github.com/FirelyTeam/firely-cql-sdk/issues/2154))

## Fixes

- **CQL to ELM translation** — the `AgeIn…` operators read the patient's birth date through the element the model of
  the `Patient` definition's type declares (its `contextInfo` `birthDateElement`, or else the model's
  `patientBirthDatePropertyName`), typed as the model types it: `birthDate.value`, a `System.Date`, on FHIR 4.0.1, as
  the reference translator writes it, and `birthDate` on QICore and US Core, where the reference translator also writes
  the element's `target` as a `value` property on top
  ([#407](https://github.com/FirelyTeam/firely-cql-sdk/issues/407)). A conversion is added only where the operator
  needs one, such as `ToDateTime` for `AgeInHours()`. On FHIR, the ELM no longer calls `FHIRHelpers.ToDate`, so a
  library that calls `AgeInYears()` without including FHIRHelpers now compiles. The age a library evaluates to is
  unchanged. ([#2154](https://github.com/FirelyTeam/firely-cql-sdk/issues/2154),
  [#942](https://github.com/FirelyTeam/firely-cql-sdk/issues/942))
