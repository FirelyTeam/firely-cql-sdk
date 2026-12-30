## Potentially Breaking

- **Runtime** — an interval selector that denotes an invalid interval now signals a run-time error, as the
  specification has it: a `CqlException<CqlInvalidIntervalError>` that carries the boundaries as written. A selector
  is invalid when its low boundary is greater than its high boundary (`Interval[5, 3]`), or when its boundaries are
  equal and one of them is open (`Interval[5, 5)`). Before, the selector gave an inverted interval, which acted as
  an empty one.
  - Integer, Long, Decimal and Quantity selectors are also checked on their closed form, so `Interval(5, 6)` of
    Integer, which has no point, is an error. Date, DateTime and Time selectors are checked as written.
  - A null boundary is not an error, and neither are two boundaries whose order is unknown, such as dates of
    differing precision that agree as far as both go.
  - A library that builds an interval from data fails for the record whose data is inverted, for example a FHIR
    `Period` whose end lies before its start that passes through `FHIRHelpers.ToInterval`.
  - Intervals that a host passes in, or that `FhirTypeConverter` reads from a FHIR `Period` or `Range`, are not
    checked.
  - New public API: `Hl7.Cql.Operators.Errors.CqlInvalidIntervalError`.
  ([#2360](https://github.com/FirelyTeam/firely-cql-sdk/pull/2360))
