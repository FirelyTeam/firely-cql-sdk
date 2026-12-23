## Potentially Breaking

- **CQL to ELM translation** — `same as`, `same or before`, `same or after`, `meets`, `meets before` and `meets after`,
  with or without a precision, and with `starts`, `ends`, `start` or `end`, check the types of their operands. Operands
  that do not fit, as in `1 same day as 'a'` or `1 meets 'a'`, are reported at translation time; they used to translate
  without a message. ([#2305](https://github.com/FirelyTeam/firely-cql-sdk/issues/2305))
- **CQL to ELM translation** — `same as` between a point and an interval, as in
  `@2020-01-02 same as Interval[@2020-01-01, @2020-01-31]`, is reported at translation time, because CQL defines
  `same as` between two points or between two intervals only. The point used to be made an interval when no precision was
  written. To compare a point with a boundary, write `same as start` or `same as end`; to test that it lies in the
  interval, write `during`. ([#2305](https://github.com/FirelyTeam/firely-cql-sdk/issues/2305))
- **CQL to ELM translation** — `same or before` and `same or after` between a point and an interval translate as
  `on or before` and `on or after` do: the point becomes a point interval that is null when the point is null, also when
  a precision is written.
  ([#2305](https://github.com/FirelyTeam/firely-cql-sdk/issues/2305))

## Fixes

- **CQL to ELM translation** — An operand of these phrases that fits through a conversion gets it. A FHIR `dateTime`
  compared with a `DateTime` is converted with `FHIRHelpers.ToDateTime`, a FHIR `Period` compared with an
  `Interval<DateTime>` with `FHIRHelpers.ToInterval`, and an `Interval<Integer>` that meets an `Interval<Decimal>` to an
  `Interval<Decimal>`. ([#2305](https://github.com/FirelyTeam/firely-cql-sdk/issues/2305))
- **CQL to ELM translation** — `Meets`, `MeetsBefore` and `MeetsAfter` can be called as functions, as `Overlaps` can.
  ([#2305](https://github.com/FirelyTeam/firely-cql-sdk/issues/2305))
