## Potentially Breaking

- **Runtime** — Comparing a quantity in calendar years or months with a quantity in another unit now follows the
  specification (Appendix B, Equal and Equivalent). The comparison used to treat a calendar year as the UCUM year `'a'`
  (365.25 days) and a calendar month as the UCUM month `'mo'` (30.4375 days). This changes CQL evaluation results in
  the following cases:
  - **Equality and ordering against any other unit give `null`.** `1 year = 1 'a'` and `1 month = 1 'mo'` were `true`,
    `1 year != 1 'a'` was `false`, and `1 year < 2 'a'` was `true`; all are now `null`. The same holds against
    calendar weeks, days and below and their UCUM units: `1 year = 365 days` (it was `false`), `1 year < 366 days` and
    `1 year > 300 'd'` (both were `true`) are now `null`.
  - **Equivalence against weeks, days and below takes a year as 365 days and a month as 30 days**, for the calendar
    keywords and their UCUM units alike. `1 year ~ 365 days`, `1 month ~ 30 days` and `1 year ~ 365 'd'` are now `true`
    (they were `false`), and `1 year ~ 365.25 days` is now `false`. `1 year ~ 1 'a'` and `1 month ~ 1 'mo'` stay
    `true`.
  - **A year is exactly 12 months.** `1 year = 12 months` is now `true` (it was `false`, by a rounding difference
    between the UCUM year and twelve UCUM months), and `distinct { 1 year, 12 months }` has one element.
  - **`convert` follows the comparison.** A calendar year or month converts only to years and months:
    `convert 1 year to 'a'` and `convert 1 month to 'mo'` are now `null` (they were `1 'a'` and `1 'mo'`), and
    `convert 2 years to months` is `24 months` (it was `null`). `convert 1 year to days` stays `null`.
    `convert 1 week to 'wk'` and `convert 1 day to 'd'` are unchanged.

  Operators that compare quantities through the same rules change with them: `in`, `contains`, `distinct`, `union`,
  `intersect`, `except`, `IndexOf`, sorting, and interval operators over quantity boundaries. Calendar durations of
  weeks and below are unchanged, as are comparisons between two UCUM units. Because CQL evaluation results change,
  this forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2359](https://github.com/FirelyTeam/firely-cql-sdk/pull/2359),
  [#1650](https://github.com/FirelyTeam/firely-cql-sdk/issues/1650))
