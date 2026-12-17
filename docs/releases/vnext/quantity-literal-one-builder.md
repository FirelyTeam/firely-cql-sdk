## Fixes

- **CQL to ELM translation** — the quantity offset of a `before` / `after` phrase, such as `X 3 'd' before Y`, kept the
  quotes around a quoted unit (`'d'` instead of `d`), so `Y - 3 'd'` could not be evaluated. Every quantity is now
  built the same way wherever it appears: as a literal, in a ratio, in a `within` or `before` / `after` phrase, or as
  the `starting` value of an aggregate. A quantity offset without a unit, as in `X 3 before Y`, was reported as
  `Unit is missing`; it now has the default unit `'1'`, as a `within` quantity without a unit already had.
  ([#1748](https://github.com/FirelyTeam/firely-cql-sdk/issues/1748))
