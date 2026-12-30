## Potentially Breaking

- **Runtime** — Comparing a quantity in calendar years or months with a quantity in another unit now follows the
  specification (Appendix B, Equal and Equivalent). The comparison used to treat a calendar year as the UCUM year `'a'`
  (365.25 days) and a calendar month as the UCUM month `'mo'` (30.4375 days). This changes CQL evaluation results in
  the following cases:
  - **Equality and ordering against a UCUM unit give `null`.** `1 year = 1 'a'` and `1 month = 1 'mo'` were `true`,
    `1 year != 1 'a'` was `false`, and `1 year < 2 'a'` was `true`; all are now `null`. The same holds against any
    other UCUM unit, such as `1 year > 300 'd'`.
  - **Against calendar weeks, days and below, a year is 365 days and a month is 30 days.** `1 year ~ 365 days` and
    `1 month ~ 30 days` are now `true` (they were `false`), and so are `1 year = 365 days` and `1 month = 30 days`.
    `1 year ~ 365.25 days` is now `false`. Ordering moves with it: `1 year < 366 days` is `true`.
  - **Equivalence against a UCUM unit of weeks or below uses the same 365 and 30 days.** `1 year ~ 365 'd'` is now
    `true` and `1 year ~ 365.25 'd'` is `false`. `1 year ~ 1 'a'` and `1 month ~ 1 'mo'` stay `true`.
  - **A year is exactly 12 months.** `1 year = 12 months` is now `true` (it was `false`, by a rounding difference
    between the UCUM year and twelve UCUM months).

  - **`convert` follows the comparison.** A calendar year or month converts to no UCUM unit, and no UCUM unit converts
    to it: `convert 1 year to 'a'` and `convert 1 month to 'mo'` are now `null` (they were `1 'a'` and `1 'mo'`).
    Between calendar duration keywords it uses the same numbers: `convert 2 years to months` is `24 months`,
    `convert 1 year to days` is `365 days` and `convert 1 month to days` is `30 days` (all three were `null`).
    `convert 1 week to 'wk'` and `convert 1 day to 'd'` are unchanged.

  Operators that compare quantities through the same rules change with them: `in`, `contains`, `distinct`, `union`,
  `intersect`, `except`, `IndexOf`, sorting, and interval operators over quantity boundaries. Calendar durations of
  weeks and below are unchanged, as are comparisons between two UCUM units. Because CQL evaluation results change,
  this forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2359](https://github.com/FirelyTeam/firely-cql-sdk/pull/2359),
  [#1650](https://github.com/FirelyTeam/firely-cql-sdk/issues/1650))
