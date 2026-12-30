## Potentially Breaking

- **CQL to ELM translation** — `same as`, `same or`, `before`, `after`, `on or`, `meets`, `overlaps`, `starts` and `ends`
  with a precision between numbers or quantities, as in `Interval[1, 4] overlaps day of Interval[2, 5]`, are reported at
  translation time, because only dates and times have a precision. Some of these failed later, when the ELM was compiled
  to C#; in the others the precision had no effect. Leave the precision out. The same holds for these operators called
  as functions, as in `Overlaps(X, Y, 'Day')`, and for a number or quantity that is `properly included in`, or
  `properly during`, an interval, or that an interval `properly includes`. The other membership tests (`in`, `contains`, `during`,
  `included in`, `includes`, and the `properly` forms between two intervals or with a list) are not changed. ([#2322](https://github.com/FirelyTeam/firely-cql-sdk/issues/2322))
- **CQL to ELM translation** — `X 3 days or less before Y`, and the other `or less` phrases and `less than` phrases with
  `on or`, are false when `Y` is an interval whose start or end, the one the phrase compares with, is null. The null test
  was on the interval instead of on that point, so the phrase could be null, or true for any `X`.
  ([#2322](https://github.com/FirelyTeam/firely-cql-sdk/issues/2322))

## Fixes

- **CQL to ELM translation** — `meets`, `overlaps`, `same or before`, `same or after`, `on or before` and `on or after`
  between two intervals without a point type, as in `Interval[null, null] meets Interval[null, null]`, are reported at
  translation time instead of failing when the ELM is compiled to C#. Give one of the nulls a type, as in
  `Interval[null as Integer, null]`. ([#2322](https://github.com/FirelyTeam/firely-cql-sdk/issues/2322))
- **CQL to ELM translation** — `SameOrBefore(X, Y)` and `SameOrAfter(X, Y)` take a point and an interval, as
  `X same or before Y` and `X same or after Y` do. Without interval promotion, which is off by default, they used to be
  reported; with it, a null point now makes the result null, as in the phrase.
  ([#2322](https://github.com/FirelyTeam/firely-cql-sdk/issues/2322))
