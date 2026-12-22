## Potentially Breaking

- **Runtime** — `duration between` and `difference between` on DateTimes now follow the specification on timezone
  offsets. This changes CQL evaluation results in the following cases:
  - **A DateTime without an offset is read at the offset of the evaluation request**, not at UTC. Such a DateTime is
    what `ToDateTime` of a Date gives (explicitly or through an implicit conversion), and what `DateTime(year, month,
    day)` and other values without a time give. With a request that is not at UTC:
    - `CalculateAge` and `CalculateAgeAt` over a DateTime, and so `AgeInHours()`, `AgeInMinutes()` and
      `AgeInSeconds()`, count from midnight at the request's offset. With birth date 2025-06-01 and now
      2025-06-02T00:30+02:00, the age in days is 1 (it was 0) and in hours 24 (it was 22).
    - `duration between` in days, weeks, hours, minutes, seconds and milliseconds between such a value and a DateTime
      with an offset moves the same way. Years and months do not change.
  - **`difference between` in days, weeks, months and years reads each value on its own calendar**, without
    normalizing offsets (Appendix H, "Difference Calculations"). It used to count at UTC. Results change whenever a
    value has an offset other than UTC, or one value has an offset and the other none, also when the request is at
    UTC. With
    a request at +02:00, `difference in days between @2025-06-01T23:30+02:00 and @2025-06-02T00:30+02:00` is 1 (it
    was 0), and `difference in days between ToDateTime(@2025-06-01) and @2025-06-01T23:00-05:00` is 0 (it was 1).
  - **`difference between` in hours, minutes, seconds and milliseconds reads two values at the same offset at that
    offset, and two values at different offsets at the request's offset** (a value without an offset is at the
    request's). It used to count at UTC. Results change for a value without an offset when the request is not at UTC,
    and for hour boundaries whenever the offset counted at is not a whole number of hours: `difference in hours between
    @2025-06-01T10:20+05:30 and @2025-06-01T10:40+05:30` is 0 (it was 1).

  `duration between` is unchanged between two values that both have an offset, and both operators are unchanged
  between two values that both lack one. Comparisons, equality, interval membership and `same ... as` are unchanged.
  The public `CqlDateTime.BoundariesBetween` and `CqlDateTime.WholeCalendarPeriodsBetween` keep their previous results;
  only the operators change. Because CQL evaluation results change, this forces at least a MESO version bump
  ([versioning](../../versioning.md)).
  ([#2273](https://github.com/FirelyTeam/firely-cql-sdk/pull/2273),
  [#2259](https://github.com/FirelyTeam/firely-cql-sdk/issues/2259),
  [#2274](https://github.com/FirelyTeam/firely-cql-sdk/issues/2274))
