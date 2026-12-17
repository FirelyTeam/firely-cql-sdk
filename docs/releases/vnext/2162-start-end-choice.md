## Fixes

- **CQL to ELM translation** — a choice-typed argument now matches a generic operand that none of the existing
  inferences fit, by casting it to the alternative that does, as the Choice Types section of the developer's guide
  allows. `start of` and `end of` over a choice with an interval alternative, or one that converts implicitly to an
  interval, translate instead of failing with `Could not resolve call to operator Start`: `start of
  MedicationAdministration.effective` (a `Choice<FHIR.dateTime, FHIR.Period>`) is written
  `Start(FHIRHelpers.ToInterval(As(effective, FHIR.Period)))`, as the reference translator writes it. The same holds
  for the other operators over `Interval<T>`, such as `width of`. The choice is cast, not converted, so a value of
  another alternative gives null. When several alternatives fit equally well, the one the others convert to implicitly
  is used, as `Interval<DateTime>` for a `Choice<Interval<Date>, Interval<DateTime>>`; without one the call is
  reported as ambiguous. That is the case for a FHIR choice with both a `Period` and a `Range` or `Age` alternative,
  such as `Condition.onset` and `Observation.value`, which a helper function such as
  `"Normalize Interval"` reduces to an interval first. ([#1541](https://github.com/FirelyTeam/firely-cql-sdk/issues/1541))
