## Fixes

- **CQL to ELM translation** — the FHIRPath methods `X.union(Y)`, `X.intersect(Y)` and `X.exclude(Y)` translate, as
  the FHIRPath translation appendix of the spec defines them: exactly as `X union Y`, `X intersect Y` and `X except Y`,
  including the cast of lists of different element types to a list of a choice. They used to fail with
  `Could not resolve call to operator union`. A fluent function of the same name that applies to the arguments is
  still called instead. ([#2179](https://github.com/FirelyTeam/firely-cql-sdk/pull/2179),
  [#2167](https://github.com/FirelyTeam/firely-cql-sdk/issues/2167))
