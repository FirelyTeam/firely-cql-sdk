## Fixes

- **CQL to ELM translation** — a choice-typed argument now matches a generic operand that none of the existing
  inferences fit, by casting it to the alternative that does, as the Choice Types section of the developer's guide
  allows. `start of` and `end of` over a choice with an interval alternative, or one that converts implicitly to an
  interval, translate instead of failing with `Could not resolve call to operator Start`: `start of
  MedicationAdministration.effective` (a `Choice<FHIR.dateTime, FHIR.Period>`) is written
  `Start(FHIRHelpers.ToInterval(As(effective, FHIR.Period)))`, as the reference translator writes it. The same holds
  for the other operators over `Interval<T>`, such as `width of`. When several alternatives fit equally well, the one
  the others convert to implicitly is used, as `Interval<DateTime>` for a `Choice<Interval<Date>, Interval<DateTime>>`;
  without one, as for `start of Observation.value` (a `Range` or a `Period`), the call is reported as ambiguous. ([#1541](https://github.com/FirelyTeam/firely-cql-sdk/issues/1541))
