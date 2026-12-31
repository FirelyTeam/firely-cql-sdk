## Potentially Breaking

- **Runtime** — A DateTime or Time that ends at the second now compares as having 0 milliseconds when no precision is
  requested, as the specification says ("For both DateTime and Time values, although the milliseconds are specified
  with a separate component, seconds and milliseconds are combined and represented as a Decimal for the purposes of
  comparison, duration, and difference calculation", Author's Guide, Comparing Dates and Times). Such a comparison used to be unknown whenever
  the two values agreed down to the second. This changes CQL evaluation results wherever a value with milliseconds
  meets one without, which FHIR data commonly mixes:
  - `@2017-09-01T00:00:00 = @2017-09-01T00:00:00.000` is `true` (it was `null`), and
    `@2017-09-01T00:00:00 < @2017-09-01T00:00:00.001` is `true` (it was `null`). The same holds for `~`, `<=`, `>`,
    `>=`, `same as`, `before` and `after` without a precision, and for Time values.
  - Interval membership and the interval relationships decide such boundaries:
    `@2017-09-01T00:00:00 in Interval[@2017-09-01T00:00:00.000, @2017-12-30T23:59:59.999]` is `true` (it was `null`),
    and `Interval[@T12:00:00.001, @T21:59:59.999] properly includes @T12:00:00` is `false` (it was `null`).
  - `Max`, `Min` and sorting order such values instead of treating them as unordered.

  A comparison with a requested precision is unchanged: `@2017-09-01T00:00:00 same millisecond as
  @2017-09-01T00:00:00.000` stays `null`. So is a comparison with a value that ends before the second. Duration and
  difference calculations in seconds or a coarser unit already read a missing millisecond as 0 and are unchanged. Because CQL evaluation results change, this forces at least a MESO version
  bump ([versioning](../../versioning.md)).
  ([#2372](https://github.com/FirelyTeam/firely-cql-sdk/pull/2372),
  [#2356](https://github.com/FirelyTeam/firely-cql-sdk/issues/2356))
