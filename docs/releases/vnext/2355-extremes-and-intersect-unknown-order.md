## Potentially Breaking

- **Runtime** — the value that `Max`, `Min` and interval `intersect` return no longer depends on the order of their
  input when two values cannot be compared: two quantities of different dimensions, or, for `intersect`, two dates,
  date times or times of different precision that agree as far as both go. Among elements of equal value, such as
  `1 'g'` and `1000 'mg'`, `Max` and `Min` return the first in the list.

  `Max` and `Min` return `null` unless one element is known to be at or beyond every other.
  `Max({ 128 'mm[Hg]', 150 'g' })` is `null`; it used to return the first element. Dates, date times and times of
  different precision have an order of their own in `Max`, `Min` and sorting, described under
  [#2402](https://github.com/FirelyTeam/firely-cql-sdk/pull/2402).

  Interval `intersect` returns `null` when it is unknown whether the intervals overlap:
  `Interval[1 'mg', 3 'mg'] intersect Interval[2 's', 5 's']` used to return the right operand. Where the intervals overlap
  and one boundary cannot be decided, that boundary is unknown:
  `Interval[@2012-01-01, @2014-01-01] intersect Interval[@2012, @2013-06-01]` is `Interval(null, @2013-06-01]`, where it
  used to start at the right operand's `@2012`.

  This changes CQL evaluation results for lists and intervals that hold such values. Lists and intervals of one
  dimension and one precision are not affected. Because CQL evaluation results change, this forces at least a MESO
  version bump ([docs/versioning.md](../../versioning.md))
  ([#2354](https://github.com/FirelyTeam/firely-cql-sdk/issues/2354),
  [#2355](https://github.com/FirelyTeam/firely-cql-sdk/pull/2355)).
