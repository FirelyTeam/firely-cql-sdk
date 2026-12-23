## Potentially Breaking

- **CQL to ELM translation** — A choice on the left of `in`, `included in`, `during` and the `within` phrases, with an
  interval on the right, is resolved once, to one overload. When a point alternative fits, it is read as a point, and
  the alternatives that do not convert to the point type are left out: `O.effective during "Measurement Period"`, with
  `O` a FHIR `Observation`, compares a `dateTime` or an `instant`, and is null for a `Period`. When only an interval
  alternative fits, as in a `Choice<Interval<DateTime>, Interval<Date>>`, or when one fits without a conversion that the
  point needs, it is read as an interval (`IncludedIn`). Such a choice used to be compared for equality with the
  interval on the right, promoted to a one-element list, or was reported.
  ([#2281](https://github.com/FirelyTeam/firely-cql-sdk/issues/2281))
- **CQL to ELM translation** — `in` and `contains` no longer take a choice, or a list of choices, as an element of an
  interval promoted to a one-element list. A choice with only interval alternatives, as in
  `{ (if true then E.period else 5) } in E.period`, is reported at translation time.
  ([#2281](https://github.com/FirelyTeam/firely-cql-sdk/issues/2281))
- **CQL to ELM translation** — A list of intervals or of Periods on the left of `included in` or `during`, with an
  interval on the right, is no longer demoted to the interval it holds: `{ Interval[2, 3] } included in Interval[1, 4]`
  and `{ E.period } included in day of E.period` are reported at translation time, as `{ E.period } included in E.period`
  already was. A list of choices there is demoted as `in` demotes it, and its point alternatives are compared.
  ([#2281](https://github.com/FirelyTeam/firely-cql-sdk/issues/2281))

## Fixes

- **CQL to ELM translation** — A choice of which several alternatives convert to the type an operator expects, such as
  the `dateTime` and `instant` of a FHIR `Observation.effective` where a `DateTime` is expected, is converted by a `Case`
  over its run-time type, with a cast and a conversion for each alternative. The conversion used to be called on the
  choice itself. This holds for every operator, not only for the ones above.
  ([#2281](https://github.com/FirelyTeam/firely-cql-sdk/issues/2281))
- **CQL to ELM translation** — A list of choices that is demoted to its element is cast to the alternative the operator
  expects; the cast was missing. `properly included in` and `properly during` with a choice of System types on the left
  compare a point with the interval as written, and no longer convert the interval to an interval of the choice.
  ([#2281](https://github.com/FirelyTeam/firely-cql-sdk/issues/2281))
