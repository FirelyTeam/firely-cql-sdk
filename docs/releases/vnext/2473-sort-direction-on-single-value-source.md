## Fixes

- **Code generator** — A query over a single value with a sort direction and no return clause, such as
  `(5) X sort asc`, compiles and gives that value. It failed while the library was compiled, with "No suitable method
  could be bound from: ListSort". `GeneratorToolVersion` is now 7.2.1.0
  ([#2472](https://github.com/FirelyTeam/firely-cql-sdk/issues/2472),
  [#2473](https://github.com/FirelyTeam/firely-cql-sdk/pull/2473)).
