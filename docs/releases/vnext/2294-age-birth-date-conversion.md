## Fixes

- **CQL to ELM translation** — `AgeInYearsAt`, `AgeInMonthsAt`, `AgeInWeeksAt` and `AgeInDaysAt` with an argument of a
  model type, or of a choice, read the birth date as the type the argument converts to, as the reference translator
  writes it. Before, the type of the argument before its conversion was looked at, so that a birth date that is a
  `DateTime` or a `String` in the model was an error next to an argument that converts to a `Date`. Nothing changes on
  FHIR, QICore or US Core, whose birth date is a `System.Date`.
  ([#2294](https://github.com/FirelyTeam/firely-cql-sdk/issues/2294))
- **CQL to ELM translation** — on a model whose birth date is of a model type that converts to a `DateTime` but not to a
  `Date`, `AgeInYears()`, `AgeInMonths()` and `AgeInYearsAt`, `AgeInMonthsAt`, `AgeInWeeksAt` and `AgeInDaysAt` at a
  `Date` are now an error, as they are for the reference translator, instead of an age computed on `DateTime` values.
  An author who wants the date part writes `CalculateAgeInYears(ToDate(Patient.birthDate))`. No bundled model has such a
  birth date.
  ([#2294](https://github.com/FirelyTeam/firely-cql-sdk/issues/2294))
