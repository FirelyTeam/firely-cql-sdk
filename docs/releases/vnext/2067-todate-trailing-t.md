## Fixes

- **Runtime** — `ToDate` and `ToDateTime` now give `null` for a date followed by `T` with no time, such as
  `'2014-01-01T'`, which is not an ISO 8601 string. Before, `ToDate` gave the date and `ToDateTime` a
  day-precision DateTime. This changes CQL evaluation results for those strings only. `GeneratorToolVersion` is
  unchanged (#2067).
