## Potentially Breaking

- **Runtime** — `properly included in` and `properly includes` with a point, and `same <precision> or after` and
  `same <precision> or before` of two intervals, no longer give `null` merely because their Date, DateTime or Time
  operands differ in precision. A comparison goes precision by precision, and "if one input has a value for the
  precision and the other does not, the comparison stops and the result is null" (CQL 1.5.3, Appendix B - CQL
  Reference, Less Or Equal); a difference at a precision both values have decides the result before that. This changes
  CQL evaluation results:
  - `@2024-06-15T properly included in Interval[@2024-01-01T00:00:00.000, @2024-12-31T23:59:59.999]` is `true` (it was
    `null`), and `@2024-06 properly included in day of Interval[@2024-01-01, @2024-12-31]` is `true` (it was `null`).
  - `Interval[@2024-06, @2024-07] same day or after Interval[@2023-01-01, @2023-12-31]` is `true` (it was `null`).

  A value on the first or last day of such an interval stays unknown:
  `@2024-01-01T properly included in Interval[@2024-01-01T00:00:00.000, @2024-12-31T23:59:59.999]` is `null`. The
  comparison operators, `in`, `included in` and the other interval relationships already worked this way and are
  unchanged. Because CQL evaluation results change, this forces at least a MESO version bump
  ([versioning](../../versioning.md)).
  ([#2403](https://github.com/FirelyTeam/firely-cql-sdk/pull/2403),
  [#2400](https://github.com/FirelyTeam/firely-cql-sdk/issues/2400))
