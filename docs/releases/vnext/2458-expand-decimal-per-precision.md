## Potentially Breaking

- **Runtime** — The intervals that a Decimal `expand` returns have the precision of the `per`: each one ends one unit
  of the scale of the `per` below the next start. `expand { Interval[10.0, 12.5] } per 0.5` starts with
  `Interval[10.0, 10.4]`, where it started with `Interval[10.0, 10.49999999]`, and
  `expand Interval[10.0, 10.3] per 0.1` is `{ 10.0, 10.1, 10.2, 10.3 }`, where it left out `10.3`. An interval
  ending at the largest Decimal keeps its last partition. Because CQL evaluation results change, this forces at least a
  MESO version bump ([docs/versioning.md](../../versioning.md))
  ([#2457](https://github.com/FirelyTeam/firely-cql-sdk/issues/2457),
  [#2458](https://github.com/FirelyTeam/firely-cql-sdk/pull/2458)).
