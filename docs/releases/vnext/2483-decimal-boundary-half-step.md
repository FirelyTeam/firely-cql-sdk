## Potentially Breaking

- **Runtime** — `LowBoundary` and `HighBoundary` of a Decimal are half a step either side of the last digit
  given, as the CQL 2.0 Reference corrects the examples of earlier versions: `LowBoundary(1.587, 8)` is
  `1.58650000` (was `1.58700000`) and `HighBoundary(1.587, 8)` is `1.58750000` (was `1.58799999`). At a
  coarser precision the low boundary is rounded down and the high boundary up, so `HighBoundary(1.587, 2)` is
  `1.59` (was `1.58`) and `LowBoundary(-1.587, 0)` is `-2` (was `-1`). Date, DateTime and Time
  boundaries are unchanged
  ([#2482](https://github.com/FirelyTeam/firely-cql-sdk/issues/2482),
  [#2483](https://github.com/FirelyTeam/firely-cql-sdk/pull/2483)).
