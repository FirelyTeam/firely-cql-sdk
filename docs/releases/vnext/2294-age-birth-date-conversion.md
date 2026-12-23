## Potentially Breaking

- **CQL to ELM translation** — on a model whose birth date converts to a `DateTime` but not to a `Date` (a model type, a
  choice such as `Choice<DateTime, String>`, or a list of `DateTime`), `AgeInYears()`, `AgeInMonths()` and
  `AgeInYearsAt`, `AgeInMonthsAt`, `AgeInWeeksAt` and `AgeInDaysAt` at a `Date` are now an error, as they are for the
  reference translator, instead of an age computed on `DateTime` values. An author who wants the date part of a model
  type writes `CalculateAgeInYears(ToDate(Patient.birthDate))`. A birth date that is a `System.DateTime` itself is still
  converted with `ToDate`. No bundled model has a birth date that this affects.
  ([#2294](https://github.com/FirelyTeam/firely-cql-sdk/issues/2294))
- **CQL to ELM translation** — `AgeInYearsAt`, `AgeInMonthsAt`, `AgeInWeeksAt` and `AgeInDaysAt` with an argument that is a
  choice of a `Date` or `DateTime` and a model type, such as `Choice<FHIR.date, DateTime>`, read it as the System type
  whatever the type of the birth date, as the reference translator does. On FHIR,
  `AgeInYearsAt(if X then Patient.birthDate else Now())` now gives the age at `Now()` and null for the birth date, where
  before it gave the age at the birth date and null for `Now()`. Branches of one System type,
  such as `Patient.birthDate.value` and `date from Now()`, avoid the null.
  ([#2294](https://github.com/FirelyTeam/firely-cql-sdk/issues/2294))
- **CQL to ELM translation** — `AgeInYears()` and `AgeInMonths()` on a model whose birth date is a choice of `DateTime` and
  a model type that converts to a `Date` read the alternative that converts to a `Date`. Before, they read the `DateTime`
  one, and gave null for the other. No bundled model has such a birth date.
  ([#2294](https://github.com/FirelyTeam/firely-cql-sdk/issues/2294))

## Fixes

- **CQL to ELM translation** — `AgeInYearsAt`, `AgeInMonthsAt`, `AgeInWeeksAt` and `AgeInDaysAt` with an argument of a
  model type read the birth date as the type the argument converts to, as the reference translator writes it. Before, a
  birth date that is a `DateTime` or a `String` in the model was an error next to an argument that converts to a `Date`,
  and a `String` was one next to an argument that converts to a `DateTime`.
  ([#2294](https://github.com/FirelyTeam/firely-cql-sdk/issues/2294))
- **CQL to ELM translation** — `AgeInYears()`, `AgeInMonths()` and `AgeInYearsAt`, `AgeInMonthsAt`, `AgeInWeeksAt` and
  `AgeInDaysAt` convert a birth date of a model type derived from `String`, `Date` or `DateTime` as one of that System type,
  where some of these were an error.
  ([#2294](https://github.com/FirelyTeam/firely-cql-sdk/issues/2294))
