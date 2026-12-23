## Potentially Breaking

- **CQL to ELM translation** — `within` reads a choice on the left as a point wherever a point alternative fits, also
  when that alternative needs a conversion and an interval alternative does not. `C within 3 days of X`, with `C` a
  `Choice<Date, Interval<DateTime>>`, used to test whether the interval of `C` lies within the range (`IncludedIn`); it
  now tests the `Date` (`In`), and is null for an interval. `starts within` and `ends within` take the interval, as before,
  and so do `included in` and `during`.
  ([#2310](https://github.com/FirelyTeam/firely-cql-sdk/issues/2310))
- **CQL to ELM translation** — A choice on the left of `in`, `included in` or `during`, with a choice of an interval and a
  list on the right, is compared with the interval alternative when both alternatives fit equally well: for a
  `Choice<DateTime, Interval<DateTime>>` in a `Choice<Interval<DateTime>, List<DateTime>>`. It used to be compared with
  the list alternative. The same holds for `contains`, with the operands the other way round.
  ([#2310](https://github.com/FirelyTeam/firely-cql-sdk/issues/2310))

## Fixes

- **CQL to ELM translation** — A `null` on the left of `in`, `included in`, `during` and their `properly` forms, with an
  interval of nulls on the right, is read as a point: `null in Interval[null, null]` translates, and is null, where it was
  reported as ambiguous.
  ([#2310](https://github.com/FirelyTeam/firely-cql-sdk/issues/2310))
- **CQL to ELM translation** — A list on the left of `included in` or `during` can be compared with a point alternative of
  a choice on the right: `{ 'a' } included in O.value`, with `O` a FHIR `Observation`, tests whether the list lies within a
  list of the one string, as it does for a value that is no choice. It used to be reported.
  ([#2310](https://github.com/FirelyTeam/firely-cql-sdk/issues/2310))
- **CQL to ELM translation** — A choice with an interval alternative whose points convert to the point type wanted, such as
  a `Choice<Interval<Date>, Integer>` where an `Interval<DateTime>` is expected, is cast to that alternative and converted,
  as an `Interval<Date>` is. It used to be reported. This holds for every operator that takes an interval, such as
  `included in`, `overlaps` and `=`.
  ([#2310](https://github.com/FirelyTeam/firely-cql-sdk/issues/2310))
