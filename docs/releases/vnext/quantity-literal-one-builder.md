## Potentially Breaking

- **CQL to ELM translation** — a quantity without a unit in a `within` phrase, as in `X within 3 of Y`, is now a
  translation error (`The quantity 3 in a timing phrase needs a unit, such as 3 days.`), as it already was in a
  `before` / `after` offset such as `X 3 before Y`. It used to translate with the default unit `'1'`, which a date or
  time cannot be offset by, so it failed at run time.
  ([#1748](https://github.com/FirelyTeam/firely-cql-sdk/issues/1748))

## Fixes

- **CQL to ELM translation** — the quantity offset of a `before` / `after` phrase, such as `X 3 'd' before Y`, kept the
  quotes around a quoted unit (`'d'` instead of `d`), so `Y - 3 'd'` could not be evaluated. Every quantity is now
  built the same way wherever it appears: as a literal, in a ratio, in a `within` or `before` / `after` phrase, or as
  the `starting` value of an aggregate.
  ([#1748](https://github.com/FirelyTeam/firely-cql-sdk/issues/1748))
