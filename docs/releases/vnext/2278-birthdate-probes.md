## Fixes

- **CQL to ELM translation** — on a model whose birth date element is not a `System.Date`, `AgeInYears()`,
  `AgeInMonths()` and `AgeInYearsAt`, `AgeInMonthsAt`, `AgeInWeeksAt` and `AgeInDaysAt` with a `Date` or `DateTime`
  argument read the birth date as the type the specification and the argument give it, as the reference translator
  writes it: a `DateTime` birth date is converted with `ToDate` for the Year and Month forms and against a `Date`
  argument, where before it was read as a `DateTime` (counting to `Now()`) and the `Date` argument was converted to a
  `DateTime` instead; a `String` birth date is converted with `ToDate` or `ToDateTime`, and a model type with the
  model's conversion function to a `Date`, where before both were an error. For these operators, a birth date element
  that does not exist is now reported once, without a second error about an ambiguous `CalculateAgeIn…` call. Nothing
  changes on FHIR, QICore or US Core, whose birth date is a `System.Date`.
  ([#2278](https://github.com/FirelyTeam/firely-cql-sdk/issues/2278))
