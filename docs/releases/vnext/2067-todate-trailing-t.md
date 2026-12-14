## Fixes

- **Runtime** — `ToDate` and `ToDateTime` now give `null` for a date followed by `T` with no hour after it, such as
  `'2014-01-01T'`, `'2014-01-01TZ'` or `'2014-01-01T-05:00'`, which is not an ISO 8601 string. Before, `ToDate` gave
  the date and `ToDateTime` a day-precision DateTime. `ConvertsToDate` and `ConvertsToDateTime` now give `false` for
  the same strings, and so does a `convert` to `Date` or `DateTime`, which gives `null`. This changes CQL evaluation
  results for those strings only. `GeneratorToolVersion` is unchanged (#2067).
