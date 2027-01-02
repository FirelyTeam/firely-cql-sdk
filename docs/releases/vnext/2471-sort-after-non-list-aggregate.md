## Fixes

- **CQL to ELM translation** — A `sort` clause after an `aggregate` clause whose result is not a list is a
  translation error that names the result type. Such a query translated without a message and failed while the
  library was compiled. A sort after an aggregate that returns a list is unchanged
  ([#2469](https://github.com/FirelyTeam/firely-cql-sdk/issues/2469),
  [#2471](https://github.com/FirelyTeam/firely-cql-sdk/pull/2471)).
