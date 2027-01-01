## Fixes

- **CQL to ELM translation** — an untyped `null` as the list argument of `contains` or `in`, as in `null contains 4`
  and `5 in null`, which reported "could not resolve", now translates to the list operator and evaluates to `false`
  per CQL §9.B. `GeneratorToolVersion` is unchanged (#2057).
