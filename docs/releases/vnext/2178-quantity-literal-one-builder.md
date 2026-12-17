## Potentially Breaking

- **CQL to ELM translation** — a `within` or `before` / `after` phrase that moves a date or time by a quantity of the
  default unit `'1'`, which a quantity written without a unit has, as in `X within 3 of Y`, is now a translation error
  (`A date or time cannot be moved by the quantity 3 '1'; ...`). It used to translate and then fail when evaluated. A
  `before` / `after` offset without a unit was already an error, with the message `Unit is missing`, which is gone. A
  number moved by a quantity without a unit gets the unit `'1'`: `5 within 3 of 4` still translates, and
  `5 3 or less before 6` and `5 less than 3 after 6` now translate too. The other `before` / `after` forms on numbers
  still fail, as they did, because their comparison is defined for dates and times only.
  ([#1748](https://github.com/FirelyTeam/firely-cql-sdk/issues/1748), [#2178](https://github.com/FirelyTeam/firely-cql-sdk/pull/2178))

## Fixes

- **CQL to ELM translation** — the quantity offset of a `before` / `after` phrase, such as `X 3 'd' before Y`, kept the
  quotes around a quoted unit (`'d'` instead of `d`), so `Y - 3 'd'` could not be evaluated. Every quantity is now
  built the same way wherever it appears: as a literal, in a ratio, in a `within` or `before` / `after` phrase, or as
  the `starting` value of an aggregate.
  ([#1748](https://github.com/FirelyTeam/firely-cql-sdk/issues/1748), [#2178](https://github.com/FirelyTeam/firely-cql-sdk/pull/2178))
