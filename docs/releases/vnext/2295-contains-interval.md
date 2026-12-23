## Potentially Breaking

- **CQL to ELM translation** — `contains` no longer takes an interval on the left as a one-element list that contains
  the right operand, which made the test true only when the two values were equal. A model value that converts to an
  interval, such as a FHIR `Period` or `Range`, on both sides, as in `E.period contains E.period`, is now reported at
  translation time, as a System interval on both sides already was. Where `includes` reads the two operands as
  intervals, the error suggests it, with the precision where one was written, such as `includes day of`. A Period on
  the left with a list of Periods on the right, which `contains` would demote to its element, is reported too. A list
  of Periods that contains a Period, such as `{ E.period } contains E.period`, stays list membership.
  ([#2295](https://github.com/FirelyTeam/firely-cql-sdk/issues/2295))
- **CQL to ELM translation** — `included in` and `during` without a precision no longer take an interval on the right
  as a one-element list when the left operand is a list, which made the test true only when the list held just that
  interval. A list of Periods or Ranges on the left with a Period, a Range, or a choice with such an alternative on the
  right, as in `{ E.period } during E.period`, is now reported at translation time. A list included in a list stays
  list inclusion.
  ([#2295](https://github.com/FirelyTeam/firely-cql-sdk/issues/2295))

## Fixes

- **CQL to ELM translation** — `contains` with a precision on an interval, such as
  `Interval[@2020-01-01T00:00:00, @2020-12-31T00:00:00] contains day of @2020-12-31T10:00:00`, writes the precision to
  the ELM `Contains` node, so the point is compared at that precision. The precision was dropped without a message. A
  list or a point with a precision, such as `{ 1, 2 } contains day of 1`, is still list membership without it.
  ([#2295](https://github.com/FirelyTeam/firely-cql-sdk/issues/2295))
