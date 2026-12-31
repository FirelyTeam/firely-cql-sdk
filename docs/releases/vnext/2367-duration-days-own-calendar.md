## Potentially Breaking

- **Runtime** — `duration between` in days and weeks on DateTimes now reads each value on its own calendar, without
  normalizing timezone offsets, as it already did for years and months (Appendix B, "Duration": the values are
  normalized "only when the comparison precision is hours, minutes, seconds, or milliseconds"). It used to count the
  elapsed time between the two moments. This changes CQL evaluation results when the two values have different
  offsets, or when one has an offset and the other has none and the offset differs from the evaluation request's:
  `days between @2017-03-12T00:00:00-07:00 and @2017-03-13T00:00:00-06:00` is 1 (it was 0), and
  `days between @2017-03-12T12:00:00+00:00 and @2017-03-13T10:00:00-06:00` is 0 (it was 1). `CalculateAge` and
  `CalculateAgeAt` in days and weeks over DateTimes move the same way. Hours and finer are unchanged, and so are two
  values at the same offset and two values without one. The public `CqlDateTime.WholeCalendarPeriodsBetween` changes
  with the operator. Because CQL evaluation results change, this forces at least a MESO version bump
  ([versioning](../../versioning.md)).
  ([#2367](https://github.com/FirelyTeam/firely-cql-sdk/pull/2367),
  [#2362](https://github.com/FirelyTeam/firely-cql-sdk/issues/2362))
