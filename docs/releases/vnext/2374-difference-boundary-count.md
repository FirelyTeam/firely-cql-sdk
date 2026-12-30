## Potentially Breaking

- **Runtime** — `difference in weeks`, `days`, `hours`, `minutes`, `seconds` and `milliseconds between` now count the
  boundaries between the two values truncated to the unit (Appendix H, "Difference Calculations"), so exchanging the
  arguments negates the result. This changes CQL evaluation results in the following cases:
  - **The first argument is after the second.** The count was too small in magnitude, or had the wrong sign, whenever
    the two values sat at different places within the unit: `difference in days between @2024-01-10T06:00:00.000 and
    @2024-01-01T12:00:00.000` is -9 (it was -7), and `difference in days between @2024-01-02T00:00:00.000 and
    @2024-01-01T23:59:59.999` is -1 (it was 1).
  - **A value within a millisecond of a boundary.** `difference in days between @2024-01-01T23:59:59.999 and
    @2024-01-10T00:00:00.000` is 9 (it was 8).
  - **Weeks.** Only a Sunday crossed counts, whatever the time of day and in both directions: `difference in weeks
    between @2024-01-06T01:00:00.000 and @2024-01-06T23:00:00.000`, within a Saturday, is 0 (it was 1), and `difference
    in weeks between @2024-01-07 and @2024-01-06` is -1 (it was 0).

  Years and months are unchanged, and so is `duration between`. The public `BoundariesBetween` methods of `CqlDate` and
  `CqlTime` change the same way. The public `CqlDateTime.BoundariesBetween` changes the same way in how it counts, and
  still reads both values at UTC at every precision, where the operator reads them as Appendix H describes. Because CQL evaluation results change, this forces at least a MESO
  version bump ([versioning](../../versioning.md)).
  ([#2374](https://github.com/FirelyTeam/firely-cql-sdk/pull/2374),
  [#2373](https://github.com/FirelyTeam/firely-cql-sdk/issues/2373))
