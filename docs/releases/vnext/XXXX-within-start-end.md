## Fixes

- **CQL to ELM translation** — in `X within Q of start B` and `X within Q of end B`, the start or end of `B` is a
  point, so the closed form now carries the `and B is not null` guard of a point, as the reference translator writes
  it: `In(X, Interval[Start(B) - Q, Start(B) + Q]) and not IsNull(Start(B))`. When that start or end is null, the
  phrase used to be true, since membership reads null closed boundaries as unbounded; it is now false. The `properly`
  form is unchanged. `start` / `end` applied to a point, as in `X within 3 days of start @2020-01-01`, is now reported
  (`Could not resolve call to operator Start with signature (Date)`) instead of being silently ignored.
  ([#1749](https://github.com/FirelyTeam/firely-cql-sdk/issues/1749), [#XXXX](https://github.com/FirelyTeam/firely-cql-sdk/pull/XXXX))
