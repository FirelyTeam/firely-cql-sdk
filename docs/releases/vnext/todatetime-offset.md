## Potentially Breaking

- **Runtime** — `duration between` and `difference between` read a DateTime without a timezone offset at the offset
  of the evaluation request, as the specification prescribes, instead of at UTC. Such a DateTime is what `ToDateTime`
  of a Date gives (explicitly or through an implicit conversion), and what `DateTime(year, month, day)` and other
  values without a time give. This changes CQL evaluation results whenever the evaluation request is not at UTC and one
  value has an offset and the other does not:
  - `CalculateAge` and `CalculateAgeAt` over a DateTime, and so `AgeInHours()`, `AgeInMinutes()` and `AgeInSeconds()`,
    now count from midnight at the request's offset. With birth date 2025-06-01 and now 2025-06-02T00:30+02:00, the
    age in days is 1 (it was 0) and in hours 24 (it was 22).
  - `duration between` in days, weeks, hours, minutes, seconds and milliseconds moves the same way. Years and months
    do not change.
  - `difference between`, when either value has no offset of its own, counts hour, minute, second and millisecond
    boundaries at the request's offset, and year, month, week and day boundaries on each value's calendar at its own
    offset, as the specification normalizes offsets only at hour precision and finer. It used to count both at UTC.

  Evaluation at UTC, and durations or differences between two values that both have an offset or both lack one, are
  unchanged. Comparisons, equality, interval membership and `same ... as` are unchanged. Because CQL evaluation results
  change, this forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2259](https://github.com/FirelyTeam/firely-cql-sdk/issues/2259))
