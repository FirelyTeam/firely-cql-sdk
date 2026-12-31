## Potentially Breaking

- **Runtime** — Sorting by a Date, DateTime or Time, and `Max` and `Min` over such values, now give one order to values
  of different precision whose comparison is unknown, such as `@2012-01-01T` and `@2012-01-01T12`. A value sorts by
  the earliest value it can stand for and then by its precision, as if `sort asc` were
  `sort by LowBoundary($this, 17) asc, Precision($this) asc` (8 for Date, 9 for Time), so a less precise value comes
  before a more precise one that starts at the same moment. This is the rule that
  [cqframework/cql-tests#168](https://github.com/cqframework/cql-tests/issues/168) gives for the conformance cases
  `SortDatesAsc` and `SortDatesDesc` and that [FHIR-60579](https://jira.hl7.org/browse/FHIR-60579) proposes for the
  specification; the published specification does not state it yet. Until FHIR-60579 is resolved this order is
  provisional: if the specification settles on another rule, a later release follows it and the order of these values
  changes again.
  - `sort asc` of `{ @2012-01-01T12, @2012-01-01T, @2012T, @2012-01T }` is
    `{ @2012T, @2012-01T, @2012-01-01T, @2012-01-01T12 }`, whatever the order of the list. `sort desc` is the reverse.
    The same holds for `sort by` an element or an expression of these types. The order used to depend on the order
    of the list.
  - `Max({ @2012-01-01T, @2012-01-01T12 })` is `@2012-01-01T12` and `Min` of the same list is `@2012-01-01T`;
    `Max({ @2012, @2012-01 })` is `@2012-01`. They were `null`. `Max` goes by the earliest value as well:
    `Max({ @2012T, @2012-06-15T })` is `@2012-06-15T`.
  - A value that ends at the second equals the same value with milliseconds and sorts before it:
    `Max({ @T10:00:00, @T10:00:00.0 })` is `@T10:00:00.0`, where `Max` used to return the first of the two in the list.
  - `collapse` reads its intervals in this order, so its result for intervals whose starts differ in precision no
    longer depends on the order of the list.

  The comparison operators are unchanged and still give `null` for such values, and an order they decide is the order
  of the sort. One case differs: two DateTimes or Times in different timezone offsets that compare as equal at their
  precision sort by their instants, so `@2012-01-01T00Z` comes before `@2012-01-01T06+05:30`. Lists of one precision
  and one offset are not affected, nor are other types: `Max` and `Min` over quantities of different dimensions stay
  `null`. A DateTime without a timezone offset is compared with one that has an offset by its components as written,
  as the comparison operators do; in a list that mixes both, the order can still depend on the order of the list, and
  `Max` and `Min` can be `null`. Because CQL evaluation results change, this forces at least a MESO version bump
  ([docs/versioning.md](../../versioning.md))
  ([#2401](https://github.com/FirelyTeam/firely-cql-sdk/issues/2401),
  [#2402](https://github.com/FirelyTeam/firely-cql-sdk/pull/2402)).
