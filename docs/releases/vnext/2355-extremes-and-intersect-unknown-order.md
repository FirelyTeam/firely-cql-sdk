## Potentially Breaking

- **Runtime** — `Max`, `Min` and interval `intersect` no longer depend on the order of their input when two values
  cannot be compared: two quantities of different dimensions, or two dates, date times or times of different precision
  that agree as far as both go.

  `Max` and `Min` return `null` unless one element is known to be at or beyond every other. `Max({ 128 'mm[Hg]', 150 'g' })`
  and `Max({ @2012, @2012-01 })` are `null`; they used to return the first element. `Max({ @2012, @2012-01, @2013-05-01 })`
  is still `@2013-05-01`.

  Interval `intersect` returns `null` when it is unknown whether the intervals overlap:
  `Interval[1 'mg', 3 'mg'] intersect Interval[2 's', 5 's']` used to return the right operand. Where the intervals overlap
  and one boundary cannot be decided, that boundary is unknown:
  `Interval[@2012-01-01, @2014-01-01] intersect Interval[@2012, @2013-06-01]` is `Interval(null, @2013-06-01]`, where it
  used to start at the right operand's `@2012`.

  The SDK compares a date time or time that ends at seconds with one that has milliseconds as values of different
  precision, so the same holds for them: `Max({ @2024-01-01T00:00:00Z, @2024-01-01T00:00:00.000Z })` is `null`, and an
  interval boundary where two such values meet is unknown. Values that differ in a part both have are decided as before.

  This changes CQL evaluation results for lists and intervals that hold such values. Lists and intervals of one
  dimension and one precision are not affected
  ([#2354](https://github.com/FirelyTeam/firely-cql-sdk/issues/2354)).
